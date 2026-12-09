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
/// Represents an RFC 9162 Merkle tree leaf that also carries the value its entry was computed from.
/// </summary>
/// <param name="hash">The RFC 9162 leaf hash of the entry.</param>
/// <param name="entry">The leaf entry, which is the hash of the value.</param>
/// <param name="value">The value from which the entry was computed.</param>
/// <typeparam name="T">The type of the value, which computes its own hash.</typeparam>
internal sealed class MerkleTreeLeaf<T>(Hash hash, Hash entry, T value) : MerkleTreeLeaf(hash, entry) where T : IHashable
{
    /// <summary>
    /// Gets the value from which the entry was computed.
    /// </summary>
    /// <value>The value from which the entry was computed.</value>
    public T Value { get; } = value;
}
