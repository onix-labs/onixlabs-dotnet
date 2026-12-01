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

/// <summary>
/// Represents the ANSI X9.63 key derivation function, as SEC 1 v2 §3.6.1 specifies it: K = K1 ‖ K2 ‖ …, truncated to the requested length,
/// where Ki = Hash(Z ‖ Counter ‖ SharedInfo) and Counter is a 32-bit big-endian integer starting at one.
/// </summary>
/// <remarks>
/// <para>
/// Why: ECIES derives its keys with this function, and .NET has none. It is shaped like <see cref="HKDF"/> and <see cref="ConcatKdf"/>:
/// static methods that take the hash algorithm, the shared secret, the output and the shared information. ISO 18033-2 calls the same
/// construction KDF2, and Bouncy Castle implements it as <c>KDF2BytesGenerator</c>.
/// </para>
/// <para>
/// SHA-1, SHA-256, SHA-384 and SHA-512 are supported, which are the hash functions of SEC 1 that .NET provides on every platform.
/// </para>
/// </remarks>
internal static class X963Kdf
{
    /// <summary>
    /// The length in bytes of the longest supported hash, SHA-512.
    /// </summary>
    private const int MaxHashLength = 64;

    /// <summary>
    /// Derives keying data of the specified length.
    /// </summary>
    /// <param name="hashAlgorithmName">The hash algorithm: SHA-1, SHA-256, SHA-384 or SHA-512.</param>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="outputLength">The length of the keying data, in bytes.</param>
    /// <param name="sharedInfo">The shared information, or <see langword="null"/> for none.</param>
    /// <returns>Returns the keying data.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="sharedSecret"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm is not supported, or <paramref name="outputLength"/> is
    /// not positive.</exception>
    public static byte[] DeriveKey(HashAlgorithmName hashAlgorithmName, byte[] sharedSecret, int outputLength, byte[]? sharedInfo = null)
    {
        RequireNotNull(sharedSecret);
        RequireWithinRangeInclusive(outputLength, 1, int.MaxValue);

        byte[] output = new byte[outputLength];
        DeriveKey(hashAlgorithmName, sharedSecret, output, sharedInfo);
        return output;
    }

    /// <summary>
    /// Derives keying data into the specified buffer.
    /// </summary>
    /// <param name="hashAlgorithmName">The hash algorithm: SHA-1, SHA-256, SHA-384 or SHA-512.</param>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="output">The buffer that receives the keying data, which must not be empty.</param>
    /// <param name="sharedInfo">The shared information, which may be empty.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="output"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm is not supported.</exception>
    public static void DeriveKey(
        HashAlgorithmName hashAlgorithmName,
        ReadOnlySpan<byte> sharedSecret,
        Span<byte> output,
        ReadOnlySpan<byte> sharedInfo)
    {
        RequireSupportedHash(hashAlgorithmName);
        Require(output.Length > 0, "The output must not be empty.", nameof(output));

        using IncrementalHash hash = IncrementalHash.CreateHash(hashAlgorithmName);
        Span<byte> counter = stackalloc byte[sizeof(uint)];
        Span<byte> block = stackalloc byte[MaxHashLength];

        try
        {
            for (uint round = 1, offset = 0; offset < output.Length; round++)
            {
                BinaryPrimitives.WriteUInt32BigEndian(counter, round);
                hash.AppendData(sharedSecret);
                hash.AppendData(counter);
                hash.AppendData(sharedInfo);

                int hashLength = hash.GetHashAndReset(block);
                int count = Math.Min(hashLength, output.Length - (int)offset);
                block[..count].CopyTo(output[(int)offset..]);
                offset += (uint)hashLength;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(block);
        }
    }

    /// <summary>
    /// Checks that the specified hash algorithm is SHA-1, SHA-256, SHA-384 or SHA-512.
    /// </summary>
    /// <param name="hashAlgorithmName">The hash algorithm to check.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the hash algorithm is not supported.</exception>
    private static void RequireSupportedHash(HashAlgorithmName hashAlgorithmName)
    {
        if (hashAlgorithmName == HashAlgorithmName.SHA1 ||
            hashAlgorithmName == HashAlgorithmName.SHA256 ||
            hashAlgorithmName == HashAlgorithmName.SHA384 ||
            hashAlgorithmName == HashAlgorithmName.SHA512) return;

        throw new ArgumentOutOfRangeException(nameof(hashAlgorithmName), "The hash algorithm must be SHA-1, SHA-256, SHA-384 or SHA-512.");
    }
}
