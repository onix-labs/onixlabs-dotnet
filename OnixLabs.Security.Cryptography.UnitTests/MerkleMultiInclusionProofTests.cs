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

public sealed class MerkleMultiInclusionProofTests
{
    [Fact(DisplayName = "MerkleMultiInclusionProof should match the reference and verify for every subset of every tree up to 16 leaves")]
    public void MerkleMultiInclusionProofShouldMatchReferenceForEverySubset()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Rfc9162MerkleReference reference = new(SHA256.HashData);
        byte[][] leaves = RandomLeaves(16);
        MerkleTree tree = MerkleTree.Create(Hashes(leaves), algorithm);

        // When / Then
        for (int size = 1; size <= leaves.Length; size++)
        {
            byte[][] prefix = leaves[..size];
            Hash root = tree.GetHash(size);

            for (int mask = 1; mask < 1 << size; mask++)
            {
                int[] shown = Enumerable.Range(0, size).Where(index => (mask & (1 << index)) is not 0).ToArray();
                MerkleMultiInclusionProof proof = tree.GetMultiInclusionProof(shown, size);

                Assert.Equal(reference.MultiProof(shown.ToHashSet(), prefix), proof.Path.Select(Bytes));
                Assert.True(proof.Verify(shown.Select(index => new Hash(leaves[index])), root, algorithm));
            }
        }
    }

    [Theory(DisplayName = "MerkleMultiInclusionProof should verify random subsets of larger trees under every algorithm")]
    [InlineData("SHA256")]
    [InlineData("SHA384")]
    [InlineData("SHA512")]
    public void MerkleMultiInclusionProofShouldVerifyRandomSubsetsOfLargerTrees(string algorithmName)
    {
        // Given
        Func<HashAlgorithm> factory = algorithmName switch
        {
            "SHA256" => SHA256.Create,
            "SHA384" => SHA384.Create,
            _ => SHA512.Create
        };

        Rfc9162MerkleReference reference = new(algorithmName switch
        {
            "SHA256" => SHA256.HashData,
            "SHA384" => SHA384.HashData,
            _ => SHA512.HashData
        });

        byte[][] leaves = RandomLeaves(500);
        MerkleTree tree = MerkleTree.Create(Hashes(leaves), factory);

        // When / Then
        for (int sample = 0; sample < 100; sample++)
        {
            int size = 1 + Random.Shared.Next(leaves.Length);
            int[] shown = Enumerable.Range(0, size).Where(_ => Random.Shared.Next(1 + sample % 20) is 0).DefaultIfEmpty(size - 1).ToArray();
            MerkleMultiInclusionProof proof = tree.GetMultiInclusionProof(Enumerable.Reverse(shown), size);

            Assert.Equal(shown.Select(index => (long)index), proof.LeafIndexes);
            Assert.Equal(reference.MultiProof(shown.ToHashSet(), leaves[..size]), proof.Path.Select(Bytes));
            Assert.True(proof.Verify(shown.Select(index => new Hash(leaves[index])), tree.GetHash(size), factory));
        }
    }

    [Fact(DisplayName = "MerkleMultiInclusionProof for one leaf should hold the hashes of that leaf's inclusion path, ordered by position")]
    public void MerkleMultiInclusionProofForOneLeafShouldHoldInclusionPath()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(29));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);

        // When / Then
        for (int index = 0; index < leaves.Length; index++)
        {
            MerkleMultiInclusionProof multi = tree.GetMultiInclusionProof([index]);
            MerkleInclusionProof single = tree.GetInclusionProof(index);

            Assert.Equal(single.Path.Order(), multi.Path.Order());
            Assert.True(multi.Verify([leaves[index]], tree.Hash, algorithm));
        }
    }

    [Fact(DisplayName = "MerkleMultiInclusionProof should be empty when every leaf is shown, and grow smaller as more leaves are shown")]
    public void MerkleMultiInclusionProofShouldShrinkAsMoreLeavesAreShown()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(32));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);

        // When
        MerkleMultiInclusionProof all = tree.GetMultiInclusionProof(Enumerable.Range(0, 32));
        MerkleMultiInclusionProof half = tree.GetMultiInclusionProof(Enumerable.Range(0, 16));
        MerkleMultiInclusionProof one = tree.GetMultiInclusionProof([0]);

        // Then
        Assert.Empty(all.Path);
        Assert.True(all.Verify(leaves, tree.Hash, algorithm));
        Assert.Single(half.Path);
        Assert.Equal(5, one.Path.Count);
    }

    [Fact(DisplayName = "MerkleMultiInclusionProof should not verify changed, moved, dropped or extra leaves, or a tampered path")]
    public void MerkleMultiInclusionProofShouldNotVerifyTampering()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(23));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);
        int[] shown = [2, 3, 9, 17];
        MerkleMultiInclusionProof proof = tree.GetMultiInclusionProof(shown);
        Hash[] shownLeaves = [.. shown.Select(index => leaves[index])];
        Hash[] path = [.. proof.Path];
        long[] indexes = [.. proof.LeafIndexes];

        // When / Then
        Assert.True(proof.Verify(shownLeaves, tree.Hash, algorithm));
        Assert.False(proof.Verify([shownLeaves[0], leaves[4], shownLeaves[2], shownLeaves[3]], tree.Hash, algorithm));
        Assert.False(proof.Verify([shownLeaves[1], shownLeaves[0], shownLeaves[2], shownLeaves[3]], tree.Hash, algorithm));
        Assert.False(proof.Verify(shownLeaves[..3], tree.Hash, algorithm));
        Assert.False(proof.Verify([.. shownLeaves, leaves[20]], tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(23, [2, 4, 9, 17], path).Verify(shownLeaves, tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(23, indexes, path[..^1]).Verify(shownLeaves, tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(23, indexes, [.. path, path[0]]).Verify(shownLeaves, tree.Hash, algorithm));
        // Why: as for inclusion proofs, the tree size is bound to the root by the caller; another size whose proof has the same shape, such as
        // 22 here, also verifies, so the size must be one that changes it.
        Assert.False(new MerkleMultiInclusionProof(18, indexes, path).Verify(shownLeaves, tree.Hash, algorithm));

        for (int position = 0; position < path.Length; position++)
        {
            Hash[] tampered = [.. path];
            byte[] bytes = Bytes(tampered[position]);
            bytes[0] ^= 0x01;
            tampered[position] = new Hash(bytes);

            Assert.False(new MerkleMultiInclusionProof(23, indexes, tampered).Verify(shownLeaves, tree.Hash, algorithm));
        }
    }

    [Fact(DisplayName = "MerkleMultiInclusionProof should not verify malformed indexes, hashes of the wrong length, or the wrong algorithm")]
    public void MerkleMultiInclusionProofShouldNotVerifyMalformedProofs()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(10));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);
        MerkleMultiInclusionProof proof = tree.GetMultiInclusionProof([1, 6]);
        Hash[] path = [.. proof.Path];
        Hash[] shownLeaves = [leaves[1], leaves[6]];

        // When / Then
        Assert.False(new MerkleMultiInclusionProof(10, [6, 1], path).Verify([leaves[6], leaves[1]], tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(10, [1, 1], path).Verify([leaves[1], leaves[1]], tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(10, [1, 10], path).Verify(shownLeaves, tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(10, [-1, 6], path).Verify(shownLeaves, tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(10, [], path).Verify([], tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(0, [], []).Verify([], tree.Hash, algorithm));
        Assert.False(new MerkleMultiInclusionProof(10, [1, 6], [new Hash(Bytes(path[0])[..31]), .. path[1..]]).Verify(shownLeaves, tree.Hash, algorithm));
        Assert.False(proof.Verify(shownLeaves, new Hash(Bytes(tree.Hash)[..31]), algorithm));
        Assert.False(proof.Verify(shownLeaves, tree.Hash, SHA512.Create));
    }

    [Fact(DisplayName = "MerkleMultiInclusionProof should verify the values of a generic tree, by either hash route")]
    public void MerkleMultiInclusionProofShouldVerifyGenericValues()
    {
        // Given
        MerkleNode[] nodes = Enumerable.Range(0, 13).Select(index => new MerkleNode($"node{index}", index, DateTime.UnixEpoch, Guid.Empty)).ToArray();
        MerkleTree<MerkleNode> tree = MerkleTree.Create(nodes, SHA256.Create);
        using SHA256 shared = SHA256.Create();

        // When
        MerkleMultiInclusionProof proof = tree.GetMultiInclusionProof([11, 0, 5]);

        // Then
        Assert.True(proof.Verify([nodes[0], nodes[5], nodes[11]], tree.Hash, SHA256.Create));
        Assert.True(proof.Verify([nodes[0], nodes[5], nodes[11]], tree.Hash, shared));
        Assert.False(proof.Verify([nodes[0], nodes[6], nodes[11]], tree.Hash, SHA256.Create));
        Assert.Equal(tree.ToMerkleTree().GetMultiInclusionProof([0, 5, 11]).Path, proof.Path);
    }

    [Fact(DisplayName = "MerkleTree.GetMultiInclusionProof should refuse no indexes, repeated indexes, and indexes outside the tree")]
    public void MerkleTreeGetMultiInclusionProofShouldRefuseBadIndexes()
    {
        // Given
        MerkleTree tree = MerkleTree.Create(Hashes(RandomLeaves(5)), SHA256.Create);

        // When / Then
        Assert.Throws<ArgumentNullException>(() => tree.GetMultiInclusionProof(null!));
        Assert.Throws<ArgumentException>(() => tree.GetMultiInclusionProof([]));
        Assert.Throws<ArgumentException>(() => tree.GetMultiInclusionProof([2, 2]));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetMultiInclusionProof([5]));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetMultiInclusionProof([-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetMultiInclusionProof([3], 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetMultiInclusionProof([0], 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleMultiInclusionProof(-1, [], []));
        Assert.Throws<ArgumentNullException>(() => new MerkleMultiInclusionProof(1, null!, []));
        Assert.Throws<ArgumentNullException>(() => new MerkleMultiInclusionProof(1, [], null!));
    }

    private static byte[][] RandomLeaves(int count) =>
        Enumerable.Range(0, count).Select(_ => RandomNumberGenerator.GetBytes(Random.Shared.Next(0, 48))).ToArray();

    private static Hash[] Hashes(IEnumerable<byte[]> values) => values.Select(value => new Hash(value)).ToArray();

    private static byte[] Bytes(Hash hash) => hash.AsReadOnlySpan().ToArray();
}
