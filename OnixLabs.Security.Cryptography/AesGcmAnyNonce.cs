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
/// Represents AES-GCM (NIST SP 800-38D) with a nonce of any non-zero length, shaped like <see cref="AesGcm"/>.
/// </summary>
/// <remarks>
/// <para>
/// Why: <see cref="AesGcm"/> accepts only 12-byte nonces, but Apple's ECIES uses AES-GCM with a 16-byte nonce. For any nonce other than
/// 12 bytes, SP 800-38D §7.1 derives the first counter block J0 by applying GHASH to the nonce, which cannot be expressed as a 12-byte nonce
/// for <see cref="AesGcm"/>. This class implements the whole mode, with AES from the platform and GHASH in managed code.
/// </para>
/// <para>
/// GHASH multiplies in GF(2^128) bit by bit, with masks instead of branches, so it takes the same steps whatever the hash key and data;
/// it does not use the table-driven method, whose memory accesses depend on secret values.
/// </para>
/// <para>
/// Like <see cref="AesGcm"/>, an instance is not thread-safe, and a nonce must never be reused with the same key.
/// </para>
/// </remarks>
internal sealed class AesGcmAnyNonce : IDisposable
{
    /// <summary>
    /// The length in bytes of an AES block.
    /// </summary>
    private const int BlockLength = AesCounterMode.BlockLength;

    /// <summary>
    /// The reduction constant R = 11100001 ‖ 0^120 of SP 800-38D §6.3, as the high 64 bits of a block.
    /// </summary>
    private const ulong ReductionHigh = 0xE100000000000000;

    /// <summary>
    /// The AES cipher, keyed with the AES-GCM key.
    /// </summary>
    private readonly Aes aes;

    /// <summary>
    /// The high 64 bits of the hash key H = AES(K, 0^128).
    /// </summary>
    private readonly ulong hashKeyHigh;

    /// <summary>
    /// The low 64 bits of the hash key H = AES(K, 0^128).
    /// </summary>
    private readonly ulong hashKeyLow;

    /// <summary>
    /// A value indicating whether the current instance has been disposed.
    /// </summary>
    private bool isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="AesGcmAnyNonce"/> class.
    /// </summary>
    /// <param name="key">The 16, 24 or 32-byte AES key.</param>
    /// <param name="tagSizeInBytes">The length of the authentication tag, from 12 to 16 bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is not 16, 24 or 32 bytes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="tagSizeInBytes"/> is not from 12 to 16.</exception>
    public AesGcmAnyNonce(ReadOnlySpan<byte> key, int tagSizeInBytes)
    {
        Require(key.Length is 16 or 24 or 32, "The key must be 16, 24 or 32 bytes.", nameof(key));
        RequireWithinRangeInclusive(tagSizeInBytes, 12, 16, "The tag must be from 12 to 16 bytes.", nameof(tagSizeInBytes));

        TagSizeInBytes = tagSizeInBytes;
        aes = Aes.Create();

        byte[] keyCopy = key.ToArray();
        Span<byte> hashKey = stackalloc byte[BlockLength];

        try
        {
            aes.Key = keyCopy;
            aes.EncryptEcb(stackalloc byte[BlockLength], hashKey, PaddingMode.None);
            hashKeyHigh = BinaryPrimitives.ReadUInt64BigEndian(hashKey);
            hashKeyLow = BinaryPrimitives.ReadUInt64BigEndian(hashKey[8..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyCopy);
            CryptographicOperations.ZeroMemory(hashKey);
        }
    }

    /// <summary>
    /// Gets the nonce sizes, in bytes, that the class supports: any non-zero length.
    /// </summary>
    /// <value>The supported nonce sizes, in bytes.</value>
    public static KeySizes NonceByteSizes { get; } = new(1, int.MaxValue / 8, 1);

    /// <summary>
    /// Gets the tag sizes, in bytes, that the class supports: 12 to 16, as for <see cref="AesGcm"/>.
    /// </summary>
    /// <value>The supported tag sizes, in bytes.</value>
    public static KeySizes TagByteSizes { get; } = new(12, 16, 1);

    /// <summary>
    /// Gets the length in bytes of the authentication tag.
    /// </summary>
    /// <value>The length in bytes of the authentication tag.</value>
    public int TagSizeInBytes { get; }

    /// <summary>
    /// Encrypts the specified plaintext and authenticates it, together with the specified associated data.
    /// </summary>
    /// <param name="nonce">The nonce, of any non-zero length, which must never be reused with the same key.</param>
    /// <param name="plaintext">The plaintext to encrypt.</param>
    /// <param name="ciphertext">The buffer that receives the ciphertext, which must be as long as <paramref name="plaintext"/>.</param>
    /// <param name="tag">The buffer that receives the authentication tag, which must be <see cref="TagSizeInBytes"/> long.</param>
    /// <param name="associatedData">The associated data, which is authenticated but not encrypted.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="nonce"/> is empty, <paramref name="ciphertext"/> is not as long as <paramref name="plaintext"/>, or
    /// <paramref name="tag"/> is not <see cref="TagSizeInBytes"/> long.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the current instance has been disposed.</exception>
    public void Encrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> plaintext,
        Span<byte> ciphertext,
        Span<byte> tag,
        ReadOnlySpan<byte> associatedData = default)
    {
        RequireArguments(nonce, plaintext.Length, ciphertext.Length, tag.Length, nameof(ciphertext));

        Span<byte> counter = stackalloc byte[BlockLength];
        DeriveInitialCounter(nonce, counter);

        Span<byte> initialCounter = stackalloc byte[BlockLength];
        counter.CopyTo(initialCounter);

        AesCounterMode.Increment(counter, incrementWholeBlock: false);
        AesCounterMode.Transform(aes, counter, plaintext, ciphertext, incrementWholeBlock: false);
        ComputeTag(initialCounter, associatedData, ciphertext, tag);
    }

