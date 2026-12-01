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
using System.Buffers.Binary;
using System.Security.Cryptography;
using OnixLabs.Core;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Specifies a family of ECIES variants: SEC 1, Bouncy Castle, Apple or go-ethereum.
/// </summary>
/// <remarks>
/// <para>
/// Each entry carries the behaviour of its family: how the keys are derived from the shared secret, how the message is encrypted and
/// authenticated, and how the ciphertext is laid out after the ephemeral public key R. <see cref="Ecies"/> does what every family shares,
/// generating the ephemeral key pair, writing and reading R, and deriving the shared secret Z, and hands the rest to the entry.
/// </para>
/// <para>
/// An <see cref="EciesScheme"/> combines a family with its settings, such as the hash algorithm and key size; use
/// <see cref="EciesScheme.Kind"/> to find the family of a variant.
/// </para>
/// </remarks>
public abstract partial class EciesSchemeKind : Enumeration<EciesSchemeKind>
{
    /// <summary>
    /// SEC 1 v2 §5.1, with the X9.63 key derivation function over Z, AES-CBC with a zero initialization vector, and HMAC over
    /// EM ‖ SharedInfo2.
    /// </summary>
    public static readonly EciesSchemeKind Sec1 = new Sec1Kind();

    /// <summary>
    /// Bouncy Castle's Java provider, whose <c>ECIESwith…AES-CBC</c> ciphers derive keys from R ‖ Z, use an agreed initialization vector,
    /// and append the length of SharedInfo2 to the MAC input.
    /// </summary>
    public static readonly EciesSchemeKind BouncyCastle = new BouncyCastleKind();

    /// <summary>
    /// Apple's Security framework, whose <c>eciesEncryption…X963…AESGCM</c> algorithms derive the key, and optionally the nonce, with the
    /// X9.63 key derivation function over Z with R as the shared information, and encrypt with AES-GCM.
    /// </summary>
    public static readonly EciesSchemeKind Apple = new AppleKind();

    /// <summary>
    /// go-ethereum's <c>crypto/ecies</c> package, with the concatenation key derivation function, AES-128-CTR with a random initialization
    /// vector sent with the message, and HMAC-SHA-256 with a hashed MAC key, on secp256k1 only.
    /// </summary>
    public static readonly EciesSchemeKind Ethereum = new EthereumKind();

    /// <summary>
    /// The length in bytes of an AES block, of the AES-CBC and AES-CTR initialization vectors, and of Apple's AES-GCM nonce.
    /// </summary>
    private protected const int BlockLength = 16;

    /// <summary>
    /// Initializes a new instance of the <see cref="EciesSchemeKind"/> class.
    /// </summary>
    /// <param name="value">The value of the entry.</param>
    /// <param name="name">The name of the entry.</param>
    /// <remarks>Why: <see langword="private protected"/>, so that only the entries nested in this class can derive from it.</remarks>
    private protected EciesSchemeKind(int value, string name) : base(value, name)
    {
    }

