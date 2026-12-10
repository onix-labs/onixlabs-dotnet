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

// Command merkle-oracle writes RFC 9162 Merkle tree vectors made by transparency-dev/merkle, the library behind Certificate Transparency
// and Sigstore logs, as JSON on standard output. In "tree" mode, every proof it writes is first checked by that library's own verifier.
// In "compact" mode, it writes the compact range (the tree's right edge) at every size, and every node the range reports as completed.
package main

import (
	"crypto"
	"crypto/rand"
	_ "crypto/sha256"
	_ "crypto/sha512"
	"encoding/binary"
	"encoding/hex"
	"encoding/json"
	"fmt"
	mrand "math/rand/v2"
	"os"

	"github.com/transparency-dev/merkle/compact"
	"github.com/transparency-dev/merkle/proof"
	"github.com/transparency-dev/merkle/rfc6962"
	"github.com/transparency-dev/merkle/testonly"
)

// smallExtraLeaves is the number of random leaves added after the eight Certificate Transparency leaves, for the exhaustive vectors.
const smallExtraLeaves = 9

// largeLeafCount is the number of leaves in the large tree, whose leaf i is the eight bytes of i, big-endian.
const largeLeafCount = 1000

// largeSamples is the number of random inclusion and consistency proofs written for the large tree.
const largeSamples = 40

type inclusion struct {
	Index uint64   `json:"index"`
	Size  uint64   `json:"size"`
	Path  []string `json:"path"`
}

type consistency struct {
	From uint64   `json:"from"`
	To   uint64   `json:"to"`
	Path []string `json:"path"`
}

type algorithmVectors struct {
	Algorithm        string        `json:"algorithm"`
	Roots            []string      `json:"roots"`
	Inclusion        []inclusion   `json:"inclusion"`
	Consistency      []consistency `json:"consistency"`
	LargeRoot        string        `json:"largeRoot"`
	LargeInclusion   []inclusion   `json:"largeInclusion"`
	LargeConsistency []consistency `json:"largeConsistency"`
}

type fixture struct {
	Source         string             `json:"source"`
	Leaves         []string           `json:"leaves"`
	LargeLeafCount uint64             `json:"largeLeafCount"`
	Algorithms     []algorithmVectors `json:"algorithms"`
}

// compactLeafCount is the number of leaves in the compact vectors, where leaf i is the eight bytes of i, big-endian. It passes 128, so
// that every size up to a seven-level merge is covered.
const compactLeafCount = 129

type completedNode struct {
	Start uint64 `json:"start"`
	Size  uint64 `json:"size"`
	Hash  string `json:"hash"`
}

type compactAlgorithmVectors struct {
	Algorithm string          `json:"algorithm"`
	Roots     []string        `json:"roots"`
	Frontiers [][]string      `json:"frontiers"`
	Completed []completedNode `json:"completed"`
}

type compactFixture struct {
	Source     string                    `json:"source"`
	LeafCount  uint64                    `json:"leafCount"`
	Algorithms []compactAlgorithmVectors `json:"algorithms"`
}

var algorithms = []struct {
	name string
	hash crypto.Hash
}{{"SHA256", crypto.SHA256}, {"SHA384", crypto.SHA384}, {"SHA512", crypto.SHA512}}

func main() {
	if len(os.Args) != 3 || (os.Args[2] != "tree" && os.Args[2] != "compact") {
		fail(fmt.Errorf("usage: merkle-oracle <transparency-dev/merkle version> tree|compact"))
	}

	var result any
	if os.Args[2] == "tree" {
		result = treeFixture(os.Args[1])
	} else {
		result = compactVectors(os.Args[1])
	}

	encoder := json.NewEncoder(os.Stdout)
	encoder.SetIndent("", "  ")
	if err := encoder.Encode(result); err != nil {
		fail(err)
	}
}

// compactVectors appends leaves one at a time to a compact range, recording its hashes and root at every size, and every node its
// visitor reports: each leaf, then each node completed by merging.
func compactVectors(version string) compactFixture {
	result := compactFixture{
		Source:    "github.com/transparency-dev/merkle " + version + ": compact.Range, appended one leaf at a time",
		LeafCount: compactLeafCount,
	}

	for _, algorithm := range algorithms {
		hasher := rfc6962.New(algorithm.hash)
		factory := compact.RangeFactory{Hash: hasher.HashChildren}
		r := factory.NewEmptyRange(0)
		vectors := compactAlgorithmVectors{Algorithm: algorithm.name}

		record := func() {
			root, err := r.GetRootHash(nil)
			if err != nil {
				fail(err)
			}
			if r.End() == 0 {
				root = hasher.EmptyRoot()
			}
			vectors.Roots = append(vectors.Roots, hex.EncodeToString(root))
			vectors.Frontiers = append(vectors.Frontiers, hexAll(r.Hashes()))
		}

		record()
		for i := uint64(0); i < compactLeafCount; i++ {
			leaf := hasher.HashLeaf(binary.BigEndian.AppendUint64(nil, i))
			err := r.Append(leaf, func(id compact.NodeID, hash []byte) {
				vectors.Completed = append(vectors.Completed, completedNode{Start: id.Index << id.Level, Size: 1 << id.Level, Hash: hex.EncodeToString(hash)})
			})
			if err != nil {
				fail(err)
			}
			record()
		}

		result.Algorithms = append(result.Algorithms, vectors)
	}

	return result
}

