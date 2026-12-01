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

public abstract partial class EciesSchemeKind
{
    /// <summary>
    /// Represents the families that encrypt with AES-CBC and PKCS #7 padding and authenticate with HMAC: SEC 1 and Bouncy Castle. The
    /// ciphertext is R ‖ EM ‖ D.
    /// </summary>
    private closed class CbcHmacKind(int value, string name) : EciesSchemeKind(value, name)
    {
        /// <inheritdoc/>
        internal override bool AllowsCompressedPoint => true;

        /// <inheritdoc/>
        internal override int MinimumEncryptedLength => BlockLength;

        /// <inheritdoc/>
        internal override int GetTagLength(EciesScheme scheme) => EciesScheme.GetHashLength(scheme.HashAlgorithm);

        /// <inheritdoc/>
        internal override int GetBodyLength(EciesScheme scheme, int plaintextLength) =>
            checked((((plaintextLength / BlockLength) + 1) * BlockLength) + GetTagLength(scheme));

        /// <inheritdoc/>
        internal override void Encrypt(
            EciesScheme scheme,
            ReadOnlySpan<byte> point,
            ReadOnlySpan<byte> sharedSecret,
            ReadOnlySpan<byte> data,
            Span<byte> body,
            ReadOnlySpan<byte> sharedInfo1,
            ReadOnlySpan<byte> sharedInfo2,
            ReadOnlySpan<byte> iv)
        {
            int cipherKeyLength = scheme.CipherKeySizeInBytes;
            Span<byte> keys = stackalloc byte[cipherKeyLength + scheme.MacKeySizeInBytes];

            try
            {
                DeriveKeys(scheme, point, sharedSecret, sharedInfo1, keys);

                using Aes aes = CreateAes(keys[..cipherKeyLength]);
                int encryptedLength = aes.EncryptCbc(data, GetIv(scheme), body, PaddingMode.PKCS7);

                ComputeHmac(scheme.HashAlgorithm, keys[cipherKeyLength..], body[..encryptedLength], sharedInfo2, HasLengthTag,
                    body[encryptedLength..]);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(keys);
            }
        }

        /// <inheritdoc/>
        internal override byte[] Decrypt(
            EciesScheme scheme,
            ReadOnlySpan<byte> point,
            ReadOnlySpan<byte> sharedSecret,
            ReadOnlySpan<byte> encrypted,
            ReadOnlySpan<byte> tag,
            ReadOnlySpan<byte> sharedInfo1,
            ReadOnlySpan<byte> sharedInfo2,
            out int length)
        {
            int cipherKeyLength = scheme.CipherKeySizeInBytes;
            Span<byte> keys = stackalloc byte[cipherKeyLength + scheme.MacKeySizeInBytes];
            Span<byte> expected = stackalloc byte[tag.Length];

            try
            {
                DeriveKeys(scheme, point, sharedSecret, sharedInfo1, keys);
                ComputeHmac(scheme.HashAlgorithm, keys[cipherKeyLength..], encrypted, sharedInfo2, HasLengthTag, expected);

                // Why: the tag is checked before any padding is examined, so failed ciphertexts cannot be used as a padding oracle.
                bool isAuthentic = CryptographicOperations.FixedTimeEquals(expected, tag);
                bool isWholeBlocks = encrypted.Length % BlockLength == 0;

                if (!isAuthentic || !isWholeBlocks) throw new AuthenticationTagMismatchException();

                using Aes aes = CreateAes(keys[..cipherKeyLength]);
                byte[] plaintext = new byte[encrypted.Length];

                try
                {
                    length = aes.DecryptCbc(encrypted, GetIv(scheme), plaintext, PaddingMode.PKCS7);
                    return plaintext;
                }
                catch
                {
                    CryptographicOperations.ZeroMemory(plaintext);
                    throw;
                }
            }
            finally
            {
                CryptographicOperations.ZeroMemory(keys);
            }
        }

        /// <summary>
        /// Gets a value indicating whether the MAC input ends with the length of SharedInfo2 in bits.
        /// </summary>
        private protected abstract bool HasLengthTag { get; }

        /// <summary>
        /// Gets the AES-CBC initialization vector.
        /// </summary>
        /// <param name="scheme">The variant.</param>
        /// <returns>Returns the 16-byte initialization vector.</returns>
        private protected abstract ReadOnlySpan<byte> GetIv(EciesScheme scheme);

        /// <summary>
        /// Derives the AES key followed by the MAC key with the X9.63 key derivation function.
        /// </summary>
        /// <param name="scheme">The variant.</param>
        /// <param name="point">The encoded ephemeral public key R, as sent.</param>
        /// <param name="sharedSecret">The shared secret Z.</param>
        /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
        /// <param name="keys">The buffer that receives the AES key followed by the MAC key.</param>
        private protected abstract void DeriveKeys(
            EciesScheme scheme,
            ReadOnlySpan<byte> point,
            ReadOnlySpan<byte> sharedSecret,
            ReadOnlySpan<byte> sharedInfo1,
            Span<byte> keys);
    }

    /// <summary>
    /// Represents SEC 1 v2 §5.1: keys from X9.63-KDF(Z, SharedInfo1) (step 5), AES-CBC with a zero initialization vector (§3.8), and
    /// HMAC over EM ‖ SharedInfo2 (step 8).
    /// </summary>
    private sealed class Sec1Kind() : CbcHmacKind(0, nameof(Sec1))
    {
        /// <inheritdoc/>
        private protected override bool HasLengthTag => false;

        /// <inheritdoc/>
        private protected override ReadOnlySpan<byte> GetIv(EciesScheme scheme) => ZeroBlock;

        /// <inheritdoc/>
        private protected override void DeriveKeys(
            EciesScheme scheme,
            ReadOnlySpan<byte> point,
            ReadOnlySpan<byte> sharedSecret,
            ReadOnlySpan<byte> sharedInfo1,
            Span<byte> keys) =>
            X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, keys, sharedInfo1);
    }

    /// <summary>
    /// Represents Bouncy Castle's <c>IESEngine</c> in its ephemeral-key mode, which follows DHAES: keys from X9.63-KDF(R ‖ Z,
    /// SharedInfo1), so that they depend on R as sent, AES-CBC with the agreed initialization vector, and HMAC over
    /// EM ‖ SharedInfo2 ‖ the length of SharedInfo2 in bits, so that the input can be parsed uniquely.
    /// </summary>
    private sealed class BouncyCastleKind() : CbcHmacKind(1, nameof(BouncyCastle))
    {
        /// <inheritdoc/>
        private protected override bool HasLengthTag => true;

        /// <inheritdoc/>
        private protected override ReadOnlySpan<byte> GetIv(EciesScheme scheme) => scheme.Iv;

        /// <inheritdoc/>
        private protected override void DeriveKeys(
            EciesScheme scheme,
            ReadOnlySpan<byte> point,
            ReadOnlySpan<byte> sharedSecret,
            ReadOnlySpan<byte> sharedInfo1,
            Span<byte> keys)
        {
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
    }
}
