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
using System.Collections.Generic;
using System.Numerics;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Provides the ranges of leaves whose RFC 9162 hashes make up a Merkle tree's roots and proofs, worked out from sizes and indexes alone.
/// </summary>
/// <remarks>
/// <para>
/// Why: every root and proof is a list of RFC 9162 subtree hashes, MTH(D[start:start + length]), and which ranges they cover depends only on
/// the sizes and indexes involved, never on the hashes. Working the ranges out first lets an in-memory tree read them from its nodes, and a
/// stored tree fetch every hash it needs in one call, through the same code.
/// </para>
/// <para>
/// Every range that RFC 9162 splits a tree into begins at a multiple of its largest power of two, so its hash is the perfect subtrees of its
/// length's set bits, largest first, folded from the smallest: see <see cref="GetPerfectSubtrees"/>.
/// </para>
/// </remarks>
internal static class MerkleTreeRanges
{
    /// <summary>
    /// Gets the largest power of two that is less than the specified number.
    /// </summary>
    /// <param name="number">The number, which must be at least two.</param>
    /// <returns>Returns the largest power of two that is less than the specified number; RFC 9162 calls it k.</returns>
    public static long GetSplit(long number) => 1L << BitOperations.Log2((ulong)(number - 1));

    /// <summary>
    /// Gets the perfect subtrees whose hashes, folded from the last, give the hash of the specified range.
    /// </summary>
    /// <param name="range">The range, which must be one that RFC 9162's definitions split a tree into, such as a whole tree from leaf zero.</param>
    /// <returns>Returns the perfect subtrees of the range, one for each set bit of its length, largest first.</returns>
    public static IEnumerable<MerkleSubtree> GetPerfectSubtrees(MerkleTreeRange range)
    {
        long start = range.Start;
        long remaining = range.Length;

        while (remaining is not 0)
        {
            long size = 1L << BitOperations.Log2((ulong)remaining);

            yield return MerkleSubtree.FromValid(start, size);
            start += size;
            remaining -= size;
        }
    }

    /// <summary>
    /// Gets the ranges of RFC 9162's PATH(index, D[count]).
    /// </summary>
    /// <param name="index">The zero-based index of the leaf, which must be less than <paramref name="count"/>.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <returns>Returns the ranges of the inclusion path, ordered from the leaf towards the root.</returns>
    /// <remarks>
    /// Why: RFC 9162 defines the path recursively, appending a sibling after each recursive call. This walks from the root down instead,
    /// collecting the same siblings in the opposite order, and reverses them.
    /// </remarks>
    public static List<MerkleTreeRange> GetInclusionRanges(long index, long count)
    {
        List<MerkleTreeRange> ranges = [];
        long start = 0;
        long length = count;

        while (length > 1)
        {
            long split = GetSplit(length);

            if (index < split)
            {
                ranges.Add(new MerkleTreeRange(start + split, length - split));
                length = split;
            }
            else
            {
                ranges.Add(new MerkleTreeRange(start, split));
                start += split;
                index -= split;
                length -= split;
            }
        }

        ranges.Reverse();
        return ranges;
    }

    /// <summary>
    /// Gets the ranges of RFC 9162's PROOF(fromCount, D[toCount]), which is SUBPROOF(fromCount, D[toCount], true).
    /// </summary>
    /// <param name="fromCount">The number of leaves in the earlier tree, which must be between one and <paramref name="toCount"/>, exclusive.</param>
    /// <param name="toCount">The number of leaves in the later tree.</param>
    /// <returns>Returns the ranges of the consistency path.</returns>
    /// <remarks>
    /// Why: as for <see cref="GetInclusionRanges"/>, this walks from the root down and reverses. The earlier tree's own range is added last,
    /// so that it comes first, only once the walk has left the earlier tree's right edge, which is when SUBPROOF's flag becomes false.
    /// </remarks>
    public static List<MerkleTreeRange> GetConsistencyRanges(long fromCount, long toCount)
    {
        List<MerkleTreeRange> ranges = [];
        long start = 0;
        long earlier = fromCount;
        long length = toCount;
        bool isWholeEarlierTree = true;

        while (earlier != length)
        {
            long split = GetSplit(length);

            if (earlier <= split)
            {
                ranges.Add(new MerkleTreeRange(start + split, length - split));
                length = split;
            }
            else
            {
                ranges.Add(new MerkleTreeRange(start, split));
                start += split;
                earlier -= split;
                length -= split;
                isWholeEarlierTree = false;
            }
        }

        if (!isWholeEarlierTree) ranges.Add(new MerkleTreeRange(start, length));

        ranges.Reverse();
        return ranges;
    }

    /// <summary>
    /// Sorts and checks the indexes of the leaves to show in a multi-inclusion proof.
    /// </summary>
    /// <param name="indexes">The zero-based indexes of the leaves, in any order.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <returns>Returns the indexes in ascending order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="indexes"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no indexes, or an index appears more than once.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an index is negative, or not less than <paramref name="count"/>.</exception>
    public static long[] SortIndexes(IEnumerable<long> indexes, long count)
    {
        long[] result = [.. RequireNotNull(indexes)];

        Require(result.Length > 0, "There must be at least one index.", nameof(indexes));
        Array.Sort(result);

        for (int position = 0; position < result.Length; position++)
        {
            if (result[position] < 0 || result[position] >= count)
                throw new ArgumentOutOfRangeException(nameof(indexes), result[position], "Every index must be between zero and one less than the count.");

            Require(position is 0 || result[position] != result[position - 1], "Every index must appear only once.", nameof(indexes));
        }

        return result;
    }

    /// <summary>
    /// Gets the ranges of a multi-inclusion proof: every largest range of the tree that holds none of the specified leaves.
    /// </summary>
    /// <param name="indexes">The zero-based indexes of the shown leaves, strictly ascending and each less than <paramref name="count"/>.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <returns>Returns the ranges, from left to right.</returns>
    public static List<MerkleTreeRange> GetMultiInclusionRanges(IReadOnlyList<long> indexes, long count)
    {
        List<MerkleTreeRange> ranges = [];
        int next = 0;

        CollectHiddenRanges(indexes, ref next, 0, count, ranges);
        return ranges;
    }

    /// <summary>
    /// Collects, from left to right, every largest range within the specified range that holds none of the shown leaves.
    /// </summary>
    /// <param name="indexes">The zero-based indexes of the shown leaves, strictly ascending.</param>
    /// <param name="next">The position in <paramref name="indexes"/> of the first shown leaf not yet passed.</param>
    /// <param name="start">The zero-based index of the range's first leaf.</param>
    /// <param name="length">The number of leaves in the range.</param>
    /// <param name="ranges">The list that receives the ranges.</param>
    /// <remarks>
    /// Why: the ranges follow RFC 9162's own splits, so every one is a subtree whose hash the RFC defines, and the recursion is only as deep
    /// as the tree, at most 63 levels.
    /// </remarks>
    private static void CollectHiddenRanges(IReadOnlyList<long> indexes, ref int next, long start, long length, List<MerkleTreeRange> ranges)
    {
        bool holdsShownLeaf = next < indexes.Count && indexes[next] < start + length;

        if (!holdsShownLeaf)
        {
            ranges.Add(new MerkleTreeRange(start, length));
            return;
        }

        if (length is 1)
        {
            next++;
            return;
        }

        long split = GetSplit(length);
        CollectHiddenRanges(indexes, ref next, start, split, ranges);
        CollectHiddenRanges(indexes, ref next, start + split, length - split, ranges);
    }
}
