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
/// Represents ECIES, the Elliptic Curve Integrated Encryption Scheme: public-key encryption with an elliptic curve key, in the variants
/// that <see cref="EciesScheme"/> describes.
/// </summary>
/// <remarks>
/// <para>
/// The class is used as <see cref="RSA"/> is: an instance holds a key, <c>Encrypt</c> encrypts to its public key, and <c>Decrypt</c>
/// decrypts with its private key, each with an <see cref="EciesScheme"/> that chooses the variant, as <see cref="RSAEncryptionPadding"/>
/// chooses RSA's padding. Every encryption generates a fresh ephemeral key pair, so encrypting the same message twice gives different
/// ciphertexts.
/// </para>
/// <para>
/// The class derives from <see cref="ECAlgorithm"/>, as <see cref="ECDsa"/> and <see cref="ECDiffieHellman"/> do, so keys are imported and
/// exported in the same ways: <see cref="ECParameters"/>, PKCS #8, encrypted PKCS #8, SubjectPublicKeyInfo, ECPrivateKey and PEM.
/// </para>
/// <para>
/// The named curves P-256, P-384, P-521 and secp256k1 are supported. The NIST curves use the platform's <see cref="ECDiffieHellman"/>.
/// secp256k1 uses the platform's where it supports that curve, and otherwise the library's own constant-time code, so it works on every
/// platform, including macOS.
/// </para>
/// <para>
/// Like <see cref="RSA"/>, an instance is not thread-safe.
/// </para>
/// </remarks>
public sealed partial class Ecies : ECAlgorithm
{
    /// <summary>
    /// The OID of the P-256 curve (secp256r1).
    /// </summary>
    private const string P256Oid = "1.2.840.10045.3.1.7";

    /// <summary>
    /// The OID of the P-384 curve (secp384r1).
    /// </summary>
    private const string P384Oid = "1.3.132.0.34";

    /// <summary>
    /// The OID of the P-521 curve (secp521r1).
    /// </summary>
    private const string P521Oid = "1.3.132.0.35";

    /// <summary>
    /// A value indicating whether secp256k1 may use the platform's implementation, where it supports that curve.
    /// </summary>
    private readonly bool usePlatform;

    /// <summary>
    /// The key, held by an <see cref="ECDiffieHellman"/> on the same curve.
    /// </summary>
    private ECDiffieHellman key;

    /// <summary>
    /// The key's named curve.
    /// </summary>
    private ECCurve curve;

    /// <summary>
    /// The OID of the key's curve.
    /// </summary>
    private string curveOid;

    /// <summary>
    /// The length in bytes of a field element of the key's curve.
    /// </summary>
    private int fieldLength;

    /// <summary>
    /// A value indicating whether the key includes a private key.
    /// </summary>
    private bool hasPrivateKey;

    /// <summary>
    /// A value indicating whether the current instance has been disposed.
    /// </summary>
    private bool isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="Ecies"/> class, without a key; the factory methods generate or import one.
    /// </summary>
    /// <param name="usePlatform">Whether secp256k1 may use the platform's implementation.</param>
    private Ecies(bool usePlatform)
    {
        this.usePlatform = usePlatform;
        LegalKeySizesValue = [new KeySizes(256, 384, 128), new KeySizes(521, 521, 0)];
        key = null!;
        curveOid = null!;
    }

    /// <summary>
    /// Gets the name of the key exchange algorithm.
    /// </summary>
    /// <value>Always <c>ECIES</c>.</value>
    public override string KeyExchangeAlgorithm => "ECIES";

    /// <summary>
    /// Gets the name of the signature algorithm.
    /// </summary>
    /// <value>Always <see langword="null"/>, because ECIES does not sign.</value>
    public override string? SignatureAlgorithm => null;

    /// <summary>
    /// Gets or sets the size of the key, in bits. Setting a different size generates a new key on the NIST curve of that size, as
    /// <see cref="ECDsa"/> does.
    /// </summary>
    /// <value>The size of the key, in bits: 256, 384 or 521.</value>
    /// <exception cref="CryptographicException">Thrown when the size set is not 256, 384 or 521.</exception>
    public override int KeySize
    {
        get => KeySizeValue;
        set
        {
            if (value == KeySizeValue) return;

            base.KeySize = value;
            GenerateKey(value switch
            {
                256 => ECCurve.NamedCurves.nistP256,
                384 => ECCurve.NamedCurves.nistP384,
                _ => ECCurve.NamedCurves.nistP521
            });
        }
    }

    /// <summary>
    /// Creates a new instance of the <see cref="Ecies"/> class, with a new key on P-256.
    /// </summary>
    /// <returns>Returns a new <see cref="Ecies"/> instance.</returns>
    public static new Ecies Create() => Create(ECCurve.NamedCurves.nistP256);

    /// <summary>
    /// Creates a new instance of the <see cref="Ecies"/> class, with a new key on the specified curve.
    /// </summary>
    /// <param name="curve">The curve: P-256, P-384, P-521 or secp256k1, by name.</param>
    /// <returns>Returns a new <see cref="Ecies"/> instance.</returns>
    /// <exception cref="CryptographicException">Thrown when the curve is not supported.</exception>
    public static Ecies Create(ECCurve curve) => Create(curve, usePlatform: true);

