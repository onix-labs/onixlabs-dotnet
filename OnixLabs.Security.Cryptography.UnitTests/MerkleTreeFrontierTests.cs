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
using OnixLabs.Security.Cryptography.UnitTests.Data;

namespace OnixLabs.Security.Cryptography.UnitTests;

public sealed class MerkleTreeFrontierTests
{
    public static TheoryData<string> Algorithms => ["SHA256", "SHA384", "SHA512"];

    [Theory(DisplayName = "MerkleTreeFrontier should hold the same hashes, and give the same root, as transparency-dev/merkle's compact range at every size")]
    [MemberData(nameof(Algorithms))]
    public void MerkleTreeFrontierShouldMatchOracleCompactRange(string algorithmName)
    {
        // Given
        Rfc9162MerkleCompactVectors.AlgorithmVectors vectors = Rfc9162MerkleCompactVectors.Get(algorithmName);
        MerkleTreeFrontier frontier = MerkleTreeFrontier.Create(Factory(algorithmName));

        // When / Then
        for (int size = 0; size <= vectors.Leaves.Length; size++)
        {
            Assert.Equal(size, frontier.Count);
            Assert.Equal(vectors.Roots[size], Bytes(frontier.Hash));
            Assert.Equal(vectors.Frontiers[size], frontier.SubtreeRoots.Select(Bytes));

            if (size < vectors.Leaves.Length) frontier = frontier.Add(new Hash(vectors.Leaves[size]));
        }
    }

    [Theory(DisplayName = "MerkleTreeFrontier should report the same completed subtrees, in the same order, as transparency-dev/merkle's compact range")]
    [MemberData(nameof(Algorithms))]
    public void MerkleTreeFrontierShouldReportOracleCompletedNodes(string algorithmName)
    {
        // Given
        Rfc9162MerkleCompactVectors.AlgorithmVectors vectors = Rfc9162MerkleCompactVectors.Get(algorithmName);
        MerkleTreeFrontier frontier = MerkleTreeFrontier.Create(Factory(algorithmName));
        List<MerkleSubtreeHash> completed = [];

        // When
        foreach (byte[] leaf in vectors.Leaves)
            frontier = frontier.AddRange([new Hash(leaf)], completed);

        // Then
        Assert.Equal(
            vectors.Completed.Select(node => (node.Start, node.Size, Convert.ToHexString(node.Hash))),
            completed.Select(node => (node.Subtree.Start, node.Subtree.Size, Convert.ToHexString(Bytes(node.Hash)))));
    }

    [Theory(DisplayName = "MerkleTreeFrontier should give the same root as MerkleTree at every size up to 300, however its leaves are added")]
    [MemberData(nameof(Algorithms))]
    public void MerkleTreeFrontierShouldMatchMerkleTreeAtEverySize(string algorithmName)
    {
        // Given
        Hash[] leaves = RandomLeaves(300);
        Func<HashAlgorithm> factory = Factory(algorithmName);
        MerkleTree tree = MerkleTree.Create(leaves, factory);
        MerkleTreeFrontier oneAtATime = MerkleTreeFrontier.Create(factory);
        MerkleTreeFrontier inChunks = MerkleTreeFrontier.Create(factory);
        int added = 0;

        // When / Then
        for (int size = 1; size <= leaves.Length; size++)
        {
            oneAtATime = oneAtATime.Add(leaves[size - 1]);
            Assert.Equal(tree.GetHash(size), oneAtATime.Hash);
        }

        while (added < leaves.Length)
        {
            int chunk = Math.Min(1 + added % 37, leaves.Length - added);
            inChunks = inChunks.AddRange(leaves[added..(added + chunk)]);
            added += chunk;
            Assert.Equal(tree.GetHash(added), inChunks.Hash);
        }

        Assert.Equal(tree.Hash, MerkleTreeFrontier.Create(factory).AddRange(leaves).Hash);
    }

    [Fact(DisplayName = "MerkleTree.ToFrontier should give the frontier that adding the same leaves gives, without hashing")]
    public void MerkleTreeToFrontierShouldMatchBuiltFrontier()
    {
        // Given
        Hash[] leaves = RandomLeaves(77);
        int created = 0;
        MerkleTree tree = MerkleTree.Create(leaves, SHA256.Create);
        MerkleTreeFrontier built = MerkleTreeFrontier.Create(SHA256.Create).AddRange(leaves);

        // When
        MerkleTreeFrontier converted = MerkleTree.Create(leaves, () =>
        {
            created++;
            return SHA256.Create();
        }).ToFrontier();

        // Then
        Assert.Equal(1, created);
        Assert.Equal(built.Count, converted.Count);
        Assert.Equal(built.Hash, converted.Hash);
        Assert.Equal(built.SubtreeRoots, converted.SubtreeRoots);
        Assert.Equal(tree.Hash, converted.Hash);
        Assert.Equal(tree.Add(leaves[0]).Hash, converted.Add(leaves[0]).Hash);
    }

