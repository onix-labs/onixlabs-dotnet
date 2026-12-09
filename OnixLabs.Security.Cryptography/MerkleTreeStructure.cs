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
using System.Collections.Immutable;
using System.Numerics;
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents the immutable structure of an RFC 9162 Merkle tree, shared by the generic and non-generic Merkle tree types.
/// </summary>
/// <remarks>
/// Why: the tree is kept as its perfect subtrees, largest first, one for each set bit of the number of leaves (11 leaves are kept as subtrees
/// of 8, 2 and 1). Adding a leaf appends a subtree of one leaf and merges equal-sized subtrees at the end, like carrying in binary addition,
/// so it reuses every existing node and computes about log n new hashes. Every subtree that RFC 9162's definitions split a range into is
/// either one of these perfect subtrees, or one found inside them, so any earlier root or proof is computed from stored hashes.
/// </remarks>
internal sealed class MerkleTreeStructure
{
    /// <summary>
    /// The source of the hash algorithm that the tree uses.
    /// </summary>
    private readonly MerkleTreeHasher hasher;

    /// <summary>
    /// The perfect subtrees of the tree, largest first.
    /// </summary>
    private readonly ImmutableArray<MerkleTreeNode> subtrees;

    /// <summary>
    /// Initializes a new instance of the <see cref="MerkleTreeStructure"/> class.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <param name="subtrees">The perfect subtrees of the tree, largest first.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <param name="hash">The RFC 9162 root hash of the tree.</param>
    private MerkleTreeStructure(MerkleTreeHasher hasher, ImmutableArray<MerkleTreeNode> subtrees, int count, Hash hash)
    {
        this.hasher = hasher;
        this.subtrees = subtrees;
        Count = count;
        Hash = hash;
    }

    /// <summary>
    /// Gets the number of leaves in the tree.
    /// </summary>
    /// <value>The number of leaves in the tree.</value>
    public int Count { get; }

    /// <summary>
    /// Gets the RFC 9162 root hash of the tree.
    /// </summary>
    /// <value>The RFC 9162 root hash of the tree, which is the hash of no bytes when the tree is empty.</value>
    public Hash Hash { get; }

    /// <summary>
    /// Creates a tree from the specified items.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <param name="items">The items from which to create the leaves, in order.</param>
    /// <param name="createLeaf">The function that creates a leaf from an item, with the hash algorithm.</param>
    /// <typeparam name="TItem">The type of the items.</typeparam>
    /// <returns>Returns a new tree containing a leaf for each of the specified items.</returns>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTreeStructure Create<TItem>(MerkleTreeHasher hasher, IEnumerable<TItem> items, Func<HashAlgorithm, TItem, MerkleTreeLeaf> createLeaf)
    {
        TItem[] array = [.. items];
        return hasher.Use((hasher, array, createLeaf), static (algorithm, state) => Append(state.hasher, [], 0, algorithm, state.array, state.createLeaf));
    }

    /// <summary>
    /// Creates a new tree that contains the leaves of the current tree, followed by a leaf for each of the specified items.
    /// </summary>
    /// <param name="items">The items from which to create the new leaves, in order.</param>
    /// <param name="createLeaf">The function that creates a leaf from an item, with the hash algorithm.</param>
    /// <typeparam name="TItem">The type of the items.</typeparam>
    /// <returns>Returns a new tree that contains the leaves of the current tree, followed by a leaf for each of the specified items.</returns>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="int.MaxValue"/> leaves.</exception>
    public MerkleTreeStructure AddRange<TItem>(IEnumerable<TItem> items, Func<HashAlgorithm, TItem, MerkleTreeLeaf> createLeaf)
    {
        TItem[] array = [.. items];

        if (array.Length is 0) return this;

        return hasher.Use((tree: this, array, createLeaf), static (algorithm, state) =>
            Append(state.tree.hasher, state.tree.subtrees, state.tree.Count, algorithm, state.array, state.createLeaf));
    }

