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
/// Represents an RFC 9162 consistency proof, which proves that a Merkle tree of one size is a Merkle tree of a smaller size with leaves added
/// to the end, and nothing earlier changed.
/// </summary>
/// <param name="fromSize">The number of leaves in the earlier tree.</param>
/// <param name="toSize">The number of leaves in the later tree.</param>
/// <param name="path">The hashes of the consistency path.</param>
/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="fromSize"/> or <paramref name="toSize"/> is negative.</exception>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <see langword="null"/>.</exception>
/// <remarks>
/// <para>
/// A proof holds only public values, so it can be stored or sent, and recreated with its constructor to be verified elsewhere. An earlier
/// size that is greater than the later size is accepted, so that any proof read from elsewhere can be recreated, but such a proof never
/// verifies.
/// </para>
/// <para>
/// As in RFC 9162, a proof binds the two roots only together with their sizes. Take <see cref="FromSize"/> and <see cref="ToSize"/> from
/// the same trusted source as the roots, such as signed tree heads, and not from the proof's sender alone.
/// </para>
/// <para>
/// Every tree extends the empty tree, so a proof from an earlier size of zero has an empty path. It verifies only when the earlier root is
/// the empty tree's root, the hash of no bytes.
/// </para>
/// </remarks>
public sealed partial class MerkleConsistencyProof(long fromSize, long toSize, IEnumerable<Hash> path)
{
    /// <summary>
    /// The hashes of the consistency path.
    /// </summary>
    private readonly ImmutableArray<Hash> path = [.. RequireNotNull(path)];

    /// <summary>
    /// Gets the number of leaves in the earlier tree.
    /// </summary>
    /// <value>The number of leaves in the earlier tree.</value>
    public long FromSize { get; } = RequireWithinRangeInclusive(fromSize, 0, long.MaxValue, "The earlier size must not be negative.");

    /// <summary>
    /// Gets the number of leaves in the later tree.
    /// </summary>
    /// <value>The number of leaves in the later tree.</value>
    public long ToSize { get; } = RequireWithinRangeInclusive(toSize, 0, long.MaxValue, "The later size must not be negative.");

    /// <summary>
    /// Gets the hashes of the consistency path.
    /// </summary>
    /// <value>
    /// The hashes of the RFC 9162 consistency path, which is empty when the earlier tree is empty or the two trees are the same size.
    /// </value>
    public IReadOnlyList<Hash> Path => path;
}
