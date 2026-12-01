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

namespace OnixLabs.Security.Cryptography;

public sealed partial class Ecies
{
    /// <summary>
    /// The length in bytes of the AES-GCM tag of Apple's variant.
    /// </summary>
    private const int GcmTagLength = 16;

    /// <summary>
    /// Sixteen zero bytes: the initialization vector of SEC 1's AES-CBC (SEC 1 v2 §3.8), and the nonce of Apple's variants without a
    /// variable IV.
    /// </summary>
    private static ReadOnlySpan<byte> ZeroBlock => [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>
    /// Checks that the specified variant is not <see langword="null"/>, that the current instance is not disposed, and that the variant
    /// supports the key's curve.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the current instance has been disposed.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when the variant is Apple's and the curve is secp256k1, which Apple does not support, or the variant is go-ethereum's and the
    /// curve is not secp256k1, the only curve go-ethereum's ECIES can use.
    /// </exception>
    private void RequireSupported(EciesScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        ObjectDisposedException.ThrowIf(isDisposed, this);

        if (scheme.Kind == EciesSchemeKind.Apple && curveOid == Secp256k1.CurveOid)
            throw new CryptographicException("Apple's ECIES supports only the curves P-256, P-384 and P-521.");

        if (scheme.Kind == EciesSchemeKind.Ethereum && curveOid != Secp256k1.CurveOid)
            throw new CryptographicException("go-ethereum's ECIES supports only the secp256k1 curve.");
    }

    /// <summary>
    /// Checks that no shared information is given to a variant that takes none.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1.</param>
    /// <param name="sharedInfo2">SharedInfo2.</param>
    /// <exception cref="ArgumentException">Thrown when the variant is Apple's and either is not empty.</exception>
    private static void RequireSharedInfo(EciesScheme scheme, ReadOnlySpan<byte> sharedInfo1, ReadOnlySpan<byte> sharedInfo2)
    {
        if (scheme.Kind != EciesSchemeKind.Apple) return;

        Require(sharedInfo1.IsEmpty, "Apple's ECIES does not take SharedInfo1.", nameof(sharedInfo1));
        Require(sharedInfo2.IsEmpty, "Apple's ECIES does not take SharedInfo2.", nameof(sharedInfo2));
    }

    /// <summary>
    /// Gets the parameters of go-ethereum's variant, <c>ECIES_AES128_SHA256</c>, which go-ethereum uses for secp256k1.
    /// </summary>
    /// <returns>Returns the AES key length, the hash algorithm, and its output length.</returns>
    private static (int KeyLength, HashAlgorithmName HashAlgorithm, int HashLength) GetEthereumParameters() =>
        (16, HashAlgorithmName.SHA256, SHA256.HashSizeInBytes);

    /// <summary>
    /// Gets the AES key length of Apple's variant for the key's curve: 16 bytes for P-256, and 32 bytes for P-384 and P-521.
    /// </summary>
    /// <returns>Returns the AES key length, in bytes.</returns>
    private int GetAppleKeyLength() => fieldLength > 32 ? 32 : 16;

    /// <summary>
    /// Gets the AES-GCM nonce of Apple's variant: the derived bytes for the <c>VariableIV</c> algorithms, and zeros for the others.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="derivedNonce">The 16 bytes that the key derivation function produced after the key.</param>
    /// <returns>Returns the 16-byte nonce.</returns>
    private static ReadOnlySpan<byte> GetAppleNonce(EciesScheme scheme, ReadOnlySpan<byte> derivedNonce) =>
        scheme.UseVariableIv ? derivedNonce : ZeroBlock;

    /// <summary>
    /// Gets the AES-CBC initialization vector: zeros for SEC 1, as SEC 1 v2 §3.8 requires, and the agreed vector for Bouncy Castle.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <returns>Returns the 16-byte initialization vector.</returns>
    private static ReadOnlySpan<byte> GetCbcIv(EciesScheme scheme) =>
        scheme.Kind == EciesSchemeKind.Sec1 ? ZeroBlock : scheme.Iv;

    /// <summary>
    /// Derives the AES key and the MAC key of the SEC 1 and Bouncy Castle variants with the X9.63 key derivation function.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="point">The encoded ephemeral public key R, as sent.</param>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="keys">The buffer that receives the AES key followed by the MAC key.</param>
    /// <remarks>
    /// SEC 1 v2 §5.1.3 step 5 derives the keys from Z. Bouncy Castle's <c>IESEngine</c>, following DHAES, derives them from R ‖ Z, so that
    /// the keys depend on the ephemeral public key as sent.
    /// </remarks>
    private static void DeriveCbcHmacKeys(
        EciesScheme scheme,
        ReadOnlySpan<byte> point,
        ReadOnlySpan<byte> sharedSecret,
        ReadOnlySpan<byte> sharedInfo1,
        Span<byte> keys)
    {
        if (scheme.Kind == EciesSchemeKind.Sec1)
        {
            X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, keys, sharedInfo1);
            return;
        }

        Span<byte> input = stackalloc byte[point.Length + sharedSecret.Length];

        try
        {
            point.CopyTo(input);
            sharedSecret.CopyTo(input[point.Length..]);
            X963Kdf.DeriveKey(scheme.HashAlgorithm, input, keys, sharedInfo1);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(input);
        }
    }

