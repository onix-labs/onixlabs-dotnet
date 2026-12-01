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

// The go-ethereum oracle for the ECIES tests. It uses go-ethereum's own crypto/ecies package.
//
//   go run . generate > generated.json          Writes go-ethereum-made ciphertexts, in the fixture format.
//   go run . verify < candidates.txt > out.txt   Decrypts the library's "ethereum" candidates and writes "id plaintext" lines, or
//                                               "id FAIL" when go-ethereum refuses the ciphertext.
package main

import (
	"bufio"
	"crypto/rand"
	"encoding/hex"
	"encoding/json"
	"fmt"
	"os"
	"strings"

	"github.com/ethereum/go-ethereum/crypto"
	"github.com/ethereum/go-ethereum/crypto/ecies"
)

type vector struct {
	ID          int    `json:"id"`
	Direction   string `json:"direction"`
	Curve       string `json:"curve"`
	Scheme      string `json:"scheme"`
	Recipient   string `json:"recipient"`
	Ephemeral   string `json:"ephemeral"`
	IV          string `json:"iv"`
	SharedInfo1 string `json:"sharedInfo1"`
	SharedInfo2 string `json:"sharedInfo2"`
	Msg         string `json:"msg"`
	Ct          string `json:"ct"`
}

func main() {
	if len(os.Args) == 2 && os.Args[1] == "generate" {
		generate()
	} else if len(os.Args) == 2 && os.Args[1] == "verify" {
		verify()
	} else {
		fmt.Fprintln(os.Stderr, "usage: go run . generate | verify < candidates.txt")
		os.Exit(2)
	}
}

func generate() {
	cases := []struct {
		length int
		s1, s2 string
	}{{1, "", ""}, {15, "", ""}, {16, "", ""}, {17, "", ""}, {100, "", ""}, {1000, "", ""}, {32, "0102", ""},
		{32, "", "0304"}, {32, "05", "060708"}, {200, "6c6162656c", "00000000000000c8"}}
	var vectors []vector

	for _, c := range cases {
		key, err := crypto.GenerateKey()
		check(err)
		message := make([]byte, c.length)
		_, err = rand.Read(message)
		check(err)
		s1, s2 := decode(c.s1), decode(c.s2)
		ciphertext, err := ecies.Encrypt(rand.Reader, &ecies.ImportECDSA(key).PublicKey, message, s1, s2)
		check(err)

		recipient := append(crypto.FromECDSAPub(&key.PublicKey), crypto.FromECDSA(key)...)
		vectors = append(vectors, vector{ID: len(vectors) + 1, Direction: "decrypt", Curve: "secp256k1", Scheme: "ethereum",
			Recipient: hex.EncodeToString(recipient), SharedInfo1: c.s1, SharedInfo2: c.s2, Msg: hex.EncodeToString(message),
			Ct: hex.EncodeToString(ciphertext)})
	}

	output, err := json.MarshalIndent(vectors, "", " ")
	check(err)
	fmt.Println(string(output))
}

func verify() {
	scanner := bufio.NewScanner(os.Stdin)
	scanner.Buffer(make([]byte, 1<<20), 1<<20)

	for scanner.Scan() {
		// id, scheme, curve, recipient, ephemeral, iv, sharedInfo1, sharedInfo2, msg, ct
		fields := strings.Fields(scanner.Text())
		if len(fields) != 10 || fields[1] != "ethereum" {
			continue
		}
		recipient := decode(fields[3])
		key, err := crypto.ToECDSA(recipient[65:])
		check(err)
		plaintext, err := ecies.ImportECDSA(key).Decrypt(decode(fields[9]), decode(fields[6]), decode(fields[7]))
		if err != nil {
			fmt.Printf("%s FAIL %v\n", fields[0], err)
		} else {
			fmt.Printf("%s %s\n", fields[0], hex.EncodeToString(plaintext))
		}
	}
}

func decode(value string) []byte {
	if value == "-" || value == "" {
		return nil
	}
	bytes, err := hex.DecodeString(value)
	check(err)
	return bytes
}

func check(err error) {
	if err != nil {
		panic(err)
	}
}
