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
using System.Security.Cryptography;

namespace OnixLabs.Security.Cryptography;

public sealed partial class MerkleTree
{
    /// <summary>
    /// Creates a new Merkle tree that contains the leaves of the current tree, followed by the specified leaf entry.
    /// </summary>
    /// <param name="leaf">The leaf entry to add.</param>
    /// <returns>Returns a new Merkle tree that contains the leaves of the current tree, followed by the specified leaf entry.</returns>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="int.MaxValue"/> leaves.</exception>
    /// <remarks>The current tree does not change, and shares its nodes with the new tree.</remarks>
    public MerkleTree Add(Hash leaf) => AddRange([leaf]);

    /// <summary>
    /// Creates a new Merkle tree that contains the leaves of the current tree, followed by the specified leaf entries.
    /// </summary>
    /// <param name="leaves">The leaf entries to add, in order.</param>
    /// <returns>
    /// Returns a new Merkle tree that contains the leaves of the current tree, followed by the specified leaf entries, or the current tree when
    /// there are none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="leaves"/> is <see langword="null"/>.</exception>
    /// <exception cref="CryptographicException">Thrown when a hash could not be computed.</exception>
    /// <exception cref="OverflowException">Thrown when the new tree would have more than <see cref="int.MaxValue"/> leaves.</exception>
    /// <remarks>The current tree does not change, and shares its nodes with the new tree.</remarks>
    public MerkleTree AddRange(IEnumerable<Hash> leaves)
    {
        MerkleTreeStructure result = structure.AddRange(RequireNotNull(leaves), CreateLeaf);
        return ReferenceEquals(result, structure) ? this : new MerkleTree(result);
    }
}
