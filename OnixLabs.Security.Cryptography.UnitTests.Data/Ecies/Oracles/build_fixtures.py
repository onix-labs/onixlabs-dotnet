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
               "encrypt": the library encrypted with a fixed ephemeral key (and IV), the oracle decrypted it, and the library must
               reproduce the ciphertext exactly.
  curve        "P-256", "P-384", "P-521" or "secp256k1"
  scheme       "sec1:<hash>:<key bits>", "bouncycastle:<hash>:<key bits>:<mac key bits>:<iv hex>", "apple:<hash>:<variable|zero>" or
               "ethereum"
  recipient    the recipient's key, 04 || X || Y || D in hex
  ephemeral    for "encrypt", the ephemeral key, 04 || X || Y || D in hex; otherwise empty
  iv           for "encrypt" with "ethereum", the AES-CTR IV in hex; otherwise empty
  sharedInfo1, sharedInfo2, msg, ct   hex
"""

import json
import sys

APPLE_HASHES = {"SHA1": "SHA1", "SHA256": "SHA256", "SHA384": "SHA384", "SHA512": "SHA512"}


def apple_scheme(algorithm):
    hash_name = algorithm.split("X963")[1].split("AESGCM")[0]
    return f"apple:{APPLE_HASHES[hash_name]}:{'variable' if 'VariableIV' in algorithm else 'zero'}"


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


def add_verified(vectors, prefix, candidates_path, verified_path, suffixes=("",)):
    """Adds the library's candidates for one variant as "encrypt" vectors, after checking that the oracle decrypted every one of them,
    under every suffix, to its message."""
    verified = read_verified(verified_path)

    for candidate in json.load(open(candidates_path)):
        if not candidate["scheme"].startswith(prefix):
            continue
        for suffix in suffixes:
            key = f"{candidate['id']}-{suffix}" if suffix else str(candidate["id"])
            if verified.get(key) != candidate["msg"]:
                sys.exit(f"The oracle did not decrypt candidate {key} to its message: {verified.get(key)}")
        vectors.append(vector(len(vectors) + 1, "encrypt", candidate["curve"], candidate["scheme"], candidate["recipient"], candidate["msg"],
                              candidate["ct"], candidate["ephemeral"], candidate["iv"], candidate["sharedInfo1"], candidate["sharedInfo2"]))


def write(path, source, vectors):
    with open(path, "w") as file:
        json.dump({"source": source, "numberOfVectors": len(vectors), "vectors": vectors}, file, indent=1)
        file.write("\n")


def build_apple(generated_path, candidates_path, verified_path, output_path):
    vectors = []

    for entry in json.load(open(generated_path)):
        vectors.append(vector(len(vectors) + 1, "decrypt", entry["curve"], apple_scheme(entry["algorithm"]), entry["key"],
                              entry["msg"], entry["ct"]))

    if candidates_path:
        add_verified(vectors, "apple:", candidates_path, verified_path, ("Standard", "Cofactor"))

    write(output_path, "Apple Security framework, SecKeyCreateEncryptedData and SecKeyCreateDecryptedData (Oracles/apple)", vectors)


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


def build_ethereum(generated_path, candidates_path, verified_path, output_path):
    build_from_json("ethereum", "go-ethereum v1.17.10, crypto/ecies (Oracles/ethereum)", generated_path, candidates_path, verified_path,
                    output_path)


def build_bouncycastle(generated_path, candidates_path, verified_path, output_path):
    vectors = []
    undash = lambda value: "" if value == "-" else value

    for line in open(generated_path):
        if line.strip():
            scheme, curve, recipient, si1, si2, msg, ct = line.split()
            vectors.append(vector(len(vectors) + 1, "decrypt", curve, scheme, recipient, undash(msg), ct, si1=undash(si1), si2=undash(si2)))

    add_verified(vectors, "bouncycastle:", candidates_path, verified_path)
    write(output_path, "Bouncy Castle Java provider 1.87, ECIESwithAES-CBC and ECIESwith<hash>andAES-CBC (Oracles/bouncycastle-java)",
          vectors)


if __name__ == "__main__":
    globals()["build_" + sys.argv[1]](*[argument or None for argument in sys.argv[2:]])
