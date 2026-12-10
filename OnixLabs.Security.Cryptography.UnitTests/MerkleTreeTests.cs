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
using System.Threading.Tasks;
using OnixLabs.Security.Cryptography.UnitTests.Data;

namespace OnixLabs.Security.Cryptography.UnitTests;

public sealed class MerkleTreeTests
{
    private static readonly byte[][] ReferenceLeaves =
    [
        [],
        [0x00],
        [0x10],
        [0x20, 0x21],
        [0x30, 0x31],
        [0x40, 0x41, 0x42, 0x43],
        [0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57],
        [0x60, 0x61, 0x62, 0x63, 0x64, 0x65, 0x66, 0x67, 0x68, 0x69, 0x6a, 0x6b, 0x6c, 0x6d, 0x6e, 0x6f]
    ];

    // Why: these are the Certificate Transparency reference roots for sizes 0 to 8, published in transparency-dev/merkle v0.0.2,
    // testonly/constants.go, RootHashes(), and earlier in Google's certificate-transparency merkle tests.
    private static readonly string[] ReferenceRoots =
    [
        "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
        "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d",
        "fac54203e7cc696cf0dfcb42c92a1d9dbaf70ad9e621f4bd8d98662f00e3c125",
        "aeb6bcfe274b70a14fb067a5e5578264db0fa9b51af5e0ba159158f329e06e77",
        "d37ee418976dd95753c1c73862b9398fa2a2cf9b4ff0fdfe8b30cd95209614b7",
        "4e3bbb1f7b478dcfe71fb631631519a3bca12c9aefca1612bfce4c13a86264d4",
        "76e67dadbcdf1e10e1b74ddc608abd2f98dfb16fbce75277b5232a127f2087ef",
        "ddb89be403809e325750d3d263cd78929c2942b7942a34b77e122c9594a74c8c",
        "5dc9da79a70659a9ad559cb701ded9a2ab9d823aad2f4960cfe370eff4604328"
    ];

    public static TheoryData<string> Algorithms => ["SHA256", "SHA384", "SHA512"];

    // Why: these are the Certificate Transparency reference inclusion proofs, published in transparency-dev/merkle v0.0.2,
    // proof/verify_test.go, inclusionProofs, which numbers leaves from one; the indexes here are from zero.
    public static TheoryData<int, int, string[]> ReferenceInclusionProofs => new()
    {
        { 0, 1, [] },
        {
            0, 8,
            [
                "96a296d224f285c67bee93c30f8a309157f0daa35dc5b87e410b78630a09cfc7",
                "5f083f0a1a33ca076a95279832580db3e0ef4584bdff1f54c8a360f50de3031e",
                "6b47aaf29ee3c2af9af889bc1fb9254dabd31177f16232dd6aab035ca39bf6e4"
            ]
        },
        {
            5, 8,
            [
                "bc1a0643b12e4d2d7c77918f44e0f4f79a838b6cf9ec5b5c283e1f4d88599e6b",
                "ca854ea128ed050b41b35ffc1b87b8eb2bde461e9e3b5596ece6b9d5975a0ae0",
                "d37ee418976dd95753c1c73862b9398fa2a2cf9b4ff0fdfe8b30cd95209614b7"
            ]
        },
        { 2, 3, ["fac54203e7cc696cf0dfcb42c92a1d9dbaf70ad9e621f4bd8d98662f00e3c125"] },
        {
            1, 5,
            [
                "6e340b9cffb37a989ca544e6bb780a2c78901d3fb33738768511a30617afa01d",
                "5f083f0a1a33ca076a95279832580db3e0ef4584bdff1f54c8a360f50de3031e",
                "bc1a0643b12e4d2d7c77918f44e0f4f79a838b6cf9ec5b5c283e1f4d88599e6b"
            ]
        }
    };

