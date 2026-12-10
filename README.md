# ISPSoft MCP Server for .NET

A native C# MCP server for ISPSoft PLC projects on Windows. It runs over **stdio**, validates data-only JSON POU definitions, encodes and decodes ISPSoft packages (`.FBU` / `.MPU`), reads `.isp` projects, and exposes the instruction catalog and a safe build lifecycle to any MCP-capable client.

The server is **model-agnostic**: Claude, GPT, DeepSeek and local models all work through the same MCP tools. The model is chosen in your client; the server only provides tools and data.

> **خلاصهٔ فارسی:** یک سرور MCP بومی C# برای پروژه‌های PLC آی‌اس‌پی‌سافت روی ویندوز. روی stdio اجرا می‌شود، تعریف‌های JSON را اعتبارسنجی می‌کند، بسته‌های `.FBU`/`.MPU` را می‌سازد و می‌خواند و کاتالوگ و چرخهٔ امن ساخت را در اختیار هر کلاینت MCP قرار می‌دهد. مدل (Claude، GPT، DeepSeek و…) در کلاینت انتخاب می‌شود، نه در سرور.
>
> [راهنمای کامل فارسی](docs/06-mcp-guide.fa.md) · [English guide](docs/06-mcp-guide.md)

## Why this server

- **Native and self-contained.** .NET Framework 4.8 host with a `netstandard2.0` core. No script runtime, no shell process, no network client, no telemetry.
- **Data-only definitions.** POUs are strict JSON documents. The server validates them and never executes user-supplied code.
- **Byte-level compatibility.** Encoder, packer and decoder preserve the `.src.txt`, `.FBU` and `.MPU` formats used by ISPSoft.
- **Catalog-driven validation.** Instructions, operand constraints, device ranges and special registers are checked against the bundled snapshot.
- **Safe delivery.** Builds happen in staging and leave it only through an approved, one-time plan.
- **Works from a fresh clone or the prebuilt package.** The `content/toolkit/` data snapshot is included.

## What you can ask it to do

| Task | Tool |
|---|---|
| Check that the server, toolkit and catalog are healthy | `health` |
| Look up an instruction, its API number and operands | `catalog`, `help` |
| Check device ranges and special registers | `device_range`, `special_register` |
| Read format and authoring documentation | `read_doc` |
| Decode an `.FBU` / `.MPU` package or inspect an `.isp` project | `decode_package`, `decode_isp` |
| Validate a JSON definition or a `.src.txt` source | `validate_definition`, `validate_source` |
| Prepare, build, inspect and deliver a plan | `prepare_plan`, `build_plan`, `plan_status`, `deliver_plan` |
| Run the in-process regression suite | `run_regression` |

## Requirements

| Component | Requirement |
|---|---|
| OS | Windows 7 SP1 – Windows 11 |
| Runtime | .NET Framework 4.8 (in-box on Windows 10 1903+ and Windows 11) |
| Build from source | .NET SDK 6+ and the .NET Framework 4.8 Developer Pack |
| Content | Included in the package at `content/toolkit` |

Windows 7 SP1 and Windows 8.1 need a one-time .NET Framework 4.8 install. See [deployment](docs/05-deployment.md) for prerequisites.

## Install the prebuilt package

