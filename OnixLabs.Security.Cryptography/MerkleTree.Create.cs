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

public sealed partial class MerkleTree
{
    /// <summary>
    /// Creates a Merkle tree from the specified leaf entries.
    /// </summary>
    /// <param name="leaves">The leaf entries, in order; there may be none.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The caller keeps ownership of it, and must not dispose it while the tree, or any tree made from
    /// it, is in use. The tree locks it while hashing, so it must not be used by code that does not also lock it. This suits a single thread
    /// doing many operations in a tight loop; otherwise, prefer the overload that takes a function.
    /// </param>
    /// <returns>Returns a new Merkle tree containing the specified leaf entries.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTree Create(IEnumerable<Hash> leaves, HashAlgorithm algorithm) =>
        Create(leaves, MerkleTreeHasher.FromAlgorithm(algorithm));

    /// <summary>
    /// Creates a Merkle tree from the specified leaf entries.
    /// </summary>
    /// <param name="leaves">The leaf entries, in order; there may be none.</param>
    /// <param name="algorithmFactory">
    /// The function that creates the hash algorithm that the tree uses. Each operation creates its own instance and disposes it afterwards, so
    /// several threads can use the tree, and any tree made from it, at once. This is the recommended way to supply the algorithm.
    /// </param>
    /// <returns>Returns a new Merkle tree containing the specified leaf entries.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTree Create(IEnumerable<Hash> leaves, Func<HashAlgorithm> algorithmFactory) =>
        Create(leaves, MerkleTreeHasher.FromFactory(algorithmFactory));

    /// <summary>
    /// Creates a Merkle tree from the specified values, whose hashes are the leaf entries.
    /// </summary>
    /// <param name="leaves">The values, in order; there may be none.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The caller keeps ownership of it, and must not dispose it while the tree, or any tree made from
    /// it, is in use. The tree locks it while hashing, so it must not be used by code that does not also lock it. This suits a single thread
    /// doing many operations in a tight loop; otherwise, prefer the overload that takes a function.
    /// </param>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <returns>Returns a new Merkle tree containing the specified values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTree<T> Create<T>(IEnumerable<T> leaves, HashAlgorithm algorithm) where T : IHashable =>
        MerkleTree<T>.Create(leaves, algorithm);

    /// <summary>
    /// Creates a Merkle tree from the specified values, whose hashes are the leaf entries.
    /// </summary>
    /// <param name="leaves">The values, in order; there may be none.</param>
    /// <param name="algorithmFactory">
    /// The function that creates the hash algorithm that the tree uses. Each operation creates its own instance and disposes it afterwards, so
    /// several threads can use the tree, and any tree made from it, at once. This is the recommended way to supply the algorithm.
    /// </param>
    /// <typeparam name="T">The type of the values.</typeparam>
    /// <returns>Returns a new Merkle tree containing the specified values.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> or <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public static MerkleTree<T> Create<T>(IEnumerable<T> leaves, Func<HashAlgorithm> algorithmFactory) where T : IHashable =>
        MerkleTree<T>.Create(leaves, algorithmFactory);

    /// <summary>
    /// Creates a Merkle tree from the specified leaf entries, with the specified hasher.
    /// </summary>
    /// <param name="leaves">The leaf entries, in order.</param>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <returns>Returns a new Merkle tree containing the specified leaf entries.</returns>
    private static MerkleTree Create(IEnumerable<Hash> leaves, MerkleTreeHasher hasher) =>
        new(MerkleTreeStructure.Create(hasher, RequireNotNull(leaves), CreateLeaf));

    /// <summary>
    /// Creates a leaf from the specified leaf entry.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the leaf hash.</param>
    /// <param name="entry">The leaf entry.</param>
    /// <returns>Returns a new leaf for the specified leaf entry.</returns>
    private static MerkleTreeLeaf CreateLeaf(HashAlgorithm algorithm, Hash entry) =>
        new(MerkleTreeHasher.HashLeaf(algorithm, entry), entry);
}
