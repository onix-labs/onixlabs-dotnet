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
using System.Threading;
using System.Threading.Tasks;

namespace OnixLabs.Security.Cryptography;

public sealed partial class StoredMerkleTree
{
    /// <summary>
    /// Gets the root hash of the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>Returns the RFC 9162 root hash of the tree formed by the first <paramref name="count"/> leaves.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the subtree hash function returns the wrong number of hashes, or a hash that is not as long as the algorithm's hashes.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public async ValueTask<Hash> GetHashAsync(long count, CancellationToken cancellationToken = default)
    {
        RequireWithinRangeInclusive(count, 0, long.MaxValue, "The count must not be negative.");

        if (count is 0) return hasher.Use(0, static (algorithm, _) => MerkleTreeHasher.HashEmpty(algorithm));

        Hash[] hashes = await HashRangesAsync([new MerkleTreeRange(0, count)], cancellationToken).ConfigureAwait(false);
        return hashes[0];
    }

    /// <summary>
    /// Gets a proof that the leaf at the specified index is included in the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="index">The zero-based index of the leaf.</param>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>Returns an RFC 9162 inclusion proof for the leaf at the specified index.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="count"/> is less than one, or <paramref name="index"/> is negative or not less than <paramref name="count"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the subtree hash function returns the wrong number of hashes, or a hash that is not as long as the algorithm's hashes.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public async ValueTask<MerkleInclusionProof> GetInclusionProofAsync(long index, long count, CancellationToken cancellationToken = default)
    {
        RequireWithinRangeInclusive(count, 1, long.MaxValue, "The count must be at least one.");
        RequireWithinRangeInclusive(index, 0, count - 1, "The index must be between zero and one less than the count.");

        Hash[] path = await HashRangesAsync(MerkleTreeRanges.GetInclusionRanges(index, count), cancellationToken).ConfigureAwait(false);
        return new MerkleInclusionProof(index, count, path);
    }

    /// <summary>
    /// Gets a proof that the tree formed by the first <paramref name="toCount"/> leaves extends the tree formed by the first
    /// <paramref name="fromCount"/> leaves.
    /// </summary>
    /// <param name="fromCount">The number of leaves, from the first, that form the earlier tree.</param>
    /// <param name="toCount">The number of leaves, from the first, that form the later tree.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>Returns an RFC 9162 consistency proof between the two trees.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="toCount"/> is negative, or <paramref name="fromCount"/> is negative or greater than <paramref name="toCount"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the subtree hash function returns the wrong number of hashes, or a hash that is not as long as the algorithm's hashes.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public async ValueTask<MerkleConsistencyProof> GetConsistencyProofAsync(long fromCount, long toCount, CancellationToken cancellationToken = default)
    {
        RequireWithinRangeInclusive(toCount, 0, long.MaxValue, "The later count must not be negative.");
        RequireWithinRangeInclusive(fromCount, 0, toCount, "The earlier count must be between zero and the later count.");

        if (fromCount == 0 || fromCount == toCount) return new MerkleConsistencyProof(fromCount, toCount, []);

        Hash[] path = await HashRangesAsync(MerkleTreeRanges.GetConsistencyRanges(fromCount, toCount), cancellationToken).ConfigureAwait(false);
        return new MerkleConsistencyProof(fromCount, toCount, path);
    }

    /// <summary>
    /// Gets a proof that the leaves at the specified indexes are included in the tree formed by the first <paramref name="count"/> leaves.
    /// </summary>
    /// <param name="indexes">The zero-based indexes of the leaves to show, in any order.</param>
    /// <param name="count">The number of leaves, from the first, that form the tree.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>Returns a multi-inclusion proof for the leaves at the specified indexes, which it holds in ascending order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="indexes"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no indexes, or an index appears more than once.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="count"/> is less than one, or an index is negative or not less than <paramref name="count"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the subtree hash function returns the wrong number of hashes, or a hash that is not as long as the algorithm's hashes.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when the operation is cancelled.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public async ValueTask<MerkleMultiInclusionProof> GetMultiInclusionProofAsync(
        IEnumerable<long> indexes,
        long count,
        CancellationToken cancellationToken = default)
    {
        RequireWithinRangeInclusive(count, 1, long.MaxValue, "The count must be at least one.");
        long[] sorted = MerkleTreeRanges.SortIndexes(indexes, count);

        Hash[] path = await HashRangesAsync(MerkleTreeRanges.GetMultiInclusionRanges(sorted, count), cancellationToken).ConfigureAwait(false);
        return new MerkleMultiInclusionProof(count, sorted, path);
    }

    /// <summary>
    /// Computes the RFC 9162 hashes of the specified ranges, from stored perfect subtree hashes fetched in one call.
    /// </summary>
    /// <param name="ranges">The ranges, each one that RFC 9162's definitions split a tree into.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>Returns the hashes of the ranges, in the same order.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the subtree hash function returns the wrong number of hashes, or a hash that is not as long as the algorithm's hashes.
    /// </exception>
    /// <remarks>
    /// Why: ranges can share perfect subtrees, so each is asked for once, ordered by position so that a store can read them in one pass. When
    /// nothing is needed, as for the path of a tree of one leaf, the function is not called at all.
    /// </remarks>
    private async ValueTask<Hash[]> HashRangesAsync(List<MerkleTreeRange> ranges, CancellationToken cancellationToken)
    {
        if (ranges.Count is 0) return [];

        MerkleSubtree[] subtrees = ranges
            .SelectMany(MerkleTreeRanges.GetPerfectSubtrees)
            .Distinct()
            .OrderBy(subtree => subtree.Start)
            .ThenByDescending(subtree => subtree.Size)
            .ToArray();

        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<Hash> hashes = await getSubtreeHashes(subtrees, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The subtree hash function returned null.");

        if (hashes.Count != subtrees.Length)
            throw new InvalidOperationException($"The subtree hash function returned {hashes.Count} hashes for {subtrees.Length} subtrees.");

        return hasher.Use((ranges, subtrees, hashes), static (algorithm, state) =>
        {
            int hashLength = MerkleTreeHasher.GetHashLength(algorithm);
            Dictionary<MerkleSubtree, Hash> lookup = new(state.subtrees.Length);

            for (int index = 0; index < state.subtrees.Length; index++)
            {
                Hash hash = state.hashes[index];

                if (hash.Length != hashLength)
                {
                    throw new InvalidOperationException(
                        $"The hash of subtree {state.subtrees[index]} is {hash.Length} bytes long, but the algorithm's hashes are {hashLength} bytes long.");
                }

                lookup.Add(state.subtrees[index], hash);
            }

            return state.ranges.Select(range => MerkleTreeHasher.HashRange(algorithm, range, lookup, static (lookup, subtree) => lookup[subtree])).ToArray();
        });
    }
}
