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

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OnixLabs.Security.Cryptography.UnitTests.Data;

namespace OnixLabs.Security.Cryptography.UnitTests;

public sealed class EciesTests
{
    /// <summary>
    /// The full key parameters of the Wycheproof private scalars, keyed by curve and scalar.
    /// </summary>
    /// <remarks>
    /// Why: importing a bare scalar makes the platform compute the public point, which takes about 140 ms on macOS, and the encoded-point
    /// cases share few distinct private keys.
    /// </remarks>
    private static readonly ConcurrentDictionary<string, ECParameters> PrivateKeyCache = new();

    /// <summary>
    /// The plaintext lengths that every variant is exercised with: empty, under, at and over one AES block, and several blocks.
    /// </summary>
    private static readonly int[] PlaintextLengths = [0, 1, 15, 16, 17, 31, 32, 100, 1000];

    /// <summary>
    /// Gets every supported pair of curve and variant, with each secp256k1 implementation.
    /// </summary>
    public static TheoryData<string, string, bool> CurvesAndSchemes
    {
        get
        {
            TheoryData<string, string, bool> data = [];

            foreach (string curve in (string[])["nistP256", "nistP384", "nistP521", "secp256k1"])
            foreach (string scheme in (string[])["Sec1", "Sec1Sha512Aes256", "BouncyCastle", "BouncyCastleSha256", "Apple", "AppleZeroIv",
                         "Ethereum"])
            foreach (bool usePlatform in curve == "secp256k1" ? (bool[])[false, true] : [true])
            {
                if (scheme.StartsWith("Apple") && curve == "secp256k1") continue;
                if (scheme == "Ethereum" && curve != "secp256k1") continue;
                data.Add(curve, scheme, usePlatform);
            }

            return data;
        }
    }

