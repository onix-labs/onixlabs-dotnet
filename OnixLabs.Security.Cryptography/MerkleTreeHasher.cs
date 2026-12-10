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
using System.Numerics;
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents the source of the hash algorithm that a Merkle tree or proof uses, and the RFC 9162 hashing rules applied with it.
/// </summary>
/// <remarks>
/// Why: callers supply the hash algorithm in one of two ways. A shared <see cref="HashAlgorithm"/> instance is used under a lock, because one
/// instance cannot hash on two threads at once. A factory creates a new instance for each operation, so several threads can hash at once.
/// Both routes run the same code, through <see cref="Use{TState,TResult}"/>.
/// </remarks>
internal abstract class MerkleTreeHasher
{
    /// <summary>
    /// The byte that RFC 9162 §2.1.1 prefixes to a leaf entry before hashing it.
    /// </summary>
    private const byte LeafPrefix = 0x00;

    /// <summary>
    /// The byte that RFC 9162 §2.1.1 prefixes to two child hashes before hashing them.
    /// </summary>
    private const byte NodePrefix = 0x01;

    /// <summary>
    /// The largest input, in bytes, that is assembled on the stack rather than the heap.
    /// </summary>
    private const int MaxStackSize = 256;

    /// <summary>
    /// Initializes a new instance of the <see cref="MerkleTreeHasher"/> class.
    /// </summary>
    private MerkleTreeHasher()
    {
    }

    /// <summary>
    /// Creates a hasher that uses the specified shared hash algorithm instance, one operation at a time.
    /// </summary>
    /// <param name="algorithm">The hash algorithm instance to share.</param>
    /// <returns>Returns a hasher that locks the specified hash algorithm instance while using it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    public static MerkleTreeHasher FromAlgorithm(HashAlgorithm algorithm) => new SharedAlgorithmHasher(RequireNotNull(algorithm));

    /// <summary>
    /// Creates a hasher that creates a new hash algorithm instance for each operation, and disposes it afterwards.
    /// </summary>
    /// <param name="algorithmFactory">The function that creates a new hash algorithm instance.</param>
    /// <returns>Returns a hasher that creates a new hash algorithm instance for each operation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    public static MerkleTreeHasher FromFactory(Func<HashAlgorithm> algorithmFactory) => new FactoryHasher(RequireNotNull(algorithmFactory));

    /// <summary>
    /// Computes the RFC 9162 hash of a leaf entry: the hash of the byte 0x00 followed by the entry.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <param name="entry">The leaf entry to hash.</param>
    /// <returns>Returns the RFC 9162 leaf hash of the specified entry.</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    public static Hash HashLeaf(HashAlgorithm algorithm, Hash entry) => HashWithPrefix(algorithm, LeafPrefix, entry.AsReadOnlySpan(), []);

    /// <summary>
    /// Computes the RFC 9162 hash of a node: the hash of the byte 0x01 followed by the left and right child hashes.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <param name="left">The hash of the left child.</param>
    /// <param name="right">The hash of the right child.</param>
    /// <returns>Returns the RFC 9162 node hash of the specified children.</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    public static Hash HashNode(HashAlgorithm algorithm, Hash left, Hash right) =>
        HashWithPrefix(algorithm, NodePrefix, left.AsReadOnlySpan(), right.AsReadOnlySpan());

    /// <summary>
    /// Computes the RFC 9162 root hash of an empty tree: the hash of no bytes.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <returns>Returns the root hash of an empty tree.</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    public static Hash HashEmpty(HashAlgorithm algorithm) => ComputeHash(algorithm, []);

    /// <summary>
    /// Computes the RFC 9162 root hash of a tree from the hashes of its perfect subtrees.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="subtreeHashes">The hashes of the tree's perfect subtrees, largest first, one for each set bit of its size.</param>
    /// <returns>Returns the RFC 9162 root hash of the tree, or the hash of no bytes when there are no subtrees.</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    /// <remarks>
    /// Why: RFC 9162 splits a tree at the largest power of two below its size, so the root of subtrees of 8, 2 and 1 leaves is
    /// HASH(8, HASH(2, 1)); folding from the smallest subtree reproduces that without recursion.
    /// </remarks>
    public static Hash HashSubtrees(HashAlgorithm algorithm, IReadOnlyList<Hash> subtreeHashes)
    {
        if (subtreeHashes.Count is 0) return HashEmpty(algorithm);

        Hash result = subtreeHashes[^1];

        for (int index = subtreeHashes.Count - 2; index >= 0; index--)
            result = HashNode(algorithm, subtreeHashes[index], result);

        return result;
    }

