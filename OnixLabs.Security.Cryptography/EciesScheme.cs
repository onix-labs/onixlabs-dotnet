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

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Specifies the options of SEC 1 ECIES, the Elliptic Curve Integrated Encryption Scheme of SEC 1 v2 §5.1, for <see cref="Ecies"/> to
/// encrypt and decrypt with.
/// </summary>
/// <remarks>
/// <para>
/// SEC 1 standardises how ECIES works, but leaves its components to the two parties to agree in advance (§5.1.1): the hash function of the
/// key derivation function and MAC, the symmetric cipher, and the MAC. Nothing in a message says which were used, so both parties must use
/// the same options. <see cref="Sec1"/> is a common choice, and <see cref="CreateSec1"/> creates others.
/// </para>
/// <para>
/// The options supported are a subset of those SEC 1 lists:
/// </para>
/// <list type="bullet">
/// <item><description>the ANSI X9.63 key derivation function (§3.6.1), with SHA-1, SHA-256, SHA-384 or SHA-512;</description></item>
/// <item><description>AES-128, AES-192 or AES-256 in CBC mode, with a zero initialization vector (§3.8) and PKCS #7 padding;</description></item>
/// <item><description>HMAC with the same hash, a key as long as its output and a full-length tag (§3.7);</description></item>
/// <item><description>elliptic curve Diffie-Hellman, which equals cofactor Diffie-Hellman on the supported curves, whose cofactor is one;
/// and</description></item>
/// <item><description>an uncompressed ephemeral public key R when encrypting, and an uncompressed or compressed one when
/// decrypting.</description></item>
/// </list>
/// <para>
/// Not supported: SHA-224, AES in CTR mode, three-key TDES, the XOR cipher and its backwards compatibility mode, CMAC, truncated HMAC tags,
/// and sending a compressed R. The message is R ‖ EM ‖ D. The optional octet strings SharedInfo1 and SharedInfo2, which <see cref="Ecies"/>
/// accepts on every encryption and decryption, are bound into the key derivation and the MAC respectively.
/// </para>
/// </remarks>
public sealed class EciesScheme : IEquatable<EciesScheme>
{
    /// <summary>
    /// SHA-256 and AES-128: the X9.63 key derivation function with SHA-256, AES-128-CBC, and HMAC-SHA-256 with a 32-byte key and tag.
    /// </summary>
    /// <remarks>
    /// AES-128 matches the strength of P-256. On P-384 and P-521, use <see cref="CreateSec1"/> with a larger key size for matching
    /// strength, such as <c>CreateSec1(HashAlgorithmName.SHA384, 192)</c> or <c>CreateSec1(HashAlgorithmName.SHA512, 256)</c>.
    /// </remarks>
    public static readonly EciesScheme Sec1 = CreateSec1(HashAlgorithmName.SHA256);

    /// <summary>
    /// Initializes a new instance of the <see cref="EciesScheme"/> class.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm of the key derivation function and the MAC.</param>
    /// <param name="cipherKeySizeInBytes">The length of the AES key, in bytes.</param>
    /// <param name="macKeySizeInBytes">The length of the MAC key, in bytes.</param>
    private EciesScheme(HashAlgorithmName hashAlgorithm, int cipherKeySizeInBytes, int macKeySizeInBytes)
    {
        HashAlgorithm = hashAlgorithm;
        CipherKeySizeInBytes = cipherKeySizeInBytes;
        MacKeySizeInBytes = macKeySizeInBytes;
    }

    /// <summary>
    /// Gets the hash algorithm of the key derivation function and the MAC.
    /// </summary>
    internal HashAlgorithmName HashAlgorithm { get; }

    /// <summary>
    /// Gets the length of the AES key, in bytes.
    /// </summary>
    internal int CipherKeySizeInBytes { get; }

    /// <summary>
    /// Gets the length of the MAC key, in bytes.
    /// </summary>
    internal int MacKeySizeInBytes { get; }

