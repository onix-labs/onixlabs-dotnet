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
    /// Decrypts the specified ciphertext with the current private key.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="scheme">The ECIES variant it was encrypted with.</param>
    /// <returns>Returns the plaintext.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> or <paramref name="scheme"/> is
    /// <see langword="null"/>.</exception>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the ciphertext fails authentication.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when only a public key is held, the variant does not support the key's curve, or the ciphertext is malformed.
    /// </exception>
    public byte[] Decrypt(byte[] data, EciesScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Decrypt(new ReadOnlySpan<byte>(data), scheme);
    }

    /// <summary>
    /// Decrypts the specified ciphertext with the current private key and the specified shared information.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="scheme">The ECIES variant it was encrypted with.</param>
    /// <param name="sharedInfo1">The SharedInfo1 it was encrypted with, or empty for none.</param>
    /// <param name="sharedInfo2">The SharedInfo2 it was encrypted with, or empty for none.</param>
    /// <returns>Returns the plaintext.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when shared information is given to a variant that takes none.</exception>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the ciphertext fails authentication.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when only a public key is held, the variant does not support the key's curve, or the ciphertext is malformed.
    /// </exception>
    public byte[] Decrypt(
        ReadOnlySpan<byte> data,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1 = default,
        ReadOnlySpan<byte> sharedInfo2 = default)
    {
        byte[] buffer = DecryptCore(data, scheme, sharedInfo1, sharedInfo2, out int length);

        if (length == buffer.Length) return buffer;

        try
        {
            return buffer.AsSpan(0, length).ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    /// <summary>
    /// Decrypts the specified ciphertext with the current private key, into the specified destination.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="destination">The buffer that receives the plaintext.</param>
    /// <param name="scheme">The ECIES variant it was encrypted with.</param>
    /// <param name="sharedInfo1">The SharedInfo1 it was encrypted with, or empty for none.</param>
    /// <param name="sharedInfo2">The SharedInfo2 it was encrypted with, or empty for none.</param>
    /// <returns>Returns the number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> is too small, or shared information is given to a
    /// variant that takes none.</exception>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the ciphertext fails authentication.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when only a public key is held, the variant does not support the key's curve, or the ciphertext is malformed.
    /// </exception>
    public int Decrypt(
        ReadOnlySpan<byte> data,
        Span<byte> destination,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1 = default,
        ReadOnlySpan<byte> sharedInfo2 = default)
    {
        if (!TryDecrypt(data, destination, scheme, sharedInfo1, sharedInfo2, out int bytesWritten))
            throw new ArgumentException("The destination is too small to hold the plaintext.", nameof(destination));

        return bytesWritten;
    }

    /// <summary>
    /// Attempts to decrypt the specified ciphertext with the current private key, into the specified destination.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="destination">The buffer that receives the plaintext.</param>
    /// <param name="scheme">The ECIES variant it was encrypted with.</param>
    /// <param name="bytesWritten">When this method returns, contains the number of bytes written to <paramref name="destination"/>.</param>
    /// <returns>Returns <see langword="true"/> if <paramref name="destination"/> was large enough; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the ciphertext fails authentication.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when only a public key is held, the variant does not support the key's curve, or the ciphertext is malformed.
    /// </exception>
    public bool TryDecrypt(ReadOnlySpan<byte> data, Span<byte> destination, EciesScheme scheme, out int bytesWritten) =>
        TryDecrypt(data, destination, scheme, default, default, out bytesWritten);

    /// <summary>
    /// Attempts to decrypt the specified ciphertext with the current private key and the specified shared information, into the specified
    /// destination.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="destination">The buffer that receives the plaintext.</param>
    /// <param name="scheme">The ECIES variant it was encrypted with.</param>
    /// <param name="sharedInfo1">The SharedInfo1 it was encrypted with, or empty for none.</param>
    /// <param name="sharedInfo2">The SharedInfo2 it was encrypted with, or empty for none.</param>
    /// <param name="bytesWritten">When this method returns, contains the number of bytes written to <paramref name="destination"/>.</param>
    /// <returns>Returns <see langword="true"/> if <paramref name="destination"/> was large enough; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when shared information is given to a variant that takes none.</exception>
    /// <exception cref="AuthenticationTagMismatchException">Thrown when the ciphertext fails authentication.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when only a public key is held, the variant does not support the key's curve, or the ciphertext is malformed.
    /// </exception>
    public bool TryDecrypt(
        ReadOnlySpan<byte> data,
        Span<byte> destination,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        out int bytesWritten)
    {
        byte[] buffer = DecryptCore(data, scheme, sharedInfo1, sharedInfo2, out int length);
        bytesWritten = 0;

        try
        {
            if (destination.Length < length) return false;

            buffer.AsSpan(0, length).CopyTo(destination);
            bytesWritten = length;
            return true;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    /// <summary>
    /// Decrypts the specified ciphertext: reads the ephemeral public key R, derives the shared secret Z with the current private key, and
    /// then has the variant's family verify and decrypt.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <param name="sharedInfo1">SharedInfo1, or empty.</param>
    /// <param name="sharedInfo2">SharedInfo2, or empty.</param>
    /// <param name="length">When this method returns, contains the length of the plaintext at the start of the returned buffer.</param>
    /// <returns>Returns a new buffer holding the plaintext, which the caller must zero.</returns>
    private byte[] DecryptCore(
        ReadOnlySpan<byte> data,
        EciesScheme scheme,
        ReadOnlySpan<byte> sharedInfo1,
        ReadOnlySpan<byte> sharedInfo2,
        out int length)
    {
        RequireSupported(scheme);
        scheme.Kind.RequireSharedInfo(sharedInfo1, sharedInfo2);

        if (!hasPrivateKey)
            throw new CryptographicException("Object contains only the public half of a key pair. A private key must also be provided.");

        int pointLength = GetEncodedPointLength(data, scheme);
        int tagLength = scheme.Kind.GetTagLength(scheme);

        if (data.Length < pointLength + scheme.Kind.MinimumEncryptedLength + tagLength)
            throw new CryptographicException("The ciphertext is too short.");

        ReadOnlySpan<byte> point = data[..pointLength];
        byte[] sharedSecret = DeriveSharedSecret(point);

        try
        {
            return scheme.Kind.Decrypt(
                scheme, point, sharedSecret, data[pointLength..^tagLength], data[^tagLength..], sharedInfo1, sharedInfo2, out length);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
        }
    }

    /// <summary>
    /// Gets the length of the encoded ephemeral public key at the start of the specified ciphertext, from its first byte.
    /// </summary>
    /// <param name="data">The ciphertext.</param>
    /// <param name="scheme">The ECIES variant.</param>
    /// <returns>Returns the length of the encoded point.</returns>
    /// <exception cref="CryptographicException">
    /// Thrown when the ciphertext is empty, or does not start with an uncompressed point, or a compressed point where the variant allows
    /// one. SEC 1 and Bouncy Castle allow the sender to compress R; Apple and go-ethereum do not.
    /// </exception>
    private int GetEncodedPointLength(ReadOnlySpan<byte> data, EciesScheme scheme)
    {
        bool allowsCompressed = scheme.Kind.AllowsCompressedPoint;

        return data.IsEmpty ? throw new CryptographicException("The ciphertext is empty.") : data[0] switch
        {
            0x04 => 1 + (2 * fieldLength),
            0x02 or 0x03 when allowsCompressed => 1 + fieldLength,
            _ => throw new CryptographicException("The ciphertext does not start with a valid ephemeral public key.")
        };
    }

    /// <summary>
    /// Derives the shared secret Z from the current private key and the specified encoded ephemeral public key, which is checked to be a
    /// point on the key's curve.
    /// </summary>
    /// <param name="point">The encoded ephemeral public key R, uncompressed or compressed.</param>
    /// <returns>Returns the shared secret, the field length long.</returns>
    /// <exception cref="CryptographicException">Thrown when R is not a valid encoding of a point on the key's curve.</exception>
    /// <remarks>Internal so that the tests can check it against Project Wycheproof's encoded-point ECDH vectors.</remarks>
    internal byte[] DeriveSharedSecret(ReadOnlySpan<byte> point)
    {
        ECParameters parameters = new() { Curve = curve, Q = DecodePoint(point) };

        if (curveOid != Secp256k1.CurveOid && !NistCurvePoint.IsOnCurve(parameters))
            throw new CryptographicException("The ephemeral public key is not a point on the curve.");

        using ECDiffieHellman sender = CreateKeyAgreement(curveOid);

        try
        {
            sender.ImportParameters(parameters);
        }
        catch (Exception exception) when (exception is not CryptographicException)
        {
            throw new CryptographicException("The ephemeral public key could not be imported.", exception);
        }

        using ECDiffieHellmanPublicKey senderPublicKey = sender.PublicKey;
        return PadSharedSecret(key.DeriveRawSecretAgreement(senderPublicKey));
    }

    /// <summary>
    /// Decodes the specified point, uncompressed or compressed (SEC 1 v2 §2.3.4).
    /// </summary>
    /// <param name="encoded">The encoded point.</param>
    /// <returns>Returns the point.</returns>
    /// <exception cref="CryptographicException">Thrown when the encoding is not valid, or a compressed point is not on the curve.</exception>
    private ECPoint DecodePoint(ReadOnlySpan<byte> encoded)
    {
        bool isUncompressed = encoded.Length == 1 + (2 * fieldLength) && encoded[0] == 0x04;
        bool isCompressed = encoded.Length == 1 + fieldLength && encoded[0] is 0x02 or 0x03;

        if (!isUncompressed && !isCompressed) throw new CryptographicException("The ephemeral public key is not a valid encoded point.");

        if (isUncompressed)
            return new ECPoint { X = encoded.Slice(1, fieldLength).ToArray(), Y = encoded.Slice(1 + fieldLength, fieldLength).ToArray() };

        if (curveOid != Secp256k1.CurveOid)
        {
            return NistCurvePoint.TryDecompress(curveOid, encoded, out ECPoint point)
                ? point
                : throw new CryptographicException("The ephemeral public key is not a point on the curve.");
        }

        if (!Secp256k1Point.TryDecode(encoded, out Secp256k1Point decoded))
            throw new CryptographicException("The ephemeral public key is not a point on the curve.");

        byte[] x = new byte[fieldLength];
        byte[] y = new byte[fieldLength];
        decoded.GetAffineX().WriteBytes(x);
        decoded.GetAffineY().WriteBytes(y);

        return new ECPoint { X = x, Y = y };
    }
}
