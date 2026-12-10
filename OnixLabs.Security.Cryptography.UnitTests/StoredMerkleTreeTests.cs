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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace OnixLabs.Security.Cryptography.UnitTests;

public sealed class StoredMerkleTreeTests
{
    [Fact(DisplayName = "StoredMerkleTree should give exactly the roots and proofs of MerkleTree, at every size up to 64, from the subtrees a frontier reports")]
    public async Task StoredMerkleTreeShouldMatchMerkleTreeUpTo64Leaves()
    {
        // Given
        CancellationToken token = TestContext.Current.CancellationToken;
        Hash[] leaves = RandomLeaves(64);
        MerkleTree tree = MerkleTree.Create(leaves, SHA256.Create);
        SubtreeStore store = SubtreeStore.FromFrontier(leaves);
        StoredMerkleTree stored = new(store.GetAsync, SHA256.Create);

        // When / Then
        for (int size = 0; size <= leaves.Length; size++)
        {
            Assert.Equal(tree.GetHash(size), await stored.GetHashAsync(size, token));

            for (int index = 0; index < size; index++)
                Assert.Equal(tree.GetInclusionProof(index, size).Path, (await stored.GetInclusionProofAsync(index, size, token)).Path);

            for (int fromSize = 0; fromSize <= size; fromSize++)
                Assert.Equal(tree.GetConsistencyProof(fromSize, size).Path, (await stored.GetConsistencyProofAsync(fromSize, size, token)).Path);
        }
    }

    [Fact(DisplayName = "StoredMerkleTree should give the same roots and proofs as MerkleTree on a tree of 300 leaves, sampled")]
    public async Task StoredMerkleTreeShouldMatchMerkleTreeOnLargerTree()
    {
        // Given
        CancellationToken token = TestContext.Current.CancellationToken;
        Hash[] leaves = RandomLeaves(300);
        MerkleTree tree = MerkleTree.Create(leaves, SHA256.Create);
        SubtreeStore store = SubtreeStore.FromFrontier(leaves);
        StoredMerkleTree stored = new(store.GetAsync, SHA256.Create);

        // When / Then
        for (int sample = 0; sample < 300; sample++)
        {
            int size = 1 + Random.Shared.Next(leaves.Length);
            int index = Random.Shared.Next(size);
            int fromSize = Random.Shared.Next(size + 1);
            int[] shown = Enumerable.Range(0, size).Where(_ => Random.Shared.Next(4) is 0).DefaultIfEmpty(index).ToArray();

            Assert.Equal(tree.GetHash(size), await stored.GetHashAsync(size, token));
            Assert.Equal(tree.GetInclusionProof(index, size).Path, (await stored.GetInclusionProofAsync(index, size, token)).Path);
            Assert.Equal(tree.GetConsistencyProof(fromSize, size).Path, (await stored.GetConsistencyProofAsync(fromSize, size, token)).Path);
            Assert.Equal(
                tree.GetMultiInclusionProof(shown, size).Path,
                (await stored.GetMultiInclusionProofAsync(shown.Select(item => (long)item), size, token)).Path);
        }
    }

    [Fact(DisplayName = "StoredMerkleTree should fetch once per operation, only reported subtrees, and no more than RFC 9162's bounds allow")]
    public async Task StoredMerkleTreeShouldFetchOnceWithinBounds()
    {
        // Given
        CancellationToken token = TestContext.Current.CancellationToken;
        Hash[] leaves = RandomLeaves(200);
        SubtreeStore store = SubtreeStore.FromFrontier(leaves);
        StoredMerkleTree stored = new(store.GetAsync, SHA256.Create);

        // When / Then
        for (int size = 1; size <= leaves.Length; size++)
        {
            int bound = 2 * (BitOperations.Log2((uint)size) + 1);

            store.Calls.Clear();
            _ = await stored.GetHashAsync(size, token);
            _ = await stored.GetInclusionProofAsync(size / 2, size, token);
            _ = await stored.GetConsistencyProofAsync(size / 3, size, token);

            Assert.InRange(store.Calls.Count, 1, 3);
            Assert.All(store.Calls, call => Assert.InRange(call.Count, 1, bound));
            Assert.All(store.Calls, call => Assert.Equal(call.Count, call.Distinct().Count()));
        }
    }

