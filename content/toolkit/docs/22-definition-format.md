# 04 — JSON POU definition format

POUs are declared as **data-only JSON** documents. This is the contract for
`validate_definition.content` and `prepare_plan.content`.
Schema: `schema/pou-definition.schema.json`.

The schema and this guide are also shipped inside the package:
`content/toolkit/schema/pou-definition.schema.json` and
`content/toolkit/docs/22-definition-format.md`. Read them with `read_doc`
(`name="22"`, `name="definition-format"`, or
`name="schema/pou-definition.schema.json"`).

The C# encoder consumes the document directly; safety comes from schema and
semantic validation plus the catalog gate, never from executing the input.

## Top level

```json
{
  "name": "CAL_API_ARRAY_A",
  "kind": "fb",              // "fb" | "prg"
  "comment": "",             // optional, ASCII only
  "enEno": true,             // optional P_En_Eno; omit for TRUE
  "version": "1.00",         // optional P_Version; omit for 1.00
  "variables": [ ... ],
  "networks": [ ... ]
}
```

- `name`: `^[A-Za-z_][A-Za-z0-9_]{0,30}$`, not a reserved identifier.
- `kind`: `fb` → output `<NAME>.FBU`; `prg` → output `<NAME>.MPU`.
- `enEno` / `version`: optional source-header metadata. Omit them for the
  ISPSoft defaults (`TRUE` / `1.00`). The `CAL_KN_OPERANDS` and
  `CAL_NESTED_PADDED_PRG` fixtures use `FALSE` / empty, so those documents carry
  the values explicitly.
- `networks`: at least one.

## Variables

```json
{ "name": "RUN", "type": "BOOL", "scope": "VAR_INPUT", "initial": "", "comment": "", "device": "" }
```

| Field | Rules |
|---|---|
| `name` | Identifier; unique within the POU; <= 31 chars; not reserved. |
| `type` | `BOOL`, `WORD`, `REAL`, `ARRAY [n] OF <type>`, etc. |
| `scope` | `VAR_INPUT`, `VAR_OUTPUT`, `VAR`, `VAR_IN_OUT`. |
| `initial` | Omit it to use the default below. An explicit empty string is preserved as an empty initializer (the calibration set relies on this for some `VAR_OUTPUT` values). |
| `comment` | ASCII only. |
| `device` | Only for `kind=prg` and `scope=VAR`; e.g. `Y0`, `D100`. FB bodies stay symbolic. |

Default `initial` when omitted and no initial value was supplied (matches the
ISPSoft `New-FbVar` conventions):

- `VAR_INPUT` / `VAR_IN_OUT`: `""`
- `VAR_OUTPUT`: `FALSE` for `BOOL`, `""` for `ARRAY*`, else `0`
- default scope: `FALSE` for `BOOL`, `""` for `ARRAY*` and non-standard types,
  else `0`

When a document is created from an existing source fixture, the default is
written explicitly if it is non-empty, and an explicit empty string is kept when
the source had one. That distinction matters for byte-identical output.

## Networks

```json
{
  "title": "DECMP 290",
  "label": "",          // optional; a trailing ':' is added if missing
  "modified": false,
  "root": [ ...nodes... ],
  "out":  [ ...nodes... ]
}
```

`title` should be ASCII. The validator rejects titles that cannot be encoded in
CP1252 (the package encoding), not every non-ASCII character: the
`SampleFbGuide` calibration source contains em dashes and keeps them. An empty
title is allowed but produces a gate warning. An FB network needs at least one
output element (coil/instruction); a Program network may have empty root/out only
per the gate rules. Trailing whitespace in `title` is significant; the two
`KNM_*` fixture titles keep their original padding.

## Nodes

`root`/`out` are ordered node arrays. `Leg` items are node arrays too.

