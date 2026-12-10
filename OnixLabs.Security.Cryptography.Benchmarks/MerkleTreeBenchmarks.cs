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
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;

namespace OnixLabs.Security.Cryptography.Benchmarks;

/// <summary>
/// Represents benchmarks for building, extending and proving with RFC 9162 Merkle trees, frontiers and stored trees.
/// </summary>
/// <remarks>
/// Before 17.0.0, the Merkle tree did not hash leaf entries. Measured on .NET 10 against a copy of it, the RFC 9162 tree, which hashes
/// every leaf entry once more with its 0x00 prefix, took about 1.5 to 1.6 times as long to build, and about 1.5 times the memory.
/// </remarks>
// Why: not sealed, because BenchmarkDotNet generates a class that derives from each benchmark class.
public class MerkleTreeBenchmarks
{
    private readonly SHA256 sha256 = SHA256.Create();
    private Hash[] leaves = [];
    private Hash extraLeaf;
    private MerkleTree tree = null!;
    private MerkleInclusionProof inclusionProof = null!;
    private MerkleConsistencyProof consistencyProof = null!;
    private Hash earlierRoot;
    private MerkleTree factoryTree = null!;
    private MerkleTreeFrontier frontier = null!;
    private StoredMerkleTree storedTree = null!;
    private Dictionary<MerkleSubtree, Hash> store = [];
    private int[] shownIndexes = [];
    private Hash[] shownLeaves = [];
    private MerkleMultiInclusionProof multiInclusionProof = null!;

    /// <summary>
    /// Gets or sets the number of leaves in the tree.
    /// </summary>
    /// <value>The number of leaves in the tree.</value>
    [Params(16, 256, 4096)]
    public int LeafCount { get; set; }

    /// <summary>
    /// Creates the leaves, the tree and the proofs that the benchmarks use.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        leaves = Enumerable.Range(0, LeafCount).Select(index => Hash.Compute(sha256, [(byte)index, (byte)(index >> 8)])).ToArray();
        extraLeaf = Hash.Compute(sha256, [0xff, 0xff, 0xff]);
        tree = MerkleTree.Create(leaves, sha256);
        inclusionProof = tree.GetInclusionProof(LeafCount / 3);
        consistencyProof = tree.GetConsistencyProof(LeafCount / 3);
        earlierRoot = tree.GetHash(LeafCount / 3);
        factoryTree = MerkleTree.Create(leaves, SHA256.Create);

        List<MerkleSubtreeHash> completed = [];
        frontier = MerkleTreeFrontier.Create(sha256).AddRange(leaves, completed);
        store = completed.ToDictionary(subtree => subtree.Subtree, subtree => subtree.Hash);
        storedTree = new StoredMerkleTree(GetSubtreeHashes, sha256);

        shownIndexes = Enumerable.Range(0, LeafCount).Where(index => index % 8 is 3).ToArray();
        shownLeaves = shownIndexes.Select(index => leaves[index]).ToArray();
        multiInclusionProof = tree.GetMultiInclusionProof(shownIndexes);
    }

    /// <summary>
    /// Disposes the hash algorithm used by the benchmarks.
    /// </summary>
    [GlobalCleanup]
    public void Cleanup() => sha256.Dispose();

    /// <summary>
    /// Builds an RFC 9162 Merkle tree.
    /// </summary>
    /// <returns>Returns the root hash.</returns>
    [Benchmark(Baseline = true)]
    public Hash CreateMerkleTree() => MerkleTree.Create(leaves, sha256).Hash;

    /// <summary>
    /// Adds one leaf to an existing RFC 9162 Merkle tree.
    /// </summary>
    /// <returns>Returns the new root hash.</returns>
    [Benchmark]
    public Hash AddLeafToMerkleTree() => tree.Add(extraLeaf).Hash;

    /// <summary>
    /// Builds an RFC 9162 Merkle tree whose hash algorithm is supplied by a factory, which creates one instance per operation.
    /// </summary>
    /// <returns>Returns the root hash.</returns>
    [Benchmark]
    public Hash CreateMerkleTreeWithFactory() => MerkleTree.Create(leaves, SHA256.Create).Hash;

    /// <summary>
    /// Adds one leaf to an existing RFC 9162 Merkle tree whose hash algorithm is supplied by a factory.
    /// </summary>
    /// <returns>Returns the new root hash.</returns>
    [Benchmark]
    public Hash AddLeafToMerkleTreeWithFactory() => factoryTree.Add(extraLeaf).Hash;

    /// <summary>
    /// Adds one leaf to the frontier of the tree.
    /// </summary>
    /// <returns>Returns the new root hash.</returns>
    [Benchmark]
    public Hash AddLeafToFrontier() => frontier.Add(extraLeaf).Hash;

    /// <summary>
    /// Makes an RFC 9162 inclusion proof from stored subtree hashes, fetched from memory.
    /// </summary>
    /// <returns>Returns the number of hashes in the proof.</returns>
    [Benchmark]
    public async Task<int> GetStoredInclusionProof() => (await storedTree.GetInclusionProofAsync(LeafCount / 3, LeafCount).ConfigureAwait(false)).Path.Count;

    /// <summary>
    /// Makes a multi-inclusion proof for one leaf in eight.
    /// </summary>
    /// <returns>Returns the number of hashes in the proof.</returns>
    [Benchmark]
    public int GetMultiInclusionProof() => tree.GetMultiInclusionProof(shownIndexes).Path.Count;

    /// <summary>
    /// Verifies a multi-inclusion proof for one leaf in eight.
    /// </summary>
    /// <returns>Returns whether the proof verified.</returns>
    [Benchmark]
    public bool VerifyMultiInclusionProof() => multiInclusionProof.Verify(shownLeaves, tree.Hash, sha256);

    /// <summary>
    /// Makes an RFC 9162 inclusion proof.
    /// </summary>
    /// <returns>Returns the number of hashes in the proof.</returns>
    [Benchmark]
    public int GetInclusionProof() => tree.GetInclusionProof(LeafCount / 3).Path.Count;

    /// <summary>
    /// Verifies an RFC 9162 inclusion proof.
    /// </summary>
    /// <returns>Returns whether the proof verified.</returns>
    [Benchmark]
    public bool VerifyInclusionProof() => inclusionProof.Verify(leaves[LeafCount / 3], tree.Hash, sha256);

    /// <summary>
    /// Makes an RFC 9162 consistency proof.
    /// </summary>
    /// <returns>Returns the number of hashes in the proof.</returns>
    [Benchmark]
    public int GetConsistencyProof() => tree.GetConsistencyProof(LeafCount / 3).Path.Count;

    /// <summary>
    /// Verifies an RFC 9162 consistency proof.
    /// </summary>
    /// <returns>Returns whether the proof verified.</returns>
    [Benchmark]
    public bool VerifyConsistencyProof() => consistencyProof.Verify(earlierRoot, tree.Hash, sha256);

    /// <summary>
    /// Fetches stored subtree hashes from memory, as a database-backed store would from its table.
    /// </summary>
    /// <param name="subtrees">The subtrees whose hashes to fetch.</param>
    /// <param name="cancellationToken">The token that cancels the operation.</param>
    /// <returns>Returns the hashes of the subtrees, in the same order.</returns>
    private ValueTask<IReadOnlyList<Hash>> GetSubtreeHashes(IReadOnlyList<MerkleSubtree> subtrees, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IReadOnlyList<Hash>>(subtrees.Select(subtree => store[subtree]).ToArray());
}
