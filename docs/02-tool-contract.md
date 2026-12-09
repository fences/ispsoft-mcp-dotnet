# 02 — MCP tool contract

The server name is `ispsoft`, so clients expose tools as `ispsoft_<name>`. The
wire protocol is JSON-RPC 2.0 over stdio.

## Result envelope

Every tool returns an `McpToolResult`:

```json
{
  "content": [{ "type": "text", "text": "<pretty JSON, 2-space indent>" }],
  "structuredContent": { "...": "same object as the parsed text" },
  "isError": false
}
```

`text` and `structuredContent` carry the same payload. Errors set
`isError: true` and usually carry `{ ok:false, code, message|summary, detail }`.

## Presentation fields

The tool list also carries a short human `title` per tool for the client UI and
tool selection; it does not change `inputSchema` or any result shape.

Results may add two optional fields:

| Field | Meaning |
|---|---|
| `hint` | How to fix the failure (for example "pass targetCpu=DVP-ES2"). |
| `next` | The next lifecycle call (`prepare_plan` → `build_plan` → `deliver_plan`). |

Both are advisory text; `ok`/`code`/`summary`/`detail` remain the authoritative
fields. `initialize.instructions` states the expected presentation (concise
Markdown, user's language, no raw JSON unless requested), and `health` exposes
the resolved `target` and `templates` so a CPU question can be answered from one
call plus `device_range`.

## Methods

| Method | Behaviour |
|---|---|
| `initialize` | Protocol version (accept `2025-06-18`, `2025-03-26`, `2024-11-05`; default `2025-06-18`), capabilities, `serverInfo`, `instructions`. |
| `notifications/initialized` | Accepted, no response. |
| `ping` | `{}` |
| `tools/list` | The 19 tool definitions below. |
| `tools/call` | Run one tool; mutating calls are serialized. |
| `resources/list` | `{ resources: [] }` |
| `resources/read` | JSON-RPC error `-32602` ("use the tools"). |
| `logging/setLevel` | No-op `{}`. |
| unknown method | JSON-RPC `-32601`. |
| unknown tool | JSON-RPC `-32602`. |
| tool throws | Normal tool result with `isError:true` (not a protocol error). |

The `initialize` instructions state that definitions are **JSON data** and that
`prepare_plan → build_plan → deliver_plan` is required.

## The 19 tools

| # | Tool | Args | Mutating |
|---|---|---|---|
| 1 | `health` | none | no |
| 2 | `catalog` | `instruction?`, `targetCpu?` | no |
| 3 | `help` | `instruction`, `role?` | no |
| 4 | `device_range` | `device`, `targetCpu?` | no |
| 5 | `special_register` | `query`, `targetCpu?` | no |
| 6 | `read_doc` | `name`, `section?`, `offset?`, `limit?` | no |
| 7 | `decode_package` | `path`, `includeText?` | no |
| 8 | `list_definitions` | none | no |
| 9 | `read_definition` | `name`, `kind?` | no |
| 10 | `read_build_output` | `name`, `planId?` | no |
| 11 | `validate_definition` | `content`, `name?`, `kind?`, `targetCpu?`, `emitSource?`, `dryRun?` | no |
| 12 | `validate_source` | `srcText`, `name?`, `kind?`, `strictFbInterfaces?`, `targetCpu?`, `fbInterfaces?` | no |
| 13 | `run_regression` | none | no |
| 14 | `prepare_plan` | `name`, `kind`, `content`, `targetCpu?`, `reason?`, `overwrite?`, `devicePlan?`, `fbInterfaces?` | **yes** |
| 15 | `build_plan` | `planId`, `expectHash?`, `template?` | **yes** |
| 16 | `deliver_plan` | `planId`, `approve`, `expectHash?`, `overwrite?` | **yes** |
| 17 | `plan_status` | `planId?` | no |
| 18 | `discard_plan` | `planId` | **yes** |
| 19 | `decode_isp` | `path`, `pou?`, `includeText?`, `offset?`, `limit?` | no |

`decode_isp` reads an **unprotected** `.isp`/`.bak` project container (a
164-byte header plus a raw DEFLATE source stream) and returns the project
properties and POU inventory. `pou=NAME` returns one POU's source;
`includeText=true` returns the whole source; `offset`/`limit` page large text
(default 200000, max 500000). It supports the ISPSoft 3.25 program-data table
and the earlier fixed `0xA4` layout, detects `Active_CodePage`, and never writes
a file.

`read_doc` serves the bundled toolkit docs plus
`docs/22-definition-format.md` and `schema/pou-definition.schema.json`.
Convenience aliases are `definition-format`, `pou-schema` and `schema`. A large
document returns a table of contents first; use `section` or `offset`/`limit`.

`list_definitions` now returns a `definitions` array with `kind`, `name`
(file name), `pouName`, `declaredKind`, `folder`, `path`, `bytes`, `sha256`,
`parseOk`, and variable/network counts. `configuredTargetCpu` is the server
target, not a per-definition build target.

`health` reports `docs` (`ok`, `required`, `missing`) and `definitionSchema`
(`name`, `path`, `available`, and `id`/`draft`/`title` when readable).

`validate_source` runs the same full gate resources as `build_plan`, including
instruction families, operand constraints, documented API metadata and the
curated special-register map. It is no longer a reduced gate.

Argument coercion: `kind` defaults to `fb` when absent and not required; boolean
arguments accept `true`/`false` (and string equivalents where documented).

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

## Definition issue fields

`validate_definition.errors` and `prepare_plan.errors` use the same additive
shape: `code`, `message`, `path`, `pointer` (RFC 6901), `expected`, `allowed`
and `suggestion`. Codes and `path` remain stable; the other fields are optional
hints. With `emitSource=true` (or `dryRun=true`), `validate_definition` also
returns `source` (`text`, `chars`, `bytes`, `encoding`, `lineEnding`, `sha256`)
or `sourceError`; nothing is written.

## Error codes

| Code | Meaning |
|---|---|
| `invalid-args` | Missing or malformed argument, or an unknown `read_doc` name. |
| `not-found` | A document, definition, plan, file or specific special-register entry does not exist. |
| `toolkit-missing` | Required toolkit data (catalog or special-register files) is absent. |
| `path-outside-workspace` | A path escapes the configured roots. |
| `target-required` / `target-ambiguous` | `targetCpu` must be supplied or narrowed. |
| `definition-invalid` | Schema or semantic validation failed. |
| `gate-failed` | Catalog/rules gate rejected the source. |
| `plan-expired` / `plan-hash-mismatch` | The plan is stale or was superseded. |
| `approval-required` | Delivery was attempted without `approve=true`. |
| `not-built` | Delivery was attempted before a successful build. |
| `output-conflict` | Output exists and `overwrite` is not set. |
| `tool-failed` | Unexpected internal failure; `detail` carries the message. |

Unknown tools are protocol errors (`-32602`); a known tool that fails returns a
normal result with `isError:true`.
