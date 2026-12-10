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
using System.Threading;
using System.Threading.Tasks;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents an RFC 9162 Merkle tree whose hashes are kept by the caller, such as in a database, rather than in memory: it computes roots
/// and proofs from the stored hashes of perfect subtrees, fetching all that each one needs in one call.
/// </summary>
/// <remarks>
/// <para>
/// Every root and proof is made of the hashes of a few dozen perfect subtrees, and which ones depends only on the sizes and indexes involved.
/// So a stored tree works them out first, asks the caller's function for all of them at once, and then computes the result exactly as
/// <see cref="MerkleTree"/> would. It holds nothing but the function and the hash algorithm, so it uses no memory however large the tree.
/// </para>
/// <para>
/// The caller fills its store as the tree grows: <see cref="MerkleTreeFrontier.AddRange(IEnumerable{Hash}, ICollection{MerkleSubtreeHash})"/>
/// reports every perfect subtree that new leaves complete, and storing each one, keyed by its <see cref="MerkleSubtree"/>, is enough for any
/// root or proof of the tree. A stored tree cannot add leaves itself.
/// </para>
/// <para>
/// The proofs it makes are the same types that <see cref="MerkleTree"/> makes, and verify in the same way.
/// </para>
/// </remarks>
public sealed partial class StoredMerkleTree
{
    /// <summary>
    /// The function that fetches the hashes of the specified perfect subtrees, in the same order.
    /// </summary>
    private readonly Func<IReadOnlyList<MerkleSubtree>, CancellationToken, ValueTask<IReadOnlyList<Hash>>> getSubtreeHashes;

    /// <summary>
    /// The source of the hash algorithm that the tree uses.
    /// </summary>
    private readonly MerkleTreeHasher hasher;

    /// <summary>
    /// Initializes a new instance of the <see cref="StoredMerkleTree"/> class.
    /// </summary>
    /// <param name="getSubtreeHashes">
    /// The function that fetches the stored hashes of the specified perfect subtrees, returning them in the same order. It is called at most
    /// once for each root or proof, with every subtree that root or proof needs, and its exceptions are passed on unchanged.
    /// </param>
    /// <param name="algorithmFactory">
    /// The function that creates the hash algorithm that the tree uses. Each operation creates its own instance and disposes it afterwards, so
    /// several threads can use the tree at once. This is the recommended way to supply the algorithm.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="getSubtreeHashes"/> or <paramref name="algorithmFactory"/> is <see langword="null"/>.
    /// </exception>
    public StoredMerkleTree(
        Func<IReadOnlyList<MerkleSubtree>, CancellationToken, ValueTask<IReadOnlyList<Hash>>> getSubtreeHashes,
        Func<HashAlgorithm> algorithmFactory) : this(getSubtreeHashes, MerkleTreeHasher.FromFactory(algorithmFactory))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StoredMerkleTree"/> class.
    /// </summary>
    /// <param name="getSubtreeHashes">
    /// The function that fetches the stored hashes of the specified perfect subtrees, returning them in the same order. It is called at most
    /// once for each root or proof, with every subtree that root or proof needs, and its exceptions are passed on unchanged.
    /// </param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The caller keeps ownership of it, and must not dispose it while the tree is in use. The tree
    /// locks it while hashing, so it must not be used by code that does not also lock it.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="getSubtreeHashes"/> or <paramref name="algorithm"/> is <see langword="null"/>.
    /// </exception>
    public StoredMerkleTree(
        Func<IReadOnlyList<MerkleSubtree>, CancellationToken, ValueTask<IReadOnlyList<Hash>>> getSubtreeHashes,
        HashAlgorithm algorithm) : this(getSubtreeHashes, MerkleTreeHasher.FromAlgorithm(algorithm))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StoredMerkleTree"/> class.
    /// </summary>
    /// <param name="getSubtreeHashes">The function that fetches the stored hashes of the specified perfect subtrees.</param>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    private StoredMerkleTree(Func<IReadOnlyList<MerkleSubtree>, CancellationToken, ValueTask<IReadOnlyList<Hash>>> getSubtreeHashes, MerkleTreeHasher hasher)
    {
        this.getSubtreeHashes = RequireNotNull(getSubtreeHashes);
        this.hasher = hasher;
    }
}