    /// <summary>
    /// Gets the leaves of the tree, in order.
    /// </summary>
    /// <returns>Returns the leaves of the tree, in order.</returns>
    public IEnumerable<MerkleTreeLeaf> GetLeaves()
    {
        Stack<MerkleTreeNode> pending = new();

        foreach (MerkleTreeNode subtree in subtrees)
        {
            pending.Push(subtree);

            while (pending.TryPop(out MerkleTreeNode? node))
            {
                if (node is MerkleTreeBranch branch)
                {
                    pending.Push(branch.Right);
                    pending.Push(branch.Left);
                }
                else
                {
                    yield return (MerkleTreeLeaf)node;
                }
            }
        }
    }

    /// <summary>
    /// Gets the RFC 9162 root hash of the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <returns>Returns the RFC 9162 root hash of the tree formed by the first <paramref name="count"/> leaves.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count"/> is negative or greater than <see cref="Count"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public Hash GetHash(int count)
    {
        RequireWithinRangeInclusive(count, 0, Count, "The count must be between zero and the number of leaves in the tree.");

        if (count == Count) return Hash;

        return hasher.Use((tree: this, count), static (algorithm, state) =>
            state.count is 0 ? MerkleTreeHasher.HashEmpty(algorithm) : state.tree.GetSubtreeHash(algorithm, 0, state.count));
    }

    /// <summary>
    /// Gets the RFC 9162 inclusion path of the leaf at the specified index, in the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="index">The zero-based index of the leaf.</param>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <returns>Returns the RFC 9162 inclusion path, PATH(index, D[count]), ordered from the leaf towards the root.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="count"/> is not between one and <see cref="Count"/>, or <paramref name="index"/> is not less than it.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public ImmutableArray<Hash> GetInclusionPath(int index, int count)
    {
        RequireWithinRangeInclusive(count, 1, Count, "The count must be between one and the number of leaves in the tree.");
        RequireWithinRangeInclusive(index, 0, count - 1, "The index must be between zero and one less than the count.");

        return hasher.Use((tree: this, index, count), static (algorithm, state) => state.tree.ComputeInclusionPath(algorithm, state.index, state.count));
    }

    /// <summary>
    /// Gets the RFC 9162 consistency path between the trees formed by the first <paramref name="fromCount"/> and <paramref name="toCount"/> leaves.
    /// </summary>
    /// <param name="fromCount">The number of leaves, from the first, that form the earlier tree.</param>
    /// <param name="toCount">The number of leaves, from the first, that form the later tree.</param>
    /// <returns>
    /// Returns the RFC 9162 consistency path, PROOF(fromCount, D[toCount]), or an empty path when <paramref name="fromCount"/> is zero or equal
    /// to <paramref name="toCount"/>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="toCount"/> is negative or greater than <see cref="Count"/>, or <paramref name="fromCount"/> is negative or
    /// greater than <paramref name="toCount"/>.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public ImmutableArray<Hash> GetConsistencyPath(int fromCount, int toCount)
    {
        RequireWithinRangeInclusive(toCount, 0, Count, "The later count must be between zero and the number of leaves in the tree.");
        RequireWithinRangeInclusive(fromCount, 0, toCount, "The earlier count must be between zero and the later count.");

        if (fromCount == 0 || fromCount == toCount) return [];

        return hasher.Use((tree: this, fromCount, toCount), static (algorithm, state) =>
            state.tree.ComputeConsistencyPath(algorithm, state.fromCount, state.toCount));
    }

    /// <summary>
    /// Gets the largest power of two that is less than the specified number.
    /// </summary>
    /// <param name="number">The number, which must be at least two.</param>
    /// <returns>Returns the largest power of two that is less than the specified number; RFC 9162 calls it k.</returns>
    private static int GetSplit(int number) => 1 << BitOperations.Log2((uint)(number - 1));

