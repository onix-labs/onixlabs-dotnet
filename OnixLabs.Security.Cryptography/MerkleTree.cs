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

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents an RFC 9162 Merkle tree: an immutable, ordered list of leaf entries with a root hash, from which inclusion and consistency
/// proofs can be made.
/// </summary>
/// <remarks>
/// <para>
/// A leaf is hashed as HASH(0x00 || entry), and two children as HASH(0x01 || left || right), so a node can never pass as a leaf. A tree whose
/// size is not a power of two is split at the largest power of two below its size, with no padding. The root of an empty tree is the hash of
/// no bytes.
/// </para>
/// <para>
/// A tree never changes. Adding leaves returns a new tree that shares the nodes of the current one, so adding a leaf computes about log n new
/// hashes, and every earlier tree stays valid. Trees can therefore be shared between threads.
/// </para>
/// <para>
/// The hash algorithm can be supplied in two ways. A function, such as <c>SHA256.Create</c>, is recommended: each operation creates its own
/// instance and disposes it, so there is no lock, nothing for the caller to keep alive or dispose, and several threads can work at once. It
/// costs about 0.2 µs more per operation, such as adding a leaf, than a shared instance, and nothing measurable when building a tree. A
/// shared <see cref="System.Security.Cryptography.HashAlgorithm"/> instance suits a single thread doing many operations in a tight loop; the
/// tree locks it while hashing.
/// </para>
/// </remarks>
public sealed partial class MerkleTree : ICryptoPrimitive<MerkleTree>
{
    /// <summary>
    /// The immutable structure of the tree.
    /// </summary>
    private readonly MerkleTreeStructure structure;

    /// <summary>
    /// Initializes a new instance of the <see cref="MerkleTree"/> class.
    /// </summary>
    /// <param name="structure">The immutable structure of the tree.</param>
    internal MerkleTree(MerkleTreeStructure structure) => this.structure = structure;

    /// <summary>
    /// Gets the number of leaves in the tree.
    /// </summary>
    /// <value>The number of leaves in the tree.</value>
    public int Count => structure.Count;

    /// <summary>
    /// Gets the root hash of the tree.
    /// </summary>
    /// <value>The RFC 9162 root hash of the tree, which is the hash of no bytes when the tree is empty.</value>
    public Hash Hash => structure.Hash;
}
