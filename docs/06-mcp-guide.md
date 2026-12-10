# 12 — MCP guide (English)

This document describes every capability, tool, parameter and setting of the
`ispsoft` MCP server, with a complete hypothetical example. The normative
contract remains `docs/02-tool-contract.md`, `docs/03-config.md` and
`docs/04-definition-format.md`; this guide is the day-to-day reference.

> Persian version: [`docs/06-mcp-guide.fa.md`](06-mcp-guide.fa.md)

## Contents

1. Overview
2. Setup and configuration
3. Result contract
4. Read-only tools
5. Plan-lifecycle tools (mutating)
6. The prepare → build → deliver lifecycle
7. JSON definition format
8. Complete hypothetical example
9. Reading and analysing an existing package (`.FBU`/`.MPU`)
10. Common errors
11. Security and limits
12. Clean output in an IDE
13. References

---

## 1) Overview

`ispsoft` is a **stdio** MCP server: JSON-RPC 2.0 in/out, `stdout` carries only
the protocol, and `stderr` carries logs. It:

- accepts a POU definition as **data-only JSON**;
- produces `.src.txt` byte-for-byte and packs it into `.FBU` (FB) or `.MPU`
  (Program), verifying the result with a round-trip;
- decodes existing packages;
- runs the catalog/rules gate;
- keeps the plan lifecycle (`planId`/`planHash`, staging, exactly-two-file
  delivery);
- never executes scripts, external processes or network calls.

There are 22 tools: 18 read-only and 4 mutating. Static data is also exposed as
`ispsoft://` MCP resources.

```mermaid
flowchart LR
    C["MCP client<br/>Kilo / VS Code / harness"] -->|stdio JSON-RPC| S["Ispsoft.Mcp"]
    S --> T1["Read-only tools<br/>catalog, help, decode, ..."]
    S --> T2["Plan lifecycle<br/>prepare → build → deliver"]
    T1 --> K["Ispsoft.Core<br/>catalog / decoder / encoder / gate"]
    T2 --> K
```

---

## 2) Setup and configuration

### Running

```text
Ispsoft.Mcp.exe                 # start the stdio server (normal mode)
Ispsoft.Mcp.exe --version       # name and version
Ispsoft.Mcp.exe --print-config  # resolved config (no secrets)
Ispsoft.Mcp.exe --doctor        # check OS/.NET 4.8/paths/catalog
Ispsoft.Mcp.exe --health        # JSON health report
Ispsoft.Mcp.exe approve <planId># write the approval file in token mode
```

### Precedence

1. Environment variables (`ISPSOFT_*`)
2. JSON config v1 (`--config` or `ISPSOFT_CONFIG`)
3. Defaults

Relative paths in a config file resolve against that file's folder. Unknown keys
are ignored.

### Environment variables

| Variable | Meaning | Default |
|---|---|---|
| `ISPSOFT_CONFIG` | Path to a JSON config file | — |
| `ISPSOFT_DATA_ROOT` | Per-user data root | `%LOCALAPPDATA%\ispsoft-fb-mcp` |
| `ISPSOFT_TOOLKIT_ROOT` | Catalog/docs/calibration | `<package>/content/toolkit` |
| `ISPSOFT_WORK_ROOT` | Work store (`fbs`, `prgs`, `inbox`, plans, staging) | `<data>/work` |
| `ISPSOFT_OUTPUT_DIR` | Final delivery folder | `<data>/output` |
| `ISPSOFT_DECODED_DIR` | Decoded output | `<data>/decoded` |
| `ISPSOFT_STAGING_DIR` | Staging root | `<work>/mcp-staging` |
| `ISPSOFT_PLANS_DIR` | Plan records | `<work>/mcp-plans` |
| `ISPSOFT_APPROVALS_DIR` | Approval files | `<work>/mcp-approvals` |
| `ISPSOFT_CALIBRATION_ROOT` | Optional catalog overlay | — |
| `ISPSOFT_MODE` | `readonly` or `write` | `readonly` |
| `ISPSOFT_APPROVAL_MODE` | `client`, `token` or `none` | `client` |
| `ISPSOFT_TARGET_CPU` | Target CPU model/group or `auto` | `auto` |
| `ISPSOFT_TARGET_FIRMWARE` | Target firmware version | empty |
| `ISPSOFT_DEFAULT_TEMPLATE` | Default FB template | `calibration/SampleFbGuide.FBU` |
| `ISPSOFT_PROGRAM_TEMPLATE` | Default Program template | `calibration/SampleProgram.MPU` |
| `ISPSOFT_REQUEST_TIMEOUT_MS` | Tool/build timeout | `240000` |
| `ISPSOFT_MAX_ATTACHMENT_KB` | Max attachment size | `2000` |
| `ISPSOFT_MAX_DEFINITION_BYTES` | Max definition size | `524288` |
| `ISPSOFT_PLAN_TTL_MS` | Plan TTL | `1800000` |
| `ISPSOFT_APPROVAL_TTL_MS` | Approval TTL | `1800000` |
| `ISPSOFT_LOCK_TIMEOUT_MS` | Cross-process lock wait | `15000` |
| `ISPSOFT_ALLOW_OUTSIDE_READS` | Allow reads outside the workspace (`1`/`true`) | `0` |
| `ISPSOFT_MCP_NAME` | Server name | `ispsoft-mcp` |
| `ISPSOFT_MCP_VERSION` | Server version | build version |

