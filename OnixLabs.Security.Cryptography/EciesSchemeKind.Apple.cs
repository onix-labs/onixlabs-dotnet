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
    /// Represents Apple's <c>SecKeyAlgorithm.eciesEncryption…X963…AESGCM</c> algorithms: X9.63-KDF(Z, R) gives the AES key, 16 bytes on
    /// P-256 and 32 bytes on P-384 and P-521, followed by the 16-byte AES-GCM nonce for the <c>VariableIV</c> algorithms; the others use a
    /// zero nonce. The ciphertext is R ‖ C ‖ T, with no associated data.
    /// </summary>
    private sealed class AppleKind() : EciesSchemeKind(2, nameof(Apple))
    {
        /// <summary>
        /// The length in bytes of the AES-GCM tag.
        /// </summary>
        private const int TagLength = 16;

        /// <inheritdoc/>
        internal override int MinimumEncryptedLength => 0;

        /// <inheritdoc/>
        internal override void RequireCurve(string curveOid)
        {
            if (curveOid == Secp256k1.CurveOid)
                throw new CryptographicException("Apple's ECIES supports only the curves P-256, P-384 and P-521.");
        }

        /// <inheritdoc/>
        internal override void RequireSharedInfo(ReadOnlySpan<byte> sharedInfo1, ReadOnlySpan<byte> sharedInfo2)
        {
            Require(sharedInfo1.IsEmpty, "Apple's ECIES does not take SharedInfo1.", nameof(sharedInfo1));
            Require(sharedInfo2.IsEmpty, "Apple's ECIES does not take SharedInfo2.", nameof(sharedInfo2));
        }

        /// <inheritdoc/>
        internal override int GetTagLength(EciesScheme scheme) => TagLength;

        /// <inheritdoc/>
        internal override int GetBodyLength(EciesScheme scheme, int plaintextLength) => checked(plaintextLength + TagLength);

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
            int keyLength = GetKeyLength(sharedSecret);
            Span<byte> derived = stackalloc byte[keyLength + BlockLength];

            try
            {
                X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, derived, point);

                using AesGcmAnyNonce gcm = new(derived[..keyLength], TagLength);
                gcm.Encrypt(GetNonce(scheme, derived[keyLength..]), data, body[..data.Length], body[data.Length..]);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(derived);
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
            int keyLength = GetKeyLength(sharedSecret);
            Span<byte> derived = stackalloc byte[keyLength + BlockLength];

            try
            {
                X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, derived, point);

                using AesGcmAnyNonce gcm = new(derived[..keyLength], TagLength);
                byte[] plaintext = new byte[encrypted.Length];
                gcm.Decrypt(GetNonce(scheme, derived[keyLength..]), encrypted, tag, plaintext);

                length = plaintext.Length;
                return plaintext;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(derived);
            }
        }

        /// <summary>
        /// Gets the AES key length for the curve, from the length of its field elements: 16 bytes up to 256-bit curves, and 32 above.
        /// </summary>
        /// <param name="sharedSecret">The shared secret, which is one field element long.</param>
        /// <returns>Returns the AES key length, in bytes.</returns>
        private static int GetKeyLength(ReadOnlySpan<byte> sharedSecret) => sharedSecret.Length > 32 ? 32 : 16;

        /// <summary>
        /// Gets the AES-GCM nonce: the derived bytes for the <c>VariableIV</c> algorithms, and zeros for the others.
        /// </summary>
        /// <param name="scheme">The variant.</param>
        /// <param name="derivedNonce">The 16 bytes that the key derivation function produced after the key.</param>
        /// <returns>Returns the 16-byte nonce.</returns>
        private static ReadOnlySpan<byte> GetNonce(EciesScheme scheme, ReadOnlySpan<byte> derivedNonce) =>
            scheme.UseVariableIv ? derivedNonce : ZeroBlock;
    }
}
