# ECIES oracle

ECIES has no shared test vectors: Project Wycheproof has none, and every implementation makes its own choices. The fixture in the
folder above, `ecies_sec1_test.json`, is therefore made by an independent implementation of SEC 1. These programs made it, and
`generate.sh` runs them again.

| Fixture                | Oracle                                                       | Program                |
|------------------------|--------------------------------------------------------------|------------------------|
| `ecies_sec1_test.json` | Bouncy Castle for .NET 2.7.0, `IesEngine` with a static key | `bouncycastle-dotnet/` |

Bouncy Castle for .NET has no ephemeral-key mode. Given the ephemeral private key and the recipient's public key, its `IesEngine`
computes exactly the steps of SEC 1 v2 §5.1.3: the X9.63 key derivation function over Z with SharedInfo1, AES-CBC with a zero IV and
PKCS #7 padding, and HMAC over EM ‖ SharedInfo2. That makes it the SEC 1 oracle. Bouncy Castle is used only to generate the fixture: it is
not referenced by the library or by the test projects.

The Bouncy Castle (Java), Apple and go-ethereum variants, with their oracles, are on the `feature/ecies-all-variants` branch.

## What the vectors check

The fixture holds vectors in two directions:

- **decrypt**: the oracle encrypted, with an ephemeral key it does not record, here because R is compressed, and the library must decrypt
  to the message.
- **encrypt**: the ephemeral key is fixed and recorded, the other side decrypted the ciphertext to the message, and the library must both
  decrypt it and reproduce it byte for byte. The oracle's own vectors with an uncompressed R are of this kind, and so are the library's
  candidates, made by `candidates/`, which the oracle decrypted.

So the library reads what the oracle writes, and the oracle reads what the library writes. `build_fixtures.py` documents the format, and
refuses to write the fixture if the oracle failed to decrypt any candidate to its message.

## Regenerating

`./generate.sh [work directory]` needs the .NET SDK, and network access to NuGet the first time, for Bouncy Castle. The keys, messages and
shared information are random, so every run writes a different fixture; any run that completes is valid.
