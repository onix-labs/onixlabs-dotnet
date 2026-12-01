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
    /// Represents go-ethereum's <c>crypto/ecies</c> package with <c>ECIES_AES128_SHA256</c>, its parameters for secp256k1: K =
    /// ConcatKDF-SHA-256(Z, s1), Ke is the first 16 bytes of K and the MAC key is SHA-256 of the next 16, the message is encrypted with
    /// AES-128-CTR under a random IV, and the tag is HMAC-SHA-256 over IV ‖ C ‖ s2. The ciphertext is R ‖ IV ‖ C ‖ D.
    /// </summary>
    /// <remarks>
    /// go-ethereum's ECIES works only on secp256k1: Go's standard curves lack the point-encoding methods it requires, and on P-521 it
    /// would copy the 66-byte shared secret into a 64-byte buffer.
    /// </remarks>
    private sealed class EthereumKind() : EciesSchemeKind(3, nameof(Ethereum))
    {
        /// <summary>
        /// The length in bytes of the AES-128 key Ke.
        /// </summary>
        private const int KeyLength = 16;

        /// <summary>
        /// The hash algorithm of the key derivation function, the MAC key and the MAC.
        /// </summary>
        private static readonly HashAlgorithmName HashAlgorithm = HashAlgorithmName.SHA256;

        /// <inheritdoc/>
        internal override int MinimumEncryptedLength => BlockLength;

        /// <inheritdoc/>
        internal override void RequireCurve(string curveOid)
        {
            if (curveOid != Secp256k1.CurveOid)
                throw new CryptographicException("go-ethereum's ECIES supports only the secp256k1 curve.");
        }

        /// <inheritdoc/>
        internal override int GetTagLength(EciesScheme scheme) => SHA256.HashSizeInBytes;

        /// <inheritdoc/>
        internal override int GetBodyLength(EciesScheme scheme, int plaintextLength) =>
            checked(BlockLength + plaintextLength + SHA256.HashSizeInBytes);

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
            Span<byte> keys = stackalloc byte[KeyLength + SHA256.HashSizeInBytes];
            Span<byte> counter = stackalloc byte[BlockLength];
            int encryptedLength = BlockLength + data.Length;

            try
            {
                DeriveKeys(sharedSecret, sharedInfo1, keys);

                if (iv.IsEmpty) RandomNumberGenerator.Fill(body[..BlockLength]);
                else iv.CopyTo(body);

                body[..BlockLength].CopyTo(counter);

                using Aes aes = CreateAes(keys[..KeyLength]);
                AesCounterMode.Transform(aes, counter, data, body[BlockLength..encryptedLength], incrementWholeBlock: true);

                ComputeHmac(HashAlgorithm, keys[KeyLength..], body[..encryptedLength], sharedInfo2, lengthTag: false, body[encryptedLength..]);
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
            Span<byte> keys = stackalloc byte[KeyLength + SHA256.HashSizeInBytes];
            Span<byte> expected = stackalloc byte[SHA256.HashSizeInBytes];
            Span<byte> counter = stackalloc byte[BlockLength];

            try
            {
                DeriveKeys(sharedSecret, sharedInfo1, keys);
                ComputeHmac(HashAlgorithm, keys[KeyLength..], encrypted, sharedInfo2, lengthTag: false, expected);

                if (!CryptographicOperations.FixedTimeEquals(expected, tag)) throw new AuthenticationTagMismatchException();

                encrypted[..BlockLength].CopyTo(counter);
                byte[] plaintext = new byte[encrypted.Length - BlockLength];

                using Aes aes = CreateAes(keys[..KeyLength]);
                AesCounterMode.Transform(aes, counter, encrypted[BlockLength..], plaintext, incrementWholeBlock: true);

                length = plaintext.Length;
                return plaintext;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(keys);
            }
        }

        /// <summary>
        /// Derives Ke followed by the MAC key: K = ConcatKDF(Z, s1), Ke is the first half of K, and the MAC key is the hash of the second.
        /// </summary>
        /// <param name="sharedSecret">The shared secret Z.</param>
        /// <param name="sharedInfo1">s1, or empty.</param>
        /// <param name="keys">The buffer that receives Ke followed by the MAC key.</param>
        private static void DeriveKeys(ReadOnlySpan<byte> sharedSecret, ReadOnlySpan<byte> sharedInfo1, Span<byte> keys)
        {
            Span<byte> keyData = stackalloc byte[2 * KeyLength];

            try
            {
                ConcatKdf.DeriveKey(HashAlgorithm, sharedSecret, keyData, sharedInfo1);
                keyData[..KeyLength].CopyTo(keys);
                SHA256.HashData(keyData[KeyLength..], keys[KeyLength..]);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(keyData);
            }
        }
    }
}
