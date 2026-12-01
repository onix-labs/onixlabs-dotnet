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

public sealed partial class Ecies
{
    /// <summary>
    /// The length in bytes of an AES block, and of the AES-CBC initialization vector.
    /// </summary>
    private const int BlockLength = 16;

    /// <summary>
    /// Sixteen zero bytes: the AES-CBC initialization vector that SEC 1 v2 §3.8 requires.
    /// </summary>
    private static ReadOnlySpan<byte> ZeroBlock => [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    /// <summary>
    /// Gets the length of the ciphertext after R, EM ‖ D, for a plaintext of the specified length: the plaintext padded with PKCS #7 to the
    /// next whole AES block, and a full-length HMAC tag.
    /// </summary>
    /// <param name="scheme">The SEC 1 options.</param>
    /// <param name="plaintextLength">The length of the plaintext, in bytes.</param>
    /// <returns>Returns the length of EM ‖ D, in bytes.</returns>
    private static int GetBodyLength(EciesScheme scheme, int plaintextLength) =>
        checked((((plaintextLength / BlockLength) + 1) * BlockLength) + EciesScheme.GetHashLength(scheme.HashAlgorithm));

    /// <summary>
    /// Encrypts and authenticates the specified data as SEC 1 v2 §5.1.3 steps 5 to 8 specify: keys from X9.63-KDF(Z, SharedInfo1),
    /// EM = AES-CBC(EK, M) with a zero initialization vector and PKCS #7 padding, and D = HMAC(MK, EM ‖ SharedInfo2).
    /// </summary>
    /// <param name="scheme">The SEC 1 options.</param>
    /// <param name="sharedSecret">The shared secret Z, the field length long.</param>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="body">The buffer that receives EM ‖ D, exactly <see cref="GetBodyLength"/> long.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    private static void EncryptSec1(
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedSecret,
        ReadOnlySpan<byte> data,
        Span<byte> body,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2)
    {
        int cipherKeyLength = scheme.CipherKeySizeInBytes;
        Span<byte> keys = stackalloc byte[cipherKeyLength + scheme.MacKeySizeInBytes];

        try
        {
            X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, keys, sharedInfo1);

            using Aes aes = CreateAes(keys[..cipherKeyLength]);
            int encryptedLength = aes.EncryptCbc(data, ZeroBlock, body, PaddingMode.PKCS7);

            ComputeHmac(scheme.HashAlgorithm, keys[cipherKeyLength..], body[..encryptedLength], sharedInfo2, body[encryptedLength..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keys);
        }
    }

    /// <summary>
    /// Verifies the tag, and only then decrypts, as SEC 1 v2 §5.1.4 specifies.
    /// </summary>
    /// <param name="scheme">The SEC 1 options.</param>
    /// <param name="sharedSecret">The shared secret Z, the field length long.</param>
    /// <param name="encrypted">The encrypted message EM.</param>
    /// <param name="tag">The tag D.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="length">When this method returns, contains the length of the plaintext at the start of the returned buffer.</param>
    /// <returns>Returns a new buffer holding the plaintext, which the caller must zero.</returns>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the tag does not match, or EM is not a whole number of
    /// blocks.</exception>
    /// <exception cref="CryptographicException">Thrown when the tag matches but the padding is invalid.</exception>
    private static byte[] DecryptSec1(
        EciesScheme scheme,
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
            X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, keys, sharedInfo1);
            ComputeHmac(scheme.HashAlgorithm, keys[cipherKeyLength..], encrypted, sharedInfo2, expected);

            // Why: the tag is checked before any padding is examined, so failed ciphertexts cannot be used as a padding oracle.
            bool isAuthentic = CryptographicOperations.FixedTimeEquals(expected, tag);
            bool isWholeBlocks = encrypted.Length % BlockLength == 0;

            if (!isAuthentic || !isWholeBlocks) throw new AuthenticationTagMismatchException();

            using Aes aes = CreateAes(keys[..cipherKeyLength]);
            byte[] plaintext = new byte[encrypted.Length];

            try
            {
                length = aes.DecryptCbc(encrypted, ZeroBlock, plaintext, PaddingMode.PKCS7);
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
    /// Computes HMAC(key, data ‖ sharedInfo2).
    /// </summary>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="macKey">The MAC key.</param>
    /// <param name="data">The data.</param>
    /// <param name="sharedInfo2">The shared information, or empty.</param>
    /// <param name="destination">The buffer that receives the tag, the hash output long.</param>
    private static void ComputeHmac(
        HashAlgorithmName hashAlgorithm,
        ReadOnlySpan<byte> macKey,
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> sharedInfo2,
        Span<byte> destination)
    {
        using IncrementalHash hmac = IncrementalHash.CreateHMAC(hashAlgorithm, macKey);
        hmac.AppendData(data);
        hmac.AppendData(sharedInfo2);
        hmac.GetHashAndReset(destination);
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
}