    /// <summary>
    /// Creates a tree from existing subtrees and the leaves created from the specified items.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <param name="subtrees">The perfect subtrees of the existing tree, largest first.</param>
    /// <param name="count">The number of leaves in the existing tree.</param>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="items">The items from which to create the new leaves, in order.</param>
    /// <param name="createLeaf">The function that creates a leaf from an item, with the hash algorithm.</param>
    /// <typeparam name="TItem">The type of the items.</typeparam>
    /// <returns>Returns a new tree that contains the existing leaves, followed by a leaf for each of the specified items.</returns>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="int.MaxValue"/> leaves.</exception>
    private static MerkleTreeStructure Append<TItem>(
        MerkleTreeHasher hasher,
        ImmutableArray<MerkleTreeNode> subtrees,
        int count,
        HashAlgorithm algorithm,
        TItem[] items,
        Func<HashAlgorithm, TItem, MerkleTreeLeaf> createLeaf)
    {
        int newCount = checked(count + items.Length);
        ImmutableArray<MerkleTreeNode>.Builder builder = ImmutableArray.CreateBuilder<MerkleTreeNode>(BitOperations.PopCount((uint)newCount) + 1);

        builder.AddRange(subtrees);

        foreach (TItem item in items)
        {
            builder.Add(createLeaf(algorithm, item));

            while (builder.Count >= 2 && builder[^1].Size == builder[^2].Size)
            {
                MerkleTreeNode left = builder[^2];
                MerkleTreeNode right = builder[^1];

                builder.RemoveRange(builder.Count - 2, 2);
                builder.Add(new MerkleTreeBranch(MerkleTreeHasher.HashNode(algorithm, left.Hash, right.Hash), left, right));
            }
        }

        ImmutableArray<MerkleTreeNode> result = builder.ToImmutable();
        return new MerkleTreeStructure(hasher, result, newCount, ComputeRootHash(algorithm, result));
    }

    /// <summary>
    /// Computes the RFC 9162 root hash of a tree from its perfect subtrees.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="subtrees">The perfect subtrees of the tree, largest first.</param>
    /// <returns>Returns the RFC 9162 root hash of the tree.</returns>
    /// <remarks>
    /// Why: RFC 9162 splits a tree at the largest power of two below its size, so the root of subtrees of 8, 2 and 1 leaves is
    /// HASH(8, HASH(2, 1)); folding from the smallest subtree reproduces that without recursion.
    /// </remarks>
    private static Hash ComputeRootHash(HashAlgorithm algorithm, ImmutableArray<MerkleTreeNode> subtrees)
    {
        if (subtrees.IsEmpty) return MerkleTreeHasher.HashEmpty(algorithm);

        Hash result = subtrees[^1].Hash;

        for (int index = subtrees.Length - 2; index >= 0; index--)
            result = MerkleTreeHasher.HashNode(algorithm, subtrees[index].Hash, result);

        return result;
    }

    /// <summary>
    /// Computes RFC 9162's MTH(D[start:start + length]), the hash of the subtree of the specified leaves.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="start">The zero-based index of the first leaf of the subtree.</param>
    /// <param name="length">The number of leaves in the subtree, which must be at least one.</param>
    /// <returns>Returns the RFC 9162 hash of the subtree.</returns>
    /// <remarks>
    /// Why: every range that RFC 9162 splits a tree into begins at a multiple of its own largest power of two, so a range whose length is a
    /// power of two is always a stored perfect subtree, and needs no hashing.
    /// </remarks>
    private Hash GetSubtreeHash(HashAlgorithm algorithm, int start, int length)
    {
        if (BitOperations.IsPow2(length)) return FindPerfectSubtree(start, length).Hash;

        int split = GetSplit(length);
        Hash left = FindPerfectSubtree(start, split).Hash;
        Hash right = GetSubtreeHash(algorithm, start + split, length - split);

        return MerkleTreeHasher.HashNode(algorithm, left, right);
    }

    /// <summary>
    /// Finds the stored perfect subtree that begins at the specified leaf and has the specified number of leaves.
    /// </summary>
    /// <param name="start">The zero-based index of the first leaf of the subtree, which must be a multiple of <paramref name="size"/>.</param>
    /// <param name="size">The number of leaves in the subtree, which must be a power of two.</param>
    /// <returns>Returns the stored perfect subtree that begins at the specified leaf and has the specified number of leaves.</returns>
    /// <remarks>
    /// Why: aligned power-of-two ranges either nest or do not overlap, so the subtree lies wholly inside one of the tree's perfect subtrees,
    /// and is reached from it by halving.
    /// </remarks>
    private MerkleTreeNode FindPerfectSubtree(int start, int size)
    {
        int offset = 0;

        foreach (MerkleTreeNode subtree in subtrees)
        {
            if (start < offset + subtree.Size) return Descend(subtree, offset, start, size);
            offset += subtree.Size;
        }

        throw new InvalidOperationException("The subtree lies outside the tree.");
    }

