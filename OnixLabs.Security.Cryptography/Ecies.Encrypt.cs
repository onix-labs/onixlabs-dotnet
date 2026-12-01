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

        return checked(1 + (2 * fieldLength) + scheme.Kind.GetBodyLength(scheme, plaintextLength));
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
    /// public key, and then has the variant's family encrypt and authenticate.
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
        scheme.Kind.RequireSharedInfo(sharedInfo1, sharedInfo2);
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
            scheme.Kind.Encrypt(scheme, point, sharedSecret, data, body, sharedInfo1, sharedInfo2, iv);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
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
