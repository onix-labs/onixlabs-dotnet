# Merkle tree oracle

RFC 9162 Merkle trees have no Wycheproof vectors. The fixtures in the folder above are therefore made by
[transparency-dev/merkle](https://github.com/transparency-dev/merkle), the Go library behind Certificate Transparency and Sigstore
logs. This program made them, and `generate.sh` runs it again.

| Fixture                            | Oracle                                                              | Program                     |
|------------------------------------|---------------------------------------------------------------------|-----------------------------|
| `merkle_rfc9162_test.json`         | transparency-dev/merkle v0.0.2: `testonly.Tree` and `proof.Verify*` | `transparency-dev/`, `tree` |
| `merkle_rfc9162_compact_test.json` | transparency-dev/merkle v0.0.2: `compact.Range`                     | `transparency-dev/`, `compact` |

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

## What the compact vectors hold

`compact.Range` is transparency-dev's form of the tree's right edge: the roots of its completed perfect subtrees, largest first. For each
of SHA-256, SHA-384 and SHA-512, 129 leaves, where leaf i is the eight bytes of i, big-endian, are appended one at a time. The fixture
holds the range's hashes and root at every size from 0 to 129, and every node the range's visitor reported while appending: each leaf,
then each node completed by merging, as a start, a size and a hash. The library's `MerkleTreeFrontier` must hold the same hashes and give
the same root at every size, and must report the same completed subtrees, in the same order.

## Regenerating

`./generate.sh` needs Go 1.24 or later, and network access to the Go module proxy the first time. The random leaves and samples change
on every run; any run that completes is valid.