    /// <summary>
    /// Verifies the authentication tag, and only then decrypts the specified ciphertext.
    /// </summary>
    /// <param name="nonce">The nonce used to encrypt.</param>
    /// <param name="ciphertext">The ciphertext to decrypt.</param>
    /// <param name="tag">The authentication tag, which must be <see cref="TagSizeInBytes"/> long.</param>
    /// <param name="plaintext">The buffer that receives the plaintext, which must be as long as <paramref name="ciphertext"/>.</param>
    /// <param name="associatedData">The associated data that was authenticated with the ciphertext.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="nonce"/> is empty, <paramref name="plaintext"/> is not as long as <paramref name="ciphertext"/>, or
    /// <paramref name="tag"/> is not <see cref="TagSizeInBytes"/> long.
    /// </exception>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the tag does not match; nothing is written to
    /// <paramref name="plaintext"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the current instance has been disposed.</exception>
    public void Decrypt(
        ReadOnlySpan<byte> nonce,
        ReadOnlySpan<byte> ciphertext,
        ReadOnlySpan<byte> tag,
        Span<byte> plaintext,
        ReadOnlySpan<byte> associatedData = default)
    {
        RequireArguments(nonce, ciphertext.Length, plaintext.Length, tag.Length, nameof(plaintext));

        Span<byte> counter = stackalloc byte[BlockLength];
        DeriveInitialCounter(nonce, counter);

        Span<byte> expected = stackalloc byte[TagSizeInBytes];
        ComputeTag(counter, associatedData, ciphertext, expected);

        if (!CryptographicOperations.FixedTimeEquals(expected, tag)) throw new AuthenticationTagMismatchException();

        AesCounterMode.Increment(counter, incrementWholeBlock: false);
        AesCounterMode.Transform(aes, counter, ciphertext, plaintext, incrementWholeBlock: false);
    }

    /// <summary>
    /// Releases the cipher.
    /// </summary>
    public void Dispose()
    {
        if (isDisposed) return;

        aes.Dispose();
        isDisposed = true;
    }

