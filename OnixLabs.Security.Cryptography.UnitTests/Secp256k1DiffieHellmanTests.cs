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
using System.Numerics;
using System.Security.Cryptography;
using OnixLabs.Security.Cryptography.UnitTests.Data;

namespace OnixLabs.Security.Cryptography.UnitTests;

public sealed class Secp256k1DiffieHellmanTests
{
    /// <summary>
    /// The order n of the secp256k1 base point.
    /// </summary>
    private static readonly BigInteger Order = new(
        Convert.FromHexString("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141"), isUnsigned: true, isBigEndian: true);

    /// <summary>
    /// The secp256k1 base point, decoded by the variable-time code that verification uses, as an independent reference.
    /// </summary>
    private static readonly Secp256k1Point Generator = Secp256k1Point.TryDecode(Convert.FromHexString(
        "0479BE667EF9DCBBAC55A06295CE870B07029BFCDB2DCE28D959F2815B16F81798" +
        "483ADA7726A3C4655DA4FBFC0E1108A8FD17B448A68554199C47D08FFB10D4B8"), out Secp256k1Point point)
        ? point
        : throw new InvalidOperationException();

    /// <summary>
    /// The implementations to run every case through: the managed code, and the platform's where it supports secp256k1.
    /// </summary>
    private static readonly bool[] Implementations = Secp256k1DiffieHellman.IsPlatformSupported ? [false, true] : [false];

