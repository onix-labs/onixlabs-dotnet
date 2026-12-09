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

public sealed class MerkleTreeGenericTests
{
    private static readonly MerkleNode[] Nodes = Enumerable
        .Range(0, 13)
        .Select(index => new MerkleNode($"node{index}", index, DateTime.UnixEpoch.AddDays(index), Guid.Empty))
        .ToArray();

    [Fact(DisplayName = "MerkleTree<T> should have the root of a non-generic tree whose leaf entries are the values' hashes")]
    public void MerkleTreeGenericShouldMatchNonGenericTreeOfValueHashes()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Rfc9162MerkleReference reference = new(SHA256.HashData);
        byte[][] entries = Nodes.Select(node => node.ComputeHash(algorithm).AsReadOnlySpan().ToArray()).ToArray();

        // When
        MerkleTree<MerkleNode> tree = MerkleTree.Create(Nodes, algorithm);

        // Then
        Assert.Equal(reference.Mth(entries), tree.Hash.AsReadOnlySpan().ToArray());
        Assert.Equal(MerkleTree.Create(entries.Select(entry => new Hash(entry)), algorithm).Hash, tree.Hash);
        Assert.Equal(Nodes, tree.GetLeafValues());
        Assert.Equal(entries.Select(entry => new Hash(entry)), tree.GetLeafHashes());
    }

    [Fact(DisplayName = "MerkleTree<T>.ToMerkleTree should give a non-generic tree with the same leaves, root and proofs")]
    public void MerkleTreeGenericToMerkleTreeShouldGiveEquivalentTree()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree<MerkleNode> tree = MerkleTree.Create(Nodes, algorithm);

        // When
        MerkleTree nonGeneric = tree.ToMerkleTree();

        // Then
        Assert.Equal(tree.Hash, nonGeneric.Hash);
        Assert.Equal(tree.Count, nonGeneric.Count);
        Assert.Equal(tree.GetLeafHashes(), nonGeneric.GetLeafHashes());
        Assert.Equal(tree.GetInclusionProof(7).Path, nonGeneric.GetInclusionProof(7).Path);
        Assert.Equal(tree.GetConsistencyProof(5).Path, nonGeneric.GetConsistencyProof(5).Path);
    }

    [Fact(DisplayName = "MerkleTree<T> proofs should verify the values they were made for, and no others")]
    public void MerkleTreeGenericProofsShouldVerifyTheirValues()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree<MerkleNode> tree = MerkleTree.Create(Nodes, SHA256.Create);

        // When / Then
        for (int index = 0; index < Nodes.Length; index++)
        {
            MerkleInclusionProof proof = tree.GetInclusionProof(index);

            Assert.True(proof.Verify(Nodes[index], tree.Hash, algorithm));
            Assert.True(proof.Verify(Nodes[index], tree.Hash, SHA256.Create));
            Assert.True(proof.Verify(Nodes[index].ComputeHash(algorithm), tree.Hash, algorithm));
            Assert.False(proof.Verify(Nodes[(index + 1) % Nodes.Length], tree.Hash, algorithm));
        }

        Assert.True(tree.GetConsistencyProof(4).Verify(tree.GetHash(4), tree.Hash, algorithm));
    }

    [Fact(DisplayName = "MerkleTree<T>.Add should give the tree created from all the values, and leave the original unchanged")]
    public void MerkleTreeGenericAddShouldMatchCreatedTree()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree<MerkleNode> original = MerkleTree.Create(Nodes[..5], algorithm);
        Hash originalHash = original.Hash;

        // When
        MerkleTree<MerkleNode> extended = original.Add(Nodes[5]).AddRange(Nodes[6..]);

        // Then
        Assert.Equal(MerkleTree.Create(Nodes, algorithm), extended);
        Assert.Equal(Nodes, extended.GetLeafValues());
        Assert.Equal(Nodes[..5], original.GetLeafValues());
        Assert.Equal(originalHash, original.Hash);
        Assert.Equal(originalHash, extended.GetHash(5));
    }

    [Fact(DisplayName = "Identical MerkleTree<T>s should be considered equal, and different ones should not")]
    public void MerkleTreeGenericEqualityShouldFollowRootHash()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree<MerkleNode> a = MerkleTree.Create(Nodes, algorithm);
        MerkleTree<MerkleNode> b = MerkleTree.Create(Nodes, SHA256.Create);
        MerkleTree<MerkleNode> c = MerkleTree.Create(Nodes[1..], algorithm);

        // When / Then
        Assert.True(a == b);
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a != c);
        Assert.Equal(a.Hash.ToString(), a.ToString());
    }

    [Fact(DisplayName = "MerkleTree<T>.GetLeafValues should return a list that cannot be modified")]
    public void MerkleTreeGenericGetLeafValuesShouldReturnListThatCannotBeModified()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree<MerkleNode> tree = MerkleTree.Create(Nodes, algorithm);

        // When
        IList<MerkleNode> values = Assert.IsAssignableFrom<IList<MerkleNode>>(tree.GetLeafValues());

        // Then
        Assert.Throws<NotSupportedException>(() => values[0] = Nodes[1]);
        Assert.Throws<NotSupportedException>(() => values.Add(Nodes[1]));
    }

    [Fact(DisplayName = "MerkleTree<T> with no values should have the hash of no bytes as its root")]
    public void MerkleTreeGenericWithNoValuesShouldHaveHashOfNoBytesAsRoot()
    {
        // Given / When
        using SHA256 algorithm = SHA256.Create();
        MerkleTree<MerkleNode> tree = MerkleTree.Create(Array.Empty<MerkleNode>(), algorithm);

        // Then
        Assert.Equal(0, tree.Count);
        Assert.Equal(SHA256.HashData([]), tree.Hash.AsReadOnlySpan().ToArray());
        Assert.Empty(tree.GetLeafValues());
    }
}
