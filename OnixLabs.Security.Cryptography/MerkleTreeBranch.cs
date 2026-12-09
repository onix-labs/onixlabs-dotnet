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
/// Represents an RFC 9162 Merkle tree node with two children of equal size.
/// </summary>
/// <param name="hash">The RFC 9162 hash of the node.</param>
/// <param name="left">The left child.</param>
/// <param name="right">The right child.</param>
internal sealed class MerkleTreeBranch(Hash hash, MerkleTreeNode left, MerkleTreeNode right) : MerkleTreeNode(hash, left.Size * 2)
{
    /// <summary>
    /// Gets the left child.
    /// </summary>
    /// <value>The left child, which holds the first half of the leaves.</value>
    public MerkleTreeNode Left { get; } = left;

    /// <summary>
    /// Gets the right child.
    /// </summary>
    /// <value>The right child, which holds the second half of the leaves.</value>
    public MerkleTreeNode Right { get; } = right;
}