> The server has no external script-runtime setting.

### Client config example

```json
{
  "mcp": {
    "ispsoft": {
      "type": "local",
      "command": ["C:\\tools\\ispsoft-mcp\\Ispsoft.Mcp.exe"],
      "environment": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "%LOCALAPPDATA%\\ispsoft-fb-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "%USERPROFILE%\\ispsoft-fb-build",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_MODE": "readonly"
      },
      "timeout": 240000
    }
  }
}
```

For writes, set `ISPSOFT_MODE=write` and an `ISPSOFT_APPROVAL_MODE` other than
`none` (the default is `client`).

---

## 3) Result contract

Every tool returns an `McpToolResult`:

```json
{
  "content": [{ "type": "text", "text": "<2-space JSON>" }],
  "structuredContent": { "...": "the same object" },
  "isError": false
}
```

- `text` is the payload serialized as JSON.
- `structuredContent` is the same object for client rendering/validation.
- `_meta.chars` is the length of `text`, for context budgeting.
- Tool failures set `isError: true`; they are not protocol errors. Each failure
  carries `code`, `message` or `summary`, and `hint`/`next` when the caller can
  act. Stack traces are never returned (they go to stderr).

### Additive fields

| Field | Meaning |
|---|---|
| `title` (in `tools/list`) | Short human label per tool for UI and tool selection |
| `hint` | How to fix a failure (for example "pass targetCpu=DVP-ES2") |
| `next` | The next lifecycle call |
| `pointer` / `expected` / `allowed` / `suggestion` | Additive detail on `validate_definition` / `prepare_plan` issues |
| `violations` / `warnings` / `errors` | Structured arrays on `build_plan` failures (also kept in `detail`) |
| `truncated` / `nextOffset` | Paging state for large text results |

These fields are additive and do not change the `ok`/`code`/`summary`/`detail`
shape.

### Presentation guidance

`initialize.instructions` tells the model to answer in the user's language, keep
identifiers (`TYPE/SYMB/API_NUM` and device addresses) unchanged, prefer a
concise Markdown summary or table over raw JSON, and for a CPU question call
`health` + `device_range` (plus `catalog` when needed).

---

## 4) Read-only tools