    /// <summary>
    /// Checks the arguments common to encryption and decryption.
    /// </summary>
    /// <param name="nonce">The nonce.</param>
    /// <param name="inputLength">The length of the input.</param>
    /// <param name="outputLength">The length of the output buffer.</param>
    /// <param name="tagLength">The length of the tag.</param>
    /// <param name="outputName">The name of the output parameter.</param>
    private void RequireArguments(ReadOnlySpan<byte> nonce, int inputLength, int outputLength, int tagLength, string outputName)
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        Require(nonce.Length > 0, "The nonce must not be empty.", nameof(nonce));
        Require(outputLength == inputLength, "The output buffer must be as long as the input.", outputName);
        Require(tagLength == TagSizeInBytes, $"The authentication tag must be {TagSizeInBytes} bytes.", "tag");
    }

    /// <summary>
    /// Derives the first counter block J0 from the nonce, as SP 800-38D §7.1 step 2 defines.
    /// </summary>
    /// <param name="nonce">The nonce.</param>
    /// <param name="counter">The 16-byte buffer that receives J0.</param>
    private void DeriveInitialCounter(ReadOnlySpan<byte> nonce, Span<byte> counter)
    {
        if (nonce.Length == 12)
        {
            nonce.CopyTo(counter);
            BinaryPrimitives.WriteUInt32BigEndian(counter[12..], 1);
            return;
        }

        ulong high = 0, low = 0;
        Absorb(nonce, ref high, ref low);
        MultiplyAccumulate(0, (ulong)nonce.Length * 8, ref high, ref low);

        BinaryPrimitives.WriteUInt64BigEndian(counter, high);
        BinaryPrimitives.WriteUInt64BigEndian(counter[8..], low);
    }

    /// <summary>
    /// Computes the authentication tag, MSB_t(AES(K, J0) ⊕ GHASH(A ‖ 0^v ‖ C ‖ 0^u ‖ [len(A)]_64 ‖ [len(C)]_64)).
    /// </summary>
    /// <param name="initialCounter">The first counter block J0.</param>
    /// <param name="associatedData">The associated data A.</param>
    /// <param name="ciphertext">The ciphertext C.</param>
    /// <param name="tag">The buffer that receives the tag.</param>
    private void ComputeTag(ReadOnlySpan<byte> initialCounter, ReadOnlySpan<byte> associatedData, ReadOnlySpan<byte> ciphertext, Span<byte> tag)
    {
        ulong high = 0, low = 0;
        Absorb(associatedData, ref high, ref low);
        Absorb(ciphertext, ref high, ref low);
        MultiplyAccumulate((ulong)associatedData.Length * 8, (ulong)ciphertext.Length * 8, ref high, ref low);

        Span<byte> mask = stackalloc byte[BlockLength];
        Span<byte> hash = stackalloc byte[BlockLength];
        aes.EncryptEcb(initialCounter, mask, PaddingMode.None);
        BinaryPrimitives.WriteUInt64BigEndian(hash, high);
        BinaryPrimitives.WriteUInt64BigEndian(hash[8..], low);

        for (int index = 0; index < tag.Length; index++) tag[index] = (byte)(mask[index] ^ hash[index]);
    }

    /// <summary>
    /// Absorbs the specified data into the GHASH state, zero-padded to a whole number of blocks.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="high">The high 64 bits of the GHASH state.</param>
    /// <param name="low">The low 64 bits of the GHASH state.</param>
    private void Absorb(ReadOnlySpan<byte> data, ref ulong high, ref ulong low)
    {
        Span<byte> block = stackalloc byte[BlockLength];

        for (int offset = 0; offset < data.Length; offset += BlockLength)
        {
            int length = Math.Min(BlockLength, data.Length - offset);
            block.Clear();
            data.Slice(offset, length).CopyTo(block);
            MultiplyAccumulate(BinaryPrimitives.ReadUInt64BigEndian(block), BinaryPrimitives.ReadUInt64BigEndian(block[8..]), ref high, ref low);
        }
    }

    /// <summary>
    /// Updates the GHASH state X to (X ⊕ B) · H, where B is the specified block, with the bitwise multiplication of SP 800-38D §6.3,
    /// algorithm 1, using masks instead of branches.
    /// </summary>
    /// <param name="blockHigh">The high 64 bits of the block.</param>
    /// <param name="blockLow">The low 64 bits of the block.</param>
    /// <param name="high">The high 64 bits of the GHASH state.</param>
    /// <param name="low">The low 64 bits of the GHASH state.</param>
    private void MultiplyAccumulate(ulong blockHigh, ulong blockLow, ref ulong high, ref ulong low)
    {
        ulong xHigh = high ^ blockHigh, xLow = low ^ blockLow;
        ulong zHigh = 0, zLow = 0;
        ulong vHigh = hashKeyHigh, vLow = hashKeyLow;

        for (int index = 0; index < 128; index++)
        {
            ulong bit = index < 64 ? (xHigh >> (63 - index)) & 1 : (xLow >> (127 - index)) & 1;
            ulong mask = 0UL - bit;
            zHigh ^= vHigh & mask;
            zLow ^= vLow & mask;

            ulong reduce = 0UL - (vLow & 1);
            vLow = (vLow >> 1) | (vHigh << 63);
            vHigh = (vHigh >> 1) ^ (ReductionHigh & reduce);
        }

        high = zHigh;
        low = zLow;
    }
}
