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
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

public sealed partial class MerkleInclusionProof
{
    /// <summary>
    /// Verifies that the specified leaf is included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaf">The leaf entry, as it was added to the tree.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The proof locks it while verifying, so it must not be used by code that does not also lock it.
    /// </param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaf is included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify(Hash leaf, Hash root, HashAlgorithm algorithm) =>
        Verify(MerkleTreeHasher.FromAlgorithm(algorithm), leaf, root, GetEntry);

    /// <summary>
    /// Verifies that the specified leaf is included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaf">The leaf entry, as it was added to the tree.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithmFactory">The function that creates the hash algorithm that the tree uses; the instance is disposed after use.</param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaf is included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify(Hash leaf, Hash root, Func<HashAlgorithm> algorithmFactory) =>
        Verify(MerkleTreeHasher.FromFactory(algorithmFactory), leaf, root, GetEntry);

    /// <summary>
    /// Verifies that the specified value is included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaf">The value, as it was added to the tree; its hash is the leaf entry.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the tree uses. The proof locks it while verifying, so it must not be used by code that does not also lock it.
    /// </param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>Returns <see langword="true"/> if the proof shows that the value is included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify<T>(T leaf, Hash root, HashAlgorithm algorithm) where T : IHashable =>
        Verify(MerkleTreeHasher.FromAlgorithm(algorithm), leaf, root, GetEntry);

    /// <summary>
    /// Verifies that the specified value is included in the tree with the specified root hash.
    /// </summary>
    /// <param name="leaf">The value, as it was added to the tree; its hash is the leaf entry.</param>
    /// <param name="root">The root hash of the tree, at <see cref="TreeSize"/> leaves.</param>
    /// <param name="algorithmFactory">The function that creates the hash algorithm that the tree uses; the instance is disposed after use.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>Returns <see langword="true"/> if the proof shows that the value is included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify<T>(T leaf, Hash root, Func<HashAlgorithm> algorithmFactory) where T : IHashable =>
        Verify(MerkleTreeHasher.FromFactory(algorithmFactory), leaf, root, GetEntry);

    /// <summary>
    /// Gets the leaf entry of a leaf that is already an entry.
    /// </summary>
    /// <param name="algorithm">The hash algorithm, which is not used.</param>
    /// <param name="leaf">The leaf entry.</param>
    /// <returns>Returns the specified leaf entry.</returns>
    private static Hash GetEntry(HashAlgorithm algorithm, Hash leaf) => leaf;

    /// <summary>
    /// Gets the leaf entry of a value, which is its hash.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that computes the hash.</param>
    /// <param name="leaf">The value.</param>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <returns>Returns the hash of the specified value.</returns>
    private static Hash GetEntry<T>(HashAlgorithm algorithm, T leaf) where T : IHashable => leaf.ComputeHash(algorithm);

    /// <summary>
    /// Verifies that the specified leaf is included in the tree with the specified root hash, with the specified hasher.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the tree uses.</param>
    /// <param name="leaf">The leaf.</param>
    /// <param name="root">The root hash of the tree.</param>
    /// <param name="getEntry">The function that gets the leaf entry of the leaf, with the hash algorithm.</param>
    /// <typeparam name="TLeaf">The type of the leaf.</typeparam>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaf is included in the tree; otherwise, <see langword="false"/>.</returns>
    private bool Verify<TLeaf>(MerkleTreeHasher hasher, TLeaf leaf, Hash root, Func<HashAlgorithm, TLeaf, Hash> getEntry) =>
        hasher.Use((proof: this, leaf, root, getEntry), static (algorithm, state) =>
            state.proof.Verify(algorithm, state.getEntry(algorithm, state.leaf), state.root));

    /// <summary>
    /// Verifies that the specified leaf entry is included in the tree with the specified root hash, following RFC 9162 §2.1.3.2.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that the tree uses.</param>
    /// <param name="entry">The leaf entry.</param>
    /// <param name="root">The root hash of the tree.</param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the leaf entry is included in the tree; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// Why: the root and every path hash must be as long as the algorithm's hashes, because a hash of another length could not have been
    /// produced by the tree.
    /// </remarks>
    private bool Verify(HashAlgorithm algorithm, Hash entry, Hash root)
    {
        int hashLength = MerkleTreeHasher.GetHashLength(algorithm);

        if (LeafIndex >= TreeSize || root.Length != hashLength) return false;

        foreach (Hash hash in path)
            if (hash.Length != hashLength) return false;

        long fn = LeafIndex;
        long sn = TreeSize - 1;
        Hash result = MerkleTreeHasher.HashLeaf(algorithm, entry);

        foreach (Hash hash in path)
        {
            if (sn is 0) return false;

            if ((fn & 1) is 1 || fn == sn)
            {
                result = MerkleTreeHasher.HashNode(algorithm, hash, result);

                while ((fn & 1) is 0 && fn is not 0)
                {
                    fn >>= 1;
                    sn >>= 1;
                }
            }
            else
            {
                result = MerkleTreeHasher.HashNode(algorithm, result, hash);
            }

            fn >>= 1;
            sn >>= 1;
        }

        return sn is 0 && result == root;
    }
}
