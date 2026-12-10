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
using System.Linq;
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

public sealed partial class MerkleMultiInclusionProof
{
    /// <summary>
    /// Verifies that the specified leaves are included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaves">The leaf entries, as they were added to the tree, in the order of <see cref="LeafIndexes"/>.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithmFactory">The function that creates the hash algorithm that the tree uses; the instance is disposed after use.</param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaves are included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify(IEnumerable<Hash> leaves, Hash root, Func<HashAlgorithm> algorithmFactory) =>
        Verify(MerkleTreeHasher.FromFactory(algorithmFactory), RequireNotNull(leaves).ToArray(), root, GetEntry);

    /// <summary>
    /// Verifies that the specified leaves are included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaves">The leaf entries, as they were added to the tree, in the order of <see cref="LeafIndexes"/>.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The proof locks it while verifying, so it must not be used by code that does not also lock it.
    /// </param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaves are included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify(IEnumerable<Hash> leaves, Hash root, HashAlgorithm algorithm) =>
        Verify(MerkleTreeHasher.FromAlgorithm(algorithm), RequireNotNull(leaves).ToArray(), root, GetEntry);

    /// <summary>
    /// Verifies that the specified values are included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaves">The values, as they were added to the tree, in the order of <see cref="LeafIndexes"/>; their hashes are the leaf entries.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithmFactory">The function that creates the hash algorithm that the tree uses; the instance is disposed after use.</param>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <returns>Returns <see langword="true"/> if the proof shows that the values are included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify<T>(IEnumerable<T> leaves, Hash root, Func<HashAlgorithm> algorithmFactory) where T : IHashable =>
        Verify(MerkleTreeHasher.FromFactory(algorithmFactory), RequireNotNull(leaves).ToArray(), root, GetEntry);

    /// <summary>
    /// Verifies that the specified values are included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaves">The values, as they were added to the tree, in the order of <see cref="LeafIndexes"/>; their hashes are the leaf entries.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The proof locks it while verifying, so it must not be used by code that does not also lock it.
    /// </param>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <returns>Returns <see langword="true"/> if the proof shows that the values are included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify<T>(IEnumerable<T> leaves, Hash root, HashAlgorithm algorithm) where T : IHashable =>
        Verify(MerkleTreeHasher.FromAlgorithm(algorithm), RequireNotNull(leaves).ToArray(), root, GetEntry);

    /// <summary>
    /// Gets the leaf entry of a leaf that is already an entry.
    /// </summary>
    /// <param name="algorithm">The hash algorithm, which is not used.</param>
    /// <param name="leaf">The leaf entry.</param>
    /// <returns>Returns the specified leaf entry.</returns>
    private static Hash GetEntry(HashAlgorithm algorithm, Hash leaf) => leaf;

    /// <summary>
    /// Gets the leaf entry of a value, which is its hash.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <param name="leaf">The value.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>Returns the hash of the specified value.</returns>
    private static Hash GetEntry<T>(HashAlgorithm algorithm, T leaf) where T : IHashable => leaf.ComputeHash(algorithm);

    /// <summary>
    /// Verifies that the specified leaves are included in the tree with the specified root hash, with the specified hasher.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <param name="leaves">The leaves, in the order of <see cref="LeafIndexes"/>.</param>
    /// <param name="root">The root hash of the tree.</param>
    /// <param name="getEntry">The function that gets the leaf entry of a leaf, with the hash algorithm.</param>
    /// <typeparam name="TLeaf">The type of the leaves.</typeparam>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaves are included in the tree; otherwise, <see langword="false"/>.</returns>
    private bool Verify<TLeaf>(MerkleTreeHasher hasher, TLeaf[] leaves, Hash root, Func<HashAlgorithm, TLeaf, Hash> getEntry) =>
        hasher.Use((proof: this, leaves, root, getEntry), static (algorithm, state) =>
        {
            if (!state.proof.IsWellFormed(algorithm, state.leaves.Length, state.root)) return false;

            Hash[] entries = [.. state.leaves.Select(leaf => state.getEntry(algorithm, leaf))];
            Reconstruction reconstruction = new(state.proof, algorithm, entries);

            Hash? rebuilt = reconstruction.Rebuild(0, state.proof.TreeSize);
            return rebuilt is not null && reconstruction.IsComplete && rebuilt.Value == state.root;
        });

