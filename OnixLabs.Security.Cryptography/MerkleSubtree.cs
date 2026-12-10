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
using System.Numerics;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents a perfect subtree of an RFC 9162 Merkle tree: a run of leaves whose length is a power of two, beginning at a multiple of it.
/// </summary>
/// <remarks>
/// Every subtree that RFC 9162's definitions split a tree into is made of perfect subtrees, and each is named by where it begins and how many
/// leaves it holds. Storing the hash of each perfect subtree as a tree grows, keyed by its start and size, is enough to compute any root or
/// proof later; see <see cref="MerkleTreeFrontier"/> and <see cref="StoredMerkleTree"/>.
/// </remarks>
public readonly record struct MerkleSubtree
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MerkleSubtree"/> struct.
    /// </summary>
    /// <param name="start">The zero-based index of the subtree's first leaf, which must be a multiple of <paramref name="size"/>.</param>
    /// <param name="size">The number of leaves in the subtree, which must be a power of two.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="size"/> is not a power of two, or <paramref name="start"/> is negative or not a multiple of <paramref name="size"/>.
    /// </exception>
    public MerkleSubtree(long start, long size)
    {
        if (!BitOperations.IsPow2(size)) throw new ArgumentOutOfRangeException(nameof(size), size, "The size must be a power of two.");
        if (start < 0 || start % size != 0) throw new ArgumentOutOfRangeException(nameof(start), start, "The start must be a non-negative multiple of the size.");

        Start = start;
        Size = size;
    }

    /// <summary>
    /// Gets the zero-based index of the subtree's first leaf.
    /// </summary>
    /// <value>The zero-based index of the subtree's first leaf, which is a multiple of <see cref="Size"/>.</value>
    public long Start { get; private init; }

    /// <summary>
    /// Gets the number of leaves in the subtree.
    /// </summary>
    /// <value>The number of leaves in the subtree, which is a power of two.</value>
    public long Size { get; private init; }

    /// <summary>
    /// Creates a subtree that is already known to be valid, without validating it again.
    /// </summary>
    /// <param name="start">The zero-based index of the subtree's first leaf, which is a multiple of <paramref name="size"/>.</param>
    /// <param name="size">The number of leaves in the subtree, which is a power of two.</param>
    /// <returns>Returns the subtree.</returns>
    /// <remarks>
    /// Why: the subtrees of every root and proof are worked out from RFC 9162's own splits, so they are valid by construction, and checking
    /// each one again was measurable on every proof. The setters are private, so only this type can build one without the checks.
    /// </remarks>
    internal static MerkleSubtree FromValid(long start, long size) => new() { Start = start, Size = size };

    /// <inheritdoc/>
    public override string ToString() => $"[{Start}, {Start + Size})";
}
