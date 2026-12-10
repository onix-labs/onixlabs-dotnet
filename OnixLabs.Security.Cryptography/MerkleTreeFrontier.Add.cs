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
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

public sealed partial class MerkleTreeFrontier
{
    /// <summary>
    /// Creates a new frontier for the current tree followed by the specified leaf entry.
    /// </summary>
    /// <param name="leaf">The leaf entry to add.</param>
    /// <returns>Returns a new frontier for the current tree followed by the specified leaf entry.</returns>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="long.MaxValue"/> leaves.</exception>
    /// <remarks>The current frontier does not change.</remarks>
    public MerkleTreeFrontier Add(Hash leaf) => AddRange([leaf]);

    /// <summary>
    /// Creates a new frontier for the current tree followed by the specified leaf entries.
    /// </summary>
    /// <param name="leaves">The leaf entries to add, in order.</param>
    /// <returns>
    /// Returns a new frontier for the current tree followed by the specified leaf entries, or the current frontier when there are none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="long.MaxValue"/> leaves.</exception>
    /// <remarks>The current frontier does not change.</remarks>
    public MerkleTreeFrontier AddRange(IEnumerable<Hash> leaves) => Extend(RequireNotNull(leaves), null);

    /// <summary>
    /// Creates a new frontier for the current tree followed by the specified leaf entries, reporting every perfect subtree they complete.
    /// </summary>
    /// <param name="leaves">The leaf entries to add, in order.</param>
    /// <param name="completed">
    /// The collection that receives every perfect subtree that the new leaves complete, with its hash: each new leaf as a subtree of one leaf,
    /// followed by each subtree its addition completes, smallest first. Storing every subtree reported, from the first leaf on, is enough for
    /// <see cref="StoredMerkleTree"/> to compute any root or proof of the tree.
    /// </param>
    /// <returns>
    /// Returns a new frontier for the current tree followed by the specified leaf entries, or the current frontier when there are none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="completed"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="long.MaxValue"/> leaves.</exception>
    /// <remarks>The current frontier does not change. Subtrees are reported only once the new frontier has been computed.</remarks>
    public MerkleTreeFrontier AddRange(IEnumerable<Hash> leaves, ICollection<MerkleSubtreeHash> completed) =>
        Extend(RequireNotNull(leaves), RequireNotNull(completed));

    /// <summary>
    /// Creates a new frontier for the current tree followed by the specified leaf entries, optionally reporting the completed subtrees.
    /// </summary>
    /// <param name="leaves">The leaf entries to add, in order.</param>
    /// <param name="completed">The collection that receives the completed subtrees, or <see langword="null"/> to not report them.</param>
    /// <returns>Returns the new frontier, or the current frontier when there are no leaves.</returns>
    private MerkleTreeFrontier Extend(IEnumerable<Hash> leaves, ICollection<MerkleSubtreeHash>? completed)
    {
        Hash[] entries = [.. leaves];

        if (entries.Length is 0) return this;

        List<MerkleSubtreeHash> reported = [];
        MerkleTreeFrontier result = hasher.Use((frontier: this, entries, reported), static (algorithm, state) =>
            state.frontier.Append(algorithm, state.entries, state.reported));

        // Why: reporting after the frontier is computed means a failed hash leaves the caller's collection untouched, rather than holding
        // subtrees of a frontier that was never returned.
        if (completed is not null)
            foreach (MerkleSubtreeHash subtree in reported)
                completed.Add(subtree);

        return result;
    }

    /// <summary>
    /// Creates a new frontier for the current tree followed by the specified leaf entries.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="entries">The leaf entries to add, in order.</param>
    /// <param name="completed">The list that receives every perfect subtree the new leaves complete.</param>
    /// <returns>Returns the new frontier.</returns>
    /// <remarks>
    /// Why: adding a leaf works like adding one in binary. After the leaf, the number of trailing zero bits of the new count is the number of
    /// equal-sized subtrees at the end that merge, each into one twice the size, so the subtree completed by the merge into size s begins at
    /// the new count minus s.
    /// </remarks>
    private MerkleTreeFrontier Append(HashAlgorithm algorithm, Hash[] entries, List<MerkleSubtreeHash> completed)
    {
        long newCount = checked(Count + entries.Length);
        long count = Count;
        List<Hash> roots = [.. subtreeRoots];

        foreach (Hash entry in entries)
        {
            Hash leaf = MerkleTreeHasher.HashLeaf(algorithm, entry);
            completed.Add(new MerkleSubtreeHash(new MerkleSubtree(count, 1), leaf));
            roots.Add(leaf);
            count++;

            for (long size = 1; (count & size) is 0;)
            {
                Hash node = MerkleTreeHasher.HashNode(algorithm, roots[^2], roots[^1]);
                roots.RemoveRange(roots.Count - 2, 2);
                roots.Add(node);
                size <<= 1;
                completed.Add(new MerkleSubtreeHash(new MerkleSubtree(count - size, size), node));
            }
        }

        return new MerkleTreeFrontier(hasher, [.. roots], newCount, MerkleTreeHasher.HashSubtrees(algorithm, roots));
    }
}
