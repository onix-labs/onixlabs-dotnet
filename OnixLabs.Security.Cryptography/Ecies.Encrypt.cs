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
    /// Gets the length of the ciphertext produced for a plaintext of the specified length, with the current key and the specified variant.
    /// </summary>
    /// <param name="plaintextLength">The length of the plaintext, in bytes.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <returns>Returns the length of the ciphertext, in bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="plaintextLength"/> is negative.</exception>
    /// <exception cref="CryptographicException">Thrown when the variant does not support the key's curve.</exception>
    public int GetCiphertextLength(int plaintextLength, EciesScheme scheme)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(plaintextLength);
        RequireSupported(scheme);

        int pointLength = 1 + (2 * fieldLength);

        return checked(scheme.Kind switch
        {
            EciesSchemeKind.Sec1 or EciesSchemeKind.BouncyCastle =>
                pointLength + (((plaintextLength / EciesScheme.BlockLength) + 1) * EciesScheme.BlockLength) +
                EciesScheme.GetHashLength(scheme.HashAlgorithm),
            EciesSchemeKind.Apple => pointLength + plaintextLength + GcmTagLength,
            _ => pointLength + EciesScheme.BlockLength + plaintextLength + GetEthereumParameters().HashLength
        });
    }

    /// <summary>
    /// Encrypts the specified data to the current public key.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <returns>Returns the ciphertext.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> or <paramref name="scheme"/> is
    /// <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when the variant does not support the key's curve.</exception>
    public byte[] Encrypt(byte[] data, EciesScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Encrypt(new ReadOnlySpan<byte>(data), scheme);
    }

    /// <summary>
    /// Encrypts the specified data to the current public key, with the specified shared information.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1, which the key derivation function takes, or empty for none.</param>
    /// <param name="sharedInfo2">SharedInfo2, which the MAC covers, or empty for none.</param>
    /// <returns>Returns the ciphertext.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when shared information is given to a variant that takes none.</exception>
    /// <exception cref="CryptographicException">Thrown when the variant does not support the key's curve.</exception>
    public byte[] Encrypt(
        ReadOnlySpan<byte> data,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1 = default,
        ReadOnlySpan<byte> sharedInfo2 = default)
    {
        byte[] destination = new byte[GetCiphertextLength(data.Length, scheme)];
        EncryptCore(data, destination, scheme, sharedInfo1, sharedInfo2, null, default);
        return destination;
    }

    /// <summary>
    /// Encrypts the specified data to the current public key, into the specified destination.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="destination">The buffer that receives the ciphertext, which must be at least <see cref="GetCiphertextLength"/> long, and
    /// must not overlap <paramref name="data"/>.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1, which the key derivation function takes, or empty for none.</param>
    /// <param name="sharedInfo2">SharedInfo2, which the MAC covers, or empty for none.</param>
    /// <returns>Returns the number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="destination"/> is too small or overlaps <paramref name="data"/>, or shared information is given to a
    /// variant that takes none.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when the variant does not support the key's curve.</exception>
    public int Encrypt(
        ReadOnlySpan<byte> data,
        Span<byte> destination,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1 = default,
        ReadOnlySpan<byte> sharedInfo2 = default)
    {
        if (!TryEncrypt(data, destination, scheme, sharedInfo1, sharedInfo2, out int bytesWritten))
            throw new ArgumentException("The destination is too small to hold the ciphertext.", nameof(destination));

        return bytesWritten;
    }

    /// <summary>
    /// Attempts to encrypt the specified data to the current public key, into the specified destination.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="destination">The buffer that receives the ciphertext, which must not overlap <paramref name="data"/>.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="bytesWritten">When this method returns, contains the number of bytes written to <paramref name="destination"/>.</param>
    /// <returns>Returns <see langword="true"/> if <paramref name="destination"/> was large enough; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> overlaps <paramref name="data"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when the variant does not support the key's curve.</exception>
    public bool TryEncrypt(ReadOnlySpan<byte> data, Span<byte> destination, EciesScheme scheme, out int bytesWritten) =>
        TryEncrypt(data, destination, scheme, default, default, out bytesWritten);

    /// <summary>
    /// Attempts to encrypt the specified data to the current public key, with the specified shared information, into the specified
    /// destination.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="destination">The buffer that receives the ciphertext, which must not overlap <paramref name="data"/>.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1, which the key derivation function takes, or empty for none.</param>
    /// <param name="sharedInfo2">SharedInfo2, which the MAC covers, or empty for none.</param>
    /// <param name="bytesWritten">When this method returns, contains the number of bytes written to <paramref name="destination"/>.</param>
    /// <returns>Returns <see langword="true"/> if <paramref name="destination"/> was large enough; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> overlaps <paramref name="data"/>, or shared
    /// information is given to a variant that takes none.</exception>
    /// <exception cref="CryptographicException">Thrown when the variant does not support the key's curve.</exception>
    public bool TryEncrypt(
        ReadOnlySpan<byte> data,
        Span<byte> destination,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        out int bytesWritten)
    {
        int length = GetCiphertextLength(data.Length, scheme);
        bytesWritten = 0;

        if (destination.Length < length) return false;

        EncryptCore(data, destination[..length], scheme, sharedInfo1, sharedInfo2, null, default);
        bytesWritten = length;
        return true;
    }

    /// <summary>
    /// Encrypts the specified data with the specified ephemeral key and, for go-ethereum's variant, initialization vector.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="ephemeralKey">The ephemeral private key.</param>
    /// <param name="iv">The 16-byte initialization vector, for go-ethereum's variant only.</param>
    /// <returns>Returns the ciphertext.</returns>
    /// <remarks>Why: the tests compare ciphertexts with known answers, which needs every random input fixed.</remarks>
    internal byte[] Encrypt(
        ReadOnlySpan<byte> data,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        ECParameters ephemeralKey,
        ReadOnlySpan<byte> iv)
    {
        byte[] destination = new byte[GetCiphertextLength(data.Length, scheme)];
        EncryptCore(data, destination, scheme, sharedInfo1, sharedInfo2, ephemeralKey, iv);
        return destination;
    }

    /// <summary>
    /// Encrypts the specified data: generates an ephemeral key pair, writes its public key R, derives the shared secret Z with the current
    /// public key, and then encrypts and authenticates as the variant specifies.
    /// </summary>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="destination">The buffer that receives the ciphertext, which is exactly <see cref="GetCiphertextLength"/> long.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="ephemeralKey">The ephemeral private key to use, or <see langword="null"/> to generate one.</param>
    /// <param name="iv">The initialization vector to use for go-ethereum's variant, or empty to generate one.</param>
    private void EncryptCore(
        ReadOnlySpan<byte> data,
        Span<byte> destination,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        ECParameters? ephemeralKey,
        ReadOnlySpan<byte> iv)
    {
        RequireSharedInfo(scheme, sharedInfo1, sharedInfo2);
        Require(!data.Overlaps(destination), "The destination must not overlap the data.", nameof(destination));

        using ECDiffieHellman ephemeral = CreateKeyAgreement(curveOid);

        if (ephemeralKey is { } parameters) ephemeral.ImportParameters(parameters);
        else ephemeral.GenerateKey(curve);

        int pointLength = 1 + (2 * fieldLength);
        Span<byte> point = destination[..pointLength];
        Span<byte> body = destination[pointLength..];
        WriteUncompressedPoint(ephemeral.ExportParameters(false).Q, point);

        byte[] sharedSecret;

        using (ECDiffieHellmanPublicKey recipient = key.PublicKey)
        {
            sharedSecret = PadSharedSecret(ephemeral.DeriveRawSecretAgreement(recipient));
        }

        try
        {
            switch (scheme.Kind)
            {
                case EciesSchemeKind.Sec1 or EciesSchemeKind.BouncyCastle:
                    EncryptCbcHmac(scheme, point, sharedSecret, data, body, sharedInfo1, sharedInfo2);
                    break;
                case EciesSchemeKind.Apple:
                    EncryptApple(scheme, point, sharedSecret, data, body);
                    break;
                default:
                    EncryptEthereum(sharedSecret, data, body, sharedInfo1, sharedInfo2, iv);
                    break;
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
        }
    }

    /// <summary>
    /// Encrypts with AES-CBC and authenticates with HMAC, as the SEC 1 and Bouncy Castle variants do.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="point">The encoded ephemeral public key R.</param>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="body">The buffer that receives EM ‖ D.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    private static void EncryptCbcHmac(
        EciesScheme scheme,
        ReadOnlySpan<byte> point,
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
            DeriveCbcHmacKeys(scheme, point, sharedSecret, sharedInfo1, keys);

            using Aes aes = CreateAes(keys[..cipherKeyLength]);
            int encryptedLength = aes.EncryptCbc(data, GetCbcIv(scheme), body, PaddingMode.PKCS7);

            ComputeCbcHmacTag(scheme, keys[cipherKeyLength..], body[..encryptedLength], sharedInfo2, body[encryptedLength..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keys);
        }
    }

    /// <summary>
    /// Encrypts and authenticates with AES-GCM, as Apple's variant does.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="point">The encoded ephemeral public key R.</param>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="body">The buffer that receives C ‖ T.</param>
    private void EncryptApple(EciesScheme scheme, ReadOnlySpan<byte> point, ReadOnlySpan<byte> sharedSecret, ReadOnlySpan<byte> data, Span<byte> body)
    {
        int keyLength = GetAppleKeyLength();
        Span<byte> derived = stackalloc byte[keyLength + EciesScheme.BlockLength];

        try
        {
            X963Kdf.DeriveKey(scheme.HashAlgorithm, sharedSecret, derived, point);

            using AesGcmAnyNonce gcm = new(derived[..keyLength], GcmTagLength);
            gcm.Encrypt(GetAppleNonce(scheme, derived[keyLength..]), data, body[..data.Length], body[data.Length..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    /// <summary>
    /// Encrypts with AES-CTR and authenticates with HMAC, as go-ethereum's variant does.
    /// </summary>
    /// <param name="sharedSecret">The shared secret Z.</param>
    /// <param name="data">The data to encrypt.</param>
    /// <param name="body">The buffer that receives IV ‖ C ‖ D.</param>
    /// <param name="sharedInfo1">s1, or empty.</param>
    /// <param name="sharedInfo2">s2, or empty.</param>
    /// <param name="iv">The initialization vector to use, or empty to generate one.</param>
    private static void EncryptEthereum(
        ReadOnlySpan<byte> sharedSecret,
        ReadOnlySpan<byte> data,
        Span<byte> body,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        ReadOnlySpan<byte> iv)
    {
        (int keyLength, HashAlgorithmName hashAlgorithm, int hashLength) = GetEthereumParameters();
        Span<byte> derived = stackalloc byte[keyLength + hashLength];
        Span<byte> counter = stackalloc byte[EciesScheme.BlockLength];
        int encryptedLength = EciesScheme.BlockLength + data.Length;

        try
        {
            DeriveEthereumKeys(hashAlgorithm, sharedSecret, sharedInfo1, keyLength, derived);

            if (iv.IsEmpty) RandomNumberGenerator.Fill(body[..EciesScheme.BlockLength]);
            else iv.CopyTo(body);

            body[..EciesScheme.BlockLength].CopyTo(counter);

            using Aes aes = CreateAes(derived[..keyLength]);
            AesCounterMode.Transform(aes, counter, data, body[EciesScheme.BlockLength..encryptedLength], incrementWholeBlock: true);

            ComputeHmac(hashAlgorithm, derived[keyLength..], body[..encryptedLength], sharedInfo2, lengthTag: false, body[encryptedLength..]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    /// <summary>
    /// Writes the specified point in the uncompressed form of SEC 1 v2 §2.3.3, <c>04 ‖ X ‖ Y</c>.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="destination">The buffer that receives the encoded point, which is 1 + 2 × the field length long.</param>
    private void WriteUncompressedPoint(ECPoint point, Span<byte> destination)
    {
        destination[0] = 0x04;
        WriteFieldElement(point.X, destination.Slice(1, fieldLength));
        WriteFieldElement(point.Y, destination.Slice(1 + fieldLength, fieldLength));
    }

    /// <summary>
    /// Writes the specified big-endian field element, left-padded with zeros to the field length.
    /// </summary>
    /// <param name="value">The field element, which may be shorter than the field length.</param>
    /// <param name="destination">The buffer that receives it, which is the field length long.</param>
    private static void WriteFieldElement(ReadOnlySpan<byte> value, Span<byte> destination)
    {
        destination.Clear();
        value.CopyTo(destination[(destination.Length - value.Length)..]);
    }
}