    /// <summary>
    /// Determines whether the proof's shape can verify, before any hashing.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that the tree uses.</param>
    /// <param name="leafCount">The number of leaves supplied.</param>
    /// <param name="root">The root hash of the tree.</param>
    /// <returns>
    /// Returns <see langword="true"/> if there is at least one index, one leaf per index, the indexes are strictly ascending and less than the
    /// tree size, and the root and every path hash are as long as the algorithm's hashes; otherwise, <see langword="false"/>.
    /// </returns>
    private bool IsWellFormed(HashAlgorithm algorithm, int leafCount, Hash root)
    {
        int hashLength = MerkleTreeHasher.GetHashLength(algorithm);

        if (leafIndexes.IsEmpty || leafIndexes.Length != leafCount || root.Length != hashLength) return false;

        for (int index = 0; index < leafIndexes.Length; index++)
        {
            long leafIndex = leafIndexes[index];
            if (leafIndex < 0 || leafIndex >= TreeSize || (index > 0 && leafIndex <= leafIndexes[index - 1])) return false;
        }

        foreach (Hash hash in path)
            if (hash.Length != hashLength) return false;

        return true;
    }

    /// <summary>
    /// Represents the rebuilding of a tree's root from the shown leaves and the proof's hashes.
    /// </summary>
    /// <param name="proof">The proof being verified.</param>
    /// <param name="algorithm">The hash algorithm that the tree uses.</param>
    /// <param name="entries">The leaf entries of the shown leaves, in the order of the proof's indexes.</param>
    private sealed class Reconstruction(MerkleMultiInclusionProof proof, HashAlgorithm algorithm, Hash[] entries)
    {
        /// <summary>
        /// The position in the proof's indexes of the first shown leaf not yet used.
        /// </summary>
        private int nextLeaf;

        /// <summary>
        /// The position in the proof's path of the first hash not yet used.
        /// </summary>
        private int nextHash;

        /// <summary>
        /// Gets a value indicating whether every shown leaf and every hash of the path have been used.
        /// </summary>
        /// <value><see langword="true"/> if every shown leaf and every path hash have been used; otherwise, <see langword="false"/>.</value>
        public bool IsComplete => nextLeaf == entries.Length && nextHash == proof.path.Length;

        /// <summary>
        /// Rebuilds the RFC 9162 hash of the specified range, by RFC 9162's own splits.
        /// </summary>
        /// <param name="start">The zero-based index of the range's first leaf.</param>
        /// <param name="length">The number of leaves in the range, which is at least one.</param>
        /// <returns>Returns the hash of the range, or <see langword="null"/> if the path ran out of hashes.</returns>
        /// <remarks>
        /// Why: a range that holds no shown leaf takes the next path hash, a shown leaf is hashed as a leaf, and any other range is split, so
        /// the path's hashes are used in exactly the order in which they were made, and the recursion is only as deep as the tree.
        /// </remarks>
        public Hash? Rebuild(long start, long length)
        {
            bool holdsShownLeaf = nextLeaf < entries.Length && proof.leafIndexes[nextLeaf] < start + length;

            if (!holdsShownLeaf) return nextHash < proof.path.Length ? proof.path[nextHash++] : null;
            if (length is 1) return MerkleTreeHasher.HashLeaf(algorithm, entries[nextLeaf++]);

            long split = MerkleTreeRanges.GetSplit(length);

            if (Rebuild(start, split) is not { } left) return null;
            if (Rebuild(start + split, length - split) is not { } right) return null;

            return MerkleTreeHasher.HashNode(algorithm, left, right);
        }
    }
}
