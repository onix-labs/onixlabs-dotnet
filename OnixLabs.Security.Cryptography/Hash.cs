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
using System.Buffers;
using OnixLabs.Core;

namespace OnixLabs.Security.Cryptography;

/// <summary>
/// Represents a cryptographic hash.
/// </summary>
// ReSharper disable MemberCanBePrivate.Global
public readonly partial struct Hash : ICryptoPrimitive<Hash>, IValueComparable<Hash>, ISpanParsable<Hash>
{
    private readonly byte[] value;

    /// <summary>
    /// Initializes a new instance of the <see cref="Hash"/> struct.
    /// </summary>
    /// <remarks>
    /// This constructor is intentionally marked <see langword="private"/> and is used exclusively to initialize the underlying <see cref="byte"/> array.
    /// Because <see cref="Hash"/> is designed to be immutable, external array references are not permitted.
    /// The overloaded constructors below ensure immutability by creating defensive copies of the provided arrays.
    /// </remarks>
    /// <param name="value">The value from which to initialize a new <see cref="Hash"/> instance.</param>
    private Hash(byte[] value) => this.value = value;

    /// <summary>
    /// Initializes a new instance of the <see cref="Hash"/> struct.
    /// </summary>
    /// <param name="value">The value from which to initialize a new <see cref="Hash"/> instance.</param>
    public Hash(ReadOnlySpan<byte> value) : this(value.ToArray())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Hash"/> struct.
    /// </summary>
    /// <param name="value">The value from which to initialize a new <see cref="Hash"/> instance.</param>
    public Hash(ReadOnlyMemory<byte> value) : this(value.ToArray())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Hash"/> struct.
    /// </summary>
    /// <param name="value">The value from which to initialize a new <see cref="Hash"/> instance.</param>
    public Hash(ReadOnlySequence<byte> value) : this(value.ToArray())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Hash"/> struct.
    /// </summary>
    /// <param name="value">The underlying value of the cryptographic hash.</param>
    /// <param name="length">The length of the cryptographic hash in bytes.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="length"/> is negative.</exception>
    public Hash(byte value, int length) : this(CreateFilledArray(value, length))
    {
    }

    /// <summary>
    /// Gets the length of the current <see cref="Hash"/> in bytes.
    /// </summary>
    /// <value>The number of bytes in the underlying hash value.</value>
    public int Length => value?.Length ?? 0;

    /// <summary>
    /// Creates a new <see cref="Hash"/> instance that takes ownership of the specified <see cref="byte"/> array, without copying it.
    /// </summary>
    /// <param name="value">The newly allocated array that nothing else references, and that nothing will modify.</param>
    /// <returns>Returns a new <see cref="Hash"/> instance whose underlying value is the specified array.</returns>
    /// <remarks>
    /// Why: Merkle trees compute thousands of hashes into fresh arrays, and copying each one again, as the public constructors must, doubled
    /// their allocations. Only callers that allocate the array themselves may use this.
    /// </remarks>
    internal static Hash FromOwnedArray(byte[] value) => new(value);

    /// <summary>
    /// Creates a new <see cref="byte"/> array of the specified length, with every element set to the specified value.
    /// </summary>
    /// <param name="value">The value of every element.</param>
    /// <param name="length">The length of the array.</param>
    /// <returns>Returns a new <see cref="byte"/> array of the specified length, with every element set to the specified value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="length"/> is negative.</exception>
    private static byte[] CreateFilledArray(byte value, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);

        byte[] result = new byte[length];
        result.AsSpan().Fill(value);
        return result;
    }
}
