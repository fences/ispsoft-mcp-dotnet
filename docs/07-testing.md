# 07 — Testing

The test suite is xUnit on `net48` and covers the core library, the stdio host,
the plan lifecycle and the catalog gate.

## Running

```bat
dotnet build -c Release
dotnet test -c Release
```

The suite uses the bundled toolkit snapshot in `content/toolkit/`, which holds
`catalog/ispsoft-3.22.json`, `calibration/`, `docs/`, `schema/` and `tools/`. The
test host also checks the build output and accepts `ISPSOFT_TOOLKIT_ROOT` as an
override.

## What is covered

| Area | Tests |
|---|---|
| Transport | Real stdio `initialize` + `ping` handshake against the built exe; BOM-free stdout |
| Configuration | Environment/config precedence, path confinement, CLI output |
| Decoding | ZipCrypto and raw-DEFLATE packages, CP1252 text, negative cases |
| Encoding | Byte-identical `.src.txt` for the calibration set; package round-trip |
| Definitions | Strict JSON parsing, aggregated issues with `pointer`/`expected`/`allowed`/`suggestion`, reserved names, device preflight, `emitSource` preview |
| Documentation | Toolkit copies of `docs/22-definition-format.md` and `schema/pou-definition.schema.json` match the canonical files; every read_doc path exists |
| Gate | Catalog/rules verdicts and stable issue codes, including negative fixtures; `validate_source` uses the full build gate; a Program `fbcall` in `out` is rejected (`fb-call-in-outlink` / `fb-call-in-out`) while root placement passes |
| Health | `docs` and `definitionSchema` availability are reported |
| Plans | `prepare_plan` → `build_plan` → `deliver_plan`, hashes, expiry, approvals, overwrite rules |
| `.isp` reader | Project properties and POU inventory; bounded inflate (`isp-too-large`); lazy POU slices; `analyze_pou` structure |
| Discovery | `search_catalog`/`search_docs` filters and limits; MCP resources list/read and path confinement |
| Error contract | Failures are `isError:true` with `code` + message/summary + hint/next; `not-found`/`invalid-args` codes; `build_plan` exposes structured violations |
| Operand constraints | The 73-entry table loads; device and constant boundaries match the reviewed ES2-family source exactly |
| Token budget | `_meta.chars`, `truncated`/`nextOffset`, summary modes (`health`, `read_definition`), list limits, POU paging |
| Safety | Shipped source does not spawn processes or use the network |

## Fixtures

- `tests/Ispsoft.Tests/Fixtures/definitions/` — JSON POU definitions checked in
  with the repository.
- `tests/Ispsoft.Tests/Fixtures/gate-expectations.json` — expected gate verdicts and
  codes for the regression sources.
- `tests/Ispsoft.Tests/Fixtures/negative/` — `.src.txt` inputs that must be
  rejected.
- `tests/Ispsoft.Tests/Fixtures/positive/` — `.src.txt` inputs that must pass
  the gate (for example an FB call placed in `root`).
- Calibration `.src.txt`, `.FBU` and `.MPU` files are read from
  `content/toolkit/calibration/` and are checked in with the repository. They
  are golden outputs.

When you change encoder, packer or gate behaviour, update the affected fixtures
and add a regression test in the same change.

`CAL_TMRCNT` is special: its nine instruction chains are built in memory by
`RegressionRunner`, so there is no `CAL_TMRCNT.json` fixture. Only the decoded
`.src.txt` export is read from `content/toolkit/calibration/`.
