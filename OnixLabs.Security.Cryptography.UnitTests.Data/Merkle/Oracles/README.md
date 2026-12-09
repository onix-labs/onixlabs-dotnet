# Merkle tree oracle

RFC 9162 Merkle trees have no Wycheproof vectors. The fixture in the folder above, `merkle_rfc9162_test.json`, is therefore made by
[transparency-dev/merkle](https://github.com/transparency-dev/merkle), the Go library behind Certificate Transparency and Sigstore
logs. This program made it, and `generate.sh` runs it again.

| Fixture                   | Oracle                                                          | Program             |
|---------------------------|-----------------------------------------------------------------|---------------------|
| `merkle_rfc9162_test.json` | transparency-dev/merkle v0.0.2: `testonly.Tree` and `proof.Verify*` | `transparency-dev/` |

`testonly.Tree` builds the tree from `rfc6962.New(hash)` and makes its proofs with the library's `proof` package, as a log does. Before
a proof is written, the library's own verifier, `proof.VerifyInclusion` or `proof.VerifyConsistency`, must accept it, or the program
stops. RFC 6962 and RFC 9162 define the same tree, so the vectors apply to both. transparency-dev/merkle is used only to generate the
fixture: it is not referenced by the library or by the test projects.

## What the vectors hold

For each of SHA-256, SHA-384 and SHA-512:

- **The small tree.** 17 leaves: the eight Certificate Transparency reference leaves, then nine random leaves of 0 to 40 bytes. The root
  of every size from 0 to 17, the inclusion proof of every leaf in every size, and the consistency proof between every pair of sizes,
  including size 0 and equal sizes.
- **The large tree.** 1000 leaves, where leaf i is the eight bytes of i, big-endian, so they are not stored. The root, and 40 random
  inclusion proofs and 40 random consistency proofs.

The library must reproduce every root and every path exactly, and every proof must verify with the library's verifier.

## Regenerating

`./generate.sh` needs Go 1.24 or later, and network access to the Go module proxy the first time. The random leaves and samples change
on every run; any run that completes is valid.