| Tool | Parameters | Purpose |
|---|---|---|
| `health` | `detail?` | Server, mode/approval, target, templates, catalog and runtime; `full` adds paths and model/toolkit details |
| `catalog` | `instruction?`, `targetCpu?` | Verified catalog index or one full entry; source of truth for `TYPE/SYMB/API_NUM` |
| `search_catalog` | `query`, `status?`, `limit?`, `targetCpu?` | Compact mnemonic matches (`name`, `source`, `api`, `status`, `family`) |
| `help` | `instruction`, `role?` | CHM metadata: data types, ranges, constants, help page |
| `device_range` | `device`, `targetCpu?` | X/Y/M/S/D/T/C ranges, timer/counter bands, `Kn` span |
| `special_register` | `query`, `targetCpu?` | Special M/D register with scope/timing and CHM notes |
| `read_doc` | `name`, `section?`, `offset?`, `limit?` | Toolkit docs, `22-definition-format.md` and `schema/pou-definition.schema.json`; large docs return a table of contents first |
| `search_docs` | `query`, `limit?` | Line-level document search with doc/section/line/snippet |
| `decode_package` | `path`, `includeText?` | Decode `.FBU/.MPU/.FCU/.CLU` + POU summary |
| `decode_isp` | `path`, `pou?`, `includeText?`, `offset?`, `limit?`, `pousOffset?`, `pousLimit?` | Decode an unprotected `.isp`/`.bak` project + paged POU inventory |
| `analyze_pou` | `path`, `pou`, `networkLimit?`, `variableLimit?` | Structural summary of one POU: variables, networks, instructions, devices |
| `list_definitions` | `limit?` | List `fbs/` and `prgs/` with kind, counts, bytes and SHA-256 |
| `read_definition` | `name?`, `kind?`, `detail?`, `offset?`, `maxChars?` | Read `fbs|prgs/<NAME>.json` with provenance; `summary` omits the text |
| `read_build_output` | `name`, `planId?` | Read `<NAME>.src.txt` from staging or the final output |
| `validate_definition` | `content`, `name?`, `kind?`, `targetCpu?`, `emitSource?`, `dryRun?` | Validate JSON (schema/reserved names/preflight); optionally emit `.src` |
| `validate_source` | `srcText`, `name?`, `kind?`, `strictFbInterfaces?`, `targetCpu?`, `fbInterfaces?` | The same full catalog/rules gate as a build |
| `run_regression` | — | In-process encoder + instruction regression |
| `plan_status` | `planId?`, `limit?` | One plan's status or the most recent plans (default 5) |

### Notes

- `catalog` also reports `family_columns`/`family_blocked`/`family_unrecorded`
  for the target CPU. `family_blocked` instructions are invalid for that target.
- `help` is CHM documentation only; `verified` status and `API_NUM` come from
  `catalog`.
- `read_doc` accepts `22`, `definition-format`,
  `schema/pou-definition.schema.json`, `pou-schema` and `schema` in addition to
  the toolkit docs. The schema and format guide are shipped in `content/toolkit`.
- `list_definitions` returns a `definitions` array with `kind`, file `name`,
  `pouName`, `declaredKind`, `bytes`, `sha256`, `parseOk` and counts.
- `validate_definition` with `emitSource=true` (or `dryRun=true`) returns the
  generated `.src` text, byte count and SHA-256 without writing anything.
- `validate_source` uses the same full gate resources as `build_plan`
  (families, operand constraints, documented API and curated special registers).
- `decode_package`:
  - `includeText=false` → summary, container facts and POU summary.
  - `includeText=true` → the `.src` text (up to 200,000 characters) after
    `--- decoded text ---`.
  - The path may be absolute, relative to `WorkRoot`, `file:///...`, quoted or
    `~`.
  - 64 MB cap; a non-ZIP file is rejected with `no-zip`.
- `validate_source` is the same gate `build_plan` runs after encoding, so it is
  useful for debugging without writing a package.
- `decode_isp`:
  - reads an **unprotected** project container (164-byte header + raw DEFLATE);
  - supports the ISPSoft 3.25 program-data table (`0x94/0x98`) and the earlier
    fixed `0xA4/0xAA` layout;
  - detects `Active_CodePage` (for example 1256) and returns UTF-decoded source;
  - `pou=NAME` returns one POU's source; `includeText=true` returns the whole
    project source; `offset`/`limit` page large text (default 200000, max 500000);
  - `pousOffset`/`pousLimit` page the POU inventory and report `pouTotal`/
    `pousTruncated`/`pousNextOffset`;
  - the inflated stream is bounded by `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES`
    (default 64 MB) and a larger project fails with `isp-too-large`;
  - 64 MB file cap; never writes a file.
- `analyze_pou` returns only structure (variables, networks, instructions with
  `SYMB`/`API_NUM`, devices) so a large project can be analyzed without the raw
  source.
- Large text results carry `_meta.chars`, plus `truncated`/`nextOffset` where the
  tool pages; tool errors never include a stack trace (it goes to stderr).
- `resources/list` and `resources/read` expose the docs, schema and catalog
  tables as allowlisted `ispsoft://` URIs.
- `run_regression` can take several minutes.

---

## 5) Plan-lifecycle tools (mutating)

