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

/// <summary>
/// Represents elliptic curve Diffie-Hellman key agreement on the secp256k1 curve (SEC 1 v2 §3.3.1), as an <see cref="ECDiffieHellman"/>.
/// </summary>
/// <remarks>
/// <para>
/// Why: secp256k1 is an ordinary short Weierstrass curve, which <see cref="ECDiffieHellman"/> and <see cref="ECParameters"/> already
/// describe, so this class derives from <see cref="ECDiffieHellman"/>, as <see cref="Secp256k1"/> derives from <see cref="ECDsa"/>. The base
/// class then provides PKCS #8, SubjectPublicKeyInfo, ECPrivateKey and PEM import and export, on top of <see cref="ImportParameters"/> and
/// <see cref="ExportParameters"/>.
/// </para>
/// <para>
/// Where the platform supports secp256k1, as OpenSSL generally does, the work is handed to the platform's <see cref="ECDiffieHellman"/>;
/// elsewhere, as on macOS, the library's own code is used. That code handles the private key in constant time, through
/// <see cref="Secp256k1ProjectivePoint"/>. Both paths check the other party's public key, and a private key against its public key, in
/// the same way.
/// </para>
/// <para>
/// <see cref="DeriveRawSecretAgreement"/>, <see cref="DeriveKeyFromHash"/> and <see cref="DeriveKeyFromHmac"/> are supported.
/// <see cref="ECDiffieHellman.DeriveKeyTls"/> is not, and throws as the base class does.
/// </para>
/// </remarks>
internal sealed class Secp256k1DiffieHellman : ECDiffieHellman
{
    /// <summary>
    /// The length in bytes of a field element, a private key, and a shared secret.
    /// </summary>
    public const int ElementLength = 32;

    /// <summary>
    /// The curve that this class supports: secp256k1, by its OID.
    /// </summary>
    public static readonly ECCurve Curve = ECCurve.CreateFromValue(Secp256k1.CurveOid);

    /// <summary>
    /// The order n of the base point G, as 32 big-endian bytes, from SEC 2 v2 §2.4.1.
    /// </summary>
    private static readonly byte[] Order = Convert.FromHexString("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141");

    /// <summary>
    /// A value indicating whether the platform's <see cref="ECDiffieHellman"/> supports secp256k1.
    /// </summary>
    private static readonly Lazy<bool> PlatformSupport = new(DetectPlatformSupport);

    /// <summary>
    /// A value indicating whether the platform's implementation may be used.
    /// </summary>
    private readonly bool usePlatform;

    /// <summary>
    /// The platform's <see cref="ECDiffieHellman"/> holding the key, or <see langword="null"/> if the managed code is used or no key is held.
    /// </summary>
    private ECDiffieHellman? platform;

    /// <summary>
    /// The private key, as 32 big-endian bytes, or <see langword="null"/> if the managed code holds a public key only, or no key.
    /// </summary>
    private byte[]? privateKey;

    /// <summary>
    /// The affine x-coordinate of the public key, when the managed code holds a key.
    /// </summary>
    private Secp256k1FieldElement publicX;

    /// <summary>
    /// The affine y-coordinate of the public key, when the managed code holds a key.
    /// </summary>
    private Secp256k1FieldElement publicY;

    /// <summary>
    /// A value indicating whether a key is held, by either implementation.
    /// </summary>
    private bool hasKey;

    /// <summary>
    /// A value indicating whether the current instance has been disposed.
    /// </summary>
    private bool isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="Secp256k1DiffieHellman"/> class, which uses the platform's implementation where it
    /// supports secp256k1. A key is generated when one is first needed, unless one is imported before then.
    /// </summary>
    public Secp256k1DiffieHellman() : this(usePlatform: true)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Secp256k1DiffieHellman"/> class, with the specified implementation.
    /// </summary>
    /// <param name="usePlatform">Whether to use the platform's implementation, where it supports secp256k1.</param>
    /// <remarks>Why: the tests run every case through both implementations.</remarks>
    internal Secp256k1DiffieHellman(bool usePlatform)
    {
        this.usePlatform = usePlatform;
        KeySizeValue = 256;
        LegalKeySizesValue = [new KeySizes(256, 256, 0)];
    }

