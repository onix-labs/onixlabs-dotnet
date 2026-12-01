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

using System.IO;
using System.Linq;
using System.Text.Json;

namespace OnixLabs.Security.Cryptography.UnitTests.Data;

/// <summary>
/// Provides Project Wycheproof AES_CBC_HMAC_SHA2 (RFC 7518 §5.2) test vectors as theory data.
/// </summary>
/// <remarks>
/// The vectors are sourced from <c>https://github.com/C2SP/wycheproof/blob/main/testvectors_v1/</c>, from the files
/// <c>a128cbc_hs256_test.json</c>, <c>a192cbc_hs384_test.json</c> and <c>a256cbc_hs512_test.json</c>, and are embedded under the same
/// names with a <c>wycheproof_</c> prefix. Each row contains the algorithm name, a test-case identifier, the composite key, the IV, the
/// associated data, the plaintext, the ciphertext, the tag, the upstream <c>result</c> (<c>"valid"</c>, <c>"acceptable"</c> or
/// <c>"invalid"</c>), and the upstream flags joined with commas.
/// </remarks>
public sealed class WycheproofAesCbcHmacSha2DataAttribute : DataAttribute
{
    private static readonly string[] ResourceNames =
    [
        "OnixLabs.Security.Cryptography.UnitTests.Data.wycheproof_a128cbc_hs256_test.json",
        "OnixLabs.Security.Cryptography.UnitTests.Data.wycheproof_a192cbc_hs384_test.json",
        "OnixLabs.Security.Cryptography.UnitTests.Data.wycheproof_a256cbc_hs512_test.json"
    ];

    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker)
    {
        List<ITheoryDataRow> rows = [];

        foreach (string resourceName in ResourceNames)
        {
            using Stream stream = typeof(WycheproofAesCbcHmacSha2DataAttribute).Assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded resource not found: {resourceName}");

            using JsonDocument document = JsonDocument.Parse(stream);
            string algorithm = document.RootElement.GetProperty("algorithm").GetString() ?? string.Empty;

            foreach (JsonElement group in document.RootElement.GetProperty("testGroups").EnumerateArray())
            foreach (JsonElement test in group.GetProperty("tests").EnumerateArray())
            {
                int tcId = test.GetProperty("tcId").GetInt32();
                byte[] key = Convert.FromHexString(test.GetProperty("key").GetString() ?? string.Empty);
                byte[] iv = Convert.FromHexString(test.GetProperty("iv").GetString() ?? string.Empty);
                byte[] associatedData = Convert.FromHexString(test.GetProperty("aad").GetString() ?? string.Empty);
                byte[] message = Convert.FromHexString(test.GetProperty("msg").GetString() ?? string.Empty);
                byte[] ciphertext = Convert.FromHexString(test.GetProperty("ct").GetString() ?? string.Empty);
                byte[] tag = Convert.FromHexString(test.GetProperty("tag").GetString() ?? string.Empty);
                string result = test.GetProperty("result").GetString() ?? "invalid";
                string flags = string.Join(",", test.GetProperty("flags").EnumerateArray().Select(flag => flag.GetString()));

                rows.Add(new TheoryDataRow(algorithm, tcId, key, iv, associatedData, message, ciphertext, tag, result, flags));
            }
        }

        return new ValueTask<IReadOnlyCollection<ITheoryDataRow>>(rows);
    }

    public override bool SupportsDiscoveryEnumeration() => false;
}
