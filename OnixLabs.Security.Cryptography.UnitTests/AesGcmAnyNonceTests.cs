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
using OnixLabs.Security.Cryptography.UnitTests.Data;

namespace OnixLabs.Security.Cryptography.UnitTests;

public sealed class AesGcmAnyNonceTests
{
    /// <summary>
    /// Verifies every case of Project Wycheproof's <c>testvectors_v1/aes_gcm_test.json</c>, which has nonces of every length from 0 to 257
    /// bytes. Valid cases must encrypt to the ciphertext and tag, and decrypt back. Invalid cases, a zero-length nonce or a modified tag,
    /// must be rejected.
    /// </summary>
    [Theory(DisplayName = "AesGcmAnyNonce must satisfy Project Wycheproof AES-GCM test vectors")]
    [WycheproofAesGcmData]
    public void AesGcmAnyNonceMustSatisfyWycheproofTestVectors(
        string algorithm, int tcId, byte[] key, byte[] nonce, byte[] associatedData, byte[] message, byte[] ciphertext, byte[] tag,
        string result, string flags)
    {
        // Given
        _ = (algorithm, tcId, flags);
        using AesGcmAnyNonce gcm = new(key, tag.Length);
        byte[] plaintext = new byte[ciphertext.Length];

        // When
        Exception? exception = Record.Exception(() => gcm.Decrypt(nonce, ciphertext, tag, plaintext, associatedData));

        // Then
        if (result == "invalid")
        {
            Assert.True(exception is ArgumentException or AuthenticationTagMismatchException, exception?.ToString());
            return;
        }

        Assert.Null(exception);
        Assert.Equal(message, plaintext);

        byte[] actualCiphertext = new byte[message.Length];
        byte[] actualTag = new byte[tag.Length];
        gcm.Encrypt(nonce, message, actualCiphertext, actualTag, associatedData);

        Assert.Equal(ciphertext, actualCiphertext);
        Assert.Equal(tag, actualTag);
    }

    [Theory(DisplayName = "AesGcmAnyNonce must agree with AesGcm for 12-byte nonces")]
    [InlineData(16, 0, 0)]
    [InlineData(16, 1, 0)]
    [InlineData(24, 15, 7)]
    [InlineData(32, 16, 16)]
    [InlineData(32, 17, 33)]
    [InlineData(16, 1023, 5)]
    [InlineData(32, 5000, 100)]
    public void AesGcmAnyNonceMustAgreeWithAesGcm(int keyLength, int messageLength, int associatedDataLength)
    {
        // Given
        byte[] key = RandomNumberGenerator.GetBytes(keyLength);
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] message = RandomNumberGenerator.GetBytes(messageLength);
        byte[] associatedData = RandomNumberGenerator.GetBytes(associatedDataLength);
        using AesGcm reference = new(key, 16);
        using AesGcmAnyNonce gcm = new(key, 16);
        byte[] expectedCiphertext = new byte[messageLength];
        byte[] expectedTag = new byte[16];
        byte[] actualCiphertext = new byte[messageLength];
        byte[] actualTag = new byte[16];

        // When
        reference.Encrypt(nonce, message, expectedCiphertext, expectedTag, associatedData);
        gcm.Encrypt(nonce, message, actualCiphertext, actualTag, associatedData);

        // Then
        Assert.Equal(expectedCiphertext, actualCiphertext);
        Assert.Equal(expectedTag, actualTag);
    }

    [Fact(DisplayName = "AesGcmAnyNonce must write nothing when the tag does not match")]
    public void AesGcmAnyNonceMustWriteNothingWhenTheTagDoesNotMatch()
    {
        // Given
        using AesGcmAnyNonce gcm = new(new byte[16], 16);
        byte[] nonce = new byte[16];
        byte[] ciphertext = new byte[32];
        byte[] tag = new byte[16];
        gcm.Encrypt(nonce, new byte[32], ciphertext, tag);
        tag[0] ^= 1;
        byte[] plaintext = new byte[32];
        Array.Fill(plaintext, (byte)0xAA);

        // When
        Exception? exception = Record.Exception(() => gcm.Decrypt(nonce, ciphertext, tag, plaintext));

        // Then
        Assert.IsType<AuthenticationTagMismatchException>(exception);
        Assert.All(plaintext, value => Assert.Equal(0xAA, value));
    }

    [Theory(DisplayName = "AesGcmAnyNonce must reject bad arguments")]
    [InlineData(15, 16, 16, 16, 16)]
    [InlineData(16, 11, 16, 16, 16)]
    [InlineData(16, 17, 16, 16, 16)]
    [InlineData(16, 16, 0, 16, 16)]
    [InlineData(16, 16, 16, 15, 16)]
    [InlineData(16, 16, 16, 16, 15)]
    public void AesGcmAnyNonceMustRejectBadArguments(int keyLength, int tagSize, int nonceLength, int outputLength, int tagLength)
    {
        // When
        Exception? exception = Record.Exception(() =>
        {
            using AesGcmAnyNonce gcm = new(new byte[keyLength], tagSize);
            gcm.Encrypt(new byte[nonceLength], new byte[16], new byte[outputLength], new byte[tagLength]);
        });

        // Then
        Assert.IsAssignableFrom<ArgumentException>(exception);
    }
}
