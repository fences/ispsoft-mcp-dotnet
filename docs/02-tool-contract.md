# 02 — MCP tool contract

The server name is `ispsoft`, so clients expose tools as `ispsoft_<name>`. The
wire protocol is JSON-RPC 2.0 over stdio.

## Result envelope

Every tool returns an `McpToolResult`:

```json
{
  "content": [{ "type": "text", "text": "<pretty JSON, 2-space indent>" }],
  "structuredContent": { "...": "same object as the parsed text" },
  "isError": false,
  "_meta": { "chars": 1234 }
}
```

`text` and `structuredContent` carry the same payload. Errors set
`isError: true` and usually carry `{ ok:false, code, message|summary, detail }`.

`_meta` is MCP result metadata (outside the payload). It always carries `chars`,
the length of the model-visible `text`, so a client can budget context without
re-parsing the result. Tools that page large text also set `truncated`,
`returnedChars`, `totalChars` and `nextOffset` in the payload. Error results
never include a stack trace; the stack goes to stderr only.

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
| `tools/list` | The 22 tool definitions below. |
| `tools/call` | Run one tool; mutating calls are serialized. |
| `resources/list` | Static toolkit resources: bundled docs, the JSON schema and the catalog tables. |
| `resources/read` | `{ contents: [{ uri, mimeType, text }] }` for an allowlisted `ispsoft://` URI; unknown URIs are `-32602`. |
| `logging/setLevel` | No-op `{}`. |
| unknown method | JSON-RPC `-32601`. |
| unknown tool | JSON-RPC `-32602`. |
| tool throws | Normal tool result with `isError:true` (not a protocol error). |

The `initialize` instructions state that definitions are **JSON data** and that
`prepare_plan → build_plan → deliver_plan` is required.

## The 22 tools

| # | Tool | Args | Mutating |
|---|---|---|---|
| 1 | `health` | `detail?` (`summary` default, `full`) | no |
| 2 | `catalog` | `instruction?`, `targetCpu?` | no |
| 3 | `search_catalog` | `query`, `status?` (`verified`/`documented`), `limit?`, `targetCpu?` | no |
| 4 | `help` | `instruction`, `role?` | no |
| 5 | `device_range` | `device`, `targetCpu?` | no |
| 6 | `special_register` | `query`, `targetCpu?` | no |
| 7 | `read_doc` | `name`, `section?`, `offset?`, `limit?` | no |
| 8 | `search_docs` | `query`, `limit?` | no |
| 9 | `decode_package` | `path`, `includeText?` | no |
| 10 | `decode_isp` | `path`, `pou?`, `includeText?`, `offset?`, `limit?`, `pousOffset?`, `pousLimit?` | no |
| 11 | `analyze_pou` | `path`, `pou`, `networkLimit?`, `variableLimit?` | no |
| 12 | `list_definitions` | `limit?` | no |
| 13 | `read_definition` | `name`, `kind?`, `detail?` (`full` default, `summary`), `offset?`, `maxChars?` | no |
| 14 | `read_build_output` | `name`, `planId?` | no |
| 15 | `validate_definition` | `content`, `name?`, `kind?`, `targetCpu?`, `emitSource?`, `dryRun?` | no |
| 16 | `validate_source` | `srcText`, `name?`, `kind?`, `strictFbInterfaces?`, `targetCpu?`, `fbInterfaces?` | no |
| 17 | `run_regression` | none | no |
| 18 | `prepare_plan` | `name`, `kind`, `content`, `targetCpu?`, `reason?`, `overwrite?`, `devicePlan?`, `fbInterfaces?` | **yes** |
| 19 | `build_plan` | `planId`, `expectHash?`, `template?` | **yes** |
| 20 | `deliver_plan` | `planId`, `approve`, `expectHash?`, `overwrite?` | **yes** |
| 21 | `plan_status` | `planId?`, `limit?` (default 5) | no |
| 22 | `discard_plan` | `planId` | **yes** |

`decode_isp` reads an **unprotected** `.isp`/`.bak` project container (a
164-byte header plus a raw DEFLATE source stream) and returns the project
properties and POU inventory. `pou=NAME` returns one POU's source;
`includeText=true` returns the whole source; `offset`/`limit` page large text
(default 200000, max 500000). The POU inventory is paged with
`pousOffset`/`pousLimit` (default 200) and reports `pouTotal`,
`pousReturned`, `pousTruncated` and `pousNextOffset`. The inflated stream is
bounded by `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES`; a larger project fails with
`isp-too-large` instead of exhausting memory. It supports the ISPSoft 3.25
program-data table and the earlier fixed `0xA4` layout, detects
`Active_CodePage`, and never writes a file.

`analyze_pou` reads the same container, selects one POU and returns a
**structural** summary: variables, networks (label, node count, per-network
instructions and devices), aggregated `instructions` with `SYMB`/`API_NUM` from
the source, and `devices`. It does not return the raw source, so a large project
stays usable in context; pass `networkLimit`/`variableLimit` to page.