    /// <summary>
    /// Creates SEC 1 options with the specified hash algorithm and AES key size.
    /// </summary>
    /// <param name="hashAlgorithm">
    /// The hash algorithm of the X9.63 key derivation function and of HMAC: SHA-1, SHA-256, SHA-384 or SHA-512. The HMAC key and tag are
    /// as long as its output, as SEC 1 v2 §3.7 specifies.
    /// </param>
    /// <param name="keySizeInBits">
    /// The AES key size, in bits: 128, 192 or 256. 128 matches the strength of P-256; on P-384 and P-521, use 192 or 256 for matching
    /// strength.
    /// </param>
    /// <returns>Returns the SEC 1 options.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm or key size is not supported.</exception>
    public static EciesScheme CreateSec1(HashAlgorithmName hashAlgorithm, int keySizeInBits = 128)
    {
        int hashLength = GetHashLength(hashAlgorithm);
        RequireAesKeySize(keySizeInBits);
        return new EciesScheme(hashAlgorithm, keySizeInBits / 8, hashLength);
    }

    /// <summary>
    /// Determines whether two sets of options are equal.
    /// </summary>
    /// <param name="left">The first options to compare.</param>
    /// <param name="right">The second options to compare.</param>
    /// <returns>Returns <see langword="true"/> if the options are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(EciesScheme? left, EciesScheme? right) => Equals(left, right);

    /// <summary>
    /// Determines whether two sets of options are not equal.
    /// </summary>
    /// <param name="left">The first options to compare.</param>
    /// <param name="right">The second options to compare.</param>
    /// <returns>Returns <see langword="true"/> if the options are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(EciesScheme? left, EciesScheme? right) => !Equals(left, right);

    /// <summary>
    /// Determines whether the current options are equal to the specified options.
    /// </summary>
    /// <param name="other">The options to compare with.</param>
    /// <returns>Returns <see langword="true"/> if every setting is equal; otherwise, <see langword="false"/>.</returns>
    public bool Equals(EciesScheme? other) =>
        other is not null
        && HashAlgorithm == other.HashAlgorithm
        && CipherKeySizeInBytes == other.CipherKeySizeInBytes
        && MacKeySizeInBytes == other.MacKeySizeInBytes;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is EciesScheme other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(HashAlgorithm, CipherKeySizeInBytes, MacKeySizeInBytes);

    /// <summary>
    /// Gets a description of the current options.
    /// </summary>
    /// <returns>Returns a description of the current options, such as <c>SEC 1 (SHA256, AES-128-CBC)</c>.</returns>
    public override string ToString() => $"SEC 1 ({HashAlgorithm.Name}, AES-{CipherKeySizeInBytes * 8}-CBC)";

    /// <summary>
    /// Gets the output length of the specified hash algorithm, checking that it is SHA-1, SHA-256, SHA-384 or SHA-512.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <returns>Returns the output length of the hash algorithm, in bytes.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm is not supported.</exception>
    internal static int GetHashLength(HashAlgorithmName hashAlgorithm)
    {
        if (hashAlgorithm == HashAlgorithmName.SHA1) return SHA1.HashSizeInBytes;
        if (hashAlgorithm == HashAlgorithmName.SHA256) return SHA256.HashSizeInBytes;
        if (hashAlgorithm == HashAlgorithmName.SHA384) return SHA384.HashSizeInBytes;
        if (hashAlgorithm == HashAlgorithmName.SHA512) return SHA512.HashSizeInBytes;

        throw new ArgumentOutOfRangeException(nameof(hashAlgorithm), "The hash algorithm must be SHA-1, SHA-256, SHA-384 or SHA-512.");
    }

    /// <summary>
    /// Checks that the specified AES key size is 128, 192 or 256 bits.
    /// </summary>
    /// <param name="keySizeInBits">The key size, in bits.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the key size is not 128, 192 or 256 bits.</exception>
    private static void RequireAesKeySize(int keySizeInBits)
    {
        if (keySizeInBits is 128 or 192 or 256) return;
        throw new ArgumentOutOfRangeException(nameof(keySizeInBits), "The AES key size must be 128, 192 or 256 bits.");
    }
}