| Tool | Parameters | Output |
|---|---|---|
| `prepare_plan` | `name`, `kind`, `content` (required); `targetCpu?`, `reason?`, `overwrite?`, `devicePlan?`, `fbInterfaces?` | `planId` + `planHash` |
| `build_plan` | `planId` (required); `expectHash?`, `template?` | Staging build + gate + hashes |
| `deliver_plan` | `planId`, `approve` (required, must be `true`); `expectHash?`, `overwrite?` | Copy exactly two files |
| `discard_plan` | `planId` | Delete the record and staging |

### Key rules

- `prepare_plan` requires `ISPSOFT_MODE=write` and `approvalMode != none`.
- `targetCpu` must be an **exact model**; `auto` fails with `target-required`, and
  a group without a model fails with `target-ambiguous`.
- For a Program, `devicePlan` must cover **every** address/`Kn` token used.
- For a Program that calls FBs, `fbInterfaces` must describe each called FB.
- `build_plan` writes only inside `.../mcp-staging/<planId>/`.
- `deliver_plan` is the only tool that writes the final output, and it copies
  exactly `<NAME>.src.txt` + `<NAME>.FBU|.MPU`.
- `planHash` is the SHA-256 of the definition content; `expectHash` must match.
- An expired plan cannot build or deliver.

---

## 6) The prepare → build → deliver lifecycle

```mermaid
sequenceDiagram
    participant U as User/model
    participant M as MCP
    U->>M: prepare_plan(name, kind, content, targetCpu, devicePlan, fbInterfaces)
    M-->>U: planId + planHash + next
    U->>M: build_plan(planId, expectHash)
    M->>M: encode → pack → decode → compare
    M->>M: catalog gate
    M-->>U: staging + srcHash/packageHash + next
    U->>M: deliver_plan(planId, approve=true, expectHash)
    M-->>U: two final files + hashes
```

If a build fails, the plan becomes `failed` and `hint`/`detail` explain why.
`discard_plan` deletes only the record and staging, not the `fbs/prgs`
definition and not delivered output.

---

## 7) JSON definition format

Top level:

```json
{
  "name": "MAIN",
  "kind": "prg",
  "comment": "",
  "enEno": true,
  "version": "1.00",
  "variables": [],
  "networks": []
}
```

- `name`: `^[A-Za-z_][A-Za-z0-9_]{0,30}$`, not reserved.
- `kind`: `fb` → `<NAME>.FBU`; `prg` → `<NAME>.MPU`.
- `enEno`/`version` are optional (default `TRUE`/`1.00`).
- At least one network is required.

Variable:

```json
{ "name": "RUN", "type": "BOOL", "scope": "VAR_INPUT", "initial": "", "comment": "", "device": "" }
```

- `scope`: `VAR_INPUT`, `VAR_OUTPUT`, `VAR`, `VAR_IN_OUT`.
- `device` only for `kind=prg` and `scope=VAR`.
- `comment` is ASCII only.

Node kinds:

| `kind` | Example | Output |
|---|---|---|
| `no` / `nc` / `ldp` / `ldf` | `{"kind":"no","device":"X0"}` | TYPE 1/2/3/4 |
| `inv` | `{"kind":"inv"}` | TYPE 26 |
| `out` / `set` / `rst` | `{"kind":"out","device":"Y0"}` | TYPE 13/15/16 |
| `cmp` | `{"kind":"cmp","operator":"=","a":"D0","b":"K10"}` | chain 11+10+12+7 |
| `inst` | `{"kind":"inst","symbol":"MOV","api":28,"inputs":["D0"],"outputs":["D1"]}` | chain 11+9+12+7 |
| `fbcall` | `{"kind":"fbcall","symbol":"FB_X","instance":"I1","inputs":[],"outputs":[]}` | chain 11+8+12+7 |
| `branch` / `outbranch` | `{"kind":"branch","legs":[{"items":[...]}]}` | TYPE 5/6/29 |

Full details: `docs/04-definition-format.md` and
`schema/pou-definition.schema.json`.

---

## 8) Complete hypothetical example

Suppose the user has a production line and wants this Program built and
delivered:

- start/stop with `X0`/`X1`, output `Y0`
- timer `T0` for `K50`
- call an FB `FB_MOTOR` with input `RUN` and output `ALARM`

