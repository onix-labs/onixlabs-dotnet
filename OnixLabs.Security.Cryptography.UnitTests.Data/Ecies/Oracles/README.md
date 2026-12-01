# ECIES oracles

ECIES has no shared test vectors: Project Wycheproof has none, and every implementation makes its own choices. The fixtures in the
folder above (`ecies_*_test.json`) are therefore made by the implementations that each `EciesScheme` variant is meant to work with.
These programs made them, and `generate.sh` runs them all again.

| Fixture                          | Oracle                                                         | Program                         |
|----------------------------------|----------------------------------------------------------------|---------------------------------|
| `ecies_sec1_test.json`           | Bouncy Castle for .NET 2.7.0, `IesEngine` with a static key   | `bouncycastle-dotnet/`          |
| `ecies_bouncycastle_test.json`   | Bouncy Castle Java provider 1.87, `ECIESwith…AES-CBC` ciphers | `bouncycastle-java/`            |
| `ecies_apple_test.json`          | Apple's Security framework, `SecKeyCreateEncryptedData`        | `apple/`                        |
| `ecies_ethereum_test.json`       | go-ethereum v1.17.10, `crypto/ecies`                           | `ethereum/`                     |

Bouncy Castle for .NET has no ephemeral-key mode. Given the ephemeral private key and the recipient's public key, its `IesEngine`
computes exactly the steps of SEC 1 v2 §5.1.3, which makes it the SEC 1 oracle. The Bouncy Castle variant is the Java provider's, which
derives keys from R ‖ Z and adds a length tag to the MAC.

## What the vectors check

Each fixture holds vectors in two directions:

- **decrypt**: the oracle encrypted, with its own random ephemeral key, and the library must decrypt to the message.
- **encrypt**: the library encrypted with a fixed ephemeral key (and, for go-ethereum, a fixed IV), the oracle decrypted that ciphertext
  to the message, and the library must reproduce the ciphertext byte for byte. The SEC 1 oracle can be given the ephemeral key, so its
  own vectors with an uncompressed R are of this kind too.

So every variant is checked both ways: the library reads what the oracle writes, and the oracle reads what the library writes.
`candidates/` makes the library's ciphertexts for the second direction. `build_fixtures.py` documents the format, and refuses to write a
fixture if an oracle failed to decrypt any candidate to its message.

## Regenerating

`./generate.sh [work directory]` needs:

- macOS, for the Apple oracle (`clang` and the Security framework);
- the .NET SDK, for the candidates and the SEC 1 oracle;
- Docker, for the Java oracle, which runs in `eclipse-temurin:25-jdk` with `bcprov-jdk18on` from Maven Central, checked against its
  SHA-1;
- Go, for the go-ethereum oracle;
- network access to NuGet, Maven Central and the Go module proxy, the first time.

The keys, messages and IVs are random, so every run writes different fixtures; any run that completes is valid.

## Findings

- go-ethereum's ECIES works only on secp256k1. On P-256 and P-384 it returns "invalid elliptic curve", because Go's standard curves do
  not have the point-encoding methods it requires, and on P-521 it would panic, because it copies the 66-byte shared secret into a
  64-byte buffer. go-ethereum also refuses to encrypt an empty message, though it decrypts one.
- Apple's `Standard` and `Cofactor` algorithms give the same results, as they must on curves with a cofactor of one. Its AES key is 16
  bytes on P-256 and 32 bytes on P-384 and P-521, and its AES-GCM nonce is 16 bytes, which .NET's `AesGcm` does not accept.