    /// <summary>
    /// Gets a value indicating whether the platform's <see cref="ECDiffieHellman"/> supports secp256k1.
    /// </summary>
    /// <value><see langword="true"/> if the platform can create a secp256k1 key; otherwise, <see langword="false"/>.</value>
    internal static bool IsPlatformSupported => PlatformSupport.Value;

    /// <summary>
    /// Gets the public key of the current instance.
    /// </summary>
    /// <value>The public key, which holds a copy of the public parameters.</value>
    public override ECDiffieHellmanPublicKey PublicKey => new Secp256k1PublicKey(ExportParameters(false));

    /// <summary>
    /// Determines whether the specified curve is secp256k1, by its OID or its friendly name.
    /// </summary>
    /// <param name="curve">The curve to check.</param>
    /// <returns>Returns <see langword="true"/> if the curve is the named curve secp256k1; otherwise, <see langword="false"/>.</returns>
    public static bool IsSecp256k1(ECCurve curve) =>
        curve.IsNamed && (curve.Oid.Value == Secp256k1.CurveOid || curve.Oid.FriendlyName == "secp256k1");

    /// <summary>
    /// Imports the specified secp256k1 key.
    /// </summary>
    /// <param name="parameters">
    /// The key parameters, whose curve must be secp256k1 by name. A public key only needs <see cref="ECParameters.Q"/>; a private key needs
    /// <see cref="ECParameters.D"/>, and its <see cref="ECParameters.Q"/>, if present, must match it.
    /// </param>
    /// <exception cref="CryptographicException">
    /// Thrown when the curve is not secp256k1, the point is not on the curve, the private key is not in [1, n), or the private key does not
    /// match the public key.
    /// </exception>
    public override void ImportParameters(ECParameters parameters)
    {
        if (!IsSecp256k1(parameters.Curve))
            throw new CryptographicException("The parameters are not for the secp256k1 named curve.");

        byte[]? scalar = null;
        Secp256k1FieldElement x = default, y = default;
        bool hasPublic = parameters.Q.X is not null || parameters.Q.Y is not null;

        if (hasPublic && !TryDecodePublicKey(parameters.Q, out x, out y))
            throw new CryptographicException("The secp256k1 public key is not a valid point on the curve.");

        try
        {
            if (parameters.D is not null)
            {
                if (!IsValidScalar(parameters.D))
                    throw new CryptographicException("The secp256k1 private key is not in the range [1, n).");

                scalar = parameters.D.AsSpan().ToArray();

                if (!Secp256k1ProjectivePoint.Multiply(scalar, Secp256k1ProjectivePoint.Generator)
                        .TryGetAffine(out Secp256k1FieldElement derivedX, out Secp256k1FieldElement derivedY))
                    throw new CryptographicException("The secp256k1 private key is not in the range [1, n).");

                if (hasPublic && (derivedX != x || derivedY != y))
                    throw new CryptographicException("The secp256k1 private key does not match the public key.");

                x = derivedX;
                y = derivedY;
            }
            else if (!hasPublic)
            {
                throw new CryptographicException("The parameters contain neither a public key nor a private key.");
            }

            SetKey(scalar, x, y);
            scalar = null;
        }
        finally
        {
            if (scalar is not null) CryptographicOperations.ZeroMemory(scalar);
        }
    }

    /// <summary>
    /// Exports the key, with the named secp256k1 curve.
    /// </summary>
    /// <param name="includePrivateParameters">Whether to include the private key.</param>
    /// <returns>Returns the key parameters.</returns>
    /// <exception cref="CryptographicException">Thrown when <paramref name="includePrivateParameters"/> is <see langword="true"/> and only a
    /// public key is held.</exception>
    public override ECParameters ExportParameters(bool includePrivateParameters)
    {
        EnsureKey();

        if (includePrivateParameters && !HasPrivateKey)
            throw new CryptographicException("Object contains only the public half of a key pair. A private key must also be provided.");

        byte[] x = new byte[ElementLength];
        byte[] y = new byte[ElementLength];
        publicX.WriteBytes(x);
        publicY.WriteBytes(y);

        return new ECParameters
        {
            Curve = Curve,
            Q = new ECPoint { X = x, Y = y },
            D = includePrivateParameters ? ExportPrivateKey() : null
        };
    }