### Step 0 — target CPU

```json
{ "tool": "health" }
```

Part of the response:

```json
{
  "ok": true,
  "target": { "requested": "DVP-ES2", "code": "ok", "resolved": "DVP-ES2", "group": "ES2" },
  "templates": { "fb": "calibration/SampleFbGuide.FBU", "program": "calibration/SampleProgram.MPU" }
}
```

### Step 1 — check devices

```json
{ "tool": "device_range", "arguments": { "device": "T0", "targetCpu": "DVP-ES2" } }
```

And for a bit combination:

```json
{ "tool": "device_range", "arguments": { "device": "K4Y0", "targetCpu": "DVP-ES2" } }
```

### Step 2 — the Program definition

```json
{
  "name": "MAIN",
  "kind": "prg",
  "variables": [
    { "name": "MOTOR1", "type": "FB_MOTOR", "scope": "VAR" }
  ],
  "networks": [
    {
      "title": "start-stop",
      "root": [
        { "kind": "no", "device": "X0" },
        { "kind": "nc", "device": "X1" }
      ],
      "out": [ { "kind": "out", "device": "Y0" } ]
    },
    {
      "title": "timer",
      "root": [ { "kind": "no", "device": "Y0" } ],
      "out": [
        { "kind": "inst", "symbol": "TMR", "api": 257,
          "inputs": ["T0", "K50"], "outputs": [] }
      ]
    },
    {
      "title": "fb call",
      "root": [
        { "kind": "no", "device": "Y0" },
        { "kind": "fbcall", "symbol": "FB_MOTOR", "instance": "MOTOR1",
          "inputs": ["Y0"], "outputs": ["M10"] }
      ],
      "out": []
    }
  ]
}
```

The FB call chain stays in `root` (with an empty `out` here). If you need ENO,
keep the call in `root` and put the ENO coil in `out`.

### Step 3 — validate (optional but recommended)

```json
{
  "tool": "validate_definition",
  "arguments": {
    "content": "<the JSON above as a string>",
    "name": "MAIN",
    "kind": "prg",
    "targetCpu": "DVP-ES2"
  }
}
```

The response should have `ok: true` and an empty `preflight.errors`.

### Step 4 — prepare_plan

```json
{
  "tool": "prepare_plan",
  "arguments": {
    "name": "MAIN",
    "kind": "prg",
    "targetCpu": "DVP-ES2",
    "content": "<the JSON above as a string>",
    "reason": "Bottle line - first version",
    "devicePlan": [
      { "address": "X0", "symbol": "START", "purpose": "Start button" },
      { "address": "X1", "symbol": "STOP", "purpose": "Stop button" },
      { "address": "Y0", "symbol": "MOTOR", "purpose": "Motor command" },
      { "address": "T0", "symbol": "DELAY", "purpose": "Delay timer" },
      { "address": "M10", "symbol": "ALARM", "purpose": "FB alarm" }
    ],
    "fbInterfaces": [
      {
        "name": "FB_MOTOR",
        "inputs": [ { "name": "RUN", "type": "BOOL" } ],
        "outputs": [ { "name": "ALARM", "type": "BOOL" } ]
      }
    ]
  }
}
```

Response (abridged):

```json
{
  "ok": true,
  "code": "prepared",
  "plan": { "planId": "plan_…", "planHash": "…", "targetCpu": "DVP-ES2" },
  "summary": "Wrote prgs/MAIN.json (… lines)",
  "next": "Call build_plan with planId plan_… and expectHash …."
}
```

### Step 5 — build_plan

```json
{
  "tool": "build_plan",
  "arguments": { "planId": "plan_…", "expectHash": "…" }
}
```

On success:

```json
{
  "ok": true,
  "code": "built",
  "summary": "Built MAIN: 3 network(s), 1 variable(s), verified round-trip.",
  "plan": {
    "status": "built",
    "build": {
      "srcPath": ".../mcp-staging/plan_…/MAIN.src.txt",
      "packagePath": ".../mcp-staging/plan_…/MAIN.MPU",
      "networks": 3,
      "variables": 1,
      "srcHash": "…",
      "packageHash": "…",
      "verified": true
    }
  },
  "next": "Call deliver_plan with approve=true after a human approves; …"
}
```