    /// <summary>
    /// Computes the HMAC tag of the SEC 1 and Bouncy Castle variants.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="macKey">The MAC key.</param>
    /// <param name="encrypted">The encrypted message EM.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="tag">The buffer that receives the tag, the hash output long.</param>
    /// <remarks>
    /// SEC 1 v2 §5.1.3 step 8 computes the tag on EM ‖ SharedInfo2. Bouncy Castle's <c>IESEngine</c> appends the length of SharedInfo2 in
    /// bits, as a 64-bit big-endian integer, so that EM ‖ SharedInfo2 can be parsed uniquely.
    /// </remarks>
    private static void ComputeCbcHmacTag(
        EciesScheme scheme,
        ReadOnlySpan<byte> macKey,
        ReadOnlySpan<byte> encrypted,
        ReadOnlySpan<byte> sharedInfo2,
        Span<byte> tag) =>
        ComputeHmac(scheme.HashAlgorithm, macKey, encrypted, sharedInfo2, scheme.Kind == EciesSchemeKind.BouncyCastle, tag);

    /// <summary>
    /// Computes HMAC(key, data ‖ sharedInfo2 [‖ length of sharedInfo2 in bits]).
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="macKey">The MAC key.</param>
    /// <param name="data">The data.</param>
    /// <param name="sharedInfo2">The shared information, or empty.</param>
    /// <param name="lengthTag">Whether to append the length of the shared information in bits, as a 64-bit big-endian integer.</param>
    /// <param name="destination">The buffer that receives the tag, the hash output long.</param>
    private static void ComputeHmac(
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
    /// Derives the AES key and the MAC key of go-ethereum's variant: K = ConcatKDF(Z, s1), Ke is the first half of K, and the MAC key is the
    /// hash of the second half.
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="sharedInfo1">s1, or empty.</param>
    /// <param name="keyLength">The AES key length.</param>
    /// <param name="derived">The buffer that receives Ke followed by the MAC key, the AES key length plus the hash output long.</param>
    private static void DeriveEthereumKeys(
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> sharedSecret,
        ReadOnlySpan<byte> sharedInfo1,
        int keyLength,
        Span<byte> derived)
    {
        Span<byte> keyData = stackalloc byte[2 * keyLength];

        try
        {
            ConcatKdf.DeriveKey(hashAlgorithm, sharedSecret, keyData, sharedInfo1);
            keyData[..keyLength].CopyTo(derived);

            using IncrementalHash hash = IncrementalHash.CreateHash(hashAlgorithm);
            hash.AppendData(keyData[keyLength..]);
            hash.GetHashAndReset(derived[keyLength..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyData);
        }
    }

    /// <summary>
    /// Creates an AES cipher with the specified key, zeroing the temporary copy that the <see cref="SymmetricAlgorithm.Key"/> property
    /// requires.
    /// </summary>
    /// <param name="key">The AES key.</param>
    /// <returns>Returns a new, keyed <see cref="Aes"/>.</returns>
    private static Aes CreateAes(ReadOnlySpan<byte> key)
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

    /// <summary>
    /// Left-pads the specified raw shared secret with zeros to the field length, which SEC 1 v2 §2.3.5 requires, zeroing the original if a
    /// copy is made.
    /// </summary>
    /// <param name="sharedSecret">The raw shared secret.</param>
    /// <returns>Returns the shared secret, the field length long.</returns>
    private byte[] PadSharedSecret(byte[] sharedSecret)
    {
        if (sharedSecret.Length == fieldLength) return sharedSecret;

        byte[] padded = new byte[fieldLength];
        sharedSecret.CopyTo(padded, fieldLength - sharedSecret.Length);
        CryptographicOperations.ZeroMemory(sharedSecret);
        return padded;
    }
}