    /// <summary>
    /// Exports the key, with the secp256k1 curve given by its explicit parameters, from SEC 2 v2 §2.4.1.
    /// </summary>
    /// <param name="includePrivateParameters">Whether to include the private key.</param>
    /// <returns>Returns the key parameters, with an explicit prime curve.</returns>
    /// <exception cref="CryptographicException">Thrown when <paramref name="includePrivateParameters"/> is <see langword="true"/> and only a
    /// public key is held.</exception>
    public override ECParameters ExportExplicitParameters(bool includePrivateParameters)
    {
        ECParameters parameters = ExportParameters(includePrivateParameters);
        parameters.Curve = CreateExplicitCurve();
        return parameters;
    }

    /// <summary>
    /// Generates a new secp256k1 key pair.
    /// </summary>
    /// <param name="curve">The curve, which must be secp256k1 by name.</param>
    /// <exception cref="CryptographicException">Thrown when <paramref name="curve"/> is not secp256k1.</exception>
    public override void GenerateKey(ECCurve curve)
    {
        if (!IsSecp256k1(curve))
            throw new CryptographicException("The curve is not the secp256k1 named curve.");

        byte[] scalar = new byte[ElementLength];

        try
        {
            // Why: rejection sampling gives a uniform scalar in [1, n); a value outside it occurs with probability about 2^-128.
            do RandomNumberGenerator.Fill(scalar);
            while (!IsValidScalar(scalar));

            Secp256k1ProjectivePoint.Multiply(scalar, Secp256k1ProjectivePoint.Generator)
                .TryGetAffine(out Secp256k1FieldElement x, out Secp256k1FieldElement y);
            SetKey(scalar, x, y);
            scalar = [];
        }
        finally
        {
            CryptographicOperations.ZeroMemory(scalar);
        }
    }

    /// <summary>
    /// Derives the raw shared secret: the x-coordinate of the product of the private key and the other party's public key, as 32 bytes.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key, on secp256k1.</param>
    /// <returns>Returns the shared secret.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="otherPartyPublicKey"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when no private key is held, the other party's key is not on secp256k1, or its point is not on the curve.
    /// </exception>
    public override byte[] DeriveRawSecretAgreement(ECDiffieHellmanPublicKey otherPartyPublicKey)
    {
        ArgumentNullException.ThrowIfNull(otherPartyPublicKey);
        EnsureKey();

        if (!HasPrivateKey)
            throw new CryptographicException("Object contains only the public half of a key pair. A private key must also be provided.");

        ECParameters theirs = otherPartyPublicKey.ExportParameters();

        if (!IsSecp256k1(theirs.Curve))
            throw new CryptographicException("The other party's public key is not on the secp256k1 named curve.");

        if (!TryDecodePublicKey(theirs.Q, out Secp256k1FieldElement theirX, out Secp256k1FieldElement theirY))
            throw new CryptographicException("The other party's secp256k1 public key is not a valid point on the curve.");

        if (platform is not null)
        {
            using ECDiffieHellman theirKey = Create(new ECParameters { Curve = Curve, Q = theirs.Q });
            using ECDiffieHellmanPublicKey theirPublicKey = theirKey.PublicKey;
            return platform.DeriveRawSecretAgreement(theirPublicKey);
        }

        Secp256k1ProjectivePoint product =
            Secp256k1ProjectivePoint.Multiply(privateKey!, Secp256k1ProjectivePoint.FromAffine(theirX, theirY));

        // Why: secp256k1 has prime order and the private key is in [1, n), so a valid point never gives the point at infinity.
        if (!product.TryGetAffine(out Secp256k1FieldElement sharedX, out _))
            throw new CryptographicException("The shared secret is the point at infinity.");

        byte[] secret = new byte[ElementLength];
        sharedX.WriteBytes(secret);
        return secret;
    }