If the gate rejects it, `code` is `build-failed` and `cause` is for example
`catalog-violation`, with the exact codes in `violations`.

### Step 6 — deliver_plan

```json
{
  "tool": "deliver_plan",
  "arguments": { "planId": "plan_…", "approve": true, "expectHash": "…" }
}
```

Response:

```json
{
  "ok": true,
  "code": "delivered",
  "summary": "Delivered Program MAIN",
  "artifacts": [
    { "label": "MAIN.src.txt", "kind": "source", "path": "…/output/MAIN.src.txt" },
    { "label": "MAIN.MPU", "kind": "prg", "path": "…/output/MAIN.MPU" }
  ],
  "importOrder": [ "Import .FBU files first, then the .MPU program." ],
  "hashes": { "src": "…", "package": "…" }
}
```

In `token` mode, write the approval file before delivering:

```text
Ispsoft.Mcp.exe approve plan_…
```

### Step 7 — inspect the result

```json
{ "tool": "read_build_output", "arguments": { "name": "MAIN", "planId": "plan_…" } }
```

---

## 9) Reading and analysing an existing package (`.FBU`/`.MPU`)

If the user has an ISPSoft file and wants the model to analyse it:

1. Put the file in an allowed path (for example
   `%LOCALAPPDATA%\ispsoft-fb-mcp\work\inbox`).
2. Or set `ISPSOFT_ALLOW_OUTSIDE_READS=1` in the server environment so any
   absolute path is read.
3. Let the model read it with `decode_package`:

```json
{ "tool": "decode_package", "arguments": { "path": "inbox/MAIN.MPU", "includeText": true } }
```

```json
{ "tool": "decode_package", "arguments": { "path": "<workspace>\\Line1\\FB_MOTOR.FBU", "includeText": true } }
```

The response includes:

- `summary`: `Decoded MAIN.MPU (… bytes)`
- `detail`: entry, PLC model code (header `0x10`), sizes, encryption, offset
- `POU summary`: name, properties, variable-scope counts, network count
- with `includeText=true`: the full `.src` text after `--- decoded text ---`

For several Programs/FBs, the model calls `decode_package` once per file and
then analyses the call relationships. Documented formats: `.FBU`, `.MPU`, `.FCU`,
`.CLU`. Detection is content-based, so a compatible container with a different
extension may still decode; otherwise it fails with `no-zip`.

### ISPSoft project files (`.isp`/`.bak`)

An unprotected `.isp` project is a 164-byte vendor header plus a raw DEFLATE
source stream (not a ZIP). `decode_isp` validates the CRC-32 and size, detects
the project code page, and returns the project properties plus a POU inventory.

```json
{ "tool": "decode_isp", "arguments": { "path": "<workspace>\\Line1\\Line1.isp" } }
```

The first call is intentionally lightweight (no source text):

```json
{
  "ok": true,
  "summary": "Decoded Line1.isp: 12 program(s), 9 FB(s), 396243 source bytes",
  "project": {
    "name": "Line1", "plcFamily": "ES2", "ispSoftVersion": "3.25",
    "codePage": 1256, "sourceBytes": 396243, "pouCount": 21
  },
  "pous": [
    { "name": "PRG_05_AUTO", "type": "program", "language": 1,
      "networks": 42, "sourceLength": 60263 }
  ]
}
```

Read one POU (recommended for large projects):

```json
{ "tool": "decode_isp", "arguments": { "path": "<workspace>\\Line1\\Line1.isp", "pou": "FB_JACK" } }
```

The response adds `pou.source` (the full `<POU>...</POU>` block),
`pou.networks`, `pou.sourceLength` and `pou.truncated`. Use
`includeText=true` (with `offset`/`limit`) only when the model needs the whole
project text. Paths follow the same rules as `decode_package`;
`ISPSOFT_ALLOW_OUTSIDE_READS=1` allows any absolute path.

The decoder supports the ISPSoft 3.25 program-data table (`0x94` size, `0x98`
offset) and the earlier fixed `0xA4` layout. Protected or password-locked
projects are not decrypted.

---

## 10) Common errors