    [Fact(DisplayName = "StoredMerkleTree should not call the fetch function when nothing needs fetching")]
    public async Task StoredMerkleTreeShouldNotFetchWhenNothingIsNeeded()
    {
        // Given
        CancellationToken token = TestContext.Current.CancellationToken;
        int calls = 0;
        StoredMerkleTree stored = new((_, _) =>
        {
            calls++;
            return ValueTask.FromResult<IReadOnlyList<Hash>>([]);
        }, SHA256.Create);

        // When
        Hash emptyRoot = await stored.GetHashAsync(0, token);
        MerkleInclusionProof singleLeaf = await stored.GetInclusionProofAsync(0, 1, token);
        MerkleConsistencyProof fromEmpty = await stored.GetConsistencyProofAsync(0, 10, token);
        MerkleConsistencyProof sameSize = await stored.GetConsistencyProofAsync(10, 10, token);

        // Then
        Assert.Equal(0, calls);
        Assert.Equal(SHA256.HashData([]), emptyRoot.AsReadOnlySpan().ToArray());
        Assert.Empty(singleLeaf.Path);
        Assert.Empty(fromEmpty.Path);
        Assert.Empty(sameSize.Path);
    }

    [Fact(DisplayName = "StoredMerkleTree proofs should verify against the roots of the tree they were made from")]
    public async Task StoredMerkleTreeProofsShouldVerify()
    {
        // Given
        CancellationToken token = TestContext.Current.CancellationToken;
        Hash[] leaves = RandomLeaves(37);
        SubtreeStore store = SubtreeStore.FromFrontier(leaves);
        using SHA256 shared = SHA256.Create();
        StoredMerkleTree stored = new(store.GetAsync, shared);
        Hash root = await stored.GetHashAsync(37, token);

        // When
        MerkleInclusionProof inclusion = await stored.GetInclusionProofAsync(20, 37, token);
        MerkleConsistencyProof consistency = await stored.GetConsistencyProofAsync(13, 37, token);
        MerkleMultiInclusionProof multi = await stored.GetMultiInclusionProofAsync([30, 2, 17], 37, token);

        // Then
        Assert.True(inclusion.Verify(leaves[20], root, SHA256.Create));
        Assert.True(consistency.Verify(await stored.GetHashAsync(13, token), root, SHA256.Create));
        Assert.Equal([2L, 17L, 30L], multi.LeafIndexes);
        Assert.True(multi.Verify([leaves[2], leaves[17], leaves[30]], root, SHA256.Create));
    }

    [Fact(DisplayName = "StoredMerkleTree should pass on the fetch function's own exceptions unchanged")]
    public async Task StoredMerkleTreeShouldPassOnFetchExceptions()
    {
        // Given
        InvalidTimeZoneException failure = new("The store is unavailable.");
        StoredMerkleTree stored = new((_, _) => throw failure, SHA256.Create);

        // When
        InvalidTimeZoneException exception = await Assert.ThrowsAsync<InvalidTimeZoneException>(() => stored.GetHashAsync(5, TestContext.Current.CancellationToken).AsTask());

        // Then
        Assert.Same(failure, exception);
    }

