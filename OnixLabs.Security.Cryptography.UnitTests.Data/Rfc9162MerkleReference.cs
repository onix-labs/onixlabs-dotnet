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

using System.Linq;

namespace OnixLabs.Security.Cryptography.UnitTests.Data;

/// <summary>
/// Provides RFC 9162's recursive definitions of a Merkle tree's root, inclusion path and consistency path, transcribed literally, as an
/// oracle for the library's RFC 9162 Merkle tree.
/// </summary>
/// <param name="hash">The hash function, such as <c>SHA256.HashData</c>.</param>
/// <remarks>
/// Each method follows the text of RFC 9162 §2.1.1, §2.1.3.1 and §2.1.4.1, recursing on copies of the leaf list. It is slow, and meant to be
/// easy to check against the RFC by eye. It uses only the supplied hash function, never <see cref="Hash"/>, the library's Merkle tree, or
/// its hash algorithm extensions.
/// </remarks>
public sealed class Rfc9162MerkleReference(Func<byte[], byte[]> hash)
{
    /// <summary>
    /// Computes MTH(D[n]), the Merkle Tree Hash of the specified leaves.
    /// </summary>
    /// <param name="leaves">The leaf entries, D[n].</param>
    /// <returns>Returns the Merkle Tree Hash.</returns>
    public byte[] Mth(byte[][] leaves)
    {
        // The hash of an empty list is the hash of an empty string: MTH({}) = HASH().
        if (leaves.Length == 0) return hash([]);

        // The hash of a list with one entry: MTH({d(0)}) = HASH(0x00 || d(0)).
        if (leaves.Length == 1) return hash([0x00, .. leaves[0]]);

        // For n > 1, let k be the largest power of two smaller than n. MTH(D[n]) = HASH(0x01 || MTH(D[0:k]) || MTH(D[k:n])).
        int k = Split(leaves.Length);
        return hash([0x01, .. Mth(leaves[..k]), .. Mth(leaves[k..])]);
    }

    /// <summary>
    /// Computes PATH(m, D[n]), the inclusion path of leaf m.
    /// </summary>
    /// <param name="m">The zero-based index of the leaf.</param>
    /// <param name="leaves">The leaf entries, D[n].</param>
    /// <returns>Returns the inclusion path.</returns>
    public byte[][] Path(int m, byte[][] leaves)
    {
        // The path for the single leaf in a tree with a one-element input list D[1] = {d(0)} is empty: PATH(0, {d(0)}) = {}.
        if (leaves.Length == 1) return [];

        int k = Split(leaves.Length);

        // If m < k: PATH(m, D[n]) = PATH(m, D[0:k]) : MTH(D[k:n]).
        // If m >= k: PATH(m, D[n]) = PATH(m - k, D[k:n]) : MTH(D[0:k]).
        return m < k
            ? [.. Path(m, leaves[..k]), Mth(leaves[k..])]
            : [.. Path(m - k, leaves[k..]), Mth(leaves[..k])];
    }

    /// <summary>
    /// Computes PROOF(m, D[n]) = SUBPROOF(m, D[n], true), the consistency path from the first m leaves to all n.
    /// </summary>
    /// <param name="m">The number of leaves in the earlier tree, where 0 &lt; m &lt; n.</param>
    /// <param name="leaves">The leaf entries, D[n].</param>
    /// <returns>Returns the consistency path.</returns>
    public byte[][] Proof(int m, byte[][] leaves) => SubProof(m, leaves, true);

    /// <summary>
    /// Computes the library's multi-inclusion proof for the specified leaves: the Merkle Tree Hash of every largest subtree, by RFC 9162's
    /// splits, that holds none of the shown leaves, from left to right.
    /// </summary>
    /// <param name="shown">The zero-based indexes of the shown leaves.</param>
    /// <param name="leaves">The leaf entries, D[n].</param>
    /// <returns>Returns the multi-inclusion proof's hashes.</returns>
    /// <remarks>
    /// This is not in RFC 9162; it transcribes the library's own definition in the same recursive style, on copies of the leaf list.
    /// </remarks>
    public byte[][] MultiProof(ISet<int> shown, byte[][] leaves) => MultiProof(shown, 0, leaves);

    /// <summary>
    /// Gets k, the largest power of two smaller than the specified number.
    /// </summary>
    /// <param name="n">The number, which is greater than one.</param>
    /// <returns>Returns the largest power of two smaller than the specified number.</returns>
    private static int Split(int n)
    {
        int k = 1;
        while (k * 2 < n) k *= 2;
        return k;
    }

    /// <summary>
    /// Computes the multi-inclusion proof of the subtree of the specified leaves, which begin at the specified index of the whole tree.
    /// </summary>
    /// <param name="shown">The zero-based indexes, in the whole tree, of the shown leaves.</param>
    /// <param name="offset">The index, in the whole tree, of the first of <paramref name="leaves"/>.</param>
    /// <param name="leaves">The leaf entries of the subtree.</param>
    /// <returns>Returns the proof's hashes for the subtree.</returns>
    private byte[][] MultiProof(ISet<int> shown, int offset, byte[][] leaves)
    {
        // A subtree that holds no shown leaf is hidden whole: its hash is part of the proof.
        if (!Enumerable.Range(offset, leaves.Length).Any(shown.Contains)) return [Mth(leaves)];

        // A shown leaf needs no hash: the verifier hashes it.
        if (leaves.Length == 1) return [];

        // Otherwise, split as MTH does, and take the left subtree's hashes, then the right's.
        int k = Split(leaves.Length);
        return [.. MultiProof(shown, offset, leaves[..k]), .. MultiProof(shown, offset + k, leaves[k..])];
    }

    /// <summary>
    /// Computes SUBPROOF(m, D[n], b).
    /// </summary>
    /// <param name="m">The number of leaves in the earlier tree.</param>
    /// <param name="leaves">The leaf entries, D[n].</param>
    /// <param name="b">Whether the subtree is the whole of a tree that the earlier tree's root is known for.</param>
    /// <returns>Returns the subproof.</returns>
    private byte[][] SubProof(int m, byte[][] leaves, bool b)
    {
        // If m = n, and b is true, SUBPROOF(m, D[m], true) = {}; if b is false, SUBPROOF(m, D[m], false) = {MTH(D[m])}.
        if (m == leaves.Length) return b ? [] : [Mth(leaves)];

        int k = Split(leaves.Length);

        // If m <= k: SUBPROOF(m, D[n], b) = SUBPROOF(m, D[0:k], b) : MTH(D[k:n]).
        // If m > k: SUBPROOF(m, D[n], b) = SUBPROOF(m - k, D[k:n], false) : MTH(D[0:k]).
        return m <= k
            ? [.. SubProof(m, leaves[..k], b), Mth(leaves[k..])]
            : [.. SubProof(m - k, leaves[k..], false), Mth(leaves[..k])];
    }
}
