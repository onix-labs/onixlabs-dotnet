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

using System.Collections.Generic;
using System.Collections.Immutable;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents the right edge, or frontier, of an RFC 9162 Merkle tree: the root hashes of its perfect subtrees alone, from which the tree's
/// root can be computed and to which leaves can be added, without holding the tree.
/// </summary>
/// <remarks>
/// <para>
/// A tree of any size is held as one hash for each set bit of its size, largest subtree first: a tree of 11 leaves as the roots of its
/// subtrees of 8, 2 and 1 leaves, and a tree of a billion leaves as about 30 hashes. For the same leaf entries, a frontier gives exactly the
/// root that <see cref="MerkleTree"/> gives. It cannot make proofs, because it does not hold the hashes they need; to make proofs without
/// holding a tree, store the subtrees that <see cref="AddRange(IEnumerable{Hash}, ICollection{MerkleSubtreeHash})"/> reports, and use
/// <see cref="StoredMerkleTree"/>.
/// </para>
/// <para>
/// A frontier never changes. Adding leaves returns a new frontier, and costs about log n hashes per leaf. It can be saved as its
/// <see cref="Count"/> and <see cref="SubtreeRoots"/>, and restored with <c>Create</c>. This is the form known elsewhere as a compact range.
/// </para>
/// </remarks>
public sealed partial class MerkleTreeFrontier
{
    /// <summary>
    /// The source of the hash algorithm that the frontier uses.
    /// </summary>
    private readonly MerkleTreeHasher hasher;

    /// <summary>
    /// The root hashes of the tree's perfect subtrees, largest first.
    /// </summary>
    private readonly ImmutableArray<Hash> subtreeRoots;

    /// <summary>
    /// Initializes a new instance of the <see cref="MerkleTreeFrontier"/> class.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the frontier uses.</param>
    /// <param name="subtreeRoots">The root hashes of the tree's perfect subtrees, largest first.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <param name="hash">The RFC 9162 root hash of the tree.</param>
    private MerkleTreeFrontier(MerkleTreeHasher hasher, ImmutableArray<Hash> subtreeRoots, long count, Hash hash)
    {
        this.hasher = hasher;
        this.subtreeRoots = subtreeRoots;
        Count = count;
        Hash = hash;
    }

    /// <summary>
    /// Gets the number of leaves in the tree.
    /// </summary>
    /// <value>The number of leaves in the tree.</value>
    public long Count { get; }

    /// <summary>
    /// Gets the root hash of the tree.
    /// </summary>
    /// <value>The RFC 9162 root hash of the tree, which is the hash of no bytes when the tree is empty.</value>
    public Hash Hash { get; }

    /// <summary>
    /// Gets the root hashes of the tree's perfect subtrees.
    /// </summary>
    /// <value>The root hashes of the tree's perfect subtrees, largest first, one for each set bit of <see cref="Count"/>.</value>
    public IReadOnlyList<Hash> SubtreeRoots => subtreeRoots;

    /// <summary>
    /// Creates a frontier from a tree's perfect subtrees, without computing anything.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <param name="subtreeRoots">The root hashes of the tree's perfect subtrees, largest first.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <param name="hash">The RFC 9162 root hash of the tree.</param>
    /// <returns>Returns a new frontier for the tree.</returns>
    internal static MerkleTreeFrontier FromSubtrees(MerkleTreeHasher hasher, ImmutableArray<Hash> subtreeRoots, long count, Hash hash) =>
        new(hasher, subtreeRoots, count, hash);
}