    // Why: these are the Certificate Transparency reference consistency proofs, published in transparency-dev/merkle v0.0.2,
    // proof/verify_test.go, consistencyProofs.
    public static TheoryData<int, int, string[]> ReferenceConsistencyProofs => new()
    {
        { 1, 1, [] },
        {
            1, 8,
            [
                "96a296d224f285c67bee93c30f8a309157f0daa35dc5b87e410b78630a09cfc7",
                "5f083f0a1a33ca076a95279832580db3e0ef4584bdff1f54c8a360f50de3031e",
                "6b47aaf29ee3c2af9af889bc1fb9254dabd31177f16232dd6aab035ca39bf6e4"
            ]
        },
        {
            6, 8,
            [
                "0ebc5d3437fbe2db158b9f126a1d118e308181031d0a949f8dededebc558ef6a",
                "ca854ea128ed050b41b35ffc1b87b8eb2bde461e9e3b5596ece6b9d5975a0ae0",
                "d37ee418976dd95753c1c73862b9398fa2a2cf9b4ff0fdfe8b30cd95209614b7"
            ]
        },
        {
            2, 5,
            [
                "5f083f0a1a33ca076a95279832580db3e0ef4584bdff1f54c8a360f50de3031e",
                "bc1a0643b12e4d2d7c77918f44e0f4f79a838b6cf9ec5b5c283e1f4d88599e6b"
            ]
        },
        {
            6, 7,
            [
                "0ebc5d3437fbe2db158b9f126a1d118e308181031d0a949f8dededebc558ef6a",
                "b08693ec2e721597130641e8211e7eedccb4c26413963eee6c1e2ed16ffb1a5f",
                "d37ee418976dd95753c1c73862b9398fa2a2cf9b4ff0fdfe8b30cd95209614b7"
            ]
        }
    };

