// Copyright 2020 ONIXLabs
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//    http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

// The Apple oracle for the ECIES tests. It uses the Security framework's own ECIES (SecKeyCreateEncryptedData and
// SecKeyCreateDecryptedData), so it runs on macOS only.
//
//   ecies_apple generate          Writes Apple-made ciphertexts as JSON lines: a key, an algorithm, a message and a ciphertext.
//   ecies_apple verify < input    Reads "id algorithm key ciphertext" lines (hex), decrypts each with Apple's code, and writes
//                                 "id plaintext" lines, or "id FAIL" when Apple refuses the ciphertext.
//
// Build: clang -o ecies_apple ecies_apple.c -framework Security -framework CoreFoundation

#include <Security/Security.h>
#include <stdio.h>
#include <string.h>

typedef struct { const char *name; CFStringRef algorithm; } Algorithm;

static Algorithm algorithms[] = {
    { "StandardX963SHA1AESGCM", NULL }, { "StandardX963SHA256AESGCM", NULL }, { "StandardX963SHA384AESGCM", NULL },
    { "StandardX963SHA512AESGCM", NULL }, { "CofactorX963SHA1AESGCM", NULL }, { "CofactorX963SHA256AESGCM", NULL },
    { "CofactorX963SHA384AESGCM", NULL }, { "CofactorX963SHA512AESGCM", NULL }, { "StandardVariableIVX963SHA256AESGCM", NULL },
    { "StandardVariableIVX963SHA384AESGCM", NULL }, { "StandardVariableIVX963SHA512AESGCM", NULL },
    { "CofactorVariableIVX963SHA256AESGCM", NULL }, { "CofactorVariableIVX963SHA384AESGCM", NULL },
    { "CofactorVariableIVX963SHA512AESGCM", NULL },
};

static void initialize(void) {
    CFStringRef values[] = {
        kSecKeyAlgorithmECIESEncryptionStandardX963SHA1AESGCM, kSecKeyAlgorithmECIESEncryptionStandardX963SHA256AESGCM,
        kSecKeyAlgorithmECIESEncryptionStandardX963SHA384AESGCM, kSecKeyAlgorithmECIESEncryptionStandardX963SHA512AESGCM,
        kSecKeyAlgorithmECIESEncryptionCofactorX963SHA1AESGCM, kSecKeyAlgorithmECIESEncryptionCofactorX963SHA256AESGCM,
        kSecKeyAlgorithmECIESEncryptionCofactorX963SHA384AESGCM, kSecKeyAlgorithmECIESEncryptionCofactorX963SHA512AESGCM,
        kSecKeyAlgorithmECIESEncryptionStandardVariableIVX963SHA256AESGCM, kSecKeyAlgorithmECIESEncryptionStandardVariableIVX963SHA384AESGCM,
        kSecKeyAlgorithmECIESEncryptionStandardVariableIVX963SHA512AESGCM, kSecKeyAlgorithmECIESEncryptionCofactorVariableIVX963SHA256AESGCM,
        kSecKeyAlgorithmECIESEncryptionCofactorVariableIVX963SHA384AESGCM, kSecKeyAlgorithmECIESEncryptionCofactorVariableIVX963SHA512AESGCM,
    };
    for (size_t i = 0; i < sizeof(algorithms) / sizeof(algorithms[0]); i++) algorithms[i].algorithm = values[i];
}

static CFStringRef find(const char *name) {
    for (size_t i = 0; i < sizeof(algorithms) / sizeof(algorithms[0]); i++)
        if (strcmp(algorithms[i].name, name) == 0) return algorithms[i].algorithm;
    return NULL;
}

static void print_hex(const UInt8 *bytes, long length) {
    for (long i = 0; i < length; i++) printf("%02x", bytes[i]);
}

static long parse_hex(const char *hex, UInt8 *out) {
    long length = (long)strlen(hex) / 2;
    for (long i = 0; i < length; i++) sscanf(hex + 2 * i, "%2hhx", &out[i]);
    return length;
}

static SecKeyRef create_key(int bits) {
    CFNumberRef size = CFNumberCreate(NULL, kCFNumberIntType, &bits);
    const void *keys[] = { kSecAttrKeyType, kSecAttrKeySizeInBits };
    const void *values[] = { kSecAttrKeyTypeECSECPrimeRandom, size };
    CFDictionaryRef attributes = CFDictionaryCreate(NULL, keys, values, 2, &kCFTypeDictionaryKeyCallBacks,
                                                    &kCFTypeDictionaryValueCallBacks);
    SecKeyRef key = SecKeyCreateRandomKey(attributes, NULL);
    CFRelease(attributes);
    CFRelease(size);
    return key;
}