| Node `kind` | JSON | Encoder output (TYPE) | Width |
|---|---|---|---|
| `no` | `{ "kind":"no", "device":"X0" }` | `TYPE=1` | 1 |
| `nc` | `{ "kind":"nc", "device":"X0" }` | `TYPE=2` | 1 |
| `ldp` | `{ "kind":"ldp", "device":"X0" }` | `TYPE=3` | 1 |
| `ldf` | `{ "kind":"ldf", "device":"X0" }` | `TYPE=4` | 1 |
| `inv` | `{ "kind":"inv" }` | `TYPE=26` (`DEV_NAME=???`) | 0 |
| `out` | `{ "kind":"out", "device":"Y0" }` | `TYPE=13` | 1 |
| `set` | `{ "kind":"set", "device":"M0" }` | `TYPE=15` | 1 |
| `rst` | `{ "kind":"rst", "device":"M0" }` | `TYPE=16` | 1 |
| `cmp` | `{ "kind":"cmp", "operator":"=", "a":"D0", "b":"K10" }` | `TYPE=11`+`10`+`12`+`7` | 3 |
| `inst` | `{ "kind":"inst", "symbol":"MOV", "api":28, "inputs":["D0"], "outputs":["D1"] }` | `TYPE=11`+`9`+`12`+`7` | 3 |
| `fbcall` | `{ "kind":"fbcall", "symbol":"FB_X", "instance":"I1", "inputs":[], "outputs":[] }` | `TYPE=11`+`8`+`12`+`7` | 3 |
| `branch` | `{ "kind":"branch", "legs":[{"items":[...]},{"items":[...]}] }` | legs + `TYPE=5` pad + `TYPE=6` | 1 |
| `outbranch` | `{ "kind":"outbranch", "legs":[...] }` | legs + `TYPE=5` pad + `TYPE=29` | 1 |

Note: `cmp`, `inst`, `fbcall` are single JSON objects but expand to a 4-node
chain in the source text. An empty operand group becomes a bare `TYPE=11` /
`TYPE=12` node (no `VAR_NODE_S/E` block).

`fbcall` is a series element, not an output: put it in `root`. `out` holds
output elements (a coil, an `outbranch`, or a terminal `inst` chain such as
`TMR`/`CNT`/`EI`). To use ENO, keep the call in `root` and put the ENO coil in
`out`; otherwise `out` may stay empty.

### Convenience instruction helpers

The ISPSoft ladder helper API (`LdMov`, `LdAdd`, `LdTmr`, ...) maps directly to
`inst` nodes with the right `symbol`/`api`. The authoritative symbol→api map
comes from the toolkit catalog. Examples:

| Helper | JSON |
|---|---|
| `LdMov S D` | `{ "kind":"inst","symbol":"MOV","api":28,"inputs":["S"],"outputs":["D"] }` |
| `LdAdd A B D` | `{ "kind":"inst","symbol":"ADD","api":60,"inputs":["A","B"],"outputs":["D"] }` |
| `LdTmr T P` | `{ "kind":"inst","symbol":"TMR","api":257,"inputs":["T","P"],"outputs":[] }` |
| `LdCnt C P` | `{ "kind":"inst","symbol":"CNT","api":258,"inputs":["C","P"],"outputs":[] }` |
| `LdCallFb T I in out` | `{ "kind":"fbcall","symbol":"T","instance":"I","inputs":[...],"outputs":[...] }` |
| `LdOr legs` | `{ "kind":"branch","legs":[...] }` |
| `LdOutOr legs` | `{ "kind":"outbranch","legs":[...] }` |

The full helper list is supplied by the toolkit calibration sources. The server
implements it as static data, never as executable code.

## Example: FB (from the calibration set, trimmed)

```json
{
  "name": "CAL_API_ARRAY_A",
  "kind": "fb",
  "variables": [
    { "name": "RUN", "type": "BOOL", "scope": "VAR_INPUT", "initial": "" },
    { "name": "R_A", "type": "REAL", "scope": "VAR_INPUT", "initial": "" },
    { "name": "R_B", "type": "REAL", "scope": "VAR_INPUT", "initial": "" },
    { "name": "BOOL_DECMP", "type": "ARRAY [3] OF BOOL", "scope": "VAR", "initial": "FALSE" }
  ],
  "networks": [
    {
      "title": "DECMP 290",
      "root": [ { "kind": "no", "device": "RUN" } ],
      "out": [
        { "kind": "inst", "symbol": "DECMP", "api": 290,
          "inputs": ["R_A", "R_B"], "outputs": ["BOOL_DECMP"] }
      ]
    }
  ]
}
```

## Example: Program (global devices + timer + FB call)

```json
{
  "name": "MAIN",
  "kind": "prg",
  "variables": [
    { "name": "JACK1", "type": "FB_JACK", "scope": "VAR" }
  ],
  "networks": [
    { "title": "start",
      "root": [ { "kind": "no", "device": "X0" } ],
      "out":  [ { "kind": "out", "device": "Y0" } ] },
    { "title": "timer",
      "root": [ { "kind": "no", "device": "X1" } ],
      "out":  [ { "kind": "inst", "symbol": "TMR", "api": 257,
                  "inputs": ["T0", "K10"], "outputs": [] } ] },
    { "title": "fb call",
      "root": [ { "kind": "no", "device": "M0" },
                { "kind": "fbcall", "symbol": "FB_JACK", "instance": "JACK1",
                  "inputs": [], "outputs": [] } ],
      "out":  [ { "kind": "out", "device": "Y0" } ] }
  ]
}
```