    /// <summary>
    /// Verifies every case of Project Wycheproof's <c>testvectors_v1/ecdh_secp256k1_test.json</c> through both implementations. Valid
    /// cases must produce the shared secret. Invalid cases, including every point that is not on the curve and every key on another curve,
    /// must throw <see cref="CryptographicException"/>. Acceptable cases may do either.
    /// </summary>
    [Theory(DisplayName = "Secp256k1DiffieHellman must satisfy Project Wycheproof ECDH test vectors")]
    [WycheproofEcdhData("secp256k1")]
    public void Secp256k1DiffieHellmanMustSatisfyWycheproofTestVectors(
        int tcId, string curve, byte[] privateKey, byte[] publicKey, byte[] shared, string result, string flags)
    {
        _ = (tcId, curve, flags);

        foreach (bool usePlatform in Implementations)
        {
            // Given
            using Secp256k1DiffieHellman ours = new(usePlatform);
            ours.ImportParameters(new ECParameters { Curve = Secp256k1DiffieHellman.Curve, D = ToScalar(privateKey) });

            // When
            byte[]? actual = null;
            Exception? exception = Record.Exception(() =>
            {
                using Secp256k1DiffieHellman theirs = new(usePlatform);
                theirs.ImportSubjectPublicKeyInfo(publicKey, out _);
                using ECDiffieHellmanPublicKey theirPublicKey = theirs.PublicKey;
                actual = ours.DeriveRawSecretAgreement(theirPublicKey);
            });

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
    }

    [Theory(DisplayName = "Secp256k1ProjectivePoint.Multiply must agree with the variable-time point arithmetic")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000001")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000002")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000003")]
    [InlineData("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364140")]
    [InlineData("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD036413F")]
    [InlineData("7FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF5D576E7357A4501DDFE92F46681B20A0")]
    [InlineData("8000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("AA5E28D6A97A2479A65527F7290311A3624D4CC0FA1578598EE3C2613BF99522")]
    public void MultiplyMustAgreeWithVariableTimeArithmetic(string scalarHex)
    {
        // Given
        byte[] scalar = Convert.FromHexString(scalarHex);
        Secp256k1Point expected = MultiplyVariableTime(new BigInteger(scalar, isUnsigned: true, isBigEndian: true), Generator);

        // When
        bool isFinite = Secp256k1ProjectivePoint.Multiply(scalar, Secp256k1ProjectivePoint.Generator)
            .TryGetAffine(out Secp256k1FieldElement x, out Secp256k1FieldElement y);

        // Then
        Assert.True(isFinite);
        Assert.Equal(expected.GetAffineX(), x);
        Assert.Equal(expected.GetAffineY(), y);
    }

    [Fact(DisplayName = "Secp256k1ProjectivePoint.Multiply must agree with the variable-time point arithmetic for random scalars")]
    public void MultiplyMustAgreeWithVariableTimeArithmeticForRandomScalars()
    {
        for (int index = 0; index < 32; index++)
        {
            // Given
            byte[] scalar = RandomNumberGenerator.GetBytes(32);
            Secp256k1Point expected = MultiplyVariableTime(new BigInteger(scalar, isUnsigned: true, isBigEndian: true) % Order, Generator);

            // When
            bool isFinite = Secp256k1ProjectivePoint.Multiply(scalar, Secp256k1ProjectivePoint.Generator)
                .TryGetAffine(out Secp256k1FieldElement x, out Secp256k1FieldElement y);

            // Then
            Assert.True(isFinite);
            Assert.Equal(expected.GetAffineX(), x);
            Assert.Equal(expected.GetAffineY(), y);
        }
    }

    [Fact(DisplayName = "Secp256k1ProjectivePoint.Multiply must give the point at infinity for the order and for zero")]
    public void MultiplyMustGiveInfinityForTheOrderAndForZero()
    {
        // Given
        byte[] order = Convert.FromHexString("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141");
        byte[] zero = new byte[32];

        // When
        bool orderIsFinite = Secp256k1ProjectivePoint.Multiply(order, Secp256k1ProjectivePoint.Generator).TryGetAffine(out _, out _);
        bool zeroIsFinite = Secp256k1ProjectivePoint.Multiply(zero, Secp256k1ProjectivePoint.Generator).TryGetAffine(out _, out _);

        // Then
        Assert.False(orderIsFinite);
        Assert.False(zeroIsFinite);
    }

    [Fact(DisplayName = "Secp256k1DiffieHellman must derive the same secret on both sides, through both implementations")]
    public void Secp256k1DiffieHellmanMustDeriveTheSameSecretOnBothSides()
    {
        foreach (bool alicePlatform in Implementations)
        foreach (bool bobPlatform in Implementations)
        {
            // Given
            using Secp256k1DiffieHellman alice = new(alicePlatform);
            using Secp256k1DiffieHellman bob = new(bobPlatform);
            alice.GenerateKey(Secp256k1DiffieHellman.Curve);
            bob.GenerateKey(Secp256k1DiffieHellman.Curve);
            using ECDiffieHellmanPublicKey alicePublicKey = alice.PublicKey;
            using ECDiffieHellmanPublicKey bobPublicKey = bob.PublicKey;

            // When
            byte[] aliceSecret = alice.DeriveRawSecretAgreement(bobPublicKey);
            byte[] bobSecret = bob.DeriveRawSecretAgreement(alicePublicKey);

            // Then
            Assert.Equal(32, aliceSecret.Length);
            Assert.Equal(aliceSecret, bobSecret);
            Assert.Equal(SHA256.HashData(aliceSecret), alice.DeriveKeyFromHash(bobPublicKey, HashAlgorithmName.SHA256, null, null));
            Assert.Equal(HMACSHA256.HashData([1, 2, 3], [9, ..aliceSecret, 8]),
                alice.DeriveKeyFromHmac(bobPublicKey, HashAlgorithmName.SHA256, [1, 2, 3], [9], [8]));
        }
    }

    [Fact(DisplayName = "Secp256k1DiffieHellman must round-trip PKCS #8, SubjectPublicKeyInfo and PEM through the base class")]
    public void Secp256k1DiffieHellmanMustRoundTripKeyFormats()
    {
        foreach (bool usePlatform in Implementations)
        {
            // Given
            using Secp256k1DiffieHellman original = new(usePlatform);
            original.GenerateKey(Secp256k1DiffieHellman.Curve);
            ECParameters expected = original.ExportParameters(true);

            // When
            using Secp256k1DiffieHellman fromPkcs8 = new(usePlatform);
            fromPkcs8.ImportPkcs8PrivateKey(original.ExportPkcs8PrivateKey(), out _);
            using Secp256k1DiffieHellman fromPem = new(usePlatform);
            fromPem.ImportFromPem(original.ExportECPrivateKeyPem());
            using Secp256k1DiffieHellman fromSpki = new(usePlatform);
            fromSpki.ImportSubjectPublicKeyInfo(original.ExportSubjectPublicKeyInfo(), out _);

            // Then
            Assert.Equal(expected.D, fromPkcs8.ExportParameters(true).D);
            Assert.Equal(expected.D, fromPem.ExportParameters(true).D);
            Assert.Equal(expected.Q.X, fromSpki.ExportParameters(false).Q.X);
            Assert.Equal(expected.Q.Y, fromSpki.ExportParameters(false).Q.Y);
            Assert.Throws<CryptographicException>(() => fromSpki.ExportParameters(true));
            Assert.Equal("1.3.132.0.10", fromPkcs8.ExportParameters(false).Curve.Oid.Value);
        }
    }

    [Fact(DisplayName = "Secp256k1DiffieHellman must export the explicit secp256k1 parameters")]
    public void Secp256k1DiffieHellmanMustExportExplicitParameters()
    {
        // Given
        using Secp256k1DiffieHellman key = new(usePlatform: false);

        // When
        ECParameters parameters = key.ExportExplicitParameters(false);

        // Then
        Assert.True(parameters.Curve.IsPrime);
        Assert.Equal(Convert.FromHexString("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEFFFFFC2F"), parameters.Curve.Prime);
        Assert.Equal(new byte[32], parameters.Curve.A);
        Assert.Equal(7, parameters.Curve.B![^1]);
        Assert.Equal(Convert.FromHexString("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141"), parameters.Curve.Order);
    }

    [Theory(DisplayName = "Secp256k1DiffieHellman must reject private keys outside [1, n)")]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141")]
    [InlineData("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF")]
    [InlineData("0102")]
    public void Secp256k1DiffieHellmanMustRejectPrivateKeysOutsideTheRange(string scalarHex)
    {
        foreach (bool usePlatform in Implementations)
        {
            // Given
            using Secp256k1DiffieHellman key = new(usePlatform);

            // When
            Exception? exception = Record.Exception(() =>
                key.ImportParameters(new ECParameters { Curve = Secp256k1DiffieHellman.Curve, D = Convert.FromHexString(scalarHex) }));

            // Then
            Assert.IsAssignableFrom<CryptographicException>(exception);
        }
    }

    [Fact(DisplayName = "Secp256k1DiffieHellman must reject a private key that does not match its public key")]
    public void Secp256k1DiffieHellmanMustRejectMismatchedKeys()
    {
        foreach (bool usePlatform in Implementations)
        {
            // Given
            using Secp256k1DiffieHellman first = new(usePlatform);
            using Secp256k1DiffieHellman second = new(usePlatform);
            ECParameters mismatched = first.ExportParameters(true);
            mismatched.Q = second.ExportParameters(false).Q;
            using Secp256k1DiffieHellman key = new(usePlatform);

            // When
            Exception? exception = Record.Exception(() => key.ImportParameters(mismatched));

            // Then
            Assert.IsAssignableFrom<CryptographicException>(exception);
        }
    }

    [Fact(DisplayName = "Secp256k1DiffieHellman must reject keys on other curves")]
    public void Secp256k1DiffieHellmanMustRejectKeysOnOtherCurves()
    {
        // Given
        using ECDiffieHellman other = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using ECDiffieHellmanPublicKey otherPublicKey = other.PublicKey;
        using Secp256k1DiffieHellman key = new(usePlatform: false);

        // When
        Exception? importException = Record.Exception(() => key.ImportParameters(other.ExportParameters(false)));
        Exception? deriveException = Record.Exception(() => key.DeriveRawSecretAgreement(otherPublicKey));
        Exception? generateException = Record.Exception(() => key.GenerateKey(ECCurve.NamedCurves.nistP256));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(importException);
        Assert.IsAssignableFrom<CryptographicException>(deriveException);
        Assert.IsAssignableFrom<CryptographicException>(generateException);
    }

    [Fact(DisplayName = "Secp256k1DiffieHellman must not derive a secret from a public key alone")]
    public void Secp256k1DiffieHellmanMustNotDeriveFromAPublicKeyAlone()
    {
        // Given
        using Secp256k1DiffieHellman other = new(usePlatform: false);
        using ECDiffieHellmanPublicKey otherPublicKey = other.PublicKey;
        using Secp256k1DiffieHellman key = new(usePlatform: false);
        key.ImportParameters(other.ExportParameters(false));

        // When
        Exception? exception = Record.Exception(() => key.DeriveRawSecretAgreement(otherPublicKey));

        // Then
        Assert.IsAssignableFrom<CryptographicException>(exception);
    }

    /// <summary>
    /// Normalizes a Wycheproof private key, which may have a leading zero byte or be shorter than 32 bytes, to 32 big-endian bytes.
    /// </summary>
    /// <param name="value">The private key.</param>
    /// <returns>Returns the private key as 32 big-endian bytes.</returns>
    internal static byte[] ToScalar(byte[] value)
    {
        BigInteger integer = new(value, isUnsigned: true, isBigEndian: true);
        byte[] scalar = new byte[32];
        integer.TryWriteBytes(scalar.AsSpan(32 - integer.GetByteCount(isUnsigned: true)), out _, isUnsigned: true, isBigEndian: true);
        return scalar;
    }

    /// <summary>
    /// Multiplies a point by double-and-add with the variable-time Jacobian arithmetic.
    /// </summary>
    /// <param name="scalar">The scalar.</param>
    /// <param name="point">The point.</param>
    /// <returns>Returns the product.</returns>
    private static Secp256k1Point MultiplyVariableTime(BigInteger scalar, in Secp256k1Point point)
    {
        Secp256k1Point result = Secp256k1Point.Infinity;

        for (int bit = (int)scalar.GetBitLength() - 1; bit >= 0; bit--)
        {
            result = Secp256k1Point.Double(result);
            if (!(scalar >> bit).IsEven) result += point;
        }

        return result;
    }
}