    /// <summary>
    /// Derives a key as the hash of the prepended data, the raw shared secret, and the appended data.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key, on secp256k1.</param>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="secretPrepend">The data to hash before the shared secret, or <see langword="null"/>.</param>
    /// <param name="secretAppend">The data to hash after the shared secret, or <see langword="null"/>.</param>
    /// <returns>Returns the derived key.</returns>
    public override byte[] DeriveKeyFromHash(
        ECDiffieHellmanPublicKey otherPartyPublicKey,
        HashAlgorithmName hashAlgorithm,
        byte[]? secretPrepend,
        byte[]? secretAppend)
    {
        ArgumentException.ThrowIfNullOrEmpty(hashAlgorithm.Name, nameof(hashAlgorithm));
        byte[] secret = DeriveRawSecretAgreement(otherPartyPublicKey);

        try
        {
            using IncrementalHash hash = IncrementalHash.CreateHash(hashAlgorithm);
            hash.AppendData(secretPrepend ?? []);
            hash.AppendData(secret);
            hash.AppendData(secretAppend ?? []);
            return hash.GetHashAndReset();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    /// <summary>
    /// Derives a key as the HMAC of the prepended data, the raw shared secret, and the appended data.
    /// </summary>
    /// <param name="otherPartyPublicKey">The other party's public key, on secp256k1.</param>
    /// <param name="hashAlgorithm">The hash algorithm.</param>
    /// <param name="hmacKey">The HMAC key, or <see langword="null"/> to use the raw shared secret as the key.</param>
    /// <param name="secretPrepend">The data to authenticate before the shared secret, or <see langword="null"/>.</param>
    /// <param name="secretAppend">The data to authenticate after the shared secret, or <see langword="null"/>.</param>
    /// <returns>Returns the derived key.</returns>
    public override byte[] DeriveKeyFromHmac(
        ECDiffieHellmanPublicKey otherPartyPublicKey,
        HashAlgorithmName hashAlgorithm,
        byte[]? hmacKey,
        byte[]? secretPrepend,
        byte[]? secretAppend)
    {
        ArgumentException.ThrowIfNullOrEmpty(hashAlgorithm.Name, nameof(hashAlgorithm));
        byte[] secret = DeriveRawSecretAgreement(otherPartyPublicKey);

        try
        {
            using IncrementalHash hmac = IncrementalHash.CreateHMAC(hashAlgorithm, hmacKey ?? secret);
            hmac.AppendData(secretPrepend ?? []);
            hmac.AppendData(secret);
            hmac.AppendData(secretAppend ?? []);
            return hmac.GetHashAndReset();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    /// <summary>
    /// Releases the platform's implementation, if one is used, and zeroes the private key.
    /// </summary>
    /// <param name="disposing">Whether the method is called from <see cref="IDisposable.Dispose"/>.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !isDisposed)
        {
            SetKey(null, default, default, hasKey: false);
            isDisposed = true;
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Gets a value indicating whether a private key is held.
    /// </summary>
    private bool HasPrivateKey => privateKey is not null;

    /// <summary>
    /// Attempts to decode a public point, checking that its coordinates are field elements and that it lies on the curve.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="x">When this method returns, contains the x-coordinate, if the point is valid.</param>
    /// <param name="y">When this method returns, contains the y-coordinate, if the point is valid.</param>
    /// <returns>Returns <see langword="true"/> if the point is valid; otherwise, <see langword="false"/>.</returns>
    private static bool TryDecodePublicKey(ECPoint point, out Secp256k1FieldElement x, out Secp256k1FieldElement y)
    {
        y = default;
        return Secp256k1FieldElement.TryFromBytes(point.X, out x)
               && Secp256k1FieldElement.TryFromBytes(point.Y, out y)
               && Secp256k1Point.TryFromAffine(x, y, out _);
    }

    /// <summary>
    /// Determines whether the specified bytes are a valid private key: 32 big-endian bytes, in [1, n), checked in constant time.
    /// </summary>
    /// <param name="scalar">The bytes to check.</param>
    /// <returns>Returns <see langword="true"/> if the scalar is in [1, n); otherwise, <see langword="false"/>.</returns>
    private static bool IsValidScalar(ReadOnlySpan<byte> scalar)
    {
        if (scalar.Length != ElementLength) return false;

        int borrow = 0;
        int any = 0;

        // Why: the scalar is below n exactly when subtracting n borrows out of the most significant byte.
        for (int index = ElementLength - 1; index >= 0; index--)
        {
            borrow = ((scalar[index] - Order[index] - borrow) >> 8) & 1;
            any |= scalar[index];
        }

        return (borrow & ((any | -any) >>> 31)) == 1;
    }

    /// <summary>
    /// Creates the secp256k1 curve from its explicit parameters, from SEC 2 v2 §2.4.1.
    /// </summary>
    /// <returns>Returns the explicit prime curve.</returns>
    private static ECCurve CreateExplicitCurve() => new()
    {
        CurveType = ECCurve.ECCurveType.PrimeShortWeierstrass,
        Prime = Convert.FromHexString("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEFFFFFC2F"),
        A = new byte[ElementLength],
        B = Convert.FromHexString("0000000000000000000000000000000000000000000000000000000000000007"),
        G = new ECPoint
        {
            X = Convert.FromHexString("79BE667EF9DCBBAC55A06295CE870B07029BFCDB2DCE28D959F2815B16F81798"),
            Y = Convert.FromHexString("483ADA7726A3C4655DA4FBFC0E1108A8FD17B448A68554199C47D08FFB10D4B8")
        },
        Order = Order.AsSpan().ToArray(),
        Cofactor = [1]
    };

    /// <summary>
    /// Determines whether the platform's <see cref="ECDiffieHellman"/> supports secp256k1, by trying to create a key on it.
    /// </summary>
    /// <returns>Returns <see langword="true"/> if the platform can create a secp256k1 key; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// Why: .NET has no <c>IsSupported</c> property for a curve. macOS reports an unsupported curve as
    /// <see cref="PlatformNotSupportedException"/>, and other platforms as <see cref="CryptographicException"/>.
    /// </remarks>
    private static bool DetectPlatformSupport()
    {
        try
        {
            using ECDiffieHellman algorithm = Create(Curve);
            return true;
        }
        catch (Exception exception) when (exception is PlatformNotSupportedException or CryptographicException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Generates a key if none is held, as the platform's <see cref="ECDiffieHellman"/> does.
    /// </summary>
    private void EnsureKey()
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        if (!hasKey) GenerateKey(Curve);
    }

    /// <summary>
    /// Gets a copy of the private key.
    /// </summary>
    /// <returns>Returns a copy of the 32-byte private key.</returns>
    private byte[] ExportPrivateKey() =>
        platform?.ExportParameters(true).D ?? privateKey!.AsSpan().ToArray();

    /// <summary>
    /// Replaces the key held, handing it to the platform's implementation where it is used.
    /// </summary>
    /// <param name="scalar">The private key, which the current instance takes ownership of, or <see langword="null"/> for a public key.</param>
    /// <param name="x">The affine x-coordinate of the public key.</param>
    /// <param name="y">The affine y-coordinate of the public key.</param>
    /// <param name="hasKey">Whether a key is now held; <see langword="false"/> only when disposing.</param>
    private void SetKey(byte[]? scalar, in Secp256k1FieldElement x, in Secp256k1FieldElement y, bool hasKey = true)
    {
        ECDiffieHellman? replacement = null;

        if (hasKey && usePlatform && IsPlatformSupported)
        {
            byte[] qx = new byte[ElementLength];
            byte[] qy = new byte[ElementLength];
            x.WriteBytes(qx);
            y.WriteBytes(qy);
            replacement = Create(new ECParameters { Curve = Curve, Q = new ECPoint { X = qx, Y = qy }, D = scalar });
        }

        platform?.Dispose();
        platform = replacement;

        if (privateKey is not null) CryptographicOperations.ZeroMemory(privateKey);

        // Why: once the platform holds the private key, the managed copy is not needed, and is zeroed rather than kept.
        if (replacement is not null && scalar is not null)
        {
            CryptographicOperations.ZeroMemory(scalar);
            privateKey = [];
        }
        else
        {
            privateKey = scalar;
        }

        publicX = x;
        publicY = y;
        this.hasKey = hasKey;
    }

    /// <summary>
    /// Represents a secp256k1 public key, as the other party's key in key agreement.
    /// </summary>
    /// <param name="parameters">The public key parameters, which the new instance takes ownership of.</param>
    private sealed class Secp256k1PublicKey(ECParameters parameters) : ECDiffieHellmanPublicKey
    {
        /// <inheritdoc/>
        public override ECParameters ExportParameters() => new()
        {
            Curve = parameters.Curve,
            Q = new ECPoint { X = parameters.Q.X.AsSpan().ToArray(), Y = parameters.Q.Y.AsSpan().ToArray() }
        };

        /// <inheritdoc/>
        public override ECParameters ExportExplicitParameters()
        {
            ECParameters explicitParameters = ExportParameters();
            explicitParameters.Curve = CreateExplicitCurve();
            return explicitParameters;
        }
    }
}