Programs that use global devices or `Kn` tokens must also pass a `devicePlan`
argument to `prepare_plan` (one entry per address/Kn token, see
`docs/02-tool-contract.md`).

## Validation rules

`validate_definition` and `prepare_plan` must reject:

- invalid JSON, unknown fields, missing required fields, wrong `kind`;
- bad `name` (pattern/length/reserved);
- duplicate variables, invalid identifiers, unknown scope, non-ASCII comments;
- `device` on an FB variable, or on a non-`VAR` scope;
- empty definitions, malformed node shapes;
- a Program that places an `fbcall` in `out` (FB calls are series elements and
  belong in `root`).

Semantic checks that need the catalog (instructions, operand ranges, families,
timers in FB, etc.) belong to the **gate** (`validate_source` / `build_plan`), not
to the definition validator. `validate_definition` also runs reserved-name checks
and, for `prg`, the device-range / special-register preflight.

## Source preview without a package

`validate_definition` accepts `emitSource=true` (or its alias `dryRun=true`) to
run the encoder and return the generated `.src` text without creating a plan or
a package:

```json
{
  "tool": "validate_definition",
  "arguments": {
    "content": "<definition JSON>",
    "emitSource": true
  }
}
```

The response adds `source` with `text`, `chars`, `bytes`, `encoding` (`CP1252`),
`lineEnding` (`CRLF`) and `sha256`. If the definition cannot be parsed, `source`
is `null` and `sourceError` explains why. This does not run the catalog gate;
use `validate_source` with the returned text for the full gate.

## Validation result and stable codes

`validate_definition` returns
`{ ok, code, name, kind, errors, reserved, preflight }`. `code` is `ok` or
`validation-failed`; `preflight` is `{ errors: [{ code, message }], warnings: [] }`.
Parser and validator issues carry a stable `code`, a `message` and a `path`.
The same issue objects also carry these additive fields when known:

| Field | Meaning |
|---|---|
| `pointer` | RFC 6901 JSON Pointer derived from `path`, for example `/networks/0/root/1/kind`. |
| `expected` | The expected type or value, for example `string`, `array`, or `one of: fb, prg`. |
| `allowed` | The accepted values for enum-like fields. |
| `suggestion` | A concrete correction, including reserved-name alternatives. |

Issues are aggregated: the parser collects every issue it can find, then the
semantic validator runs when the document is parseable. A syntax error stops
further JSON parsing, but a document with several schema/semantic problems
returns them all in one response.

The stable codes are:

| Code | Meaning |
|---|---|
| `invalid-json` | Text is not strict JSON (duplicate properties included). |
| `wrong-type` | A field has the wrong JSON type. |
| `missing-field` | A required field is absent (or `networks` is empty). |
| `unknown-field` | A property is not in the schema for that object. |
| `unknown-node-kind` | Node `kind` is not one of the twelve supported kinds. |
| `invalid-node-shape` | A node/branch/Variable shape is not usable. |
| `missing-network` | The definition has no networks. |
| `empty-network` | A network has empty `root` and `out`. |
| `network-without-output` | An FB network has no output element. |
| `invalid-name` | POU name fails the identifier pattern. |
| `invalid-identifier` | Variable name fails the identifier pattern. |
| `duplicate-variable` | Two variables share a name (case-insensitive). |
| `invalid-scope` | Scope is not one of the four VAR_* values. |
| `invalid-type` | Type is empty, malformed, or contains a line break. |
| `device-not-allowed` | `device` is used outside `kind=prg` + `scope=VAR`. |
| `invalid-device` | Program variable device is not a global device address. |
| `non-ascii` | A comment contains a non-ASCII character. |
| `non-cp1252` | A title/label cannot be encoded in the package code page. |
| `reserved-name` | POU or variable name is reserved. |
| `kind-mismatch` | Tool `kind` differs from the definition `kind`. |
| `fb-call-in-out` | A Program places an `fbcall` node in `out`; move it to `root`. |

The catalog gate additionally reports `fb-call-in-outlink` when a Program's
generated `OUTLINK` contains an `fbcall` chain.

The preflight adds `device-out-of-range` and
`special-register-model-mismatch`; unverified special-register addresses are
warnings (`[special-register-unverified] ...`).

## Fixture provenance

The JSON definitions under `tests/Ispsoft.Tests/Fixtures/definitions/` are
checked-in regression inputs. The matching `.src.txt` and package fixtures come
from the external toolkit snapshot and are used as golden outputs; they are not
redistributed with this repository.
