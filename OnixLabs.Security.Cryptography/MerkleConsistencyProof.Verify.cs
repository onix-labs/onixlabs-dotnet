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

public sealed partial class MerkleConsistencyProof
{
    /// <summary>
    /// Verifies that the tree with the later root hash extends the tree with the earlier root hash.
    /// </summary>
    /// <param name="fromRoot">The root hash of the earlier tree, at <see cref="FromSize"/> leaves.</param>
    /// <param name="toRoot">The root hash of the later tree, at <see cref="ToSize"/> leaves.</param>
    /// <param name="algorithm">
    /// The hash algorithm that the trees use. The proof locks it while verifying, so it must not be used by code that does not also lock it.
    /// </param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the later tree extends the earlier tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithm"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify(Hash fromRoot, Hash toRoot, HashAlgorithm algorithm) =>
        Verify(MerkleTreeHasher.FromAlgorithm(algorithm), fromRoot, toRoot);

    /// <summary>
    /// Verifies that the tree with the later root hash extends the tree with the earlier root hash.
    /// </summary>
    /// <param name="fromRoot">The root hash of the earlier tree, at <see cref="FromSize"/> leaves.</param>
    /// <param name="toRoot">The root hash of the later tree, at <see cref="ToSize"/> leaves.</param>
    /// <param name="algorithmFactory">The function that creates the hash algorithm that the trees use; the instance is disposed after use.</param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the later tree extends the earlier tree; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="algorithmFactory"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    public bool Verify(Hash fromRoot, Hash toRoot, Func<HashAlgorithm> algorithmFactory) =>
        Verify(MerkleTreeHasher.FromFactory(algorithmFactory), fromRoot, toRoot);

    /// <summary>
    /// Verifies that the tree with the later root hash extends the tree with the earlier root hash, with the specified hasher.
    /// </summary>
    /// <param name="hasher">The source of the hash algorithm that the trees use.</param>
    /// <param name="fromRoot">The root hash of the earlier tree.</param>
    /// <param name="toRoot">The root hash of the later tree.</param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the later tree extends the earlier tree; otherwise, <see langword="false"/>.</returns>
    private bool Verify(MerkleTreeHasher hasher, Hash fromRoot, Hash toRoot) =>
        hasher.Use((proof: this, fromRoot, toRoot), static (algorithm, state) => state.proof.Verify(algorithm, state.fromRoot, state.toRoot));

    /// <summary>
    /// Verifies that the tree with the later root hash extends the tree with the earlier root hash, following RFC 9162 §2.1.4.2.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that the trees use.</param>
    /// <param name="fromRoot">The root hash of the earlier tree.</param>
    /// <param name="toRoot">The root hash of the later tree.</param>
    /// <returns>Returns <see langword="true"/> if the proof shows that the later tree extends the earlier tree; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// Why: RFC 9162 defines verification only for 0 &lt; FromSize &lt; ToSize. Every tree extends the empty tree, and two trees of the same size
    /// are consistent only when their roots are equal; both cases take an empty path, as in the transparency-dev reference implementation.
    /// Unlike that implementation, an empty earlier tree must also have the empty tree's root, the hash of no bytes, so that no other root
    /// can pass as the root of an empty tree.
    /// </remarks>
    private bool Verify(HashAlgorithm algorithm, Hash fromRoot, Hash toRoot)
    {
        int hashLength = MerkleTreeHasher.GetHashLength(algorithm);

        if (FromSize > ToSize || fromRoot.Length != hashLength || toRoot.Length != hashLength) return false;

        foreach (Hash hash in path)
            if (hash.Length != hashLength) return false;

        if (FromSize is 0) return path.IsEmpty && fromRoot == MerkleTreeHasher.HashEmpty(algorithm) && (ToSize is not 0 || toRoot == fromRoot);
        if (FromSize == ToSize) return path.IsEmpty && fromRoot == toRoot;
        if (path.IsEmpty) return false;

        return VerifyPath(algorithm, fromRoot, toRoot);
    }

    /// <summary>
    /// Runs RFC 9162 §2.1.4.2 steps 2 to 7 over a non-empty path, for 0 &lt; FromSize &lt; ToSize.
    /// </summary>
    /// <param name="algorithm">The hash algorithm that the trees use.</param>
    /// <param name="fromRoot">The root hash of the earlier tree.</param>
    /// <param name="toRoot">The root hash of the later tree.</param>
    /// <returns>Returns <see langword="true"/> if the path reproduces both roots; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// Why: when the earlier size is a power of two, the earlier tree is a perfect subtree of the later one, and RFC 9162 omits its root from
    /// the path, so verification starts from the supplied earlier root instead of prepending it to a copy of the path.
    /// </remarks>
    private bool VerifyPath(HashAlgorithm algorithm, Hash fromRoot, Hash toRoot)
    {
        bool isEarlierRootOmitted = (FromSize & (FromSize - 1)) is 0;
        int next = isEarlierRootOmitted ? 0 : 1;
        Hash first = isEarlierRootOmitted ? fromRoot : path[0];

        long fn = FromSize - 1;
        long sn = ToSize - 1;

        while ((fn & 1) is 1)
        {
            fn >>= 1;
            sn >>= 1;
        }

        Hash fr = first;
        Hash sr = first;

        for (int index = next; index < path.Length; index++)
        {
            Hash hash = path[index];

            if (sn is 0) return false;

            if ((fn & 1) is 1 || fn == sn)
            {
                fr = MerkleTreeHasher.HashNode(algorithm, hash, fr);
                sr = MerkleTreeHasher.HashNode(algorithm, hash, sr);

                while ((fn & 1) is 0 && fn is not 0)
                {
                    fn >>= 1;
                    sn >>= 1;
                }
            }
            else
            {
                sr = MerkleTreeHasher.HashNode(algorithm, sr, hash);
            }

            fn >>= 1;
            sn >>= 1;
        }

        return sn is 0 && fr == fromRoot && sr == toRoot;
    }
}
