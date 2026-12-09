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
/// Represents the root of a perfect RFC 9162 Merkle subtree: one whose number of leaves is a power of two.
/// </summary>
/// <param name="hash">The RFC 9162 hash of the subtree.</param>
/// <param name="size">The number of leaves in the subtree, which is a power of two.</param>
/// <remarks>
/// Why: nodes never change once created, so a tree and every tree made from it by adding leaves can share the same nodes.
/// </remarks>
internal abstract class MerkleTreeNode(Hash hash, int size)
{
    /// <summary>
    /// Gets the RFC 9162 hash of the subtree.
    /// </summary>
    /// <value>The RFC 9162 hash of the subtree rooted at the current node.</value>
    public Hash Hash { get; } = hash;

    /// <summary>
    /// Gets the number of leaves in the subtree.
    /// </summary>
    /// <value>The number of leaves in the subtree rooted at the current node, which is a power of two.</value>
    public int Size { get; } = size;
}
