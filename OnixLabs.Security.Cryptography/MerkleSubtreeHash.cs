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
/// Represents a perfect subtree of an RFC 9162 Merkle tree, together with its hash.
/// </summary>
/// <param name="Subtree">The perfect subtree.</param>
/// <param name="Hash">The RFC 9162 hash of the subtree: the leaf hash for a subtree of one leaf, and the node hash otherwise.</param>
public readonly record struct MerkleSubtreeHash(MerkleSubtree Subtree, Hash Hash);