`search_catalog` matches a mnemonic substring and returns compact
`{ name, source, api, status, family }` rows (optionally filtered by
`status=verified|documented`), then `catalog instruction=NAME` returns one full
entry. `search_docs` searches the bundled documents line by line and returns
`{ doc, line, section, text }`.

`health` defaults to `detail="summary"` (mode, resolved target, templates,
catalog counts, docs availability, warnings, runtime). `detail="full"` adds
paths, the model list, the toolkit flags, `configFile` and the full document
report.

`read_definition` defaults to `detail="full"` and returns the serialized
definition with `offset`/`maxChars` paging (default 200000, max 500000).
`detail="summary"` returns metadata, variable/network counts and up to 20
network titles without the JSON text. Both modes add a `definition` object with
`bytes`, `sha256`, `lines`, `totalChars`, `returnedChars`, `truncated` and
`nextOffset`.

`list_definitions` and `plan_status` return `count`, `returned` and
`truncated`; `plan_status` lists at most `limit` (default 5, max 50) plans.

`read_doc` serves the bundled toolkit docs plus
`docs/22-definition-format.md` and `schema/pou-definition.schema.json`.
Convenience aliases are `definition-format`, `pou-schema` and `schema`. A large
document returns a table of contents first; use `section` or `offset`/`limit`.

`list_definitions` returns a `definitions` array with `kind`, `name`
(file name), `pouName`, `declaredKind`, `folder`, `path`, `bytes`, `sha256`,
`parseOk`, and variable/network counts, plus `count`, `returned` and
`truncated` (`limit` defaults to 200, max 1000). `configuredTargetCpu` is the
server target, not a per-definition build target.

`health` reports `docs` (`ok`, `required`, `missing`) and `definitionSchema`
(`name`, `path`, `available`, and `id`/`draft`/`title` when readable).

`validate_source` runs the same full gate resources as `build_plan`, including
instruction families, operand constraints, documented API metadata and the
curated special-register map. It is no longer a reduced gate.

Both `validate_source` (with `kind="prg"`) and `build_plan` reject a Program
that places an `fbcall` chain in `OUTLINK` (`fb-call-in-outlink`);
`validate_definition` reports the same mistake as `fb-call-in-out`. An FB call
is a series element and belongs in `root`.

Argument coercion: `kind` defaults to `fb` when absent and not required; boolean
arguments accept `true`/`false` (and string equivalents where documented).

## Resources

`resources/list` exposes the static toolkit data so a client can read and cache
it once instead of asking the model to re-read it through tools:

| URI | Content |
|---|---|
| `ispsoft://docs/<NN>-*.md`, `ispsoft://docs/20..22-*.md` | Bundled toolkit guides |
| `ispsoft://AGENTS.md`, `ispsoft://README.md`, `ispsoft://tools/README.md`, `ispsoft://calibration/README.md` | Additional bundled docs |
| `ispsoft://schema/pou-definition.schema.json` | POU definition JSON schema |
| `ispsoft://catalog/ispsoft-3.22.json` | Instruction catalog index |
| `ispsoft://catalog/instruction-families.csv` | Target CPU family matrix |
| `ispsoft://catalog/operand-constraints.json` | Operand constraints |
| `ispsoft://catalog/device-ranges.json` | Device bands |
| `ispsoft://catalog/special-registers.json`, `.../special-register-map.json` | Special registers |
| `ispsoft://catalog/plc-models.json`, `.../help-index.json` | Models and help index |

The URI maps to a fixed allowlist of paths under the toolkit root and is checked
with `PathGuard.RequireInside`; unknown or escaping URIs return `-32602`. The
3.3 MB `api-catalog-dvp.json` and 681 KB `documented-instructions.json` are
intentionally not resources; reach them through `catalog`/`help` instead.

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
  │    └─ on rejection: cause=catalog-violation + structured violations/warnings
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

## Failure shape

Every failure is a normal tool result with `isError:true` (not a JSON-RPC error)
and carries:

- `ok:false`;
- a stable `code` from the table below;
- one of `message` or `summary`;
- `hint` and/or `next` when the caller can act;
- optional `detail`, `errors` or `violations`.

`build_plan` failures add structured `violations`/`warnings` (gate) or `errors`
(parse) alongside the legacy `detail` string, so a model does not have to parse
JSON inside a string. Stack traces are never returned; they go to stderr.
Codes are canonical: `invalid-args` (not `invalid-arguments`), `not-found`,
`path-outside-workspace`, `project-too-large`, `tool-failed`.

## Error codes

| Code | Meaning |
|---|---|
| `invalid-args` | Missing or malformed argument, or an unknown `read_doc` name. |
| `not-found` | A document, definition, build output, package, plan or special-register entry does not exist. |
| `toolkit-missing` | Required toolkit data (catalog or special-register files) is absent. |
| `path-outside-workspace` | A path escapes the configured roots. |
| `project-too-large` | The `.isp` file itself exceeds the 64 MB input cap. |
| `isp-too-large` | The inflated program data exceeds `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES`. |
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