    /// <summary>
    /// Creates a new instance of the <see cref="Ecies"/> class, with a new key on the specified curve, with the specified secp256k1
    /// implementation.
    /// </summary>
    /// <param name="curve">The curve.</param>
    /// <param name="usePlatform">Whether secp256k1 may use the platform's implementation.</param>
    /// <returns>Returns a new <see cref="Ecies"/> instance.</returns>
    /// <remarks>Why: the tests run every secp256k1 case through both implementations.</remarks>
    internal static Ecies Create(ECCurve curve, bool usePlatform) => Initialize(new Ecies(usePlatform), ecies => ecies.GenerateKey(curve));

    /// <summary>
    /// Creates a new instance of the <see cref="Ecies"/> class, holding the specified key.
    /// </summary>
    /// <param name="parameters">The key: a public key, to encrypt only, or a private key, to decrypt as well.</param>
    /// <returns>Returns a new <see cref="Ecies"/> instance.</returns>
    /// <exception cref="CryptographicException">Thrown when the curve is not supported or the key is not valid.</exception>
    public static Ecies Create(ECParameters parameters) => Create(parameters, usePlatform: true);

    /// <summary>
    /// Creates a new instance of the <see cref="Ecies"/> class, holding the specified key, with the specified secp256k1 implementation.
    /// </summary>
    /// <param name="parameters">The key.</param>
    /// <param name="usePlatform">Whether secp256k1 may use the platform's implementation.</param>
    /// <returns>Returns a new <see cref="Ecies"/> instance.</returns>
    /// <remarks>Why: the tests run every secp256k1 case through both implementations.</remarks>
    internal static Ecies Create(ECParameters parameters, bool usePlatform) =>
        Initialize(new Ecies(usePlatform), ecies => ecies.ImportParameters(parameters));

    /// <summary>
    /// Imports the specified key, replacing the current key.
    /// </summary>
    /// <param name="parameters">The key: a public key, to encrypt only, or a private key, to decrypt as well.</param>
    /// <exception cref="CryptographicException">
    /// Thrown when the curve is not one of P-256, P-384, P-521 or secp256k1 by name, the public point is not on the curve, or the key is
    /// otherwise not valid.
    /// </exception>
    public override void ImportParameters(ECParameters parameters)
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        parameters.Validate();

        ECCurve named = GetSupportedCurve(parameters.Curve, out string oid, out int length);
        parameters.Curve = named;

        if (parameters.Q.X is not null && oid != Secp256k1.CurveOid && !NistCurvePoint.IsOnCurve(parameters))
            throw new CryptographicException("The public key is not a point on its curve.");

        ECDiffieHellman replacement = CreateKeyAgreement(oid);

        try
        {
            replacement.ImportParameters(parameters);
        }
        catch (Exception exception) when (exception is not CryptographicException)
        {
            replacement.Dispose();

            // Why: macOS reports some invalid keys as ArgumentException or PlatformNotSupportedException.
            throw new CryptographicException("The key could not be imported.", exception);
        }
        catch
        {
            replacement.Dispose();
            throw;
        }

