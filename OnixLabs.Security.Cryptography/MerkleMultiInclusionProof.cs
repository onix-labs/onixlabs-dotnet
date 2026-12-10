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
/// Represents a multi-inclusion proof, which proves that several leaves are in a Merkle tree of a given size, without revealing the other
/// leaves.
/// </summary>
/// <param name="treeSize">The number of leaves in the tree in which the leaves are included.</param>
/// <param name="leafIndexes">The zero-based indexes of the shown leaves, in ascending order.</param>
/// <param name="path">The hashes of every largest subtree that holds none of the shown leaves, from left to right.</param>
/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="treeSize"/> is negative.</exception>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="leafIndexes"/> or <paramref name="path"/> is <see langword="null"/>.</exception>
/// <remarks>
/// <para>
/// This proof is the library's own construction: no standard defines it. It needs no new hashing rule, because every hash in it is the hash
/// of a subtree that RFC 9162 defines, and the verifier rebuilds the root by RFC 9162's own splits. Where several inclusion proofs would repeat
/// the hashes that their leaves share, this proof holds each hidden subtree once, so it shrinks as more leaves are shown, and is empty when
/// every leaf is.
/// </para>
/// <para>
/// A proof holds only public values, so it can be stored or sent, and recreated with its constructor to be verified elsewhere. Indexes that
/// are not strictly ascending, or not less than the tree size, are accepted, so that any proof read from elsewhere can be recreated, but such
/// a proof never verifies.
/// </para>
/// <para>
/// As for <see cref="MerkleInclusionProof"/>, a proof binds the leaves to the root only together with the tree size. Take
/// <see cref="TreeSize"/> from the same trusted source as the root, and not from the proof's sender alone.
/// </para>
/// </remarks>
public sealed partial class MerkleMultiInclusionProof(long treeSize, IEnumerable<long> leafIndexes, IEnumerable<Hash> path)
{
    /// <summary>
    /// The zero-based indexes of the shown leaves.
    /// </summary>
    private readonly ImmutableArray<long> leafIndexes = [.. RequireNotNull(leafIndexes)];

    /// <summary>
    /// The hashes of every largest subtree that holds none of the shown leaves, from left to right.
    /// </summary>
    private readonly ImmutableArray<Hash> path = [.. RequireNotNull(path)];

    /// <summary>
    /// Gets the number of leaves in the tree in which the leaves are included.
    /// </summary>
    /// <value>The number of leaves in the tree in which the leaves are included.</value>
    public long TreeSize { get; } = RequireWithinRangeInclusive(treeSize, 0, long.MaxValue, "The tree size must not be negative.");

    /// <summary>
    /// Gets the zero-based indexes of the shown leaves.
    /// </summary>
    /// <value>The zero-based indexes of the shown leaves, in ascending order.</value>
    public IReadOnlyList<long> LeafIndexes => leafIndexes;

    /// <summary>
    /// Gets the hashes of the proof.
    /// </summary>
    /// <value>
    /// The hashes of every largest subtree that holds none of the shown leaves, from left to right. For one leaf, they are the hashes of its
    /// inclusion path, ordered by position in the tree rather than by height.
    /// </value>
    public IReadOnlyList<Hash> Path => path;
}
