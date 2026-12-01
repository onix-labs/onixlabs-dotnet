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

# Regenerates the ECIES fixture from the oracle. See README.md for what it needs.
#
#   ./generate.sh [work directory]

set -eu

ORACLES=$(cd "$(dirname "$0")" && pwd -P)
FIXTURES=$(cd "$ORACLES/.." && pwd -P)
WORK=${1:-${TMPDIR:-/tmp}/ecies-oracles}

mkdir -p "$WORK"
WORK=$(cd "$WORK" && pwd -P)

echo "1. The library's candidates"
dotnet build "$ORACLES/candidates/Candidates.csproj" -m:1 --artifacts-path "$WORK/artifacts/candidates" -v q -nologo
dotnet "$WORK/artifacts/candidates/bin/Candidates/debug_net10.0/Candidates.dll" "$WORK"

echo "2. SEC 1 (Bouncy Castle for .NET)"
dotnet build "$ORACLES/bouncycastle-dotnet/BouncyCastleOracle.csproj" -m:1 --artifacts-path "$WORK/artifacts/bc" -v q -nologo
dotnet "$WORK/artifacts/bc/bin/BouncyCastleOracle/debug_net10.0/BouncyCastleOracle.dll" generate > "$WORK/sec1_generated.json"
dotnet "$WORK/artifacts/bc/bin/BouncyCastleOracle/debug_net10.0/BouncyCastleOracle.dll" verify < "$WORK/candidates.txt" > "$WORK/sec1_verified.txt"

echo "3. Fixture"
python3 -I "$ORACLES/build_fixtures.py" sec1 "$WORK/sec1_generated.json" "$WORK/candidates.json" "$WORK/sec1_verified.txt" "$FIXTURES/ecies_sec1_test.json"

echo "Done."
