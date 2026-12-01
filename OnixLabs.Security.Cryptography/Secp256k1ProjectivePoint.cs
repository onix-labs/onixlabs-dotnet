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

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents a point on the secp256k1 curve y^2 = x^3 + 7 (SEC 2 v2 §2.4.1), in homogeneous projective coordinates (X : Y : Z), which
/// represent the affine point (X / Z, Y / Z). The point at infinity is (0 : 1 : 0).
/// </summary>
/// <remarks>
/// <para>
/// Why: <see cref="Secp256k1Point"/> branches on its values, which is safe for verifying signatures but not for key agreement, where the
/// scalar is a private key. This type uses the complete addition and doubling formulas for curves with a = 0 of Renes, Costello and Batina,
/// "Complete addition formulas for prime order elliptic curves" (EUROCRYPT 2016), algorithms 7 and 9. They give the right answer for every
/// pair of points, including equal points, inverse points and the point at infinity, so no operation has a special case to branch on.
/// </para>
/// <para>
/// <see cref="Multiply"/> doubles and adds for every bit of the scalar and keeps the sum under a mask, so it takes the same steps whatever
/// the scalar. Only <see cref="TryGetAffine"/> branches, on whether the result is the point at infinity, which is not secret.
/// </para>
/// </remarks>
internal readonly struct Secp256k1ProjectivePoint
{
    /// <summary>
    /// The point at infinity, the identity of the group.
    /// </summary>
    public static readonly Secp256k1ProjectivePoint Infinity = new
    (
        Secp256k1FieldElement.Zero,
        Secp256k1FieldElement.One,
        Secp256k1FieldElement.Zero
    );

    /// <summary>
    /// The base point G, from SEC 2 v2 §2.4.1.
    /// </summary>
    public static readonly Secp256k1ProjectivePoint Generator = FromAffine
    (
        Secp256k1Point.FromHex("79BE667EF9DCBBAC55A06295CE870B07029BFCDB2DCE28D959F2815B16F81798"),
        Secp256k1Point.FromHex("483ADA7726A3C4655DA4FBFC0E1108A8FD17B448A68554199C47D08FFB10D4B8")
    );

    /// <summary>
    /// The constant 3 · b = 21, which the complete formulas use.
    /// </summary>
    private static readonly Secp256k1FieldElement ThreeB =
        Secp256k1Point.FromHex("0000000000000000000000000000000000000000000000000000000000000015");

    /// <summary>
    /// The projective X coordinate.
    /// </summary>
    private readonly Secp256k1FieldElement x;

    /// <summary>
    /// The projective Y coordinate.
    /// </summary>
    private readonly Secp256k1FieldElement y;

    /// <summary>
    /// The projective Z coordinate, which is zero for the point at infinity.
    /// </summary>
    private readonly Secp256k1FieldElement z;

    /// <summary>
    /// Initializes a new instance of the <see cref="Secp256k1ProjectivePoint"/> struct.
    /// </summary>
    /// <param name="x">The projective X coordinate.</param>
    /// <param name="y">The projective Y coordinate.</param>
    /// <param name="z">The projective Z coordinate.</param>
    private Secp256k1ProjectivePoint(Secp256k1FieldElement x, Secp256k1FieldElement y, Secp256k1FieldElement z)
    {
        this.x = x;
        this.y = y;
        this.z = z;
    }

    /// <summary>
    /// Creates a point from affine coordinates, which the caller must already have checked lie on the curve.
    /// </summary>
    /// <param name="affineX">The affine x-coordinate.</param>
    /// <param name="affineY">The affine y-coordinate.</param>
    /// <returns>Returns the point (x : y : 1).</returns>
    public static Secp256k1ProjectivePoint FromAffine(in Secp256k1FieldElement affineX, in Secp256k1FieldElement affineY) =>
        new(affineX, affineY, Secp256k1FieldElement.One);

    /// <summary>
    /// Computes the specified multiple of the specified point, in constant time.
    /// </summary>
    /// <param name="scalar">The scalar, as 32 big-endian bytes.</param>
    /// <param name="point">The point to multiply.</param>
    /// <returns>Returns the point multiplied by the scalar.</returns>
    public static Secp256k1ProjectivePoint Multiply(ReadOnlySpan<byte> scalar, in Secp256k1ProjectivePoint point)
    {
        Secp256k1ProjectivePoint result = Infinity;

        for (int index = 0; index < 256; index++)
        {
            ulong bit = (ulong)((scalar[index >> 3] >> (7 - (index & 7))) & 1);

            result = Double(result);
            Secp256k1ProjectivePoint sum = Add(result, point);
            result = ConditionalSelect(result, sum, bit);
        }

        return result;
    }

    /// <summary>
    /// Computes the sum of the specified points, with the complete formulas of algorithm 7.
    /// </summary>
    /// <param name="left">The first point.</param>
    /// <param name="right">The second point.</param>
    /// <returns>Returns the sum of the specified points.</returns>
    public static Secp256k1ProjectivePoint Add(in Secp256k1ProjectivePoint left, in Secp256k1ProjectivePoint right)
    {
        Secp256k1FieldElement t0 = left.x * right.x;
        Secp256k1FieldElement t1 = left.y * right.y;
        Secp256k1FieldElement t2 = left.z * right.z;
        Secp256k1FieldElement t3 = (left.x + left.y) * (right.x + right.y);
        Secp256k1FieldElement t4 = t0 + t1;
        t3 -= t4;
        t4 = (left.y + left.z) * (right.y + right.z);
        Secp256k1FieldElement x3 = t1 + t2;
        t4 -= x3;
        x3 = (left.x + left.z) * (right.x + right.z);
        Secp256k1FieldElement y3 = t0 + t2;
        y3 = x3 - y3;
        x3 = t0 + t0;
        t0 = x3 + t0;
        t2 = ThreeB * t2;
        Secp256k1FieldElement z3 = t1 + t2;
        t1 -= t2;
        y3 = ThreeB * y3;
        x3 = t4 * y3;
        t2 = t3 * t1;
        x3 = t2 - x3;
        y3 *= t0;
        t1 *= z3;
        y3 = t1 + y3;
        t0 *= t3;
        z3 *= t4;
        z3 += t0;

        return new Secp256k1ProjectivePoint(x3, y3, z3);
    }

    /// <summary>
    /// Computes twice the specified point, with the complete formulas of algorithm 9.
    /// </summary>
    /// <param name="point">The point to double.</param>
    /// <returns>Returns twice the specified point.</returns>
    public static Secp256k1ProjectivePoint Double(in Secp256k1ProjectivePoint point)
    {
        Secp256k1FieldElement t0 = Secp256k1FieldElement.Square(point.y);
        Secp256k1FieldElement z3 = t0 + t0;
        z3 += z3;
        z3 += z3;
        Secp256k1FieldElement t1 = point.y * point.z;
        Secp256k1FieldElement t2 = Secp256k1FieldElement.Square(point.z);
        t2 = ThreeB * t2;
        Secp256k1FieldElement x3 = t2 * z3;
        Secp256k1FieldElement y3 = t0 + t2;
        z3 = t1 * z3;
        t1 = t2 + t2;
        t2 = t1 + t2;
        t0 -= t2;
        y3 = t0 * y3;
        y3 = x3 + y3;
        t1 = point.x * point.y;
        x3 = t0 * t1;
        x3 += x3;

        return new Secp256k1ProjectivePoint(x3, y3, z3);
    }

    /// <summary>
    /// Selects one of two points, in constant time.
    /// </summary>
    /// <param name="whenZero">The point to return when <paramref name="bit"/> is zero.</param>
    /// <param name="whenOne">The point to return when <paramref name="bit"/> is one.</param>
    /// <param name="bit">The selector, which must be zero or one.</param>
    /// <returns>Returns <paramref name="whenOne"/> if <paramref name="bit"/> is one; otherwise, <paramref name="whenZero"/>.</returns>
    public static Secp256k1ProjectivePoint ConditionalSelect(
        in Secp256k1ProjectivePoint whenZero,
        in Secp256k1ProjectivePoint whenOne,
        ulong bit) => new(
        Secp256k1FieldElement.ConditionalSelect(whenZero.x, whenOne.x, bit),
        Secp256k1FieldElement.ConditionalSelect(whenZero.y, whenOne.y, bit),
        Secp256k1FieldElement.ConditionalSelect(whenZero.z, whenOne.z, bit));

    /// <summary>
    /// Attempts to get the affine coordinates of this point.
    /// </summary>
    /// <param name="affineX">When this method returns, contains the affine x-coordinate, if this point is not the point at infinity.</param>
    /// <param name="affineY">When this method returns, contains the affine y-coordinate, if this point is not the point at infinity.</param>
    /// <returns>Returns <see langword="true"/> if this point is not the point at infinity; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// The inverse of Z is computed by <see cref="Secp256k1FieldElement.Invert"/>, whose exponent is public, so it takes the same steps
    /// for every Z.
    /// </remarks>
    public bool TryGetAffine(out Secp256k1FieldElement affineX, out Secp256k1FieldElement affineY)
    {
        Secp256k1FieldElement inverse = Secp256k1FieldElement.Invert(z);
        affineX = x * inverse;
        affineY = y * inverse;

        return !z.IsZero;
    }
}