| Code | Meaning | Fix |
|---|---|---|
| `write-disabled` | Server is readonly | `ISPSOFT_MODE=write` |
| `approval-none` | Approval mode is `none` | Use `client` or `token` |
| `target-required` | Target is `auto` | Pass an exact model |
| `target-ambiguous` | Only a group was given | Pass an exact model |
| `target-unknown` | Unknown model | Pick from `health.targets` |
| `definition-exists` | A different definition exists | `overwrite=true` |
| `device-plan-required` | Program without `devicePlan` | List every address |
| `device-plan-incomplete` | A device is missing | Add the reported addresses |
| `fb-interface-required` | FB without an interface | Pass `fbInterfaces` |
| `plan-expired` | TTL passed | Prepare a new plan |
| `plan-hash-mismatch` | Wrong `expectHash` | Pass the correct hash |
| `definition-changed` | File changed after prepare | `prepare_plan` again |
| `not-built` | Deliver before build | `build_plan` |
| `output-exists` | Different file in the output | `overwrite=true` |
| `approval-required` | `approve=true` missing | After human approval |
| `approval-token-required` | Approval file missing | `approve <planId>` |
| `no-zip` | Not a package file | Provide the correct file |
| `not-isp` | Not a supported `.isp` container | Provide an unprotected ISPSoft project |
| `unsupported-method` | `.isp` data is not DEFLATE | Check the ISPSoft version/protection |
| `bad-crc` | `.isp` source CRC mismatch | Close ISPSoft; re-export the project |
| `isp-locked` | Project is locked/protected | Close ISPSoft or unlock the project |
| `unsupported-codepage` | Code page not available | Use a supported project code page |
| `bad-password` | ZipCrypto/password mismatch | The original ISPSoft file |
| `crc-mismatch` | Corrupt/truncated data | Re-fetch the file |
| `build-failed` | Build/gate failed | Read `cause`/`violations` |
| `invalid-args` | Missing or malformed argument | Fix the argument named in the message |
| `not-found` | Definition, artifact or file does not exist | Check the name/path or list first |
| `path-outside-workspace` | Path escapes the configured roots | Move the file or enable outside reads |
| `project-too-large` | Input exceeds the 64 MB cap | Use a smaller project/file |
| `isp-too-large` | Inflated `.isp` exceeds the configured limit | Raise `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES` on a 64-bit host |

Read-only failures usually carry `hint`/`next`; plan failures also carry `cause`
and `hint`. `build_plan` returns `violations`/`warnings` (gate) or `errors`
(parse) as real arrays in addition to the legacy `detail` string.

---

## 11) Security and limits

- **stdout is protocol only**; no banners or logs on stdout.
- **Paths are confined** (`IsInside`) unless `ISPSOFT_ALLOW_OUTSIDE_READS=1`.
- **Writes** only through `prepare/build/deliver`, with `ISPSOFT_MODE=write`;
  `build_plan` writes only to staging, `deliver_plan` only to the final output
  and exactly two files. `validate_definition` with `emitSource=true` is
  read-only and returns text only.
- **Approval**: `deliver_plan` always requires `approve=true`; `token` mode also
  needs a one-time approval file.
- **No external processes, network or telemetry.**
- Limits: definition ≤ `ISPSOFT_MAX_DEFINITION_BYTES`, decode package ≤ 64 MB,
  decoded text ≤ 200,000 characters.
- `ISPSOFT_ALLOW_OUTSIDE_READS` relaxes only `decode_package` reads, not writes;
  use it with care on shared machines.

---

## 12) Clean output in an IDE

- `initialize.instructions` gives the model the presentation contract (user's
  language, Markdown tables, avoid raw JSON, how to answer a CPU question).
- Every tool has a `title`; the client can show it in its UI.
- `hint` and `next` help the model fix errors and know the next step.
- For a "tell me about this CPU" question: `health` (its `target` and
  `templates`) + `device_range` + `catalog` when needed; then summarize the
  model/group, ranges, T/C bands, families and template.
- `health.docs` reports the read_doc document set and any missing files;
  `health.definitionSchema` reports the packaged schema and its `$schema` draft.

---

## 13) References

| Topic | File |
|---|---|
| Tool contract | `docs/02-tool-contract.md` |
| Configuration | `docs/03-config.md` |
| JSON definition format | `docs/04-definition-format.md` |
| Deployment and signing | `docs/05-deployment.md` |
| Testing | `docs/07-testing.md` |
| Schema | `schema/pou-definition.schema.json` |
