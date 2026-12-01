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

"""Builds the ECIES test fixtures from the oracles' output. See README.md for the whole procedure.

Every fixture is a JSON object with a "source" and a list of "vectors". Each vector has:

  id           a number, unique within the file
  direction    "decrypt": the oracle encrypted, and the library must decrypt.
               "encrypt": the library encrypted with a fixed ephemeral key, the oracle decrypted it, and the library must
               reproduce the ciphertext exactly.
  curve        "P-256", "P-384" or "P-521"
  scheme       "sec1:<hash>:<key bits>"
  recipient    the recipient's key, 04 || X || Y || D in hex
  ephemeral    for "encrypt", the ephemeral key, 04 || X || Y || D in hex; otherwise empty
  iv           empty; kept so that the format matches that of feature/ecies-all-variants
  sharedInfo1, sharedInfo2, msg, ct   hex
"""

import json
import sys

def vector(id, direction, curve, scheme, recipient, msg, ct, ephemeral="", iv="", si1="", si2=""):
    return {"id": id, "direction": direction, "curve": curve, "scheme": scheme, "recipient": recipient, "ephemeral": ephemeral,
            "iv": iv, "sharedInfo1": si1, "sharedInfo2": si2, "msg": msg, "ct": ct}


def read_verified(path):
    """Reads an oracle's "id plaintext" lines, where the plaintext may be empty, "FAIL", or "ERROR <message>"."""
    verified = {}
    for line in open(path):
        if line.strip():
            parts = line.rstrip("\n").split(" ", 1)
            verified[parts[0]] = parts[1].strip() if len(parts) > 1 else ""
    return verified


def add_verified(vectors, prefix, candidates_path, verified_path):
    """Adds the library's candidates for one variant as "encrypt" vectors, after checking that the oracle decrypted every one of them to
    its message."""
    verified = read_verified(verified_path)

    for candidate in json.load(open(candidates_path)):
        if not candidate["scheme"].startswith(prefix):
            continue
        key = str(candidate["id"])
        if verified.get(key) != candidate["msg"]:
            sys.exit(f"The oracle did not decrypt candidate {key} to its message: {verified.get(key)}")
        vectors.append(vector(len(vectors) + 1, "encrypt", candidate["curve"], candidate["scheme"], candidate["recipient"], candidate["msg"],
                              candidate["ct"], candidate["ephemeral"], candidate["iv"], candidate["sharedInfo1"], candidate["sharedInfo2"]))


def write(path, source, vectors):
    with open(path, "w") as file:
        json.dump({"source": source, "numberOfVectors": len(vectors), "vectors": vectors}, file, indent=1)
        file.write("\n")


def build_from_json(prefix, source, generated_path, candidates_path, verified_path, output_path):
    vectors = []

    for entry in json.load(open(generated_path)):
        entry["id"] = len(vectors) + 1
        vectors.append(entry)

    add_verified(vectors, prefix, candidates_path, verified_path)
    write(output_path, source, vectors)


def build_sec1(generated_path, candidates_path, verified_path, output_path):
    build_from_json("sec1:", "Bouncy Castle for .NET 2.7.0, IesEngine with a static key pair, which is SEC 1 v2 §5.1 (Oracles/bouncycastle-dotnet)",
                    generated_path, candidates_path, verified_path, output_path)


if __name__ == "__main__":
    globals()["build_" + sys.argv[1]](*[argument or None for argument in sys.argv[2:]])
