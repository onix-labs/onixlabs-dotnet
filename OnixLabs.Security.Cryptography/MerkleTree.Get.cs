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
using System.Linq;
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

public sealed partial class MerkleTree
{
    /// <summary>
    /// Gets the root hash of the tree formed by the first <paramref name="count"/> leaves of the current tree.
    /// </summary>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <returns>Returns the RFC 9162 root hash of the tree formed by the first <paramref name="count"/> leaves.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count"/> is negative or greater than <see cref="Count"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public Hash GetHash(int count) => structure.GetHash(count);

    /// <summary>
    /// Gets a proof that the leaf at the specified index is included in the current tree.
    /// </summary>
    /// <param name="index">The zero-based index of the leaf.</param>
    /// <returns>Returns an RFC 9162 inclusion proof for the leaf at the specified index, in the current tree.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is negative, or not less than <see cref="Count"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public MerkleInclusionProof GetInclusionProof(int index) => GetInclusionProof(index, Count);

    /// <summary>
    /// Gets a proof that the leaf at the specified index is included in the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="index">The zero-based index of the leaf.</param>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <returns>Returns an RFC 9162 inclusion proof for the leaf at the specified index, in the tree formed by the first <paramref name="count"/> leaves.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="count"/> is not between one and <see cref="Count"/>, or <paramref name="index"/> is negative or not less than it.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public MerkleInclusionProof GetInclusionProof(int index, int count) => new(index, count, structure.GetInclusionPath(index, count));

    /// <summary>
    /// Gets a proof that the current tree extends the tree formed by its first <paramref name="fromCount"/> leaves.
    /// </summary>
    /// <param name="fromCount">The number of leaves, from the first, that form the earlier tree.</param>
    /// <returns>Returns an RFC 9162 consistency proof from the tree formed by the first <paramref name="fromCount"/> leaves to the current tree.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fromCount"/> is negative or greater than <see cref="Count"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public MerkleConsistencyProof GetConsistencyProof(int fromCount) => GetConsistencyProof(fromCount, Count);

    /// <summary>
    /// Gets a proof that the tree formed by the first <paramref name="toCount"/> leaves extends the tree formed by the first
    /// <paramref name="fromCount"/> leaves.
    /// </summary>
    /// <param name="fromCount">The number of leaves, from the first, that form the earlier tree.</param>
    /// <param name="toCount">The number of leaves, from the first, that form the later tree.</param>
    /// <returns>Returns an RFC 9162 consistency proof between the two trees.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="toCount"/> is negative or greater than <see cref="Count"/>, or <paramref name="fromCount"/> is negative or
    /// greater than <paramref name="toCount"/>.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public MerkleConsistencyProof GetConsistencyProof(int fromCount, int toCount) =>
        new(fromCount, toCount, structure.GetConsistencyPath(fromCount, toCount));

    /// <summary>
    /// Gets a proof that the leaves at the specified indexes are included in the current tree.
    /// </summary>
    /// <param name="indexes">The zero-based indexes of the leaves to show, in any order.</param>
    /// <returns>Returns a multi-inclusion proof for the leaves at the specified indexes, which it holds in ascending order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="indexes"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no indexes, or an index appears more than once.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an index is negative, or not less than <see cref="Count"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public MerkleMultiInclusionProof GetMultiInclusionProof(IEnumerable<int> indexes) => GetMultiInclusionProof(indexes, Count);

    /// <summary>
    /// Gets a proof that the leaves at the specified indexes are included in the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="indexes">The zero-based indexes of the leaves to show, in any order.</param>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <returns>Returns a multi-inclusion proof for the leaves at the specified indexes, which it holds in ascending order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="indexes"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no indexes, or an index appears more than once.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="count"/> is not between one and <see cref="Count"/>, or an index is negative or not less than it.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public MerkleMultiInclusionProof GetMultiInclusionProof(IEnumerable<int> indexes, int count)
    {
        RequireWithinRangeInclusive(count, 1, Count, "The count must be between one and the number of leaves in the tree.");
        long[] sorted = MerkleTreeRanges.SortIndexes(RequireNotNull(indexes).Select(index => (long)index), count);

        return new MerkleMultiInclusionProof(count, sorted, structure.GetMultiInclusionPath(sorted, count));
    }

    /// <summary>
    /// Gets the leaf entries of the current tree.
    /// </summary>
    /// <returns>Returns the leaf entries of the current tree, in order, as they were added.</returns>
    public IReadOnlyList<Hash> GetLeafHashes() => structure.GetLeaves().Select(leaf => leaf.Entry).ToImmutableArray();

    /// <summary>
    /// Gets the frontier of the current tree: the root hashes of its perfect subtrees alone, with the same root and hash algorithm.
    /// </summary>
    /// <returns>Returns a frontier for the current tree, to which leaves can be added without holding the tree.</returns>
    /// <remarks>No hashes are computed: the tree already holds its perfect subtrees.</remarks>
    public MerkleTreeFrontier ToFrontier() => structure.ToFrontier();
}
