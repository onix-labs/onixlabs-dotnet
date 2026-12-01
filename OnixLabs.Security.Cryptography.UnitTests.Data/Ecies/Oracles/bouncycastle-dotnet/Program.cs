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

// The SEC 1 oracle for the ECIES tests, built on Bouncy Castle for .NET. See ../README.md.
//
// Bouncy Castle for .NET's IesEngine has no ephemeral-key mode: it is initialized with a private key and the other party's public key.
// Given the ephemeral private key and the recipient's public key, it computes exactly SEC 1 v2 §5.1.3 steps 3 to 8: the X9.63 key
// derivation function (KDF2) over Z with SharedInfo1, AES-CBC with a zero IV and PKCS #7 padding, and HMAC over EM ‖ SharedInfo2. It
// returns EM ‖ D, and R is prepended here.
//
//   dotnet run -- generate > generated.json         Writes Bouncy Castle-made SEC 1 ciphertexts, in the fixture format. Those with an
//                                                  uncompressed R record the ephemeral key, so the library must reproduce them.
//   dotnet run -- verify < candidates.txt > out.txt Decrypts the library's "sec1" candidates, writing "id plaintext" or "id FAIL".

using System.Text.Json;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.EC;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Macs;
using Org.BouncyCastle.Crypto.Modes;
using Org.BouncyCastle.Crypto.Paddings;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;

SecureRandom random = new();

if (args is ["generate"]) Generate();
else if (args is ["verify"]) Verify();
else
{
    Console.Error.WriteLine("usage: dotnet run -- generate | verify < candidates.txt");
    return 2;
}

return 0;

void Generate()
{
    List<Dictionary<string, object>> vectors = [];
    (int Length, string SharedInfo1, string SharedInfo2, bool Compress)[] cases =
        [(0, "", "", false), (1, "", "", false), (15, "", "", false), (16, "", "", false), (33, "", "", false), (100, "0a0b", "", false),
            (100, "", "0c0d0e", false), (100, "01", "0203", false), (64, "", "", true), (64, "0405", "06", true)];

    foreach (string curve in (string[])["P-256", "P-384", "P-521", "secp256k1"])
    foreach ((string hash, int bits) in (ReadOnlySpan<(string, int)>)[("SHA1", 128), ("SHA256", 128), ("SHA256", 256), ("SHA384", 192), ("SHA512", 256)])
    foreach ((int length, string sharedInfo1, string sharedInfo2, bool compress) in cases)
    {
        ECDomainParameters domain = GetDomain(curve);
        AsymmetricCipherKeyPair recipient = GenerateKey(domain);
        AsymmetricCipherKeyPair ephemeral = GenerateKey(domain);
        byte[] message = SecureRandom.GetNextBytes(random, length);

        IesEngine engine = CreateEngine(hash);
        engine.Init(true, ephemeral.Private, recipient.Public, CreateParameters(hash, bits, sharedInfo1, sharedInfo2));
        byte[] body = engine.ProcessBlock(message, 0, message.Length);
        byte[] point = ((ECPublicKeyParameters)ephemeral.Public).Q.GetEncoded(compress);

        vectors.Add(new Dictionary<string, object>
        {
            ["id"] = vectors.Count + 1,
            ["direction"] = compress ? "decrypt" : "encrypt",
            ["curve"] = curve,
            ["scheme"] = $"sec1:{hash}:{bits}",
            ["recipient"] = Encode(recipient, domain),
            ["ephemeral"] = compress ? "" : Encode(ephemeral, domain),
            ["iv"] = "",
            ["sharedInfo1"] = sharedInfo1,
            ["sharedInfo2"] = sharedInfo2,
            ["msg"] = Convert.ToHexStringLower(message),
            ["ct"] = Convert.ToHexStringLower([..point, ..body])
        });
    }

    Console.WriteLine(JsonSerializer.Serialize(vectors, new JsonSerializerOptions { WriteIndented = true }));
}

void Verify()
{
    while (Console.ReadLine() is { } line)
    {
        // id, scheme, curve, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, msg, ct
        string[] fields = line.Split(' ');
        if (fields.Length != 10 || !fields[1].StartsWith("sec1:")) continue;

        string[] scheme = fields[1].Split(':');
        ECDomainParameters domain = GetDomain(fields[2]);
        int length = (domain.Curve.FieldSize + 7) / 8;
        byte[] recipient = Decode(fields[3]);
        byte[] ciphertext = Decode(fields[9]);
        int pointLength = ciphertext[0] == 0x04 ? 1 + (2 * length) : 1 + length;

        try
        {
            IesEngine engine = CreateEngine(scheme[1]);
            ECPrivateKeyParameters privateKey = new(new BigInteger(1, recipient, 1 + (2 * length), length), domain);
            ECPublicKeyParameters ephemeral = new(domain.Curve.DecodePoint(ciphertext[..pointLength]), domain);
            engine.Init(false, privateKey, ephemeral, CreateParameters(scheme[1], int.Parse(scheme[2]), Hex(fields[6]), Hex(fields[7])));
            byte[] plaintext = engine.ProcessBlock(ciphertext, pointLength, ciphertext.Length - pointLength);
            Console.WriteLine($"{fields[0]} {Convert.ToHexStringLower(plaintext)}");
        }
        catch (Exception exception)
        {
            Console.WriteLine($"{fields[0]} FAIL {exception.Message}");
        }
    }
}

static IesEngine CreateEngine(string hash) => new(
    new ECDHBasicAgreement(),
    new Kdf2BytesGenerator(CreateDigest(hash)),
    new HMac(CreateDigest(hash)),
    new PaddedBufferedBlockCipher(new CbcBlockCipher(new AesEngine()), new Pkcs7Padding()));

static ICipherParameters CreateParameters(string hash, int bits, string sharedInfo1, string sharedInfo2) =>
    new IesWithCipherParameters(Decode(sharedInfo1), Decode(sharedInfo2), CreateDigest(hash).GetDigestSize() * 8, bits);

static IDigest CreateDigest(string hash) => hash switch
{
    "SHA1" => new Sha1Digest(),
    "SHA256" => new Sha256Digest(),
    "SHA384" => new Sha384Digest(),
    _ => new Sha512Digest()
};

static ECDomainParameters GetDomain(string curve)
{
    X9ECParameters parameters = CustomNamedCurves.GetByName(curve switch
    {
        "P-256" => "secp256r1",
        "P-384" => "secp384r1",
        "P-521" => "secp521r1",
        _ => "secp256k1"
    });

    return new ECDomainParameters(parameters);
}

AsymmetricCipherKeyPair GenerateKey(ECDomainParameters domain)
{
    ECKeyPairGenerator generator = new();
    generator.Init(new ECKeyGenerationParameters(domain, random));
    return generator.GenerateKeyPair();
}

static string Encode(AsymmetricCipherKeyPair key, ECDomainParameters domain)
{
    int length = (domain.Curve.FieldSize + 7) / 8;
    byte[] point = ((ECPublicKeyParameters)key.Public).Q.GetEncoded(false);
    byte[] scalar = ((ECPrivateKeyParameters)key.Private).D.ToByteArrayUnsigned();
    return Convert.ToHexStringLower([..point, ..new byte[length - scalar.Length], ..scalar]);
}

static string Hex(string value) => value == "-" ? "" : value;

static byte[] Decode(string value) => value is "-" or "" ? [] : Convert.FromHexString(value);