    [Fact(DisplayName = "MerkleTree roots should match the Certificate Transparency reference roots for every size from 0 to 8")]
    public void MerkleTreeRootsShouldMatchReferenceRoots()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(ReferenceLeaves), algorithm);

        // When
        string[] actual = Enumerable.Range(0, ReferenceLeaves.Length + 1).Select(size => tree.GetHash(size).ToString()).ToArray();

        // Then
        Assert.Equal(ReferenceRoots, actual);
        Assert.Equal(ReferenceRoots[^1], tree.Hash.ToString());
    }

    [Theory(DisplayName = "MerkleTree inclusion proofs should match the Certificate Transparency reference inclusion proofs")]
    [MemberData(nameof(ReferenceInclusionProofs))]
    public void MerkleTreeInclusionProofsShouldMatchReferenceProofs(int index, int size, string[] expected)
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(ReferenceLeaves), algorithm);

        // When
        MerkleInclusionProof proof = tree.GetInclusionProof(index, size);

        // Then
        Assert.Equal(expected, proof.Path.Select(hash => hash.ToString()));
        Assert.True(proof.Verify(new Hash(ReferenceLeaves[index]), Hash.Parse(ReferenceRoots[size]), algorithm));
    }

    [Theory(DisplayName = "MerkleTree consistency proofs should match the Certificate Transparency reference consistency proofs")]
    [MemberData(nameof(ReferenceConsistencyProofs))]
    public void MerkleTreeConsistencyProofsShouldMatchReferenceProofs(int fromSize, int toSize, string[] expected)
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(ReferenceLeaves), algorithm);

        // When
        MerkleConsistencyProof proof = tree.GetConsistencyProof(fromSize, toSize);

        // Then
        Assert.Equal(expected, proof.Path.Select(hash => hash.ToString()));
        Assert.True(proof.Verify(Hash.Parse(ReferenceRoots[fromSize]), Hash.Parse(ReferenceRoots[toSize]), algorithm));
    }

    [Theory(DisplayName = "MerkleTree should reproduce every root and proof of the transparency-dev/merkle oracle's small tree")]
    [MemberData(nameof(Algorithms))]
    public void MerkleTreeShouldReproduceOracleSmallTree(string algorithmName)
    {
        // Given
        Rfc9162MerkleVectors.AlgorithmVectors vectors = Rfc9162MerkleVectors.Get(algorithmName);
        using HashAlgorithm algorithm = CreateAlgorithm(algorithmName);
        MerkleTree tree = MerkleTree.Create(Hashes(vectors.SmallLeaves), algorithm);

        // When / Then
        for (int size = 0; size < vectors.Roots.Length; size++)
            Assert.Equal(vectors.Roots[size], Bytes(tree.GetHash(size)));

        AssertInclusionVectors(tree, vectors.SmallLeaves, vectors.Roots, vectors.Inclusion, algorithm);
        AssertConsistencyVectors(tree, vectors.Roots, vectors.Consistency, algorithm);
    }

    [Theory(DisplayName = "MerkleTree should reproduce the root and sampled proofs of the transparency-dev/merkle oracle's large tree")]
    [MemberData(nameof(Algorithms))]
    public void MerkleTreeShouldReproduceOracleLargeTree(string algorithmName)
    {
        // Given
        Rfc9162MerkleVectors.AlgorithmVectors vectors = Rfc9162MerkleVectors.Get(algorithmName);
        using HashAlgorithm algorithm = CreateAlgorithm(algorithmName);
        MerkleTree tree = MerkleTree.Create(Hashes(vectors.LargeLeaves), algorithm);
        byte[][] roots = Enumerable.Range(0, tree.Count + 1).Select(size => Bytes(tree.GetHash(size))).ToArray();

        // When / Then
        Assert.Equal(vectors.LargeRoot, Bytes(tree.Hash));
        AssertInclusionVectors(tree, vectors.LargeLeaves, roots, vectors.LargeInclusion, algorithm);
        AssertConsistencyVectors(tree, roots, vectors.LargeConsistency, algorithm);
    }

    [Theory(DisplayName = "MerkleTree should match RFC 9162's recursive definitions for every root and proof up to 64 leaves")]
    [MemberData(nameof(Algorithms))]
    public void MerkleTreeShouldMatchRfcDefinitionsUpTo64Leaves(string algorithmName)
    {
        // Given
        const int maximumSize = 64;
        byte[][] leaves = RandomLeaves(maximumSize);
        using HashAlgorithm algorithm = CreateAlgorithm(algorithmName);
        Rfc9162MerkleReference reference = new(CreateHashFunction(algorithmName));
        MerkleTree tree = MerkleTree.Create(Hashes(leaves), algorithm);

        // When / Then
        for (int size = 0; size <= maximumSize; size++)
        {
            byte[][] prefix = leaves[..size];
            Hash root = tree.GetHash(size);

            Assert.Equal(reference.Mth(prefix), Bytes(root));

            for (int index = 0; index < size; index++)
            {
                MerkleInclusionProof proof = tree.GetInclusionProof(index, size);

                Assert.Equal(reference.Path(index, prefix), proof.Path.Select(Bytes));
                Assert.True(proof.Verify(new Hash(leaves[index]), root, algorithm));
            }

            for (int fromSize = 1; fromSize < size; fromSize++)
            {
                MerkleConsistencyProof proof = tree.GetConsistencyProof(fromSize, size);

                Assert.Equal(reference.Proof(fromSize, prefix), proof.Path.Select(Bytes));
                Assert.True(proof.Verify(tree.GetHash(fromSize), root, algorithm));
            }
        }
    }

    [Fact(DisplayName = "MerkleTree built by adding one leaf at a time should equal the tree created from all the leaves")]
    public void MerkleTreeBuiltByAddingShouldEqualCreatedTree()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(100));
        MerkleTree tree = MerkleTree.Create([], algorithm);
        List<MerkleTree> history = [tree];

        // When
        foreach (Hash leaf in leaves)
        {
            tree = tree.Add(leaf);
            history.Add(tree);
        }

        // Then
        Assert.Equal(MerkleTree.Create(leaves, algorithm), tree);
        Assert.Equal(leaves, tree.GetLeafHashes());

        for (int size = 0; size <= leaves.Length; size++)
        {
            Assert.Equal(size, history[size].Count);
            Assert.Equal(tree.GetHash(size), history[size].Hash);
            Assert.Equal(MerkleTree.Create(leaves[..size], algorithm).Hash, history[size].Hash);
        }
    }

    [Fact(DisplayName = "MerkleTree.AddRange should leave the original tree unchanged")]
    public void MerkleTreeAddRangeShouldLeaveOriginalTreeUnchanged()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(20));
        MerkleTree original = MerkleTree.Create(leaves[..7], algorithm);
        Hash originalHash = original.Hash;

        // When
        MerkleTree extended = original.AddRange(leaves[7..]);
        MerkleTree unchanged = original.AddRange([]);

        // Then
        Assert.Equal(7, original.Count);
        Assert.Equal(originalHash, original.Hash);
        Assert.Equal(leaves[..7], original.GetLeafHashes());
        Assert.Equal(20, extended.Count);
        Assert.Equal(originalHash, extended.GetHash(7));
        Assert.Same(original, unchanged);
    }

    [Fact(DisplayName = "MerkleTree with an algorithm factory should give the same results as with a shared algorithm")]
    public void MerkleTreeWithFactoryShouldMatchSharedAlgorithm()
    {
        // Given
        using SHA256 shared = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(33));

        // When
        MerkleTree a = MerkleTree.Create(leaves, shared);
        MerkleTree b = MerkleTree.Create(leaves, SHA256.Create);

        // Then
        Assert.Equal(a.Hash, b.Hash);
        Assert.Equal(a.GetInclusionProof(17).Path, b.GetInclusionProof(17).Path);
        Assert.Equal(a.GetConsistencyProof(11).Path, b.GetConsistencyProof(11).Path);
        Assert.Equal(a.Add(leaves[0]).Hash, b.Add(leaves[0]).Hash);
        Assert.True(b.GetInclusionProof(17).Verify(leaves[17], b.Hash, SHA256.Create));
        Assert.True(b.GetConsistencyProof(11).Verify(b.GetHash(11), b.Hash, SHA256.Create));
    }

    [Fact(DisplayName = "MerkleTree should dispose the algorithms its factory creates, and not dispose a shared algorithm")]
    public void MerkleTreeShouldDisposeFactoryAlgorithmsOnly()
    {
        // Given
        using SHA256 shared = SHA256.Create();
        List<HashAlgorithm> created = [];
        Hash[] leaves = Hashes(RandomLeaves(9));

        // When
        MerkleTree fromFactory = MerkleTree.Create(leaves, () =>
        {
            SHA256 algorithm = SHA256.Create();
            created.Add(algorithm);
            return algorithm;
        });

        _ = fromFactory.Add(leaves[0]);
        _ = fromFactory.GetInclusionProof(3);
        _ = MerkleTree.Create(leaves, shared).Add(leaves[0]);

        // Then
        Assert.Equal(3, created.Count);
        Assert.All(created, algorithm => Assert.Throws<ObjectDisposedException>(() => algorithm.ComputeHash([])));
        Assert.NotEmpty(shared.ComputeHash([]));
    }

    [Fact(DisplayName = "MerkleTree should give the same results when used from many threads at once")]
    public void MerkleTreeShouldBeSafeToUseFromManyThreads()
    {
        // Given
        using SHA256 shared = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(200));
        MerkleTree sharedTree = MerkleTree.Create(leaves, shared);
        MerkleTree otherSharedTree = MerkleTree.Create(leaves[..150], shared);
        MerkleTree factoryTree = MerkleTree.Create(leaves, SHA256.Create);
        Hash[] expected = Enumerable.Range(1, 200).Select(size => MerkleTree.Create(leaves[..size], SHA256.Create).Hash).ToArray();
        bool[] results = new bool[2000];

        // When
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, iteration =>
        {
            int size = 1 + iteration % 200;
            int index = iteration % size;
            MerkleTree tree = (iteration % 3) switch
            {
                0 => sharedTree,
                1 => factoryTree,
                _ => size <= 150 ? otherSharedTree : sharedTree
            };

            results[iteration] = tree.GetHash(size) == expected[size - 1]
                                 && tree.GetInclusionProof(index, size).Verify(leaves[index], expected[size - 1], shared)
                                 && tree.GetConsistencyProof(index + 1, size).Verify(expected[index], expected[size - 1], SHA256.Create);
        });

        // Then
        Assert.All(results, Assert.True);
    }

    [Fact(DisplayName = "MerkleTree with no leaves should have the hash of no bytes as its root")]
    public void MerkleTreeWithNoLeavesShouldHaveHashOfNoBytesAsRoot()
    {
        // Given / When
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create([], algorithm);

        // Then
        Assert.Equal(0, tree.Count);
        Assert.Equal(SHA256.HashData([]), Bytes(tree.Hash));
        Assert.Empty(tree.GetLeafHashes());
        Assert.Empty(tree.GetConsistencyProof(0).Path);
    }

    [Fact(DisplayName = "MerkleTree inclusion proof should not verify a changed leaf")]
    public void MerkleTreeInclusionProofShouldNotVerifyChangedLeaf()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(13));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);

        // When / Then
        for (int index = 0; index < leaves.Length; index++)
        {
            MerkleInclusionProof proof = tree.GetInclusionProof(index);

            Assert.True(proof.Verify(leaves[index], tree.Hash, algorithm));
            Assert.False(proof.Verify(Flip(leaves[index].AsReadOnlySpan().ToArray(), 0), tree.Hash, algorithm));
            Assert.False(proof.Verify(new Hash([.. leaves[index].AsReadOnlySpan(), 0x00]), tree.Hash, algorithm));
        }
    }

    [Fact(DisplayName = "MerkleTree inclusion proof should not verify when any single path hash is changed")]
    public void MerkleTreeInclusionProofShouldNotVerifyWhenAnyPathHashIsChanged()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(21));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);

        // When / Then
        for (int index = 0; index < leaves.Length; index++)
        {
            MerkleInclusionProof proof = tree.GetInclusionProof(index);

            for (int position = 0; position < proof.Path.Count; position++)
            {
                Hash[] path = [.. proof.Path];
                path[position] = Flip(Bytes(path[position]), position);
                MerkleInclusionProof tampered = new(proof.LeafIndex, proof.TreeSize, path);

                Assert.False(tampered.Verify(leaves[index], tree.Hash, algorithm));
            }
        }
    }

    [Fact(DisplayName = "MerkleTree inclusion proof should not verify for another index, another size, or a malformed path")]
    public void MerkleTreeInclusionProofShouldNotVerifyForWrongIndexSizeOrPath()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(11));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);
        MerkleInclusionProof proof = tree.GetInclusionProof(6);
        Hash[] path = [.. proof.Path];

        // When / Then
        Assert.True(proof.Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(tree.GetInclusionProof(5).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(5, 11, path).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(7, 11, path).Verify(leaves[6], tree.Hash, algorithm));
        // Why: a proof binds the leaf to the root only together with the tree size, which the caller takes from the same trusted source as
        // the root. Another size whose path has the same shape, such as 12 here, also verifies, so the size must be one that changes it.
        Assert.False(new MerkleInclusionProof(6, 7, path).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(11, 11, path).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(12, 11, path).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(6, 11, path[..^1]).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(6, 11, [.. path, path[0]]).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(new MerkleInclusionProof(6, 11, [new Hash(Bytes(path[0])[..31]), .. path[1..]]).Verify(leaves[6], tree.Hash, algorithm));
        Assert.False(proof.Verify(leaves[6], new Hash(Bytes(tree.Hash)[..31]), algorithm));
        Assert.False(proof.Verify(leaves[6], tree.Hash, SHA512.Create));
    }

    [Fact(DisplayName = "MerkleTree inclusion proof should not let a node pass as a leaf")]
    public void MerkleTreeInclusionProofShouldNotLetNodePassAsLeaf()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(8));
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);
        MerkleTree leftHalf = MerkleTree.Create(leaves[..4], algorithm);
        MerkleTree rightHalf = MerkleTree.Create(leaves[4..], algorithm);

        // When
        MerkleTree nodesAsLeaves = MerkleTree.Create([leftHalf.Hash, rightHalf.Hash], algorithm);
        MerkleInclusionProof proof = new(0, 2, [rightHalf.Hash]);

        // Then
        Assert.NotEqual(tree.Hash, nodesAsLeaves.Hash);
        Assert.False(proof.Verify(leftHalf.Hash, tree.Hash, algorithm));
    }

    [Fact(DisplayName = "MerkleTree consistency proof should catch a dropped, swapped or rewritten entry before the earlier size")]
    public void MerkleTreeConsistencyProofShouldCatchChangesBeforeEarlierSize()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(30));
        Hash earlierRoot = MerkleTree.Create(leaves[..13], algorithm).Hash;
        Hash[] dropped = [.. leaves[..4], .. leaves[5..]];
        Hash[] swapped = [.. leaves];
        (swapped[2], swapped[9]) = (swapped[9], swapped[2]);
        Hash[] rewritten = [.. leaves];
        rewritten[12] = Flip(Bytes(rewritten[12]), 0);

        // When / Then
        Assert.True(MerkleTree.Create(leaves, algorithm).GetConsistencyProof(13).Verify(earlierRoot, MerkleTree.Create(leaves, algorithm).Hash, algorithm));

        foreach (Hash[] changed in new[] { dropped, swapped, rewritten })
        {
            MerkleTree later = MerkleTree.Create(changed, algorithm);
            Assert.False(later.GetConsistencyProof(13).Verify(earlierRoot, later.Hash, algorithm));
        }
    }

    [Fact(DisplayName = "MerkleTree consistency proof should be unaffected by entries added after the earlier size")]
    public void MerkleTreeConsistencyProofShouldBeUnaffectedByLaterEntries()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(13));
        MerkleTree earlier = MerkleTree.Create(leaves, algorithm);

        // When / Then
        for (int extra = 1; extra <= 20; extra++)
        {
            MerkleTree later = earlier.AddRange(Hashes(RandomLeaves(extra)));
            Assert.Equal(earlier.Hash, later.GetHash(13));
            Assert.True(later.GetConsistencyProof(13).Verify(earlier.Hash, later.Hash, algorithm));
        }
    }

    [Fact(DisplayName = "MerkleTree consistency proof should not verify when any single path hash is changed")]
    public void MerkleTreeConsistencyProofShouldNotVerifyWhenAnyPathHashIsChanged()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(RandomLeaves(21)), algorithm);

        // When / Then
        for (int fromSize = 1; fromSize < tree.Count; fromSize++)
        {
            MerkleConsistencyProof proof = tree.GetConsistencyProof(fromSize);

            for (int position = 0; position < proof.Path.Count; position++)
            {
                Hash[] path = [.. proof.Path];
                path[position] = Flip(Bytes(path[position]), position);
                MerkleConsistencyProof tampered = new(proof.FromSize, proof.ToSize, path);

                Assert.False(tampered.Verify(tree.GetHash(fromSize), tree.Hash, algorithm));
            }
        }
    }

    [Fact(DisplayName = "MerkleTree consistency proof should not verify with the wrong sizes, roots or path")]
    public void MerkleTreeConsistencyProofShouldNotVerifyWithWrongSizesRootsOrPath()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(RandomLeaves(21)), algorithm);
        MerkleConsistencyProof proof = tree.GetConsistencyProof(6);
        Hash[] path = [.. proof.Path];
        Hash fromRoot = tree.GetHash(6);

        // When / Then
        Assert.True(proof.Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(proof.Verify(tree.Hash, fromRoot, algorithm));
        Assert.False(proof.Verify(tree.GetHash(7), tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(6, 21, []).Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(7, 21, path).Verify(fromRoot, tree.Hash, algorithm));
        // Why: as for inclusion proofs, the sizes are bound to the roots by the caller; a later size that changes the path's shape is refused.
        Assert.False(new MerkleConsistencyProof(6, 8, path).Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(21, 6, path).Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(6, 21, path[..^1]).Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(6, 21, [.. path, path[0]]).Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(6, 21, [new Hash(Bytes(path[0])[..31]), .. path[1..]]).Verify(fromRoot, tree.Hash, algorithm));
        Assert.False(proof.Verify(fromRoot, tree.Hash, SHA384.Create));
    }

    [Fact(DisplayName = "MerkleTree consistency proof should treat equal sizes and the empty tree as RFC 9162's reference does")]
    public void MerkleTreeConsistencyProofShouldHandleEqualSizesAndEmptyTree()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(RandomLeaves(9)), algorithm);
        Hash otherRoot = tree.GetHash(8);

        // When / Then
        Assert.Empty(tree.GetConsistencyProof(9).Path);
        Assert.True(tree.GetConsistencyProof(9).Verify(tree.Hash, tree.Hash, algorithm));
        Assert.False(tree.GetConsistencyProof(9).Verify(otherRoot, tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(9, 9, [otherRoot]).Verify(tree.Hash, tree.Hash, algorithm));
        Assert.Empty(tree.GetConsistencyProof(0).Path);
        Assert.True(tree.GetConsistencyProof(0).Verify(tree.GetHash(0), tree.Hash, algorithm));
        Assert.False(new MerkleConsistencyProof(0, 9, [otherRoot]).Verify(tree.GetHash(0), tree.Hash, algorithm));
        Assert.False(tree.GetConsistencyProof(0).Verify(otherRoot, tree.Hash, algorithm));
        Assert.False(tree.GetConsistencyProof(0).Verify(tree.Hash, tree.Hash, algorithm));
        Assert.True(new MerkleConsistencyProof(0, 0, []).Verify(tree.GetHash(0), tree.GetHash(0), algorithm));
        Assert.False(new MerkleConsistencyProof(0, 0, []).Verify(tree.GetHash(0), otherRoot, algorithm));
        Assert.False(new MerkleConsistencyProof(0, 0, []).Verify(otherRoot, otherRoot, algorithm));
    }

    [Fact(DisplayName = "MerkleTree should give different roots for the leaf lists that collide under the 16.x MerkleTree rule")]
    public void MerkleTreeShouldNotCollideWhereOldRuleCollides()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        byte[][] leaves = Enumerable.Range(0, 4).Select(index => SHA256.HashData([(byte)index])).ToArray();
        byte[][] padded = [leaves[0], leaves[1], leaves[2], new byte[32]];
        byte[][] parents = [SHA256.HashData([.. leaves[0], .. leaves[1]]), SHA256.HashData([.. leaves[2], .. leaves[3]])];

        // When
        bool paddingCollidesUnderOldRule = OldRuleRoot(leaves[..3]).SequenceEqual(OldRuleRoot(padded));
        bool parentsCollideUnderOldRule = OldRuleRoot(leaves).SequenceEqual(OldRuleRoot(parents));

        // Then
        Assert.True(paddingCollidesUnderOldRule);
        Assert.True(parentsCollideUnderOldRule);
        Assert.NotEqual(MerkleTree.Create(Hashes(leaves[..3]), algorithm).Hash, MerkleTree.Create(Hashes(padded), algorithm).Hash);
        Assert.NotEqual(MerkleTree.Create(Hashes(leaves), algorithm).Hash, MerkleTree.Create(Hashes(parents), algorithm).Hash);
    }

    [Fact(DisplayName = "MerkleTree should refuse out-of-range indexes and counts")]
    public void MerkleTreeShouldRefuseOutOfRangeArguments()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(RandomLeaves(5)), algorithm);
        MerkleTree empty = MerkleTree.Create([], algorithm);

        // When / Then
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetHash(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetHash(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetInclusionProof(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetInclusionProof(5));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetInclusionProof(0, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetInclusionProof(3, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.GetInclusionProof(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetConsistencyProof(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetConsistencyProof(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetConsistencyProof(4, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => tree.GetConsistencyProof(1, 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleInclusionProof(-1, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleInclusionProof(0, -1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleConsistencyProof(-1, 1, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MerkleConsistencyProof(0, -1, []));
    }

    [Fact(DisplayName = "MerkleTree should refuse null arguments")]
    public void MerkleTreeShouldRefuseNullArguments()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create([], algorithm);

        // When / Then
        Assert.Throws<ArgumentNullException>(() => MerkleTree.Create(null!, algorithm));
        Assert.Throws<ArgumentNullException>(() => MerkleTree.Create([], (HashAlgorithm)null!));
        Assert.Throws<ArgumentNullException>(() => MerkleTree.Create([], (Func<HashAlgorithm>)null!));
        Assert.Throws<ArgumentNullException>(() => tree.AddRange(null!));
        Assert.Throws<ArgumentNullException>(() => new MerkleInclusionProof(0, 1, null!));
        Assert.Throws<ArgumentNullException>(() => new MerkleConsistencyProof(0, 1, null!));
        Assert.Throws<InvalidOperationException>(() => MerkleTree.Create([], () => null!));
    }

    [Fact(DisplayName = "Identical MerkleTrees should be considered equal, and different ones should not")]
    public void MerkleTreeEqualityShouldFollowRootHash()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Hashes(RandomLeaves(10));
        MerkleTree a = MerkleTree.Create(leaves, algorithm);
        MerkleTree b = MerkleTree.Create(leaves, SHA256.Create);
        MerkleTree c = MerkleTree.Create(leaves[..9], algorithm);

        // When / Then
        Assert.True(a == b);
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(a != c);
        Assert.False(a.Equals(c));
        Assert.False(a.Equals(null));
        Assert.Equal(a.Hash.ToString(), a.ToString());
        Assert.Equal(Bytes(a.Hash), a.AsReadOnlySpan().ToArray());
    }

    [Fact(DisplayName = "MerkleTree.GetLeafHashes should return a list that cannot be modified")]
    public void MerkleTreeGetLeafHashesShouldReturnListThatCannotBeModified()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        MerkleTree tree = MerkleTree.Create(Hashes(RandomLeaves(3)), algorithm);

        // When
        IList<Hash> leafHashes = Assert.IsAssignableFrom<IList<Hash>>(tree.GetLeafHashes());

        // Then
        Assert.Throws<NotSupportedException>(() => leafHashes[0] = default);
        Assert.Throws<NotSupportedException>(() => leafHashes.Add(default));
    }

    [Fact(DisplayName = "MerkleTree should build and read back a tree of one million leaves")]
    public void MerkleTreeShouldBuildAndReadBackOneMillionLeaves()
    {
        // Given
        using SHA256 algorithm = SHA256.Create();
        Hash[] leaves = Enumerable.Range(0, 1_000_000).Select(index => new Hash(BitConverter.GetBytes(index))).ToArray();

        // When
        MerkleTree tree = MerkleTree.Create(leaves, algorithm);
        MerkleInclusionProof proof = tree.GetInclusionProof(765_432);

        // Then
        Assert.Equal(leaves, tree.GetLeafHashes());
        Assert.Equal(20, proof.Path.Count);
        Assert.True(proof.Verify(leaves[765_432], tree.Hash, algorithm));
        Assert.True(tree.GetConsistencyProof(999_999).Verify(tree.GetHash(999_999), tree.Hash, algorithm));
    }

    private static void AssertInclusionVectors(
        MerkleTree tree,
        byte[][] leaves,
        byte[][] roots,
        IEnumerable<Rfc9162MerkleVectors.InclusionVector> vectors,
        HashAlgorithm algorithm)
    {
        foreach (Rfc9162MerkleVectors.InclusionVector vector in vectors)
        {
            MerkleInclusionProof proof = tree.GetInclusionProof(vector.Index, vector.Size);
            MerkleInclusionProof fromOracle = new(vector.Index, vector.Size, Hashes(vector.Path));

            Assert.Equal(vector.Path, proof.Path.Select(Bytes));
            Assert.True(fromOracle.Verify(new Hash(leaves[vector.Index]), new Hash(roots[vector.Size]), algorithm));
        }
    }

    private static void AssertConsistencyVectors(
        MerkleTree tree,
        byte[][] roots,
        IEnumerable<Rfc9162MerkleVectors.ConsistencyVector> vectors,
        HashAlgorithm algorithm)
    {
        foreach (Rfc9162MerkleVectors.ConsistencyVector vector in vectors)
        {
            MerkleConsistencyProof proof = tree.GetConsistencyProof(vector.From, vector.To);
            MerkleConsistencyProof fromOracle = new(vector.From, vector.To, Hashes(vector.Path));

            Assert.Equal(vector.Path, proof.Path.Select(Bytes));
            Assert.True(fromOracle.Verify(new Hash(roots[vector.From]), new Hash(roots[vector.To]), algorithm));
        }
    }

    private static byte[] OldRuleRoot(byte[][] leaves)
    {
        // Why: the rule of the 16.x MerkleTree, which 17.0.0 replaced: odd levels padded with an all-zero hash, and nodes hashed with no prefix.
        List<byte[]> level = [.. leaves];

        while (level.Count > 1)
        {
            if (level.Count % 2 is not 0) level.Add(new byte[32]);
            level = Enumerable.Range(0, level.Count / 2).Select(index => SHA256.HashData([.. level[2 * index], .. level[2 * index + 1]])).ToList();
        }

        return level[0];
    }

    private static HashAlgorithm CreateAlgorithm(string name) => name switch
    {
        "SHA256" => SHA256.Create(),
        "SHA384" => SHA384.Create(),
        "SHA512" => SHA512.Create(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static Func<byte[], byte[]> CreateHashFunction(string name) => name switch
    {
        "SHA256" => SHA256.HashData,
        "SHA384" => SHA384.HashData,
        "SHA512" => SHA512.HashData,
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static byte[][] RandomLeaves(int count) =>
        Enumerable.Range(0, count).Select(_ => RandomNumberGenerator.GetBytes(Random.Shared.Next(0, 48))).ToArray();

    private static Hash[] Hashes(IEnumerable<byte[]> values) => values.Select(value => new Hash(value)).ToArray();

    private static byte[] Bytes(Hash hash) => hash.AsReadOnlySpan().ToArray();

    private static Hash Flip(byte[] value, int position)
    {
        if (value.Length is 0) return new Hash([0x01]);

        value[position % value.Length] ^= 0x01;
        return new Hash(value);
    }
}
