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
using System.Collections.Immutable;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents an RFC 9162 inclusion proof, which proves that a leaf is in a Merkle tree of a given size without revealing the other leaves.
/// </summary>
/// <param name="leafIndex">The zero-based index of the leaf whose inclusion is proven.</param>
/// <param name="treeSize">The number of leaves in the tree in which the leaf is included.</param>
/// <param name="path">The hashes of the inclusion path, ordered from the leaf towards the root.</param>
/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="leafIndex"/> or <paramref name="treeSize"/> is negative.</exception>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <see langword="null"/>.</exception>
/// <remarks>
/// <para>
/// A proof holds only public values, so it can be stored or sent, and recreated with its constructor to be verified elsewhere. A leaf index
/// that is not less than the tree size is accepted, so that any proof read from elsewhere can be recreated, but such a proof never verifies.
/// </para>
/// <para>
/// As in RFC 9162, a proof binds the leaf to the root only together with the tree size. Take <see cref="TreeSize"/> from the same trusted
/// source as the root, such as a signed tree head, and not from the proof's sender alone: another size can give a path of the same shape.
/// </para>
/// </remarks>
public sealed partial class MerkleInclusionProof(long leafIndex, long treeSize, IEnumerable<Hash> path)
{
    /// <summary>
    /// The hashes of the inclusion path, ordered from the leaf towards the root.
    /// </summary>
    private readonly ImmutableArray<Hash> path = [.. RequireNotNull(path)];

    /// <summary>
    /// Gets the zero-based index of the leaf whose inclusion is proven.
    /// </summary>
    /// <value>The zero-based index of the leaf whose inclusion is proven.</value>
    public long LeafIndex { get; } = RequireWithinRangeInclusive(leafIndex, 0, long.MaxValue, "The leaf index must not be negative.");

    /// <summary>
    /// Gets the number of leaves in the tree in which the leaf is included.
    /// </summary>
    /// <value>The number of leaves in the tree in which the leaf is included.</value>
    public long TreeSize { get; } = RequireWithinRangeInclusive(treeSize, 0, long.MaxValue, "The tree size must not be negative.");

    /// <summary>
    /// Gets the hashes of the inclusion path.
    /// </summary>
    /// <value>The hashes of the RFC 9162 inclusion path, ordered from the leaf towards the root.</value>
    public IReadOnlyList<Hash> Path => path;
}
