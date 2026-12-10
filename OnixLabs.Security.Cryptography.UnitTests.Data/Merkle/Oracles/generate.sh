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

# Regenerates the RFC 9162 Merkle tree fixtures from the oracle. See README.md for what it needs.
#
#   ./generate.sh

set -eu

ORACLES=$(cd "$(dirname "$0")" && pwd -P)
FIXTURES=$(cd "$ORACLES/.." && pwd -P)
VERSION=$(cd "$ORACLES/transparency-dev" && go list -m -f '{{.Version}}' github.com/transparency-dev/merkle)

echo "Running transparency-dev/merkle $VERSION"
for MODE in tree compact; do
    if [ "$MODE" = tree ]; then FIXTURE=merkle_rfc9162_test.json; else FIXTURE=merkle_rfc9162_compact_test.json; fi
    (cd "$ORACLES/transparency-dev" && go run . "$VERSION" "$MODE") > "$FIXTURES/$FIXTURE.tmp"
    mv "$FIXTURES/$FIXTURE.tmp" "$FIXTURES/$FIXTURE"
done

echo "Done."