    /// <summary>
    /// Computes the RFC 9162 hash of the specified range, from the hashes of its perfect subtrees.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hashes.</param>
    /// <param name="range">The range, which must be one that RFC 9162's definitions split a tree into.</param>
    /// <param name="state">The state to pass to <paramref name="getSubtreeHash"/>.</param>
    /// <param name="getSubtreeHash">The function that gets the hash of a perfect subtree.</param>
    /// <typeparam name="TState">The type of the state.</typeparam>
    /// <returns>Returns the RFC 9162 hash of the range, MTH(D[start:start + length]).</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    /// <remarks>
    /// Why: this is on the path of every proof, so it allocates nothing. A range whose length is a power of two is a single stored subtree and
    /// needs no hashing; any other range is its largest perfect subtree joined with the hash of the rest, which is how RFC 9162 splits it.
    /// </remarks>
    public static Hash HashRange<TState>(HashAlgorithm algorithm, MerkleTreeRange range, TState state, Func<TState, MerkleSubtree, Hash> getSubtreeHash)
    {
        long size = 1L << BitOperations.Log2((ulong)range.Length);
        Hash first = getSubtreeHash(state, MerkleSubtree.FromValid(range.Start, size));

        if (size == range.Length) return first;

        Hash rest = HashRange(algorithm, new MerkleTreeRange(range.Start + size, range.Length - size), state, getSubtreeHash);
        return HashNode(algorithm, first, rest);
    }

    /// <summary>
    /// Gets the length, in bytes, of the hashes that the specified hash algorithm produces.
    /// </summary>
    /// <param name="algorithm">The hash algorithm.</param>
    /// <returns>Returns the length, in bytes, of the hashes that the specified hash algorithm produces.</returns>
    public static int GetHashLength(HashAlgorithm algorithm) => algorithm.HashSize / 8;

    /// <summary>
    /// Runs the specified operation with a hash algorithm instance that no other thread is using.
    /// </summary>
    /// <param name="state">The state to pass to the operation.</param>
    /// <param name="operation">The operation to run.</param>
    /// <typeparam name="TState">The type of the state to pass to the operation.</typeparam>
    /// <typeparam name="TResult">The type of the result of the operation.</typeparam>
    /// <returns>Returns the result of the operation.</returns>
    public abstract TResult Use<TState, TResult>(TState state, Func<HashAlgorithm, TState, TResult> operation);

    /// <summary>
    /// Computes the hash of the specified prefix byte followed by the first and second inputs.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <param name="prefix">The byte that precedes the inputs.</param>
    /// <param name="first">The first input.</param>
    /// <param name="second">The second input.</param>
    /// <returns>Returns the hash of the prefix byte followed by the first and second inputs.</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    private static Hash HashWithPrefix(HashAlgorithm algorithm, byte prefix, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        int length = 1 + first.Length + second.Length;

        // Why: a prefix and two digests fit comfortably on the stack, but a leaf entry's length is caller-controlled, so larger inputs fall back
        // to the heap.
        Span<byte> data = length <= MaxStackSize ? stackalloc byte[length] : new byte[length];

        data[0] = prefix;
        first.CopyTo(data[1..]);
        second.CopyTo(data[(1 + first.Length)..]);

        return ComputeHash(algorithm, data);
    }

    /// <summary>
    /// Computes the hash of the specified data into a new array, which the resulting hash takes ownership of.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <param name="data">The data to hash.</param>
    /// <returns>Returns the hash of the specified data.</returns>
    /// <exception cref="CryptographicException">Thrown when the hash could not be computed.</exception>
    /// <remarks>
    /// Why: hashing straight into the array that the hash keeps allocates once per hash, where computing on the stack and then constructing a
    /// <see cref="Hash"/> allocated and copied twice.
    /// </remarks>
    private static Hash ComputeHash(HashAlgorithm algorithm, ReadOnlySpan<byte> data)
    {
        byte[] result = new byte[GetHashLength(algorithm)];

        if (!algorithm.TryComputeHash(data, result, out int written) || written != result.Length)
            throw new CryptographicException("Failed to compute a hash for the specified input data.");

        return Hash.FromOwnedArray(result);
    }

    /// <summary>
    /// Represents a hasher that shares one hash algorithm instance, one operation at a time.
    /// </summary>
    /// <param name="algorithm">The hash algorithm instance to share.</param>
    private sealed class SharedAlgorithmHasher(HashAlgorithm algorithm) : MerkleTreeHasher
    {
        /// <inheritdoc/>
        public override TResult Use<TState, TResult>(TState state, Func<HashAlgorithm, TState, TResult> operation)
        {
            // Why: the lock is the caller's instance itself, not a private object, so that every tree and proof given the same instance takes
            // turns on it, including trees created separately from it.
            lock (algorithm) return operation(algorithm, state);
        }
    }

    /// <summary>
    /// Represents a hasher that creates a new hash algorithm instance for each operation, and disposes it afterwards.
    /// </summary>
    /// <param name="algorithmFactory">The function that creates a new hash algorithm instance.</param>
    private sealed class FactoryHasher(Func<HashAlgorithm> algorithmFactory) : MerkleTreeHasher
    {
        /// <inheritdoc/>
        /// <exception cref="InvalidOperationException">Thrown when the hash algorithm factory returns <see langword="null"/>.</exception>
        public override TResult Use<TState, TResult>(TState state, Func<HashAlgorithm, TState, TResult> operation)
        {
            using HashAlgorithm algorithm = CheckNotNull(algorithmFactory(), "The hash algorithm factory must not return null.");
            return operation(algorithm, state);
        }
    }
}