// treeFixture makes the tree vectors: roots and every proof of the small tree, and samples of the large tree.
func treeFixture(version string) fixture {

	leaves := testonly.LeafInputs()
	for i := 0; i < smallExtraLeaves; i++ {
		leaf := make([]byte, mrand.IntN(41))
		if _, err := rand.Read(leaf); err != nil {
			fail(err)
		}
		leaves = append(leaves, leaf)
	}

	large := make([][]byte, largeLeafCount)
	for i := range large {
		large[i] = binary.BigEndian.AppendUint64(nil, uint64(i))
	}

	result := fixture{
		Source:         "github.com/transparency-dev/merkle " + version + ": testonly.Tree, checked with proof.VerifyInclusion and proof.VerifyConsistency",
		Leaves:         hexAll(leaves),
		LargeLeafCount: largeLeafCount,
	}

	for _, algorithm := range algorithms {
		result.Algorithms = append(result.Algorithms, vectors(algorithm.name, rfc6962.New(algorithm.hash), leaves, large))
	}

	return result
}

// vectors makes every root, inclusion proof and consistency proof of the small tree, and samples of the large tree, for one algorithm.
func vectors(name string, hasher *rfc6962.Hasher, leaves, large [][]byte) algorithmVectors {
	small := testonly.New(hasher)
	small.AppendData(leaves...)
	result := algorithmVectors{Algorithm: name}

	for size := uint64(0); size <= small.Size(); size++ {
		result.Roots = append(result.Roots, hex.EncodeToString(small.HashAt(size)))
	}

	for size := uint64(1); size <= small.Size(); size++ {
		for index := uint64(0); index < size; index++ {
			result.Inclusion = append(result.Inclusion, proveInclusion(small, hasher, leaves, index, size))
		}
	}

	for to := uint64(0); to <= small.Size(); to++ {
		for from := uint64(0); from <= to; from++ {
			result.Consistency = append(result.Consistency, proveConsistency(small, hasher, from, to))
		}
	}

	big := testonly.New(hasher)
	big.AppendData(large...)
	result.LargeRoot = hex.EncodeToString(big.Hash())

	for i := 0; i < largeSamples; i++ {
		size := 1 + mrand.Uint64N(big.Size())
		result.LargeInclusion = append(result.LargeInclusion, proveInclusion(big, hasher, large, mrand.Uint64N(size), size))

		to := 1 + mrand.Uint64N(big.Size())
		result.LargeConsistency = append(result.LargeConsistency, proveConsistency(big, hasher, 1+mrand.Uint64N(to), to))
	}

	return result
}

// proveInclusion makes an inclusion proof and checks it with the library's verifier.
func proveInclusion(tree *testonly.Tree, hasher *rfc6962.Hasher, leaves [][]byte, index, size uint64) inclusion {
	path, err := tree.InclusionProof(index, size)
	if err != nil {
		fail(err)
	}
	if err := proof.VerifyInclusion(hasher, index, size, hasher.HashLeaf(leaves[index]), path, tree.HashAt(size)); err != nil {
		fail(fmt.Errorf("inclusion %d in %d: %w", index, size, err))
	}
	return inclusion{Index: index, Size: size, Path: hexAll(path)}
}

// proveConsistency makes a consistency proof and checks it with the library's verifier.
func proveConsistency(tree *testonly.Tree, hasher *rfc6962.Hasher, from, to uint64) consistency {
	path, err := tree.ConsistencyProof(from, to)
	if err != nil {
		fail(err)
	}
	if err := proof.VerifyConsistency(hasher, from, to, path, tree.HashAt(from), tree.HashAt(to)); err != nil {
		fail(fmt.Errorf("consistency %d to %d: %w", from, to, err))
	}
	return consistency{From: from, To: to, Path: hexAll(path)}
}

func hexAll(values [][]byte) []string {
	result := make([]string, 0, len(values))
	for _, value := range values {
		result = append(result, hex.EncodeToString(value))
	}
	return result
}

func fail(err error) {
	fmt.Fprintln(os.Stderr, "merkle-oracle:", err)
	os.Exit(1)
}