    /// <summary>
    /// Descends from the specified perfect subtree to the perfect subtree that begins at the specified leaf and has the specified number of leaves.
    /// </summary>
    /// <param name="node">The perfect subtree from which to descend.</param>
    /// <param name="offset">The zero-based index of the first leaf of <paramref name="node"/>.</param>
    /// <param name="start">The zero-based index of the first leaf of the subtree to find.</param>
    /// <param name="size">The number of leaves in the subtree to find.</param>
    /// <returns>Returns the perfect subtree that begins at the specified leaf and has the specified number of leaves.</returns>
    private static MerkleTreeNode Descend(MerkleTreeNode node, int offset, int start, int size)
    {
        while (node.Size > size)
        {
            MerkleTreeBranch branch = (MerkleTreeBranch)node;
            int half = branch.Size / 2;

            if (start < offset + half)
            {
                node = branch.Left;
            }
            else
            {
                node = branch.Right;
                offset += half;
            }
        }

        return node;
    }

    /// <summary>
    /// Computes RFC 9162's PATH(index, D[count]).
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="index">The zero-based index of the leaf.</param>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <returns>Returns the inclusion path, ordered from the leaf towards the root.</returns>
    /// <remarks>
    /// Why: RFC 9162 defines the path recursively, appending a sibling after each recursive call. This walks from the root down instead,
    /// collecting the same siblings in the opposite order, and reverses them.
    /// </remarks>
    private ImmutableArray<Hash> ComputeInclusionPath(HashAlgorithm algorithm, int index, int count)
    {
        ImmutableArray<Hash>.Builder path = ImmutableArray.CreateBuilder<Hash>();
        int start = 0;
        int length = count;

        while (length > 1)
        {
            int split = GetSplit(length);

            if (index < split)
            {
                path.Add(GetSubtreeHash(algorithm, start + split, length - split));
                length = split;
            }
            else
            {
                path.Add(GetSubtreeHash(algorithm, start, split));
                start += split;
                index -= split;
                length -= split;
            }
        }

        path.Reverse();
        return path.DrainToImmutable();
    }

    /// <summary>
    /// Computes RFC 9162's PROOF(fromCount, D[toCount]), which is SUBPROOF(fromCount, D[toCount], true).
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="fromCount">The number of leaves in the earlier tree, which must be between one and <paramref name="toCount"/>, exclusive.</param>
    /// <param name="toCount">The number of leaves in the later tree.</param>
    /// <returns>Returns the consistency path.</returns>
    /// <remarks>
    /// Why: as for <see cref="ComputeInclusionPath"/>, this walks from the root down and reverses. The earlier tree's own hash is added last,
    /// so that it comes first, only once the walk has left the earlier tree's right edge, which is when SUBPROOF's flag becomes false.
    /// </remarks>
    private ImmutableArray<Hash> ComputeConsistencyPath(HashAlgorithm algorithm, int fromCount, int toCount)
    {
        ImmutableArray<Hash>.Builder path = ImmutableArray.CreateBuilder<Hash>();
        int start = 0;
        int earlier = fromCount;
        int length = toCount;
        bool isWholeEarlierTree = true;

        while (earlier != length)
        {
            int split = GetSplit(length);

            if (earlier <= split)
            {
                path.Add(GetSubtreeHash(algorithm, start + split, length - split));
                length = split;
            }
            else
            {
                path.Add(GetSubtreeHash(algorithm, start, split));
                start += split;
                earlier -= split;
                length -= split;
                isWholeEarlierTree = false;
            }
        }

        if (!isWholeEarlierTree) path.Add(GetSubtreeHash(algorithm, start, length));

        path.Reverse();
        return path.DrainToImmutable();
    }
}