static SecKeyRef import_private_key(const UInt8 *bytes, long length) {
    int bits = length == 97 ? 256 : length == 145 ? 384 : 521;
    CFNumberRef size = CFNumberCreate(NULL, kCFNumberIntType, &bits);
    const void *keys[] = { kSecAttrKeyType, kSecAttrKeyClass, kSecAttrKeySizeInBits };
    const void *values[] = { kSecAttrKeyTypeECSECPrimeRandom, kSecAttrKeyClassPrivate, size };
    CFDictionaryRef attributes = CFDictionaryCreate(NULL, keys, values, 3, &kCFTypeDictionaryKeyCallBacks,
                                                    &kCFTypeDictionaryValueCallBacks);
    CFDataRef data = CFDataCreate(NULL, bytes, length);
    SecKeyRef key = SecKeyCreateWithData(data, attributes, NULL);
    CFRelease(data);
    CFRelease(attributes);
    CFRelease(size);
    return key;
}

static int generate(void) {
    static const int sizes[] = { 256, 384, 521 };
    static const long lengths[] = { 0, 1, 15, 16, 17, 64, 100 };
    UInt8 message[100];
    int first = 1;

    printf("[\n");
    for (size_t s = 0; s < 3; s++) {
        SecKeyRef key = create_key(sizes[s]);
        SecKeyRef publicKey = SecKeyCopyPublicKey(key);
        CFDataRef keyData = SecKeyCopyExternalRepresentation(key, NULL);

        for (size_t a = 0; a < sizeof(algorithms) / sizeof(algorithms[0]); a++)
        for (size_t l = 0; l < sizeof(lengths) / sizeof(lengths[0]); l++) {
            arc4random_buf(message, sizeof(message));
            CFDataRef plaintext = CFDataCreate(NULL, message, lengths[l]);
            CFErrorRef error = NULL;
            CFDataRef ciphertext = SecKeyCreateEncryptedData(publicKey, algorithms[a].algorithm, plaintext, &error);
            if (ciphertext == NULL) { CFShow(error); return 1; }

            printf("%s  {\"curve\": \"P-%d\", \"algorithm\": \"%s\", \"key\": \"", first ? "" : ",\n", sizes[s], algorithms[a].name);
            print_hex(CFDataGetBytePtr(keyData), CFDataGetLength(keyData));
            printf("\", \"msg\": \"");
            print_hex(message, lengths[l]);
            printf("\", \"ct\": \"");
            print_hex(CFDataGetBytePtr(ciphertext), CFDataGetLength(ciphertext));
            printf("\"}");
            first = 0;

            CFRelease(ciphertext);
            CFRelease(plaintext);
        }

        CFRelease(keyData);
        CFRelease(publicKey);
        CFRelease(key);
    }
    printf("\n]\n");
    return 0;
}

static int verify(void) {
    static char line[1 << 16];
    static char id[64], name[128], keyHex[512], ctHex[1 << 15];
    static UInt8 keyBytes[256], ctBytes[1 << 14];

    while (fgets(line, sizeof(line), stdin) != NULL) {
        if (sscanf(line, "%63s %127s %511s %32767s", id, name, keyHex, ctHex) != 4) continue;
        long keyLength = parse_hex(keyHex, keyBytes);
        long ctLength = parse_hex(ctHex, ctBytes);
        SecKeyRef key = import_private_key(keyBytes, keyLength);
        CFStringRef algorithm = find(name);
        CFDataRef ciphertext = CFDataCreate(NULL, ctBytes, ctLength);
        CFDataRef plaintext = key && algorithm ? SecKeyCreateDecryptedData(key, algorithm, ciphertext, NULL) : NULL;

        printf("%s ", id);
        if (plaintext == NULL) printf("FAIL");
        else print_hex(CFDataGetBytePtr(plaintext), CFDataGetLength(plaintext));
        printf("\n");

        if (plaintext) CFRelease(plaintext);
        CFRelease(ciphertext);
        if (key) CFRelease(key);
    }
    return 0;
}

int main(int argc, char **argv) {
    initialize();
    if (argc == 2 && strcmp(argv[1], "generate") == 0) return generate();
    if (argc == 2 && strcmp(argv[1], "verify") == 0) return verify();
    fprintf(stderr, "usage: ecies_apple generate | verify < input\n");
    return 2;
}
