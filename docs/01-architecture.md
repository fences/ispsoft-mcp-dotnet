# 01 — Architecture

## Process model

The server is a normal Windows console process launched by the MCP client over
stdio. There is no HTTP listener.

- `stdin`: newline-delimited JSON-RPC 2.0 requests/notifications (UTF-8).
- `stdout`: newline-delimited JSON-RPC responses only (UTF-8, **no BOM**).
- `stderr`: human-readable logs only.

The process owns:

- the toolkit snapshot (`content/toolkit` or `ISPSOFT_TOOLKIT_ROOT`), including
  the packaged schema (`schema/pou-definition.schema.json`) and docs
  (`docs/22-definition-format.md`);
- the work store (`ISPSOFT_WORK_ROOT/fbs`, `prgs`, `inbox`);
- plan records (`ISPSOFT_WORK_ROOT/mcp-plans`);
- staging builds (`ISPSOFT_WORK_ROOT/mcp-staging`);
- the final output folder (`ISPSOFT_OUTPUT_DIR`).

## Layers

```mermaid
flowchart TD
    Client["MCP client"] -->|stdio JSON-RPC| Host["Ispsoft.Mcp (net48)<br/>JsonRpc + Tools"]
    Host --> Core["Ispsoft.Core (netstandard2.0)"]
    Core --> Cfg["Config + path guard"]
    Core --> Plans["PlanStore / Approval / Lock"]
    Core --> Def["Definitions (JSON model + validator)"]
    Core --> Enc["LadderEncoder"]
    Core --> Pack["Package (ZipCrypto + Deflate + CP1252)"]
    Core --> Gate["CatalogGate + rules"]
    Core --> Cat["Catalog loaders (JSON/CSV)"]
    Content["content/toolkit<br/>catalog, calibration, templates"] --> Cat
    Plans --> Stage["staging build"]
    Stage --> Deliver["deliver_plan -> output dir"]
```

Design rule: `Ispsoft.Mcp` is thin. It parses JSON-RPC, resolves config, and
dispatches to tool handlers. All domain logic lives in `Ispsoft.Core` and is
unit-testable without stdio.

## Module responsibilities

| Module | Responsibility |
|---|---|
| `Mcp/JsonRpcServer` | Dispatch `initialize`, `ping`, `tools/list`, `tools/call`, `resources/*`, `logging/setLevel`; serialize mutating calls. |
| `Mcp/StdioTransport` | Read lines from stdin, write JSON lines to stdout, log errors to stderr. |
| `Mcp/ResourceRegistry` | Allowlisted `ispsoft://` resources over the toolkit snapshot; read-only and `PathGuard`-checked. |
| `Config` | Load env + `--config` JSON, resolve paths, enforce `IsInside`, expose defaults. |
| `Plans` | Plan records, TTL, hash binding, approval file, cross-process lock. |
| `Definitions` | Parse/validate JSON POU definition into the internal model; reserved-name checks; device preflight. |
| `Ispsoft/LadderEncoder` | Produce the exact `.src.txt` (CRLF) from the model. |
| `Ispsoft/PouParser` | Parse `.src` text back to a model for the gate. |
| `Ispsoft/LadderLayout` | Branch-shape validation and reconstruction. |
| `Packaging` | CRC32, ZipCrypto, package write and decode. |
| `Catalog` | Load catalog JSON/CSV, help index, models, families, operand constraints, special registers, device bands. |
| `Gate` | Run catalog/rules validation and produce stable issue codes. |

## Plan lifecycle

```
prepare_plan
  ├─ resolve exact targetCpu (target-required / target-ambiguous if missing)
  ├─ check name/kind/content size
  ├─ refuse a different existing definition unless overwrite=true
  ├─ validate JSON definition (schema + reserved names + device preflight)
  ├─ write fbs/<NAME>.json or prgs/<NAME>.json in the work store
  └─ return planId + planHash + targetCpu

build_plan
  ├─ verify planId, expiry, planHash, definition hash
  ├─ resolve plan.targetCpu + template fixture
  ├─ read header byte 0x10 and reject template-model-mismatch
  ├─ rebuild staging folder
  ├─ encode -> .src.txt, pack -> .FBU/.MPU, decode-and-compare (round-trip)
  ├─ run catalog gate on the generated .src.txt
  └─ record srcHash/packageHash; status=built

deliver_plan
  ├─ require approve=true (and a token in token approval mode)
  ├─ verify status=built and staging hashes
  ├─ refuse a different existing output file unless overwrite=true
  ├─ copy exactly <NAME>.src.txt + <NAME>.FBU|.MPU
  └─ status=delivered
```

`planId` is a one-time, path-safe `plan_<uuid>`. `planHash` is SHA-256 of the
definition content. Expired plans cannot build or deliver; delivered plans remain
readable for audit.

## Why staging

The final output folder must stay clean unless the gate passed. `build_plan`
writes only into `ISPSOFT_WORK_ROOT/mcp-staging/<planId>/`; `deliver_plan` is the
only tool that writes `config.outputDir`, and it copies exactly two files.

## Concurrency

- Mutating tool calls are serialized inside the process.
- `prepare_plan`/`build_plan` also take a cross-process lock at
  `<work>/.mcp-work.lock`, waiting up to `ISPSOFT_LOCK_TIMEOUT_MS`.
- Different POU names use different definition/staging paths. The same name with
  different content needs `overwrite=true` and supersedes the older plan; the old
  plan's hash check then fails.

## Runtime state

- A fresh state object per prepare/build call (no "written this turn" leaks).
- Plan records: JSON files under `ISPSOFT_WORK_ROOT/mcp-plans`.
- Build artifacts: files under the plan's staging directory.

## Large .isp projects

- The project is inflated once, bounded by
  `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES`; the decoder does not keep the raw
  inflated bytes.
- Each POU stores `(SourceStart, SourceLength)` into the single decoded string
  instead of a per-POU copy.
- `decode_isp` pages the inventory (`pousOffset`/`pousLimit`) and the source
  (`offset`/`limit`) and reports `nextOffset`.
- `analyze_pou` returns a structural summary (variables, networks, instructions,
  devices) so analysis does not require the raw text.
- Large text results carry `_meta.chars` so a client can budget context.