    [Fact(DisplayName = "StoredMerkleTree should refuse the wrong number of hashes, or a hash of the wrong length, naming the subtree")]
    public async Task StoredMerkleTreeShouldRefuseBadFetchResults()
    {
        // Given
        Hash[] leaves = RandomLeaves(11);
        SubtreeStore store = SubtreeStore.FromFrontier(leaves);
        StoredMerkleTree tooFew = new(async (subtrees, token) => [.. (await store.GetAsync(subtrees, token)).Skip(1)], SHA256.Create);
        StoredMerkleTree tooMany = new(async (subtrees, token) => [.. await store.GetAsync(subtrees, token), leaves[0]], SHA256.Create);
        StoredMerkleTree wrongLength = new(async (subtrees, token) =>
        {
            Hash[] hashes = [.. await store.GetAsync(subtrees, token)];
            hashes[^1] = new Hash(hashes[^1].AsReadOnlySpan()[..31]);
            return hashes;
        }, SHA256.Create);

        // When
        InvalidOperationException lengthException = await Assert.ThrowsAsync<InvalidOperationException>(() => wrongLength.GetHashAsync(11, TestContext.Current.CancellationToken).AsTask());

        // Then
        await Assert.ThrowsAsync<InvalidOperationException>(() => tooFew.GetHashAsync(11, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() => tooMany.GetInclusionProofAsync(3, 11, TestContext.Current.CancellationToken).AsTask());
        Assert.Contains("[10, 11)", lengthException.Message);
    }

    [Fact(DisplayName = "StoredMerkleTree should stop with OperationCanceledException when cancelled")]
    public async Task StoredMerkleTreeShouldHonourCancellation()
    {
        // Given
        SubtreeStore store = SubtreeStore.FromFrontier(RandomLeaves(8));
        StoredMerkleTree stored = new(store.GetAsync, SHA256.Create);
        using CancellationTokenSource source = new();
        await source.CancelAsync();

        // When / Then
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stored.GetHashAsync(8, source.Token).AsTask());
        Assert.Empty(store.Calls);
    }

    [Fact(DisplayName = "StoredMerkleTree should refuse out-of-range arguments and null functions")]
    public async Task StoredMerkleTreeShouldRefuseBadArguments()
    {
        // Given
        StoredMerkleTree stored = new(SubtreeStore.FromFrontier(RandomLeaves(4)).GetAsync, SHA256.Create);

        // When / Then
        Assert.Throws<ArgumentNullException>(() => new StoredMerkleTree(null!, SHA256.Create));
        Assert.Throws<ArgumentNullException>(() => new StoredMerkleTree((_, _) => ValueTask.FromResult<IReadOnlyList<Hash>>([]), (HashAlgorithm)null!));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => stored.GetHashAsync(-1, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => stored.GetInclusionProofAsync(0, 0, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => stored.GetInclusionProofAsync(4, 4, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => stored.GetConsistencyProofAsync(5, 4, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() => stored.GetMultiInclusionProofAsync([], 4, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() => stored.GetMultiInclusionProofAsync([1, 1], 4, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => stored.GetMultiInclusionProofAsync([4], 4, TestContext.Current.CancellationToken).AsTask());
    }

    private static Hash[] RandomLeaves(int count) =>
        Enumerable.Range(0, count).Select(_ => new Hash(RandomNumberGenerator.GetBytes(Random.Shared.Next(0, 48)))).ToArray();

    /// <summary>
    /// Represents a store of subtree hashes, filled only from the subtrees a frontier reports, that records every fetch.
    /// </summary>
    private sealed class SubtreeStore
    {
        private readonly ConcurrentDictionary<MerkleSubtree, Hash> hashes = new();

        public List<IReadOnlyList<MerkleSubtree>> Calls { get; } = [];

        public static SubtreeStore FromFrontier(Hash[] leaves)
        {
            SubtreeStore store = new();
            List<MerkleSubtreeHash> completed = [];
            MerkleTreeFrontier frontier = MerkleTreeFrontier.Create(SHA256.Create);

            foreach (Hash leaf in leaves)
                frontier = frontier.AddRange([leaf], completed);

            foreach (MerkleSubtreeHash subtree in completed)
                Assert.True(store.hashes.TryAdd(subtree.Subtree, subtree.Hash));

            return store;
        }

        public ValueTask<IReadOnlyList<Hash>> GetAsync(IReadOnlyList<MerkleSubtree> subtrees, CancellationToken token)
        {
            Calls.Add(subtrees);

            // Why: indexing throws for a subtree the frontier never reported, which fails the test that asked for it.
            return ValueTask.FromResult<IReadOnlyList<Hash>>([.. subtrees.Select(subtree => hashes[subtree])]);
        }
    }
}
