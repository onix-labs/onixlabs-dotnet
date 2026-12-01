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
/// Specifies a variant of ECIES, the Elliptic Curve Integrated Encryption Scheme, for <see cref="Ecies"/> to encrypt and decrypt with.
/// </summary>
/// <remarks>
/// <para>
/// ECIES is a family of schemes rather than one format: each variant combines an ephemeral elliptic curve Diffie-Hellman key agreement with
/// its own key derivation function, cipher, message authentication and message layout, and variants cannot read each other's messages.
/// Choose the variant that the other party uses. The variants provided are:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <see cref="Sec1"/> and <see cref="CreateSec1"/>: SEC 1 v2 §5.1, with the ANSI X9.63 key derivation function, AES-CBC with a zero
/// initialization vector and PKCS #7 padding, and HMAC with a full-length tag. The message is R ‖ EM ‖ D.
/// </description></item>
/// <item><description>
/// <see cref="CreateBouncyCastle"/>: Bouncy Castle's <c>ECIESwithAES-CBC</c> and <c>ECIESwithSHA256andAES-CBC</c> ciphers, and their
/// SHA-384 and SHA-512 forms, as its Java provider implements them. Unlike SEC 1, the key derivation function takes R ‖ Z, and the MAC
/// covers the length of SharedInfo2. The initialization vector is not sent; both parties must agree on it.
/// </description></item>
/// <item><description>
/// <see cref="Apple"/> and <see cref="CreateApple"/>: Apple's <c>SecKeyAlgorithm.eciesEncryption…X963…AESGCM</c> algorithms, with the
/// X9.63 key derivation function over Z with R as the shared information, and AES-GCM with a 16-byte nonce. The message is R ‖ C ‖ T.
/// </description></item>
/// <item><description>
/// <see cref="Ethereum"/>: the ECIES of go-ethereum's <c>crypto/ecies</c> package, used by the RLPx transport, on secp256k1, with the NIST
/// SP 800-56 concatenation key derivation function and SHA-256, AES-128-CTR with a random initialization vector sent with the message, and
/// HMAC-SHA-256 with a hashed MAC key. go-ethereum's ECIES works only on secp256k1, so this variant does too.
/// </description></item>
/// </list>
/// <para>
/// SEC 1, Bouncy Castle and Ethereum take two optional octet strings, SharedInfo1 and SharedInfo2, which <see cref="Ecies"/> accepts on
/// every encryption and decryption; Apple's variant takes neither. Bouncy Castle calls them the derivation and encoding vectors, and
/// go-ethereum calls them s1 and s2.
/// </para>
/// </remarks>
public sealed class EciesScheme : IEquatable<EciesScheme>
{
    /// <summary>
    /// The length in bytes of the initialization vector of AES-CBC and AES-CTR, and of the nonce of Apple's AES-GCM.
    /// </summary>
    internal const int BlockLength = 16;

    /// <summary>
    /// The SEC 1 variant with SHA-256 and AES-128: the X9.63 key derivation function with SHA-256, AES-128-CBC, and HMAC-SHA-256 with a
    /// 32-byte key and tag.
    /// </summary>
    public static readonly EciesScheme Sec1 = CreateSec1(HashAlgorithmName.SHA256);

    /// <summary>
    /// Apple's <c>eciesEncryptionCofactorVariableIVX963SHA256AESGCM</c> variant, which Apple recommends, and which is the same as its
    /// <c>Standard</c> counterpart on every supported curve.
    /// </summary>
    public static readonly EciesScheme Apple = CreateApple(HashAlgorithmName.SHA256);

    /// <summary>
    /// go-ethereum's variant, <c>ECIES_AES128_SHA256</c>, for secp256k1 keys.
    /// </summary>
    public static readonly EciesScheme Ethereum = new(EciesSchemeKind.Ethereum, default, 0, 0, [], false);

    /// <summary>
    /// The initialization vector of the Bouncy Castle variant, or empty for the other variants.
    /// </summary>
    private readonly byte[] iv;

