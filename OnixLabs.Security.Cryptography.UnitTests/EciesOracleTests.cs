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
using System.Security.Cryptography;
using OnixLabs.Security.Cryptography.UnitTests.Data;

namespace OnixLabs.Security.Cryptography.UnitTests;

/// <summary>
/// Checks <see cref="Ecies"/> against independent implementations of each variant, through the vectors that the oracle programs in
/// <c>OnixLabs.Security.Cryptography.UnitTests.Data/Ecies/Oracles</c> generated.
/// </summary>
public sealed class EciesOracleTests
{
    /// <summary>
    /// The secp256k1 implementations to run every secp256k1 vector through.
    /// </summary>
    private static readonly bool[] Secp256k1Implementations = Secp256k1DiffieHellman.IsPlatformSupported ? [false, true] : [false];

    [Theory(DisplayName = "Ecies must interoperate with Apple's Security framework")]
    [EciesVectorData("apple")]
    public void EciesMustInteroperateWithApple(
        int id, string direction, string curve, string scheme, byte[] recipient, byte[] ephemeral, byte[] iv, byte[] sharedInfo1,
        byte[] sharedInfo2, byte[] message, byte[] ciphertext) =>
        Verify(id, direction, curve, scheme, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, message, ciphertext);

    [Theory(DisplayName = "Ecies must interoperate with SEC 1 as Bouncy Castle for .NET implements it")]
    [EciesVectorData("sec1")]
    public void EciesMustInteroperateWithSec1(
        int id, string direction, string curve, string scheme, byte[] recipient, byte[] ephemeral, byte[] iv, byte[] sharedInfo1,
        byte[] sharedInfo2, byte[] message, byte[] ciphertext) =>
        Verify(id, direction, curve, scheme, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, message, ciphertext);

    [Theory(DisplayName = "Ecies must interoperate with Bouncy Castle's Java provider")]
    [EciesVectorData("bouncycastle")]
    public void EciesMustInteroperateWithBouncyCastle(
        int id, string direction, string curve, string scheme, byte[] recipient, byte[] ephemeral, byte[] iv, byte[] sharedInfo1,
        byte[] sharedInfo2, byte[] message, byte[] ciphertext) =>
        Verify(id, direction, curve, scheme, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, message, ciphertext);

    [Theory(DisplayName = "Ecies must interoperate with go-ethereum")]
    [EciesVectorData("ethereum")]
    public void EciesMustInteroperateWithEthereum(
        int id, string direction, string curve, string scheme, byte[] recipient, byte[] ephemeral, byte[] iv, byte[] sharedInfo1,
        byte[] sharedInfo2, byte[] message, byte[] ciphertext) =>
        Verify(id, direction, curve, scheme, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, message, ciphertext);

    /// <summary>
    /// Verifies one vector: decrypts the ciphertext to the message and, for an <c>encrypt</c> vector, reproduces the ciphertext from the
    /// fixed ephemeral key.
    /// </summary>
    private static void Verify(
        int id, string direction, string curve, string scheme, byte[] recipient, byte[] ephemeral, byte[] iv, byte[] sharedInfo1,
        byte[] sharedInfo2, byte[] message, byte[] ciphertext)
    {
        _ = id;
        EciesScheme eciesScheme = ParseScheme(scheme);

        foreach (bool usePlatform in curve == "secp256k1" ? Secp256k1Implementations : [true])
        {
            using Ecies ecies = Ecies.Create(ToParameters(curve, recipient), usePlatform);

            Assert.Equal(message, ecies.Decrypt(ciphertext, eciesScheme, sharedInfo1, sharedInfo2));

            if (direction == "encrypt")
                Assert.Equal(ciphertext, ecies.Encrypt(message, eciesScheme, sharedInfo1, sharedInfo2, ToParameters(curve, ephemeral), iv));
        }
    }

    /// <summary>
    /// Parses a scheme descriptor, as the fixture README defines it.
    /// </summary>
    /// <param name="descriptor">The scheme descriptor.</param>
    /// <returns>Returns the scheme.</returns>
    private static EciesScheme ParseScheme(string descriptor)
    {
        string[] parts = descriptor.Split(':');

        return parts[0] switch
        {
            "sec1" => EciesScheme.CreateSec1(new HashAlgorithmName(parts[1]), int.Parse(parts[2])),
            "bouncycastle" => EciesScheme.CreateBouncyCastle(
                new HashAlgorithmName(parts[1]), Convert.FromHexString(parts[4]), int.Parse(parts[2]), int.Parse(parts[3])),
            "apple" => EciesScheme.CreateApple(new HashAlgorithmName(parts[1]), parts[2] == "variable"),
            "ethereum" => EciesScheme.Ethereum,
            _ => throw new ArgumentException($"Unknown scheme descriptor: {descriptor}", nameof(descriptor))
        };
    }

    /// <summary>
    /// Converts a key in the form 04 ‖ X ‖ Y ‖ D to parameters on the named curve.
    /// </summary>
    /// <param name="curve">The curve name.</param>
    /// <param name="key">The key.</param>
    /// <returns>Returns the key parameters.</returns>
    private static ECParameters ToParameters(string curve, byte[] key)
    {
        int length = curve switch { "P-384" => 48, "P-521" => 66, _ => 32 };

        return new ECParameters
        {
            Curve = curve switch
            {
                "P-256" => ECCurve.NamedCurves.nistP256,
                "P-384" => ECCurve.NamedCurves.nistP384,
                "P-521" => ECCurve.NamedCurves.nistP521,
                _ => ECCurve.CreateFromValue("1.3.132.0.10")
            },
            Q = new ECPoint { X = key[1..(1 + length)], Y = key[(1 + length)..(1 + (2 * length))] },
            D = key[(1 + (2 * length))..]
        };
    }
}
