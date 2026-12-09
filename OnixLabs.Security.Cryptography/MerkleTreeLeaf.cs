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
/// Represents an RFC 9162 Merkle tree leaf.
/// </summary>
/// <param name="hash">The RFC 9162 leaf hash of the entry.</param>
/// <param name="entry">The leaf entry.</param>
internal class MerkleTreeLeaf(Hash hash, Hash entry) : MerkleTreeNode(hash, 1)
{
    /// <summary>
    /// Gets the leaf entry.
    /// </summary>
    /// <value>The leaf entry, as supplied to the tree, before the RFC 9162 leaf prefix is applied.</value>
    public Hash Entry { get; } = entry;
}