        SetKey(replacement, named, oid, length, parameters.D is not null);
    }

    /// <summary>
    /// Exports the key, with its named curve.
    /// </summary>
    /// <param name="includePrivateParameters">Whether to include the private key.</param>
    /// <returns>Returns the key parameters.</returns>
    /// <exception cref="CryptographicException">Thrown when <paramref name="includePrivateParameters"/> is <see langword="true"/> and only a
    /// public key is held.</exception>
    public override ECParameters ExportParameters(bool includePrivateParameters)
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        return key.ExportParameters(includePrivateParameters);
    }

    /// <summary>
    /// Exports the key, with the explicit parameters of its curve.
    /// </summary>
    /// <param name="includePrivateParameters">Whether to include the private key.</param>
    /// <returns>Returns the key parameters.</returns>
    /// <exception cref="CryptographicException">Thrown when <paramref name="includePrivateParameters"/> is <see langword="true"/> and only a
    /// public key is held.</exception>
    public override ECParameters ExportExplicitParameters(bool includePrivateParameters)
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
        return key.ExportExplicitParameters(includePrivateParameters);
    }

    /// <summary>
    /// Generates a new key on the specified curve, replacing the current key.
    /// </summary>
    /// <param name="curve">The curve: P-256, P-384, P-521 or secp256k1, by name.</param>
    /// <exception cref="CryptographicException">Thrown when the curve is not supported.</exception>
    public override void GenerateKey(ECCurve curve)
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);

        ECCurve named = GetSupportedCurve(curve, out string oid, out int length);
        ECDiffieHellman replacement = CreateKeyAgreement(oid);

        try
        {
            replacement.GenerateKey(named);
        }
        catch
        {
            replacement.Dispose();
            throw;
        }

        SetKey(replacement, named, oid, length, hasPrivate: true);
    }

    /// <summary>
    /// Releases the key.
    /// </summary>
    /// <param name="disposing">Whether the method is called from <see cref="IDisposable.Dispose"/>.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing && !isDisposed)
        {
            key?.Dispose();
            isDisposed = true;
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Gives the specified new instance its key, disposing of it if that fails.
    /// </summary>
    /// <param name="ecies">The new instance.</param>
    /// <param name="initialize">The action that generates or imports its key.</param>
    /// <returns>Returns the new instance.</returns>
    private static Ecies Initialize(Ecies ecies, Action<Ecies> initialize)
    {
        try
        {
            initialize(ecies);
            return ecies;
        }
        catch
        {
            ecies.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Gets the named curve for the specified curve, checking that it is supported.
    /// </summary>
    /// <param name="curve">The curve, named by OID or friendly name.</param>
    /// <param name="oid">When this method returns, contains the OID of the curve.</param>
    /// <param name="length">When this method returns, contains the length in bytes of a field element.</param>
    /// <returns>Returns the named curve.</returns>
    /// <exception cref="CryptographicException">Thrown when the curve is not one of P-256, P-384, P-521 or secp256k1 by name.</exception>
    private static ECCurve GetSupportedCurve(ECCurve curve, out string oid, out int length)
    {
        string? name = curve.IsNamed ? curve.Oid.Value ?? curve.Oid.FriendlyName : null;

        (ECCurve named, oid, length) = name switch
        {
            P256Oid or "nistP256" or "secp256r1" or "ECDSA_P256" or "ECDH_P256" => (ECCurve.NamedCurves.nistP256, P256Oid, 32),
            P384Oid or "nistP384" or "secp384r1" or "ECDSA_P384" or "ECDH_P384" => (ECCurve.NamedCurves.nistP384, P384Oid, 48),
            P521Oid or "nistP521" or "secp521r1" or "ECDSA_P521" or "ECDH_P521" => (ECCurve.NamedCurves.nistP521, P521Oid, 66),
            Secp256k1.CurveOid or "secp256k1" => (Secp256k1DiffieHellman.Curve, Secp256k1.CurveOid, 32),
            _ => throw new CryptographicException("ECIES supports only the named curves P-256, P-384, P-521 and secp256k1.")
        };

        return named;
    }

    /// <summary>
    /// Creates an <see cref="ECDiffieHellman"/> for the curve with the specified OID, without a key.
    /// </summary>
    /// <param name="oid">The OID of the curve.</param>
    /// <returns>Returns a new <see cref="ECDiffieHellman"/>.</returns>
    private ECDiffieHellman CreateKeyAgreement(string oid) =>
        oid == Secp256k1.CurveOid ? new Secp256k1DiffieHellman(usePlatform) : ECDiffieHellman.Create();

    /// <summary>
    /// Replaces the key held.
    /// </summary>
    /// <param name="replacement">The new key, which the current instance takes ownership of.</param>
    /// <param name="named">Its named curve.</param>
    /// <param name="oid">The OID of its curve.</param>
    /// <param name="length">The length in bytes of a field element of its curve.</param>
    /// <param name="hasPrivate">Whether it includes a private key.</param>
    private void SetKey(ECDiffieHellman replacement, ECCurve named, string oid, int length, bool hasPrivate)
    {
        key?.Dispose();
        key = replacement;
        curve = named;
        curveOid = oid;
        fieldLength = length;
        hasPrivateKey = hasPrivate;
        KeySizeValue = oid == P521Oid ? 521 : length * 8;
    }

    /// <summary>
    /// Checks that the specified variant is not <see langword="null"/>, that the current instance is not disposed, and that the variant
    /// supports the key's curve.
    /// </summary>
    /// <param name="scheme">The ECIES variant.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scheme"/> is <see langword="null"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the current instance has been disposed.</exception>
    /// <exception cref="CryptographicException">
    /// Thrown when the variant is Apple's and the curve is secp256k1, which Apple does not support, or the variant is go-ethereum's and the
    /// curve is not secp256k1, the only curve go-ethereum's ECIES can use.
    /// </exception>
    private void RequireSupported(EciesScheme scheme)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        ObjectDisposedException.ThrowIf(isDisposed, this);

        scheme.Kind.RequireCurve(curveOid);
    }

    /// <summary>
    /// Left-pads the specified raw shared secret with zeros to the field length, which SEC 1 v2 §2.3.5 requires, zeroing the original if a
    /// copy is made.
    /// </summary>
    /// <param name="sharedSecret">The raw shared secret.</param>
    /// <returns>Returns the shared secret, the field length long.</returns>
    private byte[] PadSharedSecret(byte[] sharedSecret)
    {
        if (sharedSecret.Length == fieldLength) return sharedSecret;

        byte[] padded = new byte[fieldLength];
        sharedSecret.CopyTo(padded, fieldLength - sharedSecret.Length);
        CryptographicOperations.ZeroMemory(sharedSecret);
        return padded;
    }
}
