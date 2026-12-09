# 03 — Configuration

Configuration is environment-first. A `--config <file>` / `ISPSOFT_CONFIG` JSON
file (schema v1) supplies defaults; environment variables override it. Relative
paths from the file resolve against the file's folder; environment paths resolve
against the same base (or the package root when no file is used).

## Environment variables

| Variable | Meaning | Default |
|---|---|---|
| `ISPSOFT_CONFIG` | Path to a JSON config file | none |
| `ISPSOFT_DATA_ROOT` | Per-user writable data root | `%LOCALAPPDATA%\ispsoft-fb-mcp` |
| `ISPSOFT_TOOLKIT_ROOT` | Toolkit snapshot (catalog/docs/calibration) | `<package>/content/toolkit` |
| `ISPSOFT_WORK_ROOT` | Work store (`fbs`, `prgs`, `inbox`, plans, staging) | `<data>/work` |
| `ISPSOFT_OUTPUT_DIR` | Final delivery folder | `<data>/output` |
| `ISPSOFT_DECODED_DIR` | Decoded package output | `<data>/decoded` |
| `ISPSOFT_STAGING_DIR` | Staging root | `<work>/mcp-staging` |
| `ISPSOFT_PLANS_DIR` | Plan records | `<work>/mcp-plans` |
| `ISPSOFT_APPROVALS_DIR` | Approval files | `<work>/mcp-approvals` |
| `ISPSOFT_CALIBRATION_ROOT` | Optional catalog overlay root | none |
| `ISPSOFT_GUARD_SCRIPT` | Reserved; ignored | — |
| `ISPSOFT_MODE` | `readonly` or `write` | `readonly` |
| `ISPSOFT_APPROVAL_MODE` | `client`, `token`, or `none` | `client` |
| `ISPSOFT_TARGET_CPU` | Target CPU model, group, or `auto` | `auto` |
| `ISPSOFT_TARGET_FIRMWARE` | Target firmware version | empty |
| `ISPSOFT_DEFAULT_TEMPLATE` | Default FB template | `calibration/SampleFbGuide.FBU` |
| `ISPSOFT_PROGRAM_TEMPLATE` | Default Program template | `calibration/SampleProgram.MPU` |
| `ISPSOFT_REQUEST_TIMEOUT_MS` | Build/tool timeout | `240000` |
| `ISPSOFT_MAX_ATTACHMENT_KB` | Max attachment size | `2000` |
| `ISPSOFT_MAX_DEFINITION_BYTES` | Max definition size | `524288` |
| `ISPSOFT_PLAN_TTL_MS` | Plan time-to-live | `1800000` |
| `ISPSOFT_APPROVAL_TTL_MS` | Approval TTL | `1800000` |
| `ISPSOFT_LOCK_TIMEOUT_MS` | Cross-process lock wait | `15000` |
| `ISPSOFT_ALLOW_OUTSIDE_READS` | Allow reads outside workspace roots (`1`/`true`) | `0` |
| `ISPSOFT_MCP_NAME` | Server name | `ispsoft-mcp` |
| `ISPSOFT_MCP_VERSION` | Server version | build version |

The server does not support an external script runtime or any environment
variable that points to one.

## Config file schema v1

```json
{
  "version": 1,
  "toolkitRoot": "C:/tools/toolkit",
  "workRoot": "%LOCALAPPDATA%/ispsoft-fb-mcp/work",
  "outputDir": "%USERPROFILE%/ispsoft-fb-build",
  "decodedDir": "C:/ispsoft-fb-decoded",
  "stagingDir": "...",
  "plansDir": "...",
  "calibrationRoot": "...",
  "mode": "readonly",
  "approvalMode": "client",
  "targetCpu": "DVP-ES2",
  "targetFirmware": "",
  "allowOutsideReads": false,
  "requestTimeoutMs": 240000
}
```

Unknown keys are ignored. Invalid JSON fails startup with a clear stderr message.

## Path confinement (security-critical)

- `config.workspaceRoots` = work, output, staging, plans, approvals, decoded, data
  root, the toolkit parent, the package root, and the calibration root.
- Every model-supplied path (attachments, `decode_package` path, definition reads)
  is resolved and checked with `IsInside(child, root)`; escapes throw.
- The model never chooses the final output path. `deliver_plan` writes only to
  `config.outputDir`; `build_plan` writes only to the plan staging dir.

## CLI flags (host)

| Flag | Behaviour |
|---|---|
| `--version` | Print `<name> <version>` to stdout, exit 0. |
| `--print-config` | Print the resolved config (no secrets) as JSON, exit 0. |
| `--doctor` | Run OS/framework/toolkit/catalog/writability checks, exit 0/1. |
| `--health` | Print a JSON health report, exit 0. |
| `approve <planId>` | Write an approval file for token mode, exit 0/1. |
| (no flag) | Start the stdio MCP server. |

`--doctor` must check: Windows version, presence of .NET Framework 4.8, process
bitness, toolkit/catalog presence, the read_doc document set,
`schema/pou-definition.schema.json`, and work/output writability. On Windows
7/8.1 without 4.8, print an actionable install message.