    /// <summary>
    /// Initializes a new instance of the <see cref="EciesScheme"/> class.
    /// </summary>
    /// <param name="kind">The family of the variant.</param>
    /// <param name="hashAlgorithm">The hash algorithm of the key derivation function and the MAC.</param>
    /// <param name="cipherKeySizeInBytes">The length of the AES key, in bytes, or zero when the curve decides it.</param>
    /// <param name="macKeySizeInBytes">The length of the MAC key, in bytes, or zero when the variant decides it.</param>
    /// <param name="iv">The initialization vector of the Bouncy Castle variant, or empty.</param>
    /// <param name="useVariableIv">Whether Apple's variant derives the AES-GCM nonce rather than using zeros.</param>
    private EciesScheme(
        EciesSchemeKind kind,
        HashAlgorithmName hashAlgorithm,
        int cipherKeySizeInBytes,
        int macKeySizeInBytes,
        ReadOnlySpan<byte> iv,
        bool useVariableIv)
    {
        Kind = kind;
        HashAlgorithm = hashAlgorithm;
        CipherKeySizeInBytes = cipherKeySizeInBytes;
        MacKeySizeInBytes = macKeySizeInBytes;
        UseVariableIv = useVariableIv;
        this.iv = iv.ToArray();
    }

    /// <summary>
    /// Gets the family of the current variant: <see cref="EciesSchemeKind.Sec1"/>, <see cref="EciesSchemeKind.BouncyCastle"/>,
    /// <see cref="EciesSchemeKind.Apple"/> or <see cref="EciesSchemeKind.Ethereum"/>.
    /// </summary>
    /// <value>The family of the current variant.</value>
    public EciesSchemeKind Kind { get; }

    /// <summary>
    /// Gets the hash algorithm of the key derivation function and the MAC; for <see cref="Ethereum"/>, the default, since it is fixed.
    /// </summary>
    internal HashAlgorithmName HashAlgorithm { get; }

    /// <summary>
    /// Gets the length of the AES key, in bytes, or zero when the curve decides it.
    /// </summary>
    internal int CipherKeySizeInBytes { get; }

    /// <summary>
    /// Gets the length of the MAC key, in bytes, or zero when the variant decides it.
    /// </summary>
    internal int MacKeySizeInBytes { get; }

    /// <summary>
    /// Gets a value indicating whether Apple's variant derives the AES-GCM nonce from the key derivation function, rather than using 16 zero
    /// bytes.
    /// </summary>
    internal bool UseVariableIv { get; }

    /// <summary>
    /// Gets the initialization vector of the Bouncy Castle variant.
    /// </summary>
    internal ReadOnlySpan<byte> Iv => iv;

    /// <summary>
    /// Creates a SEC 1 variant with the specified hash algorithm and AES key size.
    /// </summary>
    /// <param name="hashAlgorithm">
    /// The hash algorithm of the X9.63 key derivation function and of HMAC: SHA-1, SHA-256, SHA-384 or SHA-512. The HMAC key and tag are
    /// as long as its output, as SEC 1 v2 §3.7 specifies.
    /// </param>
    /// <param name="keySizeInBits">The AES key size, in bits: 128, 192 or 256.</param>
    /// <returns>Returns the SEC 1 variant.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm or key size is not supported.</exception>
    public static EciesScheme CreateSec1(HashAlgorithmName hashAlgorithm, int keySizeInBits = 128)
    {
        int hashLength = GetHashLength(hashAlgorithm);
        RequireAesKeySize(keySizeInBits);
        return new EciesScheme(EciesSchemeKind.Sec1, hashAlgorithm, keySizeInBits / 8, hashLength, [], false);
    }

    /// <summary>
    /// Creates a variant compatible with Bouncy Castle's <c>ECIESwithAES-CBC</c> cipher (with SHA-1), or its
    /// <c>ECIESwithSHA256andAES-CBC</c>, <c>ECIESwithSHA384andAES-CBC</c> and <c>ECIESwithSHA512andAES-CBC</c> forms.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm of the key derivation function and of HMAC: SHA-1, SHA-256, SHA-384 or SHA-512.</param>
    /// <param name="iv">
    /// The 16-byte initialization vector, which Bouncy Castle calls the nonce of its <c>IESParameterSpec</c>. It is not sent with the
    /// message, so both parties must agree on it; since every message uses fresh keys, it may be the same for every message.
    /// </param>
    /// <param name="keySizeInBits">The AES key size, in bits: 128, 192 or 256, the cipher key size of the <c>IESParameterSpec</c>.</param>
    /// <param name="macKeySizeInBits">The HMAC key size, in bits: a multiple of 8 from 128 to 1024, the MAC key size of the
    /// <c>IESParameterSpec</c>.</param>
    /// <returns>Returns the Bouncy Castle variant.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="iv"/> is not 16 bytes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm or a key size is not supported.</exception>
    public static EciesScheme CreateBouncyCastle(
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> iv,
        int keySizeInBits = 128,
        int macKeySizeInBits = 128)
    {
        GetHashLength(hashAlgorithm);
        RequireAesKeySize(keySizeInBits);
        Require(iv.Length == BlockLength, $"The initialization vector must be {BlockLength} bytes.", nameof(iv));
        RequireWithinRangeInclusive(macKeySizeInBits, 128, 1024, "The MAC key size must be from 128 to 1024 bits.", nameof(macKeySizeInBits));

        if (macKeySizeInBits % 8 != 0)
            throw new ArgumentOutOfRangeException(nameof(macKeySizeInBits), "The MAC key size must be a whole number of bytes.");

        return new EciesScheme(EciesSchemeKind.BouncyCastle, hashAlgorithm, keySizeInBits / 8, macKeySizeInBits / 8, iv, false);
    }