    [Fact(DisplayName = "MerkleTree<T>.ToFrontier should give the frontier of the values' hashes")]
    public void MerkleTreeGenericToFrontierShouldMatchFrontierOfValueHashes()
    {
        // Given
        MerkleNode[] nodes = Enumerable.Range(0, 11).Select(index => new MerkleNode($"node{index}", index, DateTime.UnixEpoch, Guid.Empty)).ToArray();
        MerkleTree<MerkleNode> tree = MerkleTree.Create(nodes, SHA256.Create);

        // When
        MerkleTreeFrontier frontier = tree.ToFrontier();

        // Then
        Assert.Equal(11, frontier.Count);
        Assert.Equal(tree.Hash, frontier.Hash);
        Assert.Equal(MerkleTreeFrontier.Create(SHA256.Create).AddRange(tree.GetLeafHashes()).SubtreeRoots, frontier.SubtreeRoots);
    }

    [Fact(DisplayName = "MerkleTreeFrontier should restore to an equal frontier from its count and subtree roots")]
    public void MerkleTreeFrontierShouldRestoreFromSavedState()
    {
        // Given
        Hash[] leaves = RandomLeaves(203);
        using SHA256 shared = SHA256.Create();

        // When / Then
        for (int size = 0; size <= leaves.Length; size += 7)
        {
            MerkleTreeFrontier original = MerkleTreeFrontier.Create(SHA256.Create).AddRange(leaves[..size]);
            MerkleTreeFrontier restored = MerkleTreeFrontier.Create(original.Count, original.SubtreeRoots, SHA256.Create);
            MerkleTreeFrontier restoredShared = MerkleTreeFrontier.Create(original.Count, original.SubtreeRoots, shared);

            Assert.Equal(original.Count, restored.Count);
            Assert.Equal(original.Hash, restored.Hash);
            Assert.Equal(original.SubtreeRoots, restored.SubtreeRoots);
            Assert.Equal(original.Hash, restoredShared.Hash);
            Assert.Equal(original.Add(leaves[0]).Hash, restored.Add(leaves[0]).Hash);
        }
    }

    [Fact(DisplayName = "MerkleTreeFrontier should refuse a restore with the wrong number of subtree roots, roots of the wrong length, or a negative count")]
    public void MerkleTreeFrontierShouldRefuseBadRestores()
    {
        // Given
        MerkleTreeFrontier frontier = MerkleTreeFrontier.Create(SHA256.Create).AddRange(RandomLeaves(11));
        Hash[] roots = [.. frontier.SubtreeRoots];

        // When / Then
        Assert.Throws<ArgumentException>(() => MerkleTreeFrontier.Create(11, roots[..2], SHA256.Create));
        Assert.Throws<ArgumentException>(() => MerkleTreeFrontier.Create(11, [.. roots, roots[0]], SHA256.Create));
        Assert.Throws<ArgumentException>(() => MerkleTreeFrontier.Create(12, roots, SHA256.Create));
        Assert.Throws<ArgumentException>(() => MerkleTreeFrontier.Create(11, [roots[0], roots[1], new Hash(Bytes(roots[2])[..31])], SHA256.Create));
        Assert.Throws<ArgumentException>(() => MerkleTreeFrontier.Create(11, roots, SHA512.Create));
        Assert.Throws<ArgumentException>(() => MerkleTreeFrontier.Create(0, [roots[0]], SHA256.Create));
        Assert.Throws<ArgumentOutOfRangeException>(() => MerkleTreeFrontier.Create(-1, [], SHA256.Create));
        Assert.Equal(SHA256.HashData([]), Bytes(MerkleTreeFrontier.Create(0, [], SHA256.Create).Hash));
    }

