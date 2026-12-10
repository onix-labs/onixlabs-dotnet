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

public sealed partial class MerkleTreeFrontier
{
    /// <summary>
    /// Creates the frontier of an empty tree.
    /// </summary>
    /// <param name="algorithmFactory">
    /// The function that creates the hash algorithm that the frontier uses. Each operation creates its own instance and disposes it afterwards.
    /// This is the recommended way to supply the algorithm.
    /// </param>
    /// <returns>Returns the frontier of an empty tree, whose root is the hash of no bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTreeFrontier Create(Func<HashAlgorithm> algorithmFactory) => CreateEmpty(MerkleTreeHasher.FromFactory(algorithmFactory));

    /// <summary>
    /// Creates the frontier of an empty tree.
    /// </summary>
    /// <param name="algorithm">
    /// The hash algorithm that the frontier uses. The caller keeps ownership of it, and must not dispose it while the frontier, or any frontier
    /// made from it, is in use. The frontier locks it while hashing, so it must not be used by code that does not also lock it.
    /// </param>
    /// <returns>Returns the frontier of an empty tree, whose root is the hash of no bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTreeFrontier Create(HashAlgorithm algorithm) => CreateEmpty(MerkleTreeHasher.FromAlgorithm(algorithm));

    /// <summary>
    /// Restores a frontier from a saved <see cref="Count"/> and <see cref="SubtreeRoots"/>.
    /// </summary>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <param name="subtreeRoots">The root hashes of the tree's perfect subtrees, largest first, one for each set bit of <paramref name="count"/>.</param>
    /// <param name="algorithmFactory">
    /// The function that creates the hash algorithm that the frontier uses. Each operation creates its own instance and disposes it afterwards.
    /// This is the recommended way to supply the algorithm.
    /// </param>
    /// <returns>Returns the restored frontier.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="subtreeRoots"/> or <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count"/> is negative.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when the number of subtree roots is not the number of set bits of <paramref name="count"/>, or a subtree root is not as long as
    /// the algorithm's hashes.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTreeFrontier Create(long count, IEnumerable<Hash> subtreeRoots, Func<HashAlgorithm> algorithmFactory) =>
        Restore(MerkleTreeHasher.FromFactory(algorithmFactory), count, subtreeRoots);

    /// <summary>
    /// Restores a frontier from a saved <see cref="Count"/> and <see cref="SubtreeRoots"/>.
    /// </summary>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <param name="subtreeRoots">The root hashes of the tree's perfect subtrees, largest first, one for each set bit of <paramref name="count"/>.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the frontier uses. The caller keeps ownership of it, and must not dispose it while the frontier, or any frontier
    /// made from it, is in use. The frontier locks it while hashing, so it must not be used by code that does not also lock it.
    /// </param>
    /// <returns>Returns the restored frontier.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="subtreeRoots"/> or <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="count"/> is negative.</exception>
    /// <exception cref="ArgumentException">
    /// Thrown when the number of subtree roots is not the number of set bits of <paramref name="count"/>, or a subtree root is not as long as
    /// the algorithm's hashes.
    /// </exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTreeFrontier Create(long count, IEnumerable<Hash> subtreeRoots, HashAlgorithm algorithm) =>
        Restore(MerkleTreeHasher.FromAlgorithm(algorithm), count, subtreeRoots);

    /// <summary>
    /// Creates the frontier of an empty tree, with the specified hasher.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the frontier uses.</param>
    /// <returns>Returns the frontier of an empty tree.</returns>
    private static MerkleTreeFrontier CreateEmpty(MerkleTreeHasher hasher) =>
        new(hasher, [], 0, hasher.Use(0, static (algorithm, _) => MerkleTreeHasher.HashEmpty(algorithm)));

    /// <summary>
    /// Restores a frontier from a saved count and subtree roots, with the specified hasher.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the frontier uses.</param>
    /// <param name="count">The number of leaves in the tree.</param>
    /// <param name="subtreeRoots">The root hashes of the tree's perfect subtrees, largest first.</param>
    /// <returns>Returns the restored frontier.</returns>
    private static MerkleTreeFrontier Restore(MerkleTreeHasher hasher, long count, IEnumerable<Hash> subtreeRoots)
    {
        RequireWithinRangeInclusive(count, 0, long.MaxValue, "The count must not be negative.");
        ImmutableArray<Hash> roots = [.. RequireNotNull(subtreeRoots)];
        Require(roots.Length == BitOperations.PopCount((ulong)count), "There must be one subtree root for each set bit of the count.", nameof(subtreeRoots));

        Hash hash = hasher.Use(roots, static (algorithm, roots) =>
        {
            int hashLength = MerkleTreeHasher.GetHashLength(algorithm);

            foreach (Hash root in roots)
                Require(root.Length == hashLength, "Every subtree root must be as long as the algorithm's hashes.", nameof(subtreeRoots));

            return MerkleTreeHasher.HashSubtrees(algorithm, roots);
        });

        return new MerkleTreeFrontier(hasher, roots, count, hash);
    }
}
