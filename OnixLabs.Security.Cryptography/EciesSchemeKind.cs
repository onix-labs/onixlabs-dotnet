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
/// Specifies the family of an ECIES variant.
/// </summary>
internal enum EciesSchemeKind
{
    /// <summary>
    /// SEC 1 v2 §5.1.
    /// </summary>
    Sec1,

    /// <summary>
    /// Bouncy Castle's Java provider.
    /// </summary>
    BouncyCastle,

    /// <summary>
    /// Apple's Security framework.
    /// </summary>
    Apple,

    /// <summary>
    /// go-ethereum's <c>crypto/ecies</c> package.
    /// </summary>
    Ethereum
}