    [Fact(DisplayName = "MerkleTreeFrontier.Add should leave the original frontier unchanged, and AddRange of nothing should return it")]
    public void MerkleTreeFrontierAddShouldLeaveOriginalUnchanged()
    {
        // Given
        Hash[] leaves = RandomLeaves(9);
        MerkleTreeFrontier original = MerkleTreeFrontier.Create(SHA256.Create).AddRange(leaves[..5]);
        Hash originalHash = original.Hash;
        List<MerkleSubtreeHash> completed = [];

        // When
        MerkleTreeFrontier extended = original.AddRange(leaves[5..]);
        MerkleTreeFrontier unchanged = original.AddRange([], completed);

        // Then
        Assert.Equal(5, original.Count);
        Assert.Equal(originalHash, original.Hash);
        Assert.Equal(9, extended.Count);
        Assert.Same(original, unchanged);
        Assert.Empty(completed);
    }

    [Fact(DisplayName = "MerkleTreeFrontier should report each new leaf, then the subtrees it completes, smallest first")]
    public void MerkleTreeFrontierShouldReportCompletedSubtreesInOrder()
    {
        // Given
        Hash[] leaves = RandomLeaves(8);
        MerkleTree tree = MerkleTree.Create(leaves, SHA256.Create);
        List<MerkleSubtreeHash> completed = [];

        // When
        _ = MerkleTreeFrontier.Create(SHA256.Create).AddRange(leaves[..7]).AddRange([leaves[7]], completed);

        // Then
        Assert.Equal([new MerkleSubtree(7, 1), new MerkleSubtree(6, 2), new MerkleSubtree(4, 4), new MerkleSubtree(0, 8)], completed.Select(node => node.Subtree));
        Assert.Equal(tree.Hash, completed[^1].Hash);
    }

    [Fact(DisplayName = "MerkleTreeFrontier should dispose the algorithms its factory creates, and give the same results as a shared algorithm")]
    public void MerkleTreeFrontierShouldSupportBothHashRoutes()
    {
        // Given
        Hash[] leaves = RandomLeaves(21);
        using SHA256 shared = SHA256.Create();
        List<HashAlgorithm> created = [];

        // When
        MerkleTreeFrontier fromFactory = MerkleTreeFrontier.Create(() =>
        {
            SHA256 algorithm = SHA256.Create();
            created.Add(algorithm);
            return algorithm;
        }).AddRange(leaves);

        MerkleTreeFrontier fromShared = MerkleTreeFrontier.Create(shared).AddRange(leaves);

        // Then
        Assert.Equal(fromShared.Hash, fromFactory.Hash);
        Assert.Equal(2, created.Count);
        Assert.All(created, algorithm => Assert.Throws<ObjectDisposedException>(() => algorithm.ComputeHash([])));
        Assert.NotEmpty(shared.ComputeHash([]));
    }

    [Fact(DisplayName = "MerkleTreeFrontier should refuse null arguments")]
    public void MerkleTreeFrontierShouldRefuseNullArguments()
    {
        // Given
        MerkleTreeFrontier frontier = MerkleTreeFrontier.Create(SHA256.Create);

        // When / Then
        Assert.Throws<ArgumentNullException>(() => MerkleTreeFrontier.Create((Func<HashAlgorithm>)null!));
        Assert.Throws<ArgumentNullException>(() => MerkleTreeFrontier.Create((HashAlgorithm)null!));
        Assert.Throws<ArgumentNullException>(() => MerkleTreeFrontier.Create(0, null!, SHA256.Create));
        Assert.Throws<ArgumentNullException>(() => frontier.AddRange(null!));
        Assert.Throws<ArgumentNullException>(() => frontier.AddRange([], null!));
    }

    [Fact(DisplayName = "MerkleSubtree should refuse a size that is not a power of two, or a start that is negative or not a multiple of the size")]
    public void MerkleSubtreeShouldRefuseInvalidSubtrees()
    {
        // When / Then
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleSubtree(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleSubtree(0, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleSubtree(0, -4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleSubtree(-8, 8));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleSubtree(4, 8));
        Assert.Equal("[16, 24)", new MerkleSubtree(16, 8).ToString());
    }

    private static Func<HashAlgorithm> Factory(string name) => name switch
    {
        "SHA256" => SHA256.Create,
        "SHA384" => SHA384.Create,
        "SHA512" => SHA512.Create,
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static Hash[] RandomLeaves(int count) =>
        Enumerable.Range(0, count).Select(_ => new Hash(RandomNumberGenerator.GetBytes(Random.Shared.Next(0, 48)))).ToArray();

    private static byte[] Bytes(Hash hash) => hash.AsReadOnlySpan().ToArray();
}
