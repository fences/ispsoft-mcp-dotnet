# 08 — Deployment & distribution

## Runtime requirement

`.NET Framework 4.8`.

| OS | 4.8 status | User action |
|---|---|---|
| Windows 10 1903+ | in-box | none |
| Windows 11 | in-box | none |
| Windows 10 1607–1809, LTSC 2019 | not in-box | install 4.8 once |
| Windows 8.1 | not in-box | install 4.8 once |
| Windows 7 SP1 | not in-box | install 4.8 once (needs SP1 + updates + admin) |

Windows 7 SP1 also needs the documented prerequisites for .NET 4.8 (including the
`D3DCompiler_47`/KB4019990 update and SHA-2 signing support). Ship an **offline
installer** (~60 MB) or point the user to Microsoft's web installer from
`--doctor`.

## Build & publish

```bat
# AnyCPU (runs 64-bit on 64-bit OS, 32-bit on 32-bit OS)
dotnet publish src/Ispsoft.Mcp -c Release -o artifacts/net48-anycpu

# explicit 32-bit for old Win7 x86 machines
dotnet publish src/Ispsoft.Mcp -c Release -p:Platform=x86 -o artifacts/net48-x86
```

Before shipping, verify that each output contains `Ispsoft.Mcp.exe`,
`content/toolkit/catalog/ispsoft-3.22.json`, `content/toolkit/calibration/`,
`content/toolkit/docs/` (including `22-definition-format.md`), and
`content/toolkit/schema/pou-definition.schema.json`. The build copies
`content/toolkit/` from the repository root to the publish folder. Binaries are
**unsigned** by default.

net48 is framework-dependent, so there is no `-r` RID and no bundled runtime.
The output is a small folder (`Ispsoft.Mcp.exe` + Newtonsoft.Json.dll +
`content/toolkit`). AnyCPU sets `Prefer32Bit=false`; the x86 publish sets
`Platform=x86`.

### Single-file (optional)

If you want one `.exe`, use **Costura.Fody** to embed managed dependencies. Keep
the toolkit as an external `content/` folder unless you explicitly embed it.
Avoid self-extracting loaders where possible; they are the friendliest to
antivirus when the file is signed with a CA-issued certificate.

## Content (toolkit)

- Default: the tracked `content/toolkit/` snapshot (catalog, calibration and
  docs), copied next to the exe at build time.
- Override: `ISPSOFT_TOOLKIT_ROOT` always wins.
- The snapshot is data; reference scripts are not included and the .NET server
  never executes files from it.
- Optional: embed as resources for a true one-file drop; then `--doctor` verifies
  the embedded catalog and extraction is never needed.

## Code signing (optional, for a future CA-issued certificate)

The release binaries are **unsigned by default**. This is intentional: a
self-signed test certificate adds no trust for end users — SmartScreen still
reports "Unknown publisher", and a signature whose root is not trusted can even
show as invalid — so it is not applied. Unsigned builds inherit normal Windows
behavior (a one-time SmartScreen "Windows protected your PC" prompt and some AV
false-positive risk). The only mitigation that actually improves this is a
CA-issued OV/EV certificate, not the location (GitHub) the file is downloaded
from.

Signing capability is available through `signtool` when such a certificate is
available:

- Sign `Ispsoft.Mcp.exe` (and any shipped helper) with Authenticode.
- Prefer an EV certificate for immediate SmartScreen reputation; otherwise sign
  early so reputation accumulates.
- Use a SHA-256 signature with an RFC3161 timestamp.
- Sign after any merge/embed step, as the last build action.

```bat
# SHA-256 + RFC3161 timestamp (run after publish, last step)
signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 `
  /sha1 <THUMBPRINT> "artifacts\net48-anycpu\Ispsoft.Mcp.exe"
signtool verify /pa /v "artifacts\net48-anycpu\Ispsoft.Mcp.exe"
```

`signtool` accepts the same thumbprint for both publish outputs. **Status in this
repository:** the release binaries are **unsigned**. If the project later
acquires a CA-issued OV/EV certificate, sign both publish outputs before release.

## Antivirus checklist

- [x] No script files or script hosts at runtime; definitions are JSON.
- [x] No shell, script host or other process spawn
  (`RegressionTests.ShippedSourceDoesNotSpawnShellsOrUseTheNetwork`).
- [x] No `Add-Type`, `Assembly.Load`, dynamic codegen.
- [x] No self-extraction to `%TEMP%` where avoidable.
- [x] Unsigned by default (no self-signed test signature); standard data
  locations (`%LOCALAPPDATA%`). Add an Authenticode signature only when a
  CA-issued OV/EV certificate is available.
- [x] No network calls, no telemetry.

`run_regression` is fully in-process (`Ispsoft.Core/Regression`): it encodes
every work-store JSON definition against its calibration `.src.txt` and rebuilds
the nine instruction operand-split chains (TMR/CNT/SUB/MUL/DIV/INC/DEC/BMOV/XCH)
without spawning an external process.

## Client configuration (MCP)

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
      "enabled": true,
      "timeout": 240000
    }
  }
}
```

## `--doctor` on the shipped binary

Must print a JSON report and exit non-zero if unusable:

- OS version + build; process bitness.
- .NET Framework 4.8 present (read the registry release key `NDP\v4\Full\Release`
  >= 528040 for 4.8).
- toolkit/catalog/docs/calibration present, including the read_doc document set
  and `content/toolkit/schema/pou-definition.schema.json`.
- work/output writable.
- On Win7/8.1 without 4.8: an actionable message with the Microsoft install link
  and the Win7 SHA-2/KB4019990 prerequisites.

Current `--doctor` output includes `checks.os.build`,
`checks.framework.installHint`, `checks.toolkit.calibration`,
`checks.docs` (read_doc document set), `checks.definitionSchema`, and
`checks.workRoot`/`checks.outputDir` writability probes.

## Versioning

- Keep `ISPSOFT_MCP_NAME` / `ISPSOFT_MCP_VERSION` behaviour; default version from
  the assembly.
- Keep the catalog and binary in sync when updating `content/toolkit`.

## Caution: the MCP client itself

Some MCP clients (VS Code, some desktop apps) no longer support Windows 7/8.1.
The server can run there, but the host application must also run. Verify the
client's OS support for the Win7/8.1 users before promising end-to-end support.
