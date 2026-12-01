#!/bin/sh
# Copyright 2020 ONIXLabs
#
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
#
#    http://www.apache.org/licenses/LICENSE-2.0
#
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.

# Regenerates every ECIES fixture from the oracles, in one run. See README.md for what it needs.
#
#   ./generate.sh [work directory]

set -eu

ORACLES=$(cd "$(dirname "$0")" && pwd -P)
FIXTURES=$(cd "$ORACLES/.." && pwd -P)
WORK=${1:-${TMPDIR:-/tmp}/ecies-oracles}
BCPROV_VERSION=1.87
BCPROV_SHA1=3cf2bbc1280a743fd3d4d7d556883c13e5d28be5

mkdir -p "$WORK/java"
WORK=$(cd "$WORK" && pwd -P)

echo "1. The library's candidates"
dotnet build "$ORACLES/candidates/Candidates.csproj" -m:1 --artifacts-path "$WORK/artifacts/candidates" -v q -nologo
dotnet "$WORK/artifacts/candidates/bin/Candidates/debug_net10.0/Candidates.dll" "$WORK"

echo "2. Apple (Security framework)"
clang -o "$WORK/ecies_apple" "$ORACLES/apple/ecies_apple.c" -framework Security -framework CoreFoundation
"$WORK/ecies_apple" generate > "$WORK/apple_generated.json"
python3 -I - "$WORK" <<'PYTHON'
import json, sys
work = sys.argv[1]
with open(f"{work}/apple_verify_input.txt", "w") as output:
    for candidate in json.load(open(f"{work}/candidates.json")):
        if candidate["scheme"].startswith("apple:"):
            _, hash_name, iv = candidate["scheme"].split(":")
            for kind in ("Standard", "Cofactor"):
                name = f"{kind}{'VariableIV' if iv == 'variable' else ''}X963{hash_name}AESGCM"
                output.write(f"{candidate['id']}-{kind} {name} {candidate['recipient']} {candidate['ct']}\n")
PYTHON
"$WORK/ecies_apple" verify < "$WORK/apple_verify_input.txt" > "$WORK/apple_verified.txt"

echo "3. SEC 1 (Bouncy Castle for .NET)"
dotnet build "$ORACLES/bouncycastle-dotnet/BouncyCastleOracle.csproj" -m:1 --artifacts-path "$WORK/artifacts/bc" -v q -nologo
dotnet "$WORK/artifacts/bc/bin/BouncyCastleOracle/debug_net10.0/BouncyCastleOracle.dll" generate > "$WORK/sec1_generated.json"
dotnet "$WORK/artifacts/bc/bin/BouncyCastleOracle/debug_net10.0/BouncyCastleOracle.dll" verify < "$WORK/candidates.txt" > "$WORK/sec1_verified.txt"

echo "4. Bouncy Castle Java provider $BCPROV_VERSION"
curl -sf -o "$WORK/java/bcprov.jar" \
    "https://repo1.maven.org/maven2/org/bouncycastle/bcprov-jdk18on/$BCPROV_VERSION/bcprov-jdk18on-$BCPROV_VERSION.jar"
echo "$BCPROV_SHA1  $WORK/java/bcprov.jar" | shasum -c -
docker run --rm -v "$WORK":/work -v "$ORACLES/bouncycastle-java":/src:ro eclipse-temurin:25-jdk \
    java -cp /work/java/bcprov.jar /src/EciesOracle.java generate > "$WORK/bc_generated.txt"
docker run --rm -i -v "$WORK":/work -v "$ORACLES/bouncycastle-java":/src:ro eclipse-temurin:25-jdk \
    java -cp /work/java/bcprov.jar /src/EciesOracle.java verify < "$WORK/candidates.txt" > "$WORK/bc_verified.txt"

echo "5. go-ethereum"
(cd "$ORACLES/ethereum" && go run . generate > "$WORK/ethereum_generated.json" && go run . verify < "$WORK/candidates.txt" > "$WORK/ethereum_verified.txt")

echo "6. Fixtures"
python3 -I "$ORACLES/build_fixtures.py" apple "$WORK/apple_generated.json" "$WORK/candidates.json" "$WORK/apple_verified.txt" "$FIXTURES/ecies_apple_test.json"
python3 -I "$ORACLES/build_fixtures.py" sec1 "$WORK/sec1_generated.json" "$WORK/candidates.json" "$WORK/sec1_verified.txt" "$FIXTURES/ecies_sec1_test.json"
python3 -I "$ORACLES/build_fixtures.py" bouncycastle "$WORK/bc_generated.txt" "$WORK/candidates.json" "$WORK/bc_verified.txt" "$FIXTURES/ecies_bouncycastle_test.json"
python3 -I "$ORACLES/build_fixtures.py" ethereum "$WORK/ethereum_generated.json" "$WORK/candidates.json" "$WORK/ethereum_verified.txt" "$FIXTURES/ecies_ethereum_test.json"

echo "Done."