    /// <summary>
    /// Sixteen zero bytes: SEC 1's AES-CBC initialization vector (SEC 1 v2 §3.8), and Apple's nonce without a variable IV.
    /// </summary>
    private protected static ReadOnlySpan<byte> ZeroBlock => [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>
    /// Gets a value indicating whether a sender of this family may compress R, so that a compressed R must be accepted.
    /// </summary>
    internal virtual bool AllowsCompressedPoint => false;

    /// <summary>
    /// Gets the shortest encrypted message that this family can produce, excluding R and the tag.
    /// </summary>
    internal abstract int MinimumEncryptedLength { get; }

    /// <summary>
    /// Checks that this family supports the curve with the specified OID.
    /// </summary>
    /// <param name="curveOid">The OID of the key's curve.</param>
    /// <exception cref="CryptographicException">Thrown when the family does not support the curve.</exception>
    internal virtual void RequireCurve(string curveOid)
    {
    }

    /// <summary>
    /// Checks that this family takes the specified shared information.
    /// </summary>
    /// <param name="sharedInfo1">SharedInfo1.</param>
    /// <param name="sharedInfo2">SharedInfo2.</param>
    /// <exception cref="ArgumentException">Thrown when the family takes no shared information and some is given.</exception>
    internal virtual void RequireSharedInfo(ReadOnlySpan<byte> sharedInfo1, ReadOnlySpan<byte> sharedInfo2)
    {
    }

    /// <summary>
    /// Gets the length of the tag at the end of the ciphertext.
    /// </summary>
    /// <param name="scheme">The variant.</param>
    /// <returns>Returns the length of the tag, in bytes.</returns>
    internal abstract int GetTagLength(EciesScheme scheme);

    /// <summary>
    /// Gets the length of the ciphertext after R for a plaintext of the specified length.
    /// </summary>
    /// <param name="scheme">The variant.</param>
    /// <param name="plaintextLength">The length of the plaintext, in bytes.</param>
    /// <returns>Returns the length of the encrypted message and tag, in bytes.</returns>
    internal abstract int GetBodyLength(EciesScheme scheme, int plaintextLength);

    /// <summary>
    /// Encrypts and authenticates the specified data into the ciphertext after R.
    /// </summary>
    /// <param name="scheme">The variant.</param>
    /// <param name="point">The encoded ephemeral public key R.</param>
    /// <param name="sharedSecret">The shared secret Z, the field length long.</param>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="body">The buffer that receives the ciphertext after R, exactly <see cref="GetBodyLength"/> long.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="iv">A fixed initialization vector, for the tests of families that send one; otherwise empty.</param>
    internal abstract void Encrypt(
        EciesScheme scheme,
        ReadOnlySpan<byte> point,
        ReadOnlySpan<byte> sharedSecret,
        ReadOnlySpan<byte> data,
        Span<byte> body,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        ReadOnlySpan<byte> iv);

    /// <summary>
    /// Verifies the tag, and only then decrypts the encrypted message.
    /// </summary>
    /// <param name="scheme">The variant.</param>
    /// <param name="point">The encoded ephemeral public key R, as received.</param>
    /// <param name="sharedSecret">The shared secret Z, the field length long.</param>
    /// <param name="encrypted">The encrypted message, between R and the tag.</param>
    /// <param name="tag">The tag.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="length">When this method returns, contains the length of the plaintext at the start of the returned buffer.</param>
    /// <returns>Returns a new buffer holding the plaintext, which the caller must zero.</returns>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the tag does not match.</exception>
    /// <exception cref="CryptographicException">Thrown when the tag matches but the padding is invalid.</exception>
    internal abstract byte[] Decrypt(
        EciesScheme scheme,
        ReadOnlySpan<byte> point,
        ReadOnlySpan<byte> sharedSecret,
        ReadOnlySpan<byte> encrypted,
        ReadOnlySpan<byte> tag,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        out int length);

    /// <summary>
    /// Computes HMAC(key, data ‖ sharedInfo2 [‖ length of sharedInfo2 in bits]).
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="macKey">The MAC key.</param>
    /// <param name="data">The data.</param>
    /// <param name="sharedInfo2">The shared information, or empty.</param>
    /// <param name="lengthTag">Whether to append the length of the shared information in bits, as a 64-bit big-endian integer.</param>
    /// <param name="destination">The buffer that receives the tag, the hash output long.</param>
    private protected static void ComputeHmac(
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> macKey,
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> sharedInfo2,
        bool lengthTag,
        Span<byte> destination)
    {
        using IncrementalHash hmac = IncrementalHash.CreateHMAC(hashAlgorithm, macKey);
        hmac.AppendData(data);
        hmac.AppendData(sharedInfo2);

        if (lengthTag)
        {
            Span<byte> length = stackalloc byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64BigEndian(length, (ulong)sharedInfo2.Length * 8);
            hmac.AppendData(length);
        }

        hmac.GetHashAndReset(destination);
    }

    /// <summary>
    /// Creates an AES cipher with the specified key, zeroing the temporary copy that the <see cref="SymmetricAlgorithm.Key"/> property
    /// requires.
    /// </summary>
    /// <param name="key">The AES key.</param>
    /// <returns>Returns a new, keyed <see cref="Aes"/>.</returns>
    private protected static Aes CreateAes(ReadOnlySpan<byte> key)
    {
        Aes aes = Aes.Create();
        byte[] copy = key.ToArray();

        try
        {
            aes.Key = copy;
            return aes;
        }
        catch
        {
            aes.Dispose();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(copy);
        }
    }
}