    /// <summary>
    /// Creates a variant compatible with Apple's <c>SecKeyAlgorithm.eciesEncryption…X963…AESGCM</c> algorithms.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm of the X9.63 key derivation function: SHA-1, SHA-256, SHA-384 or SHA-512.</param>
    /// <param name="useVariableIv">
    /// <see langword="true"/> for the <c>VariableIV</c> algorithms, which derive the AES-GCM nonce with the key; <see langword="false"/> for
    /// the others, which use 16 zero bytes.
    /// </param>
    /// <returns>Returns Apple's variant.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm is not supported.</exception>
    /// <remarks>
    /// Apple's <c>Standard</c> and <c>Cofactor</c> algorithms differ only in whether the shared secret is multiplied by the curve's
    /// cofactor. Every supported curve has a cofactor of one, so one variant serves both.
    /// </remarks>
    public static EciesScheme CreateApple(HashAlgorithmName hashAlgorithm, bool useVariableIv = true)
    {
        GetHashLength(hashAlgorithm);
        return new EciesScheme(EciesSchemeKind.Apple, hashAlgorithm, 0, 0, [], useVariableIv);
    }

    /// <summary>
    /// Determines whether two variants are equal.
    /// </summary>
    /// <param name="left">The first variant to compare.</param>
    /// <param name="right">The second variant to compare.</param>
    /// <returns>Returns <see langword="true"/> if the variants are equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator ==(EciesScheme? left, EciesScheme? right) => Equals(left, right);

    /// <summary>
    /// Determines whether two variants are not equal.
    /// </summary>
    /// <param name="left">The first variant to compare.</param>
    /// <param name="right">The second variant to compare.</param>
    /// <returns>Returns <see langword="true"/> if the variants are not equal; otherwise, <see langword="false"/>.</returns>
    public static bool operator !=(EciesScheme? left, EciesScheme? right) => !Equals(left, right);

    /// <summary>
    /// Determines whether the current variant is equal to the specified variant.
    /// </summary>
    /// <param name="other">The variant to compare with.</param>
    /// <returns>Returns <see langword="true"/> if every setting of the variants is equal; otherwise, <see langword="false"/>.</returns>
    public bool Equals(EciesScheme? other) =>
        other is not null
        && Kind == other.Kind
        && HashAlgorithm == other.HashAlgorithm
        && CipherKeySizeInBytes == other.CipherKeySizeInBytes
        && MacKeySizeInBytes == other.MacKeySizeInBytes
        && UseVariableIv == other.UseVariableIv
        && iv.AsSpan().SequenceEqual(other.iv);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is EciesScheme other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        HashCode.Combine(Kind, HashAlgorithm, CipherKeySizeInBytes, MacKeySizeInBytes, UseVariableIv, iv.Length);

    /// <summary>
    /// Gets a description of the current variant.
    /// </summary>
    /// <returns>Returns a description of the current variant, such as <c>SEC 1 (SHA256, AES-128-CBC)</c>.</returns>
    public override string ToString()
    {
        if (Kind == EciesSchemeKind.Sec1) return $"SEC 1 ({HashAlgorithm.Name}, AES-{CipherKeySizeInBytes * 8}-CBC)";

        if (Kind == EciesSchemeKind.BouncyCastle)
            return $"Bouncy Castle ({HashAlgorithm.Name}, AES-{CipherKeySizeInBytes * 8}-CBC, HMAC key {MacKeySizeInBytes * 8} bits)";

        if (Kind == EciesSchemeKind.Apple) return $"Apple ({HashAlgorithm.Name}, AES-GCM, {(UseVariableIv ? "variable" : "zero")} IV)";

        return "Ethereum";
    }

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
