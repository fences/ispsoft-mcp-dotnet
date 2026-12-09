# AGENTS.md — ISPSoft MCP Server for .NET

Instructions for AI agents and humans working in this repository.

## Golden rules

1. **No external script runtime.** The server must never spawn a shell, script
   host, or child process. Definitions are inert JSON data. Do not add
   `Add-Type`, `Assembly.Load`, or dynamic code that runs user-supplied content.
2. **stdout is the protocol.** Write JSON-RPC responses to stdout only. All logs
   and diagnostics go to **stderr**. Never emit a BOM on stdout.
3. **Never weaken safety.** Preserve `--` path confinement (`assertInside`), the
   `prepare_plan → build_plan → deliver_plan` lifecycle, the one-time `planId`,
   `planHash` binding, `approve=true` for delivery, staging-only builds, and the
   "exactly two files" delivery rule.
4. **No secrets, no telemetry, no network.** Do not read or write credentials and
   do not add a network client.
5. **Target framework discipline.** `src/Ispsoft.Core` must build as
   `netstandard2.0`; `src/Ispsoft.Mcp` targets `net48`. Do not use APIs that are
   unavailable on .NET Framework 4.8 (`Span<T>` helpers from .NET Core, async
   streams, `System.Text.Json` unless added as a NuGet package, and so on).
6. **Tests are the definition of done.** Run `dotnet build -c Release` and
   `dotnet test -c Release` before finishing. Add a regression test with every
   behaviour change.
7. **Stable contracts.** Tool names, argument names, result shapes and error
   codes are part of the public contract. Change them only with a documented
   reason and matching tests.

## Environment

- Development host: Windows (required for building `net48`).
- Requires: .NET SDK (6+) and the .NET Framework 4.8 Developer Pack.
- Runtime target: .NET Framework 4.8.
- Toolkit content is tracked under `content/toolkit/` and copied to the build
  output. `ISPSOFT_TOOLKIT_ROOT` can point at another snapshot. Tests need
  `catalog/ispsoft-3.22.json`.

## Commands

```bat
dotnet restore
dotnet build -c Release
dotnet build -c Release -p:Platform=x86   # 32-bit compatibility check
dotnet test -c Release
dotnet run --project src/Ispsoft.Mcp -- --health
dotnet run --project src/Ispsoft.Mcp -- --doctor
```

Do not print banner text to stdout.

## Where things go

| Change | Location |
|---|---|
| MCP tool definition / handler | `src/Ispsoft.Mcp/Mcp/Tools/` + `docs/02-tool-contract.md` |
| JSON-RPC / stdio transport | `src/Ispsoft.Mcp/Mcp/JsonRpc*` |
| Config / env / path guard | `src/Ispsoft.Core/Config/` + `docs/03-config.md` |
| POU definition model + JSON parse | `src/Ispsoft.Core/Definitions/` + `docs/04-definition-format.md` |
| Source writer | `src/Ispsoft.Core/Ispsoft/LadderEncoder.cs` |
| Package read/write (ZipCrypto) | `src/Ispsoft.Core/Packaging/` |
| `.isp` project reader | `src/Ispsoft.Core/Ispsoft/IspProjectDecoder.cs` |
| Catalog gate + rules | `src/Ispsoft.Core/Gate/` |
| Plan store / approval / lock | `src/Ispsoft.Core/Plans/` |
| Golden fixtures | `tests/Ispsoft.Tests/Fixtures/` |
| JSON schema | `schema/pou-definition.schema.json` (copy: `content/toolkit/schema/`) |
| Definition format guide | `docs/04-definition-format.md` (copy: `content/toolkit/docs/22-definition-format.md`) |

## Publishing

Read [`PUBLISHING.md`](PUBLISHING.md) before pushing a tag, creating a release or
changing repository metadata. In short:

- keep the repository private until the owner makes it public;
- never publish `internal/`, toolkit `*.ps1`, keys, certificates or machine-local
  paths;
- build release assets from a fresh GitHub clone, never from a raw working tree;
- keep release notes bilingual and wrap the Persian section in
  `<div dir="rtl" align="right">`;
- do not move a published tag; publish a patch release instead.

## Reporting

Report concisely:

- what changed and why;
- files added or changed;
- build and test results;
- contract or safety implications;
- anything intentionally deferred.