    [Theory(DisplayName = "Ecies must round-trip every plaintext length with every supported curve and variant")]
    [MemberData(nameof(CurvesAndSchemes))]
    public void EciesMustRoundTrip(string curveName, string schemeName, bool usePlatform)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(curveName), usePlatform);
        EciesScheme scheme = GetScheme(schemeName);
        bool takesSharedInfo = !schemeName.StartsWith("Apple");
        byte[] sharedInfo1 = takesSharedInfo ? "first"u8.ToArray() : [];
        byte[] sharedInfo2 = takesSharedInfo ? "second"u8.ToArray() : [];

        foreach (int length in PlaintextLengths)
        {
            byte[] plaintext = RandomNumberGenerator.GetBytes(length);

            // When
            byte[] ciphertext = ecies.Encrypt(plaintext, scheme, sharedInfo1, sharedInfo2);
            byte[] decrypted = ecies.Decrypt(ciphertext, scheme, sharedInfo1, sharedInfo2);

            // Then
            Assert.Equal(ecies.GetCiphertextLength(length, scheme), ciphertext.Length);
            Assert.Equal(0x04, ciphertext[0]);
            Assert.Equal(plaintext, decrypted);
        }
    }

    [Theory(DisplayName = "Ecies must produce a different ciphertext every time")]
    [MemberData(nameof(CurvesAndSchemes))]
    public void EciesMustProduceADifferentCiphertextEveryTime(string curveName, string schemeName, bool usePlatform)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(curveName), usePlatform);
        EciesScheme scheme = GetScheme(schemeName);
        byte[] plaintext = "The same message"u8.ToArray();

        // When
        byte[] first = ecies.Encrypt(plaintext, scheme);
        byte[] second = ecies.Encrypt(plaintext, scheme);

        // Then
        Assert.NotEqual(first, second);
    }

    [Theory(DisplayName = "Ecies must reject a ciphertext with any byte changed")]
    [MemberData(nameof(CurvesAndSchemes))]
    public void EciesMustRejectATamperedCiphertext(string curveName, string schemeName, bool usePlatform)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(curveName), usePlatform);
        EciesScheme scheme = GetScheme(schemeName);
        byte[] ciphertext = ecies.Encrypt("Do not change me"u8.ToArray(), scheme);

        for (int index = 0; index < ciphertext.Length; index++)
        {
            byte[] tampered = (byte[])ciphertext.Clone();
            tampered[index] ^= 0x01;

            // When
            Exception? exception = Record.Exception(() => ecies.Decrypt(tampered, scheme));

            // Then
            Assert.IsAssignableFrom<CryptographicException>(exception);
        }
    }

    [Theory(DisplayName = "Ecies must reject a ciphertext decrypted with different shared information")]
    [InlineData("Sec1", true)]
    [InlineData("Sec1", false)]
    [InlineData("BouncyCastle", true)]
    [InlineData("BouncyCastle", false)]
    [InlineData("Ethereum", true)]
    [InlineData("Ethereum", false)]
    public void EciesMustRejectDifferentSharedInformation(string schemeName, bool changeFirst)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve("secp256k1"));
        EciesScheme scheme = GetScheme(schemeName);
        byte[] ciphertext = ecies.Encrypt("message"u8, scheme, "one"u8, "two"u8);

        // When
        Exception? exception = Record.Exception(() =>
            ecies.Decrypt(ciphertext, scheme, changeFirst ? "One"u8 : "one"u8, changeFirst ? "two"u8 : "Two"u8));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Theory(DisplayName = "Ecies must not decrypt a ciphertext with another variant")]
    [InlineData("Sec1", "BouncyCastle")]
    [InlineData("BouncyCastle", "Sec1")]
    [InlineData("Sec1", "Sec1Sha512Aes256")]
    [InlineData("Apple", "AppleZeroIv")]
    [InlineData("Ethereum", "Sec1")]
    public void EciesMustNotDecryptWithAnotherVariant(string encryptWith, string decryptWith)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(encryptWith.StartsWith("Apple") ? "nistP256" : "secp256k1"));
        byte[] ciphertext = ecies.Encrypt("message"u8.ToArray(), GetScheme(encryptWith));

        // When
        Exception? exception = Record.Exception(() => ecies.Decrypt(ciphertext, GetScheme(decryptWith)));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Fact(DisplayName = "Ecies must decrypt SEC 1 ciphertexts whose ephemeral public key is compressed")]
    public void EciesMustDecryptSec1CiphertextsWithACompressedEphemeralKey()
    {
        foreach (string curveName in (string[])["nistP256", "nistP384", "nistP521", "secp256k1"])
        {
            // Given
            using Ecies ecies = Ecies.Create(GetCurve(curveName));
            int fieldLength = (ecies.KeySize + 7) / 8;
            byte[] plaintext = "compressed"u8.ToArray();
            byte[] ciphertext = ecies.Encrypt(plaintext, EciesScheme.Sec1);
            byte[] compressed = [(byte)(0x02 | (ciphertext[2 * fieldLength] & 1)), ..ciphertext.AsSpan(1, fieldLength),
                ..ciphertext.AsSpan(1 + (2 * fieldLength))];

            // When
            byte[] decrypted = ecies.Decrypt(compressed, EciesScheme.Sec1);

            // Then
            Assert.Equal(plaintext, decrypted);
        }
    }

    [Theory(DisplayName = "Ecies must refuse a compressed ephemeral public key for variants that never send one")]
    [InlineData("Apple")]
    [InlineData("Ethereum")]
    public void EciesMustRefuseACompressedEphemeralKey(string schemeName)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(schemeName == "Apple" ? "nistP256" : "secp256k1"));
        EciesScheme scheme = GetScheme(schemeName);
        byte[] ciphertext = ecies.Encrypt("compressed"u8.ToArray(), scheme);
        byte[] compressed = [(byte)(0x02 | (ciphertext[64] & 1)), ..ciphertext.AsSpan(1, 32), ..ciphertext.AsSpan(65)];

        // When
        Exception? exception = Record.Exception(() => ecies.Decrypt(compressed, scheme));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Theory(DisplayName = "Ecies must reject truncated and malformed ciphertexts")]
    [InlineData("Sec1", 0)]
    [InlineData("Sec1", 1)]
    [InlineData("Sec1", 65)]
    [InlineData("Sec1", 65 + 16 + 31)]
    [InlineData("Apple", 65 + 15)]
    [InlineData("Ethereum", 65 + 16 + 31)]
    public void EciesMustRejectTruncatedCiphertexts(string schemeName, int length)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(schemeName == "Apple" ? "nistP256" : "secp256k1"));
        EciesScheme scheme = GetScheme(schemeName);
        byte[] ciphertext = ecies.Encrypt(new byte[64], scheme);

        // When
        Exception? exception = Record.Exception(() => ecies.Decrypt(ciphertext.AsSpan(0, length), scheme));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Theory(DisplayName = "Ecies must reject an ephemeral public key that is not on the curve")]
    [InlineData("nistP256")]
    [InlineData("secp256k1")]
    public void EciesMustRejectAnEphemeralKeyNotOnTheCurve(string curveName)
    {
        // Given
        using Ecies ecies = Ecies.Create(GetCurve(curveName));
        byte[] ciphertext = ecies.Encrypt("message"u8.ToArray(), EciesScheme.Sec1);
        ciphertext[64] ^= 0x01;

        // When
        Exception? exception = Record.Exception(() => ecies.Decrypt(ciphertext, EciesScheme.Sec1));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
        Assert.IsNotType<AuthenticationTagMismatchException>(exception);
    }

    [Fact(DisplayName = "Ecies must encrypt with a public key alone, and refuse to decrypt with one")]
    public void EciesMustEncryptWithAPublicKeyAlone()
    {
        // Given
        using Ecies recipient = Ecies.Create();
        using Ecies sender = Ecies.Create(recipient.ExportParameters(false));

        // When
        byte[] ciphertext = sender.Encrypt("for the recipient"u8.ToArray(), EciesScheme.Sec1);
        byte[] decrypted = recipient.Decrypt(ciphertext, EciesScheme.Sec1);
        Exception? exception = Record.Exception(() => sender.Decrypt(ciphertext, EciesScheme.Sec1));

        // Then
        Assert.Equal("for the recipient"u8.ToArray(), decrypted);
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Fact(DisplayName = "Ecies must refuse variants that do not support the key's curve")]
    public void EciesMustRefuseUnsupportedCurveAndVariantPairs()
    {
        // Given
        using Ecies secp256k1 = Ecies.Create(Secp256k1DiffieHellman.Curve);
        using Ecies p256 = Ecies.Create(ECCurve.NamedCurves.nistP256);

        // When
        Exception? apple = Record.Exception(() => secp256k1.Encrypt(new byte[1], EciesScheme.Apple));
        Exception? ethereum = Record.Exception(() => p256.Encrypt(new byte[1], EciesScheme.Ethereum));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(apple);
        Assert.IsAssignableFrom<CryptographicException>(ethereum);
    }

    [Fact(DisplayName = "Ecies must refuse shared information for Apple's variant")]
    public void EciesMustRefuseSharedInformationForApple()
    {
        // Given
        using Ecies ecies = Ecies.Create();

        // When
        Exception? exception = Record.Exception(() => ecies.Encrypt(new byte[1], EciesScheme.Apple, "info"u8));

        // Then
        Assert.IsType<ArgumentException>(exception);
    }

    [Fact(DisplayName = "Ecies must refuse curves other than P-256, P-384, P-521 and secp256k1")]
    public void EciesMustRefuseOtherCurves()
    {
        // When
        Exception? exception = Record.Exception(() => Ecies.Create(ECCurve.NamedCurves.brainpoolP256r1));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Fact(DisplayName = "Ecies must refuse a public key that is not on the curve")]
    public void EciesMustRefuseAPublicKeyNotOnTheCurve()
    {
        // Given
        using Ecies ecies = Ecies.Create();
        ECParameters parameters = ecies.ExportParameters(false);
        parameters.Q.Y![^1] ^= 0x01;

        // When
        Exception? exception = Record.Exception(() => Ecies.Create(parameters));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    [Theory(DisplayName = "Ecies must round-trip keys through PKCS #8, SubjectPublicKeyInfo and PEM")]
    [InlineData("nistP256")]
    [InlineData("nistP384")]
    [InlineData("nistP521")]
    [InlineData("secp256k1")]
    public void EciesMustRoundTripKeyFormats(string curveName)
    {
        // Given
        using Ecies original = Ecies.Create(GetCurve(curveName));
        byte[] ciphertext = original.Encrypt("key formats"u8.ToArray(), EciesScheme.Sec1);
        using Ecies fromPkcs8 = Ecies.Create();
        using Ecies fromPem = Ecies.Create();
        using Ecies fromSpki = Ecies.Create();
        using Ecies fromEncrypted = Ecies.Create();
        PbeParameters pbe = new(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);

        // When
        fromPkcs8.ImportPkcs8PrivateKey(original.ExportPkcs8PrivateKey(), out _);
        fromPem.ImportFromPem(original.ExportECPrivateKeyPem());
        fromSpki.ImportSubjectPublicKeyInfo(original.ExportSubjectPublicKeyInfo(), out _);
        fromEncrypted.ImportEncryptedPkcs8PrivateKey("password"u8, original.ExportEncryptedPkcs8PrivateKey("password"u8, pbe), out _);

        // Then
        Assert.Equal("key formats"u8.ToArray(), fromPkcs8.Decrypt(ciphertext, EciesScheme.Sec1));
        Assert.Equal("key formats"u8.ToArray(), fromPem.Decrypt(ciphertext, EciesScheme.Sec1));
        Assert.Equal("key formats"u8.ToArray(), fromEncrypted.Decrypt(ciphertext, EciesScheme.Sec1));
        Assert.Equal("key formats"u8.ToArray(), original.Decrypt(fromSpki.Encrypt("key formats"u8.ToArray(), EciesScheme.Sec1),
            EciesScheme.Sec1));
        Assert.Equal(original.KeySize, fromSpki.KeySize);
    }

    [Fact(DisplayName = "Ecies must report and change its key size as ECDsa does")]
    public void EciesMustReportAndChangeItsKeySize()
    {
        // Given
        using Ecies ecies = Ecies.Create();

        // When
        int initial = ecies.KeySize;
        ecies.KeySize = 521;
        string? oid = ecies.ExportParameters(false).Curve.Oid.Value;
        Exception? exception = Record.Exception(() => ecies.KeySize = 300);

        // Then
        Assert.Equal(256, initial);
        Assert.Equal(521, ecies.KeySize);
        Assert.Equal("1.3.132.0.35", oid);
        Assert.IsAssignableFrom<CryptographicException>(exception);
        Assert.Equal("ECIES", ecies.KeyExchangeAlgorithm);
        Assert.Null(ecies.SignatureAlgorithm);
    }

    [Fact(DisplayName = "Ecies span methods must write the same results and report short destinations")]
    public void EciesSpanMethodsMustWriteTheSameResults()
    {
        // Given
        using Ecies ecies = Ecies.Create();
        byte[] plaintext = "span"u8.ToArray();
        int length = ecies.GetCiphertextLength(plaintext.Length, EciesScheme.Sec1);
        byte[] ciphertext = new byte[length + 10];
        byte[] decrypted = new byte[100];

        // When
        bool encryptedShort = ecies.TryEncrypt(plaintext, new byte[length - 1], EciesScheme.Sec1, out int shortWritten);
        int written = ecies.Encrypt(plaintext, ciphertext, EciesScheme.Sec1);
        bool decryptedShort = ecies.TryDecrypt(ciphertext.AsSpan(0, written), new byte[3], EciesScheme.Sec1, out int shortRead);
        bool decryptedOk = ecies.TryDecrypt(ciphertext.AsSpan(0, written), decrypted, EciesScheme.Sec1, out int read);

        // Then
        Assert.False(encryptedShort);
        Assert.Equal(0, shortWritten);
        Assert.Equal(length, written);
        Assert.False(decryptedShort);
        Assert.Equal(0, shortRead);
        Assert.True(decryptedOk);
        Assert.Equal(plaintext, decrypted.AsSpan(0, read).ToArray());
        Assert.Throws<ArgumentException>(() => ecies.Encrypt(plaintext, new byte[length - 1], EciesScheme.Sec1));
        Assert.Throws<ArgumentException>(() => ecies.Decrypt(ciphertext.AsSpan(0, written), new byte[3], EciesScheme.Sec1));
    }

    [Fact(DisplayName = "Ecies must throw ObjectDisposedException once disposed")]
    public void EciesMustThrowOnceDisposed()
    {
        // Given
        Ecies ecies = Ecies.Create();
        ecies.Dispose();

        // Then
        Assert.Throws<ObjectDisposedException>(() => ecies.Encrypt(new byte[1], EciesScheme.Sec1));
        Assert.Throws<ObjectDisposedException>(() => ecies.ExportParameters(false));
    }

    [Fact(DisplayName = "EciesScheme must compare by value and describe itself")]
    public void EciesSchemeMustCompareByValue()
    {
        // Given
        byte[] iv = new byte[16];

        // Then
        Assert.Equal(EciesScheme.Sec1, EciesScheme.CreateSec1(HashAlgorithmName.SHA256));
        Assert.True(EciesScheme.Sec1 == EciesScheme.CreateSec1(HashAlgorithmName.SHA256, 128));
        Assert.NotEqual(EciesScheme.Sec1, EciesScheme.CreateSec1(HashAlgorithmName.SHA256, 256));
        Assert.Equal(EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, iv), EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, iv));
        Assert.NotEqual(EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, iv),
            EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, [1, ..new byte[15]]));
        Assert.Equal(EciesScheme.Apple, EciesScheme.CreateApple(HashAlgorithmName.SHA256, useVariableIv: true));
        Assert.Equal("SEC 1 (SHA256, AES-128-CBC)", EciesScheme.Sec1.ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => EciesScheme.CreateSec1(HashAlgorithmName.MD5));
        Assert.Throws<ArgumentOutOfRangeException>(() => EciesScheme.CreateSec1(HashAlgorithmName.SHA256, 64));
        Assert.Throws<ArgumentException>(() => EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, new byte[12]));
        Assert.Throws<ArgumentOutOfRangeException>(() => EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, iv, 128, 100));
    }

    [Fact(DisplayName = "EciesSchemeKind must list its four families, and every variant must report its family")]
    public void EciesSchemeKindMustListItsFamilies()
    {
        // Given
        byte[] iv = new byte[16];

        // Then
        Assert.Equal(["Sec1", "BouncyCastle", "Apple", "Ethereum"], EciesSchemeKind.GetAll().OrderBy(kind => kind.Value).Select(kind => kind.Name));
        Assert.Same(EciesSchemeKind.Apple, EciesSchemeKind.FromName("Apple"));
        Assert.Same(EciesSchemeKind.Ethereum, EciesSchemeKind.FromValue(3));
        Assert.Same(EciesSchemeKind.Sec1, EciesScheme.Sec1.Kind);
        Assert.Same(EciesSchemeKind.Sec1, EciesScheme.CreateSec1(HashAlgorithmName.SHA512, 256).Kind);
        Assert.Same(EciesSchemeKind.BouncyCastle, EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, iv).Kind);
        Assert.Same(EciesSchemeKind.Apple, EciesScheme.Apple.Kind);
        Assert.Same(EciesSchemeKind.Ethereum, EciesScheme.Ethereum.Kind);
    }

    /// <summary>
    /// Verifies every case of Project Wycheproof's encoded-point ECDH vectors, <c>ecdh_secp256r1_ecpoint_test.json</c>,
    /// <c>ecdh_secp384r1_ecpoint_test.json</c> and <c>ecdh_secp521r1_ecpoint_test.json</c>, through the code that reads an ECIES ephemeral
    /// public key. Valid cases must produce the shared secret; invalid encodings and points not on the curve must be rejected.
    /// </summary>
    [Theory(DisplayName = "Ecies must read ephemeral public keys as Project Wycheproof's encoded-point ECDH vectors require")]
    [WycheproofEcdhData("secp256r1_ecpoint")]
    [WycheproofEcdhData("secp384r1_ecpoint")]
    [WycheproofEcdhData("secp521r1_ecpoint")]
    public void EciesMustSatisfyWycheproofEncodedPointVectors(
        int tcId, string curve, byte[] privateKey, byte[] publicKey, byte[] shared, string result, string flags)
    {
        // Given
        _ = (tcId, flags);
        ECCurve namedCurve = curve switch
        {
            "secp256r1_ecpoint" => ECCurve.NamedCurves.nistP256,
            "secp384r1_ecpoint" => ECCurve.NamedCurves.nistP384,
            _ => ECCurve.NamedCurves.nistP521
        };
        using Ecies ecies = Ecies.Create(GetPrivateKey(namedCurve, privateKey));

        // When
        byte[]? actual = null;
        Exception? exception = Record.Exception(() => actual = ecies.DeriveSharedSecret(publicKey));

        // Then
        switch (result)
        {
            case "valid":
                Assert.Null(exception);
                Assert.Equal(shared, actual);
                break;
            case "invalid":
                Assert.IsAssignableFrom<CryptographicException>(exception);
                break;
            default:
                if (exception is null) Assert.Equal(shared, actual);
                else Assert.IsAssignableFrom<CryptographicException>(exception);
                break;
        }
    }

    /// <summary>
    /// Gets the named curve with the specified name.
    /// </summary>
    /// <param name="name">The curve name.</param>
    /// <returns>Returns the named curve.</returns>
    internal static ECCurve GetCurve(string name) => name switch
    {
        "nistP256" => ECCurve.NamedCurves.nistP256,
        "nistP384" => ECCurve.NamedCurves.nistP384,
        "nistP521" => ECCurve.NamedCurves.nistP521,
        _ => ECCurve.CreateFromValue("1.3.132.0.10")
    };

    /// <summary>
    /// Gets the variant with the specified test name.
    /// </summary>
    /// <param name="name">The test name of the variant.</param>
    /// <returns>Returns the variant.</returns>
    private static EciesScheme GetScheme(string name) => name switch
    {
        "Sec1" => EciesScheme.Sec1,
        "Sec1Sha512Aes256" => EciesScheme.CreateSec1(HashAlgorithmName.SHA512, 256),
        "BouncyCastle" => EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA1, Encoding.ASCII.GetBytes("0123456789abcdef")),
        "BouncyCastleSha256" => EciesScheme.CreateBouncyCastle(HashAlgorithmName.SHA256, new byte[16], 256, 256),
        "Apple" => EciesScheme.Apple,
        "AppleZeroIv" => EciesScheme.CreateApple(HashAlgorithmName.SHA384, useVariableIv: false),
        _ => EciesScheme.Ethereum
    };

    /// <summary>
    /// Gets the full key parameters for a Wycheproof private scalar, computing the public point once per distinct scalar.
    /// </summary>
    /// <param name="curve">The named curve.</param>
    /// <param name="privateKey">The private scalar, which may have a leading zero byte.</param>
    /// <returns>Returns the key parameters.</returns>
    private static ECParameters GetPrivateKey(ECCurve curve, byte[] privateKey)
    {
        int length = curve.Oid.Value switch { "1.3.132.0.34" => 48, "1.3.132.0.35" => 66, _ => 32 };
        string cacheKey = $"{curve.Oid.Value}:{Convert.ToHexString(privateKey)}";

        return PrivateKeyCache.GetOrAdd(cacheKey, _ =>
        {
            byte[] scalar = new byte[length];
            ReadOnlySpan<byte> trimmed = privateKey.AsSpan().TrimStart((byte)0);
            trimmed.CopyTo(scalar.AsSpan(length - trimmed.Length));

            using ECDiffieHellman algorithm = ECDiffieHellman.Create(new ECParameters { Curve = curve, D = scalar });
            return algorithm.ExportParameters(true);
        });
    }
}
