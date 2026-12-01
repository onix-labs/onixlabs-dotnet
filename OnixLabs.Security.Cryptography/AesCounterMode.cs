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
/// Provides AES in counter mode (NIST SP 800-38A §6.5), built on <see cref="SymmetricAlgorithm.EncryptEcb(ReadOnlySpan{byte}, PaddingMode)"/>,
/// which .NET does not provide as a cipher mode.
/// </summary>
/// <remarks>
/// The counter is either the whole 128-bit block, as Go's <c>cipher.NewCTR</c> increments it, or its last 32 bits, as GCM's inc32 function
/// does (NIST SP 800-38D §6.2). Counter blocks are encrypted in batches, so the platform's AES does the work in few calls.
/// </remarks>
internal static class AesCounterMode
{
    /// <summary>
    /// The length in bytes of an AES block.
    /// </summary>
    public const int BlockLength = 16;

    /// <summary>
    /// The number of blocks of key stream generated at a time.
    /// </summary>
    private const int BatchBlocks = 64;

    /// <summary>
    /// Encrypts or decrypts the specified input, which in counter mode are the same operation.
    /// </summary>
    /// <param name="aes">The keyed AES cipher.</param>
    /// <param name="counter">The 16-byte initial counter block, which is advanced past the blocks used.</param>
    /// <param name="input">The input.</param>
    /// <param name="output">The buffer that receives the output, which must be as long as <paramref name="input"/>, and may be the same
    /// memory.</param>
    /// <param name="incrementWholeBlock">
    /// <see langword="true"/> to increment the counter as a 128-bit big-endian integer; <see langword="false"/> to increment only its last
    /// 32 bits, modulo 2^32, as GCM does.
    /// </param>
    public static void Transform(Aes aes, Span<byte> counter, ReadOnlySpan<byte> input, Span<byte> output, bool incrementWholeBlock)
    {
        Span<byte> counterBlocks = stackalloc byte[BatchBlocks * BlockLength];
        Span<byte> keyStream = stackalloc byte[BatchBlocks * BlockLength];

        try
        {
            for (int offset = 0; offset < input.Length; offset += keyStream.Length)
            {
                int length = Math.Min(keyStream.Length, input.Length - offset);
                int blocks = (length + BlockLength - 1) / BlockLength;
                Span<byte> batch = counterBlocks[..(blocks * BlockLength)];

                for (int block = 0; block < blocks; block++)
                {
                    counter.CopyTo(batch[(block * BlockLength)..]);
                    Increment(counter, incrementWholeBlock);
                }

                aes.EncryptEcb(batch, keyStream, PaddingMode.None);

                for (int index = 0; index < length; index++)
                    output[offset + index] = (byte)(input[offset + index] ^ keyStream[index]);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyStream);
        }
    }

    /// <summary>
    /// Increments the specified counter block.
    /// </summary>
    /// <param name="counter">The 16-byte counter block.</param>
    /// <param name="incrementWholeBlock">Whether to increment all 128 bits, or only the last 32.</param>
    public static void Increment(Span<byte> counter, bool incrementWholeBlock)
    {
        if (!incrementWholeBlock)
        {
            BinaryPrimitives.WriteUInt32BigEndian(counter[12..], unchecked(BinaryPrimitives.ReadUInt32BigEndian(counter[12..]) + 1));
            return;
        }

        UInt128 value = BinaryPrimitives.ReadUInt128BigEndian(counter);
        BinaryPrimitives.WriteUInt128BigEndian(counter, unchecked(value + 1));
    }
}
