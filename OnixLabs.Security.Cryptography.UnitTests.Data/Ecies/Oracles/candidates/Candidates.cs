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

// Encrypts with the library, using fixed ephemeral keys, so that the oracles can check the library's ciphertexts. See ../README.md.
//
//   dotnet run --project Candidates.csproj -- <output directory>
//
// Writes candidates.json (every candidate, in the fixture format) and candidates.txt (one line per candidate, for the oracles that do
// not read JSON): id, scheme, curve, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, msg, ct, with "-" for an empty value.

using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using OnixLabs.Security.Cryptography;

string directory = args[0];
List<Dictionary<string, object>> candidates = [];

(string Name, ECCurve Curve)[] allCurves =
[
    ("P-256", ECCurve.NamedCurves.nistP256), ("P-384", ECCurve.NamedCurves.nistP384), ("P-521", ECCurve.NamedCurves.nistP521),
    ("secp256k1", ECCurve.CreateFromValue("1.3.132.0.10"))
];

(int Length, string SharedInfo1, string SharedInfo2)[] cases = [(0, "", ""), (1, "", ""), (17, "", ""), (100, "a1", "b2c3")];

foreach ((string name, ECCurve curve) in allCurves)
{
    foreach ((string hash, int bits) in (ReadOnlySpan<(string, int)>)[("SHA1", 128), ("SHA256", 128), ("SHA256", 256), ("SHA384", 192), ("SHA512", 256)])
        Add(name, curve, $"sec1:{hash}:{bits}", EciesScheme.CreateSec1(new HashAlgorithmName(hash), bits), cases);

    foreach ((string hash, int bits, int macBits) in (ReadOnlySpan<(string, int, int)>)[("SHA1", 128, 128), ("SHA256", 128, 128), ("SHA256", 256, 256), ("SHA384", 128, 128), ("SHA512", 256, 512)])
    {
        byte[] iv = RandomNumberGenerator.GetBytes(16);
        Add(name, curve, $"bouncycastle:{hash}:{bits}:{macBits}:{Convert.ToHexStringLower(iv)}",
            EciesScheme.CreateBouncyCastle(new HashAlgorithmName(hash), iv, bits, macBits), cases);
    }

    if (name != "secp256k1")
    {
        foreach (string hash in (string[])["SHA1", "SHA256", "SHA384", "SHA512"])
        foreach (bool variable in (bool[])[false, true])
        {
            if (variable && hash == "SHA1") continue;
            Add(name, curve, $"apple:{hash}:{(variable ? "variable" : "zero")}", EciesScheme.CreateApple(new HashAlgorithmName(hash), variable),
                [(0, "", ""), (33, "", "")]);
        }
    }
    else
    {
        Add(name, curve, "ethereum", EciesScheme.Ethereum, [(0, "", ""), (1, "", ""), (16, "", ""), (100, "", ""), (40, "a1", ""), (41, "", "b2"), (42, "c3", "d4e5")]);
    }
}

File.WriteAllText(Path.Combine(directory, "candidates.json"), JsonSerializer.Serialize(candidates, new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllLines(Path.Combine(directory, "candidates.txt"), candidates.Select(candidate => string.Join(' ',
    ((string[])["id", "scheme", "curve", "recipient", "ephemeral", "iv", "sharedInfo1", "sharedInfo2", "msg", "ct"])
    .Select(key => candidate[key].ToString() is { Length: > 0 } value ? value : "-"))));

Console.WriteLine($"{candidates.Count} candidates written to {directory}");
return;

void Add(string curveName, ECCurve curve, string descriptor, EciesScheme scheme, (int Length, string SharedInfo1, string SharedInfo2)[] inputs)
{
    using Ecies recipient = Ecies.Create(curve);

    foreach ((int length, string sharedInfo1, string sharedInfo2) in inputs)
    {
        using Ecies ephemeral = Ecies.Create(curve);
        ECParameters ephemeralKey = ephemeral.ExportParameters(true);
        byte[] message = RandomNumberGenerator.GetBytes(length);
        byte[] iv = descriptor == "ethereum" ? RandomNumberGenerator.GetBytes(16) : [];
        byte[] ciphertext = EncryptWith(recipient, message, scheme, Convert.FromHexString(sharedInfo1), Convert.FromHexString(sharedInfo2),
            ephemeralKey, iv);

        candidates.Add(new Dictionary<string, object>
        {
            ["id"] = candidates.Count + 1,
            ["direction"] = "encrypt",
            ["curve"] = curveName,
            ["scheme"] = descriptor,
            ["recipient"] = Encode(recipient.ExportParameters(true)),
            ["ephemeral"] = Encode(ephemeralKey),
            ["iv"] = Convert.ToHexStringLower(iv),
            ["sharedInfo1"] = sharedInfo1,
            ["sharedInfo2"] = sharedInfo2,
            ["msg"] = Convert.ToHexStringLower(message),
            ["ct"] = Convert.ToHexStringLower(ciphertext)
        });
    }
}

static string Encode(ECParameters key) => Convert.ToHexStringLower([0x04, ..key.Q.X!, ..key.Q.Y!, ..key.D!]);

[UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Encrypt")]
static extern byte[] EncryptWith(
    Ecies ecies,
    ReadOnlySpan<byte> data,
    EciesScheme scheme,
    ReadOnlySpan<byte> sharedInfo1,
    ReadOnlySpan<byte> sharedInfo2,
    ECParameters ephemeralKey,
    ReadOnlySpan<byte> iv);
