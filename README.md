# ISPSoft MCP Server for .NET

A native C# MCP server for working with ISPSoft PLC projects on Windows. It runs
as a local **stdio** server, validates ladder definitions, encodes and decodes
ISPSoft packages (`.FBU` / `.MPU`), and exposes the catalog and plan lifecycle
through a small, stable tool contract.

> **Persian summary:** یک سرور MCP بومی C# برای کار با پروژه‌های PLC آی‌اس‌پی‌سافت
> روی ویندوز. سرور روی stdio اجرا می‌شود، تعریف‌های نردبانی را اعتبارسنجی
> می‌کند، بسته‌های `.FBU`/`.MPU` را می‌سازد و می‌خواند و کاتالوگ و چرخهٔ پلن را
> از طریق مجموعه‌ای پایدار از ابزارها در اختیار کلاینت MCP می‌گذارد.
>
> **راهنمای کامل:** [فارسی](docs/06-mcp-guide.fa.md) · [English](docs/06-mcp-guide.md)

## Why this server

- **Native and self-contained.** A single .NET Framework 4.8 host with a
  `netstandard2.0` core library. No external script runtime, no shell process,
  no network client.
- **Data-only definitions.** POUs are declared as JSON documents and validated
  against a strict schema. The server never executes user-supplied code.
- **Safe delivery.** Builds happen in staging and leave it only through an
  approved, one-time plan.
- **Byte-level compatibility.** The encoder, packer and decoder preserve the
  exact `.src.txt`, `.FBU` and `.MPU` formats used by ISPSoft.
- **Catalog-driven validation.** Instructions, operand constraints, device
  ranges and special registers are checked against the bundled catalog snapshot.

## Requirements

| Component | Requirement |
|---|---|
| OS | Windows 7 SP1 – Windows 11 |
| Runtime | .NET Framework 4.8 (in-box on Windows 10 1903+ and Windows 11) |
| Build | .NET SDK 6+ and the .NET Framework 4.8 Developer Pack |
| Content | Included ISPSoft toolkit snapshot under `content/toolkit` |

Windows 7 SP1 and Windows 8.1 need a one-time .NET Framework 4.8 install; see
[deployment](docs/05-deployment.md) for prerequisites.

## Quick start

```bat
dotnet restore
dotnet build -c Release
dotnet test
dotnet run --project src/Ispsoft.Mcp -- --health
dotnet run --project src/Ispsoft.Mcp -- --version
```

The client starts `Ispsoft.Mcp.exe` over stdio; the process prints protocol
messages to stdout and diagnostics to stderr. It is not meant to be launched
manually for normal use.

### Toolkit content

The catalog, calibration templates and help documents are data, not code. A
snapshot is included at `content/toolkit/` and is copied to the build output, so
the server works from a fresh clone. To use a different snapshot, override it:

```bat
set ISPSOFT_TOOLKIT_ROOT=C:\tools\ispsoft-mcp\content\toolkit
```

`--doctor` reports whether the catalog, calibration folder and docs are present.
The published snapshot contains catalog, calibration and documentation data;
reference scripts are not included, and the server never executes anything from
the snapshot.

## MCP client configuration

```json
{
  "mcp": {
    "ispsoft": {
      "type": "local",
      "command": ["C:\\tools\\ispsoft-mcp\\Ispsoft.Mcp.exe"],
      "environment": {
        "ISPSOFT_TOOLKIT_ROOT": "C:\\tools\\ispsoft-mcp\\content\\toolkit",
        "ISPSOFT_WORK_ROOT": "%LOCALAPPDATA%\\ispsoft-mcp\\work",
        "ISPSOFT_OUTPUT_DIR": "%USERPROFILE%\\ispsoft-build",
        "ISPSOFT_MODE": "readonly"
      },
      "enabled": true,
      "timeout": 240000
    }
  }
}
```

The server starts in `readonly` mode. Set `ISPSOFT_MODE=write` only when the
client must build and deliver packages.

## Tools

19 tools are exposed: 15 read-only and 4 mutating.

| Tool | Purpose |
|---|---|
| `health` | Server, toolkit, runtime, catalog and plan-store status |
| `catalog` | Instruction catalog lookup |
| `help` | Instruction help and examples |
| `device_range` | Device and operand range lookup |
| `special_register` | Special-register lookup |
| `read_doc` | Read bundled documentation |
| `decode_package` | Decode `.FBU` / `.MPU` packages |
| `decode_isp` | Read `.isp` project metadata and POU inventory |
| `list_definitions` | List JSON definitions in the work store |
| `read_definition` | Read one JSON definition |
| `read_build_output` | Read a staged or delivered build output |
| `validate_definition` | Validate a JSON definition |
| `validate_source` | Run the catalog gate on `.src.txt` text |
| `run_regression` | Run the in-process regression suite |
| `prepare_plan` | Create a one-time build plan |
| `build_plan` | Build an approved plan in staging |
| `deliver_plan` | Deliver an approved build (requires `approve=true`) |
| `plan_status` | Inspect a plan |
| `discard_plan` | Discard a plan and its staging output |

See the [tool contract](docs/02-tool-contract.md) for arguments and result
shapes.

## Safety model

- **Path confinement:** every path is resolved and checked against the
  configured roots; `--` path escapes are rejected.
- **Plan lifecycle:** `prepare_plan` → `build_plan` → `deliver_plan`, with a
  one-time `planId`, a `planHash` binding, and explicit `approve=true` for
  delivery.
- **Staging only:** builds write to a staging directory; delivery copies exactly
  the two expected files to the output folder.
- **No dynamic code:** no `Add-Type`, `Assembly.Load`, script host, shell spawn,
  network call or telemetry.
- **stdout is reserved for JSON-RPC.** Logs and diagnostics are written to
  stderr, and stdout never starts with a BOM.

## Project layout

| Path | Contents |
|---|---|
| `src/Ispsoft.Core` | `netstandard2.0` domain library: catalog, definitions, encoder, packaging, gate, plans |
| `src/Ispsoft.Mcp` | `net48` stdio host: JSON-RPC, transport, tools, CLI |
| `tests/Ispsoft.Tests` | xUnit tests and golden fixtures |
| `content/toolkit` | Catalog, calibration templates and documentation data |
| `schema/` | JSON schema for POU definitions |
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

## License

Licensed under the Apache License 2.0. See [LICENSE](LICENSE) and
[NOTICE](NOTICE).

ISPSoft is a product of Delta Electronics. This project is an independent
integration and is not affiliated with or endorsed by Delta Electronics.