Download the latest package from the [releases page](https://github.com/fences/ispsoft-mcp-dotnet/releases/latest):

| Package | Target |
|---|---|
| `ispsoft-mcp-<version>-net48-anycpu.zip` | AnyCPU: 64-bit on 64-bit Windows, 32-bit on 32-bit Windows |
| `ispsoft-mcp-<version>-net48-x86.zip` | Explicit 32-bit build for older x86 Windows |
| `SHA256SUMS.txt` | SHA-256 checksums |

Unzip the package anywhere, for example `C:\Tools\ispsoft-mcp`, and verify it:

```bat
Get-FileHash .\ispsoft-mcp-*-net48-anycpu.zip -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
.\Ispsoft.Mcp.exe --version
.\Ispsoft.Mcp.exe --doctor
```

`--doctor` should report `"ok": true` for the OS, framework, toolkit, catalog, work root and output directory.

> Use **v1.0.1 or newer**. v1.0.0 had a missing `content/toolkit/AGENTS.md` and generic `tool-failed` diagnostics.

The server is not a GUI application. Do not double-click the exe for normal use; it waits on stdin/stdout for an MCP client.

## Configure your MCP client

The same executable works in every client. Use the **absolute path** to `Ispsoft.Mcp.exe`, keep `ISPSOFT_MODE=readonly` until you need builds, and restart the client after editing its config.

| Client / harness | Config location | Top-level key |
|---|---|---|
| Kilo Code | `kilo.jsonc`, `.kilo/kilo.jsonc`, or `~/.config/kilo/kilo.jsonc` | `mcp` |
| VS Code + Copilot | workspace `.mcp.json` or `$COPILOT_HOME/mcp-config.json` | `mcpServers` |
| Claude Desktop | `%APPDATA%\Claude\claude_desktop_config.json` | `mcpServers` |
| Claude Code | project `.mcp.json`, `~/.claude.json`, or `claude mcp add` | `mcpServers` |
| OpenAI Codex CLI | `~/.codex/config.toml` | `[mcp_servers.ispsoft]` |
| Cursor, Windsurf, Cline | the client's `mcp.json` / `mcp_config.json` | `mcpServers` |
| DeepSeek / GPT / local models | any MCP-capable client above | client-dependent |

`ISPSOFT_TOOLKIT_ROOT` is only needed if you move `content/toolkit` away from the exe. Work and output folders default to `%LOCALAPPDATA%\ispsoft-fb-mcp`; you do not need to set them.

Start every client from this baseline. All keys are optional, but the examples below use the full set so you can see and verify each parameter:

```json
{
  "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
  "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
  "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
  "ISPSOFT_MODE": "readonly",
  "ISPSOFT_TARGET_CPU": "DVP-ES2",
  "ISPSOFT_APPROVAL_MODE": "client",
  "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
}
```

| Parameter | Example | Why it matters |
|---|---|---|
| `ISPSOFT_TOOLKIT_ROOT` | `C:\Tools\ispsoft-mcp\content\toolkit` | Catalog, calibration and docs location |
| `ISPSOFT_WORK_ROOT` | `C:\Tools\ispsoft-mcp\work` | Definitions, plans, staging and locks |
| `ISPSOFT_OUTPUT_DIR` | `C:\Tools\ispsoft-mcp\output` | Final delivery folder |
| `ISPSOFT_MODE` | `readonly` | Enables mutating build/deliver tools when set to `write` |
| `ISPSOFT_TARGET_CPU` | `DVP-ES2` | Fixes the CPU instead of `auto` resolution |
| `ISPSOFT_APPROVAL_MODE` | `client` | Chooses client, token or no approval for delivery |
| `ISPSOFT_REQUEST_TIMEOUT_MS` | `240000` | Per-call build/tool timeout |

See [parameter reference](#parameter-reference) for the full list and defaults.

<details>
<summary><strong>Kilo Code</strong> — <code>kilo.jsonc</code></summary>

Use **Settings → Agent Behaviour → MCP Servers** or edit the Kilo config file directly. Project-level config wins over global config.

```json
{
  "mcp": {
    "ispsoft": {
      "type": "local",
      "command": ["C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe"],
      "environment": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      },
      "enabled": true,
      "timeout": 240000
    }
  }
}
```

Kilo Code exposes the tools as `ispsoft_*` and asks for approval according to its permission rules. Add an allow rule only if you trust the read-only tools.

</details>

<details>
<summary><strong>VS Code + GitHub Copilot</strong> — <code>.mcp.json</code></summary>

The current Copilot harness uses the portable `mcpServers` format in the workspace `.mcp.json` or in `$COPILOT_HOME/mcp-config.json` (`~/.copilot/mcp-config.json` when unset). Older Local-harness setups use `.vscode/mcp.json` with a `servers` key instead.

```json
{
  "mcpServers": {
    "ispsoft": {
      "type": "stdio",
      "command": "C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe",
      "args": [],
      "env": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      },
      "tools": ["*"]
    }
  }
}
```

Run **MCP: List Servers** or open **Chat: Open Customizations → MCP Servers** to confirm the server is connected. Approve the tools you intend to use.

</details>

<details>
<summary><strong>Claude Desktop</strong> — <code>claude_desktop_config.json</code></summary>

On Windows the file is `%APPDATA%\Claude\claude_desktop_config.json`.

```json
{
  "mcpServers": {
    "ispsoft": {
      "command": "C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe",
      "args": [],
      "env": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      }
    }
  }
}
```

Restart Claude Desktop after saving. The `ispsoft` server appears in the MCP/tool list.

</details>

<details>
<summary><strong>Claude Code</strong> — CLI or project <code>.mcp.json</code></summary>

Add it from the CLI:

```bat
claude mcp add --transport stdio ispsoft --env ISPSOFT_TOOLKIT_ROOT=C:\Tools\ispsoft-mcp\content\toolkit --env ISPSOFT_WORK_ROOT=C:\Tools\ispsoft-mcp\work --env ISPSOFT_OUTPUT_DIR=C:\Tools\ispsoft-mcp\output --env ISPSOFT_MODE=readonly --env ISPSOFT_TARGET_CPU=DVP-ES2 --env ISPSOFT_APPROVAL_MODE=client --env ISPSOFT_REQUEST_TIMEOUT_MS=240000 -- "C:\Tools\ispsoft-mcp\Ispsoft.Mcp.exe"
```

Or share it with a project using `.mcp.json`:

```json
{
  "mcpServers": {
    "ispsoft": {
      "type": "stdio",
      "command": "C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe",
      "args": [],
      "env": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      }
    }
  }
}
```

Project-scoped servers require approval the first time you open the workspace. Check with `claude mcp list` or `/mcp`.

</details>

<details>
<summary><strong>OpenAI Codex CLI / GPT models</strong> — <code>config.toml</code></summary>

Use Codex CLI when you want a first-party local stdio host for OpenAI models. Add this to `~/.codex/config.toml`:

```toml
[mcp_servers.ispsoft]
command = 'C:\Tools\ispsoft-mcp\Ispsoft.Mcp.exe'
args = []

[mcp_servers.ispsoft.env]
ISPSOFT_TOOLKIT_ROOT = 'C:\Tools\ispsoft-mcp\content\toolkit'
ISPSOFT_WORK_ROOT = 'C:\Tools\ispsoft-mcp\work'
ISPSOFT_OUTPUT_DIR = 'C:\Tools\ispsoft-mcp\output'
ISPSOFT_MODE = 'readonly'
ISPSOFT_TARGET_CPU = 'DVP-ES2'
ISPSOFT_APPROVAL_MODE = 'client'
ISPSOFT_REQUEST_TIMEOUT_MS = '240000'
```

TOML single quotes keep Windows backslashes literal. Restart Codex CLI and check its MCP/tool status.

ChatGPT web and the ChatGPT desktop app are not local stdio hosts; use Codex CLI or another MCP-capable client for this server.

</details>

<details>
<summary><strong>DeepSeek, Cline, Cursor, Windsurf and other clients</strong></summary>

DeepSeek is a model choice, not a separate MCP runtime. Use an MCP-capable client such as **Kilo Code**, **Cline**, **Cursor** or **Windsurf**, select the DeepSeek model there, and configure the same server:

```json
{
  "mcpServers": {
    "ispsoft": {
      "command": "C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe",
      "args": [],
      "env": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      }
    }
  }
}
```

For Cline the file is usually `cline_mcp_settings.json`; for Cursor it is `.cursor/mcp.json`; for Windsurf it is `mcp_config.json`. Use the client's UI if it has one.

</details>

<details>
<summary><strong>Enable build and delivery (write mode)</strong></summary>

Read-only tools work in `readonly` mode. To build packages, set:

```text
"env": {
  "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
  "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
  "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
  "ISPSOFT_MODE": "write",
  "ISPSOFT_TARGET_CPU": "DVP-ES2",
  "ISPSOFT_APPROVAL_MODE": "client",
  "ISPSOFT_REQUEST_TIMEOUT_MS": "600000"
}
```

Delivery still requires `prepare_plan` → `build_plan` → `deliver_plan` with `approve=true`. Keep write mode enabled only for the session where you need it.

</details>

## First conversation

After connecting, try these prompts:

```text
Call ispsoft_health and summarize the toolkit, target CPU and current mode.

Look up MOV for DVP-ES2 and show its API number and operand constraints.

Validate this JSON definition and list every issue with its code.

Prepare a plan for FB_MOTOR, build it, and stop before delivery.

Decode C:\Projects\plc\SampleFbGuide.FBU and summarize the networks.

Run the in-process regression suite and report failures only.
```

A typical build conversation follows the lifecycle:

```text
1. validate_definition          → catch schema/gate problems early
2. prepare_plan                 → planId + planHash + target CPU
3. build_plan                   → encode, pack, round-trip, gate check
4. review the staged output
5. deliver_plan approve=true    → exactly <NAME>.src.txt + <NAME>.FBU/.MPU
```

The server never writes the final output path on its own; delivery is limited to the configured `outputDir`.

## Example project: two-pump water transfer station (DVP-SX2)

This is a complete prompt you can hand to an MCP client. The server first
returns the ladder design and I/O map for approval; after you confirm, it runs
the `validate_definition → validate_source → prepare_plan → build_plan → deliver_plan(approve=true)`
lifecycle, with a `devicePlan` and the FB pin interface where required.

```text
I want a two-pump water transfer station (one duty pump, one standby) for a Delta PLC with a DVP-SX2 CPU.

Inputs:
X0 = low-level float (NO; ON means the water level is low)
X1 = high-level float (NO; ON means the tank is full)
X2 = pump 1 overload (NC; ON means healthy)
X3 = pump 2 overload (NC; ON means healthy)
X4 = shared flow switch (NO; ON means water is flowing)
X5 = alarm acknowledge/reset pushbutton (NO)
X6 = very-low / dry-run float (NO; ON means a dry-run risk)

Outputs:
Y0 = pump 1 contactor
Y1 = pump 2 contactor
Y2 = alarm horn/lamp

Expected behaviour:
1) When the low level is active and the high level is not, start the duty pump and run it until the high level is reached.
2) Swap the pump duty after every stop (pumps 1 and 2 take turns) and never run both pumps at the same time.
3) If the running pump overloads, or water flow is not established within 3 seconds after start:
   - stop that pump immediately;
   - if the low level is still active, start the standby pump automatically;
   - latch the alarm until the acknowledge button is pressed and the fault is cleared.
4) If the very-low float is active, stop both pumps immediately and latch the alarm.
5) After acknowledging the alarm, do not re-activate it while the fault is still present, and prevent the faulty pump from restarting until the fault is cleared.

Structure:
- Put the base logic for each pump (hold-in, stop, fault, latch and reset) in a function block named FB_PUMP; the FB must use only pins and internal variables and must not contain global device addresses.
- Put timers, duty counting/swapping, I/O addresses and the two FB instances in the PRG_MAIN program.
- Treat NC inputs as fail-safe (a broken wire is a fault) and state that in the logic description.

Rules:
- Use only instructions, API numbers and addresses verified by this server's catalog; if something is missing from the catalog or its safety behaviour is unclear, do not guess and ask me.
- Before writing, explain the logic design and I/O map in a few lines and get my approval.
- For the program, list every address/token used in devicePlan and provide the FB interface when calling it.
- Workflow: validate_definition → validate_source → prepare_plan → build_plan → deliver_plan with approve=true.
- Deliver exactly two files per POU: the FBU/MPU package and the src.txt file, together with the package hash and the src text.
```

Expected output is two POUs: `FB_PUMP.FBU` + `FB_PUMP.src.txt` and
`PRG_MAIN.MPU` + `PRG_MAIN.src.txt`, with the package hash and `src` text. If an
instruction is not verified or its behaviour is unclear, the server stops instead
of guessing.

## Tools

22 tools are exposed: 18 read-only and 4 mutating.

| Tool | Mutating | Purpose |
|---|---|---|
| `health` | no | Server, toolkit, runtime, catalog and plan-store status |
| `catalog` | no | Instruction catalog lookup |
| `search_catalog` | no | Compact mnemonic search (name, api, status, family) |
| `search_docs` | no | Line-level search across the bundled documents |
| `help` | no | Instruction help and examples |
| `device_range` | no | Device and operand range lookup |
| `special_register` | no | Special-register lookup |
| `read_doc` | no | Read bundled docs, `22-definition-format.md` and the JSON schema |
| `decode_package` | no | Decode `.FBU` / `.MPU` packages |
| `decode_isp` | no | Read `.isp` project metadata and POU inventory (paged, size-bounded) |
| `analyze_pou` | no | Structural summary of one project POU (variables, networks, instructions, devices) |
| `list_definitions` | no | List JSON definitions with kind, counts, bytes and SHA-256 |
| `read_definition` | no | Read one JSON definition |
| `read_build_output` | no | Read a staged or delivered build output |
| `validate_definition` | no | Validate a JSON definition; optionally emit `.src` |
| `validate_source` | no | Run the catalog gate on `.src.txt` text |
| `run_regression` | no | Run the in-process regression suite |
| `plan_status` | no | Inspect a plan |
| `prepare_plan` | **yes** | Create a one-time build plan |
| `build_plan` | **yes** | Build an approved plan in staging |
| `deliver_plan` | **yes** | Deliver an approved build (`approve=true`) |
| `discard_plan` | **yes** | Discard a plan and its staging output |

See the [tool contract](docs/02-tool-contract.md) for arguments, result shapes and error codes (`invalid-args`, `not-found`, `toolkit-missing`, and so on).

Recent read-only additions:

- `read_doc` also serves `22-definition-format.md` and
  `schema/pou-definition.schema.json` (aliases: `definition-format`,
  `pou-schema`, `schema`).
- `validate_definition` accepts `emitSource=true` (or `dryRun=true`) and returns
  the generated `.src` text and SHA-256 without writing a package.
- `validate_source` now runs the same full gate resources as `build_plan`.
- `list_definitions` returns kind, declared name, counts, byte size and SHA-256,
  with `limit`/`count`/`truncated`.
- `health` reports `docs` and `definitionSchema`, including missing files;
  `detail="full"` keeps the diagnostic tail.
- `search_catalog` and `search_docs` find names and doc sections without dumping
  the whole index or document.
- `analyze_pou` summarizes one `.isp` POU (variables, networks, instructions,
  devices) without returning the raw source.
- `decode_isp` bounds the inflated stream (`ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES`,
  `isp-too-large`) and pages the POU inventory.
- `read_definition` accepts `detail="summary"`, `offset` and `maxChars`.
- Tools return `_meta.chars`, `truncated`/`nextOffset` where text can be large,
  and errors never include a stack trace (it goes to stderr).
- `resources/list` and `resources/read` expose the bundled docs, schema and
  catalog tables as allowlisted `ispsoft://` resources.
- Failures are `isError:true` with a canonical `code` (`invalid-args`,
  `not-found`, `path-outside-workspace`, `project-too-large`), one of
  `message`/`summary`, and `hint`/`next` when the caller can act. No stack
  traces are returned; they go to stderr.
- `build_plan` failures expose `violations`/`warnings` (gate) or `errors`
  (parse) as real arrays in addition to the legacy `detail` string.

## Example definition

A minimal Program definition:

```json
{
  "name": "ASC_DEMO",
  "kind": "prg",
  "networks": [
    {
      "title": "ASC 209",
      "root": [
        { "kind": "no", "device": "M1000" }
      ],
      "out": [
        {
          "kind": "inst",
          "symbol": "ASC",
          "api": 209,
          "inputs": ["\"ABCDEFGH\""],
          "outputs": ["D100"]
        }
      ]
    }
  ]
}
```

The full format is documented in [the definition format](docs/04-definition-format.md) and the [JSON schema](schema/pou-definition.schema.json).

## Safety model

- **Path confinement:** every path is resolved and checked against the configured roots; `--` path escapes are rejected.
- **Plan lifecycle:** one-time `planId`, `planHash` binding and explicit `approve=true` for delivery.
- **Staging only:** builds write to staging; delivery copies exactly the two expected files.
- **No dynamic code:** no `Add-Type`, `Assembly.Load`, script host, shell spawn, network call or telemetry.
- **stdout is reserved for JSON-RPC.** Logs go to stderr; stdout never starts with a BOM.
- **Toolkit is data.** The server reads `content/toolkit` but never executes anything from it.

## Configuration

Configuration is environment-first. A JSON config file passed with `ISPSOFT_CONFIG` or `--config` supplies defaults; environment variables override it. Relative paths in the file resolve against the file's folder.

```json
{
  "version": 1,
  "toolkitRoot": "C:/Tools/ispsoft-mcp/content/toolkit",
  "workRoot": "C:/Tools/ispsoft-mcp/work",
  "outputDir": "C:/Tools/ispsoft-mcp/output",
  "decodedDir": "C:/Tools/ispsoft-mcp/decoded",
  "mode": "readonly",
  "approvalMode": "client",
  "targetCpu": "DVP-ES2",
  "requestTimeoutMs": 240000,
  "allowOutsideReads": false
}
```

The parameters used throughout the client examples:

| Variable | Accepted | Default | Purpose |
|---|---|---|---|
| `ISPSOFT_TOOLKIT_ROOT` | path | `<package>/content/toolkit` | Catalog, calibration and documentation snapshot |
| `ISPSOFT_WORK_ROOT` | path | `%LOCALAPPDATA%\ispsoft-fb-mcp\work` | Definitions, plans, staging, locks |
| `ISPSOFT_OUTPUT_DIR` | path | `%LOCALAPPDATA%\ispsoft-fb-mcp\output` | Final delivery folder |
| `ISPSOFT_MODE` | `readonly`, `write` | `readonly` | Enables `prepare_plan`, `build_plan`, `deliver_plan`, `discard_plan` only in `write` |
| `ISPSOFT_TARGET_CPU` | model/group/`auto` | `auto` | Fixes the target instead of resolving per call |
| `ISPSOFT_APPROVAL_MODE` | `client`, `token`, `none` | `client` | Delivery approval mechanism |
| `ISPSOFT_REQUEST_TIMEOUT_MS` | milliseconds | `240000` | Per-call build/tool timeout |

### Parameter reference

Use this table to check a value before adding it to a client. The authoritative source is [docs/03-config.md](docs/03-config.md); defaults below match that document.

| Variable | Accepted | Default | Purpose |
|---|---|---|---|
| `ISPSOFT_CONFIG` | path | none | JSON config file (`--config` also works) |
| `ISPSOFT_DATA_ROOT` | path | `%LOCALAPPDATA%\ispsoft-fb-mcp` | Per-user writable data root |
| `ISPSOFT_TOOLKIT_ROOT` | path | `<package>/content/toolkit` | Toolkit snapshot |
| `ISPSOFT_WORK_ROOT` | path | `<data>/work` | Work store (`fbs`, `prgs`, plans, staging) |
| `ISPSOFT_OUTPUT_DIR` | path | `<data>/output` | Final delivery folder |
| `ISPSOFT_DECODED_DIR` | path | `<data>/decoded` | Decoded package output |
| `ISPSOFT_STAGING_DIR` | path | `<work>/mcp-staging` | Staging root for builds |
| `ISPSOFT_PLANS_DIR` | path | `<work>/mcp-plans` | Plan records |
| `ISPSOFT_APPROVALS_DIR` | path | `<work>/mcp-approvals` | Token approval files |
| `ISPSOFT_CALIBRATION_ROOT` | path | none | Optional catalog overlay |
| `ISPSOFT_MODE` | `readonly`, `write` | `readonly` | Mutating tool switch |
| `ISPSOFT_APPROVAL_MODE` | `client`, `token`, `none` | `client` | Delivery approval mode |
| `ISPSOFT_TARGET_CPU` | model/group/`auto` | `auto` | Default target CPU |
| `ISPSOFT_TARGET_FIRMWARE` | string | empty | Default firmware version |
| `ISPSOFT_DEFAULT_TEMPLATE` | path | `calibration/SampleFbGuide.FBU` | Default FB template |
| `ISPSOFT_PROGRAM_TEMPLATE` | path | `calibration/SampleProgram.MPU` | Default Program template |
| `ISPSOFT_REQUEST_TIMEOUT_MS` | milliseconds | `240000` | Build/tool timeout |
| `ISPSOFT_MAX_ATTACHMENT_KB` | KB | `2000` | Maximum attachment size |
| `ISPSOFT_MAX_DEFINITION_BYTES` | bytes | `524288` | Maximum definition size |
| `ISPSOFT_MAX_ISP_UNCOMPRESSED_BYTES` | bytes | `67108864` | Maximum inflated `.isp` program data (`isp-too-large`) |
| `ISPSOFT_PLAN_TTL_MS` | milliseconds | `1800000` | Plan lifetime |
| `ISPSOFT_APPROVAL_TTL_MS` | milliseconds | `1800000` | Approval lifetime |
| `ISPSOFT_LOCK_TIMEOUT_MS` | milliseconds | `15000` | Cross-process lock wait |
| `ISPSOFT_ALLOW_OUTSIDE_READS` | `0`/`1` | `0` | Allow reads outside workspace roots |
| `ISPSOFT_MCP_NAME` | string | `ispsoft-mcp` | Server name |
| `ISPSOFT_MCP_VERSION` | string | build version | Reported server version |

CLI checks:

```bat
Ispsoft.Mcp.exe --version
Ispsoft.Mcp.exe --doctor
Ispsoft.Mcp.exe --print-config
```

`--doctor` is the fastest way to verify the toolkit, catalog, work root and output directory. `--print-config` prints the resolved values without secrets.

## Build from source

```bat
git clone https://github.com/fences/ispsoft-mcp-dotnet.git
cd ispsoft-mcp-dotnet
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

Publish a redistributable folder:

```bat
dotnet publish src/Ispsoft.Mcp -c Release -o artifacts/net48-anycpu
dotnet publish src/Ispsoft.Mcp -c Release -p:Platform=x86 -o artifacts/net48-x86
```

Build requirements: .NET SDK 6+ and the **.NET Framework 4.8 Developer Pack**. The output includes `content/toolkit` automatically.

## Troubleshooting

| Symptom | Check |
|---|---|
| Client does not list the server | Absolute exe path, correct config key for the client, client restarted, server stderr visible |
| `--doctor` is not `ok` | .NET Framework 4.8 installed, `content/toolkit` present, work/output folders writable |
| `Unknown document name` (`invalid-args`) | Use `07`, `22`, `definition-format`, `docs/07-troubleshooting.md`, `schema/pou-definition.schema.json`, `AGENTS.md`, or another name listed by the error |
| `Document not found` (`not-found`) | The package is incomplete; re-download v1.0.1+ and keep `content/toolkit` next to the exe |
| `No specific description for "M1270"` (`not-found`) | The address is in a broad special-register area but has no exact catalog entry; verify it in the target manual |
| SmartScreen or antivirus warning | The binaries are unsigned by design; verify SHA-256 and build from source if required |
| Builds fail with `readonly` | Set `ISPSOFT_MODE=write` for that session |
| Delivery fails with `approval-required` | Call `deliver_plan` with `approve=true` after reviewing the built plan |

## Project layout

| Path | Contents |
|---|---|
| `src/Ispsoft.Core` | `netstandard2.0` domain library: catalog, definitions, encoder, packaging, gate, plans |
| `src/Ispsoft.Mcp` | `net48` stdio host: JSON-RPC, transport, tools, CLI |
| `tests/Ispsoft.Tests` | xUnit tests and golden fixtures |
| `content/toolkit` | Catalog, calibration data, documentation and the bundled schema |
| `schema/` | Canonical JSON schema for POU definitions (also copied into the toolkit) |
| `docs/` | Architecture, contract, configuration, format, deployment and guides |

## Documentation

- [Architecture](docs/01-architecture.md)
- [Tool contract](docs/02-tool-contract.md)
- [Configuration](docs/03-config.md)
- [Definition format](docs/04-definition-format.md)
- [Deployment](docs/05-deployment.md)
- [MCP guide (English)](docs/06-mcp-guide.md)
- [MCP guide (فارسی)](docs/06-mcp-guide.fa.md)
- [Testing](docs/07-testing.md)
- [Publishing and releases](PUBLISHING.md)

## License

Licensed under the Apache License 2.0. See [LICENSE](LICENSE) and [NOTICE](NOTICE).

ISPSoft is a product of Delta Electronics. This project is an independent integration and is not affiliated with or endorsed by Delta Electronics.

---

# راهنمای سریع فارسی

## نصب

1. از [آخرین ریلیز](https://github.com/fences/ispsoft-mcp-dotnet/releases/latest) بستهٔ `anycpu` یا `x86` را دانلود و در مسیری مثل `C:\Tools\ispsoft-mcp` باز کنید.
2. نسخه و سلامت را بررسی کنید:

```bat
.\Ispsoft.Mcp.exe --version
.\Ispsoft.Mcp.exe --doctor
```

3. در کلاینت MCP (Kilo Code، VS Code/Copilot، Claude Desktop، Claude Code، Codex CLI یا هر کلاینت سازگار) مسیر مطلق `Ispsoft.Mcp.exe` را ثبت کنید و کلاینت را دوباره اجرا کنید.
4. برای شروع، `ISPSOFT_MODE=readonly` بگذارید. فقط برای ساخت بسته آن را `write` کنید.

نمونهٔ Kilo Code (فایل `kilo.jsonc`):

```json
{
  "mcp": {
    "ispsoft": {
      "type": "local",
      "command": ["C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe"],
      "environment": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      },
      "enabled": true,
      "timeout": 240000
    }
  }
}
```

نمونهٔ `mcpServers` برای VS Code، Claude Desktop و کلاینت‌های مشابه:

```json
{
  "mcpServers": {
    "ispsoft": {
      "command": "C:\\Tools\\ispsoft-mcp\\Ispsoft.Mcp.exe",
      "args": [],
      "env": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\Tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "C:\\Tools\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "C:\\Tools\\ispsoft-mcp\\output",
        "ISPSOFT_MODE": "readonly",
        "ISPSOFT_TARGET_CPU": "DVP-ES2",
        "ISPSOFT_APPROVAL_MODE": "client",
        "ISPSOFT_REQUEST_TIMEOUT_MS": "240000"
      }
    }
  }
}
```

## مدل‌ها

Claude، GPT، DeepSeek و مدل‌های محلی همه با همین سرور کار می‌کنند؛ مدل را در کلاینت انتخاب کنید. برای مدل‌های OpenAI می‌توانید از Codex CLI و برای DeepSeek از Kilo Code/Cline استفاده کنید. ChatGPT وب/دسکتاپ میزبان stdio محلی نیست.

## چرخهٔ ساخت

```text
validate_definition → prepare_plan → build_plan → deliver_plan(approve=true)
```

خروجی تحویل دقیقاً دو فایل است: `<NAME>.src.txt` و `<NAME>.FBU` یا `<NAME>.MPU`.

برای دیدن سریع `.src` بدون ساخت بسته، `validate_definition` را با
`emitSource=true` صدا بزنید. `read_doc` نام‌های `22` و
`schema/pou-definition.schema.json` را هم می‌خواند و `health` وضعیت
مستندات و اسکیما را گزارش می‌کند.


## نمونهٔ پروژه: ایستگاه انتقال آب (DVP-SX2)

<div dir="rtl" align="right">

این پرامپت را کامل به کلاینت MCP بدهید. سرور ابتدا طراحی منطق و نقشهٔ I/O را برمی‌گرداند و بعد از تأیید شما، هر دو POU را با چرخهٔ زیر می‌سازد:

</div>

```text
validate_definition → validate_source → prepare_plan → build_plan → deliver_plan(approve=true)
```

<div dir="rtl" align="right">

برای برنامه از `devicePlan` و برای فراخوانی FB نیز اینترفیس پین‌ها استفاده می‌شود.

### پرامپت

یک ایستگاه انتقال آب با دو پمپ (یکی در حال کار، یکی رزرو) برای PLC دلتا با CPU DVP-SX2 می‌خواهم.

### ورودی‌ها

- X0 = شناور سطح پایین (NO؛ ON یعنی آب کم است)
- X1 = شناور سطح بالا (NO؛ ON یعنی مخزن پر است)
- X2 = اورلود پمپ ۱ (NC؛ ON یعنی سالم)
- X3 = اورلود پمپ ۲ (NC؛ ON یعنی سالم)
- X4 = فلوسوییچ مشترک (NO؛ ON یعنی جریان آب برقرار است)
- X5 = شاسی تأیید/ریست آلارم (NO)
- X6 = شناور سطح بسیار پایین/خشک‌کار (NO؛ ON یعنی خطر خشک کار کردن)

### خروجی‌ها

- Y0 = کنتاکتور پمپ ۱
- Y1 = کنتاکتور پمپ ۲
- Y2 = چراغ آژیر آلارم

### رفتار مورد انتظار

**۱. کنترل سطح مخزن**

وقتی سطح پایین فعال شد و سطح بالا فعال نیست، پمپ نوبت شروع کند و تا رسیدن به سطح بالا کار کند.

**۲. مدیریت نوبت پمپ‌ها**

نوبت پمپ‌ها بعد از هر توقف عوض شود (پمپ ۱ و ۲ به‌ترتیب جای هم کار کنند) و هرگز هر دو پمپ هم‌زمان روشن نشوند.

**۳. تشخیص خطای پمپ**

اگر پمپ در حال کار اورلود کند یا حداکثر ۳ ثانیه بعد از استارت جریان آب برقرار نشود:

- همان پمپ فوراً خاموش شود.
- پمپ رزرو (اگر سطح پایین هنوز فعال است) به‌صورت خودکار جای آن را بگیرد.
- آلارم Latch شود و تا زدن شاسی تأیید و رفع خطا باقی بماند.

**۴. حفاظت در برابر خشک‌کاری**

اگر شناور سطح بسیار پایین فعال شد، هر دو پمپ فوراً خاموش شوند و آلارم Latch شود.

**۵. تأیید آلارم و جلوگیری از راه‌اندازی مجدد**

بعد از تأیید آلارم، اگر خطا هنوز برقرار است آلارم دوباره فعال نشود تا خطا رفع شود؛ و از شروع مجدد پمپ معیوب تا رفع خطا جلوگیری شود.

### ساختار برنامه

- منطق پایهٔ هر پمپ (خودنگهدار، توقف، خطا، Latch و Reset) داخل یک فانکشن بلاک به نام `FB_PUMP` باشد.
- FB فقط با پین‌ها و متغیرهای داخلی کار کند و هیچ آدرس گلوبالی نداشته باشد.
- تایمرها، شمارش/تغییر نوبت، آدرس‌های I/O و اتصال دو نمونهٔ FB در برنامهٔ `PRG_MAIN` باشد.

### ملاحظات ایمنی

ورودی‌های NC را به‌صورت Fail-Safe در نظر بگیر (قطع سیم = خطا) و همین موضوع را در توضیح منطق مشخص کن.

### قواعد کار

- فقط از دستورها، API و آدرس‌هایی استفاده کن که در کاتالوگ همین سرور تأیید شده‌اند؛ اگر چیزی در کاتالوگ نبود یا در مورد رفتار ایمنی ابهام داشتی، حدس نزن و از من بپرس.
- قبل از نوشتن، طراحی منطق و نقشهٔ I/O را در چند خط توضیح بده و تأیید بگیر.
- برای برنامه، همهٔ آدرس‌ها/توکن‌های استفاده‌شده را در `devicePlan` فهرست کن و هنگام فراخوانی FB، اینترفیس آن را هم بده.
- مسیر کار دقیقاً به این ترتیب باشد:

</div>

```text
validate_definition
→ validate_source
→ prepare_plan
→ build_plan
→ deliver_plan(approve=true)
```

<div dir="rtl" align="right">

### فایل‌های خروجی مورد انتظار

برای هر POU دقیقاً دو فایل تحویل بده:

1. بستهٔ FBU/MPU
2. فایل `src.txt`

همراه با هش بسته و متن کامل `src`.

خروجی مورد انتظار دو POU به شرح زیر است:

</div>

```text
FB_PUMP.FBU
FB_PUMP.src.txt

PRG_MAIN.MPU
PRG_MAIN.src.txt
```

<div dir="rtl" align="right">

اگر عنصری در کاتالوگ تأیید نشده باشد یا رفتارش روشن نباشد، سرور نباید حدس بزند و باید متوقف شود و از من سؤال کند.

</div>



## خطاهای رایج

- `invalid-args`: نام سند یا ورودی نامعتبر است؛ فهرست مجاز در همان پاسخ آمده است.
- `not-found`: سند/تعریف/رجیستر خاص پیدا نشد؛ برای `M1270` فقط محدودهٔ `M1000~M1999` موجود است.
- `toolkit-missing`: دادهٔ کاتالوگ ناقص است؛ بسته را دوباره از ریلیز دانلود کنید.
- اگر `--doctor` سالم نیست، نصب بودن .NET Framework 4.8 و وجود `content/toolkit` را بررسی کنید.

رفرنس کامل پارامترها: [Parameter reference](#parameter-reference) · [docs/03-config.md](docs/03-config.md)

راهنمای کامل: [docs/06-mcp-guide.fa.md](docs/06-mcp-guide.fa.md)
