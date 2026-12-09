# Publishing and Releases

This document is the maintainer rulebook for publishing this repository and its
release artifacts. Follow it before you push, tag or upload anything. It exists
so a future maintainer or AI agent can publish without rediscovering the
project's safety and packaging rules.

## 1. Scope and visibility

- The repository starts as **private** and is made public only by the owner.
- Do not change visibility, topics or the repository description unless the
  owner asks for it.
- Publishing includes: source pushes, tags, GitHub releases, binary assets,
  release notes, topics and the repository description.

## 2. Never publish

| Item | Why |
|---|---|
| `internal/` | Local development notes and historical artifacts. It is gitignored. |
| `*.ps1` under `content/toolkit/tools/` and `content/toolkit/calibration/` | Reference scripts are not part of the public data snapshot. The .NET server never executes them. |
| The original `content/toolkit/AGENTS.md` | It contains local toolkit instructions. The published tree uses a data-only replacement. |
| `bin/`, `obj/`, `artifacts/`, `.vs/`, `TestResults/` | Build output and IDE state. |
| `reference.local.json`, `*.local.json` | Machine-specific paths. |
| `*.pfx`, `*.p12`, `*.snk`, `*.key`, `*.pem`, `*.cer`, `*.crt`, `.env*` | Keys, certificates and credentials. |
| Absolute paths such as `D:\...`, `G:\...`, `C:\Users\<name>\...` in tracked docs | They are not portable and leak the author's machine layout. |
| Access tokens, API keys or credentials in any form | The repository must remain secret-free. |

Before every push:

```bat
git status --short
git ls-files | findstr /I /R "\.pfx$ \.p12$ \.snk$ \.key$ \.pem$ \.cer$ \.crt$ \.ps1$ \.local\.json$"
```

The only expected result is no output. `content/toolkit/tools/README.md` is
allowed; actual scripts are not.

## 3. Toolkit data policy

The public `content/toolkit/` snapshot contains **data**:

- `catalog/` — instruction, model, device-range and special-register data;
- `calibration/` — `.src.txt`, `.FBU`, `.MPU`, `model-codes/` and the calibration
  README;
- `docs/` — format and authoring documentation;
- `tools/README.md` — a placeholder so health checks see the directory;
- `README.md` and `AGENTS.md` — data-only overview and rules.

The public snapshot does **not** contain:

- reference `.ps1` tooling;
- calibration `.ps1` definitions;
- machine-specific paths;
- extension or build instructions for another repository.

If you update the toolkit, copy only data, sanitize paths, remove scripts, then
run `--doctor` and the full test suite. Do not publish a raw working snapshot.

## 4. Local-only publication filters (critical)

This working copy uses local Git controls that are **not in the repository**:

| Local path | Purpose |
|---|---|
| `.git/info/exclude` | Keeps local `*.ps1` and the original `AGENTS.md` out of commits |
| `.git/info/attributes` | Applies `sanitize-paths` to `docs/04` and `docs/20` |
| `.git/sanitize-paths.ps1` | Replaces absolute drive paths with `<path>` in committed blobs |
| `.git/toolkit-readme.md` | Generic published toolkit README |
| `.git/tools-readme.md` | Generic published tools README |
| `.git/toolkit-agents.md` | Generic published toolkit AGENTS.md |

`content/toolkit/README.md`, `content/toolkit/AGENTS.md` and
`content/toolkit/tools/README.md` may be marked `skip-worktree` so the local
originals stay on disk while the committed blobs are the sanitized versions.

Consequences:

- A fresh clone does **not** have these filters and does not need them; it only
  contains the already-sanitized files.
- Do not "fix" a clone by re-adding `.ps1` files from a local toolkit.
- `git reset --hard` or `git checkout --` may replace the local sanitized files
  with the committed versions. Keep a copy of the original toolkit elsewhere
  (the source snapshot is outside the repository).
- If you recreate the filters on a new machine, do it under `.git/` only, never
  by committing a filter script or local paths.

## 5. Versioning

The version is shared by:

- `Directory.Build.props` — `Version`, `AssemblyVersion`, `FileVersion`,
  `InformationalVersion`;
- version assertions in `tests/Ispsoft.Tests/StdioHandshakeTests.cs`,
  `ToolContractTests.cs`, `TestEnv.cs` and `ConfigPathTests.cs`;
- the comment in `src/Ispsoft.Mcp/Program.cs`.

Use [Semantic Versioning](https://semver.org/):

- patch release for fixes that do not change the tool contract;
- minor release for backward-compatible features;
- major release for breaking contract changes.

Never move a published tag. If a published release is wrong, publish a patch
release and mark the old one as superseded.

## 6. Preflight from a clean clone

Always build the release from a fresh GitHub clone, not from the local working
tree:

```bat
set RELEASE_DIR=%TEMP%\ispsoft-release
if exist "%RELEASE_DIR%" rmdir /s /q "%RELEASE_DIR%"
git clone https://github.com/fences/ispsoft-mcp-dotnet.git "%RELEASE_DIR%"
cd /d "%RELEASE_DIR%"
dotnet restore
dotnet build -c Release
dotnet test -c Release
```

The build must finish with 0 warnings and 0 errors, and all tests must pass.

## 7. Build the release packages

```bat
dotnet publish src/Ispsoft.Mcp -c Release -o artifacts/net48-anycpu
dotnet publish src/Ispsoft.Mcp -c Release -p:Platform=x86 -o artifacts/net48-x86
```

Then:

1. Remove `.pdb` files from both outputs.
2. Copy `README.md`, `LICENSE`, `NOTICE` and `THIRD-PARTY-NOTICES.md` into both
   outputs.
3. Confirm `content/toolkit/AGENTS.md` exists and no `*.ps1` exists.
4. Run the shipped exe:

```bat
artifacts\net48-anycpu\Ispsoft.Mcp.exe --version
artifacts\net48-anycpu\Ispsoft.Mcp.exe --doctor
artifacts\net48-x86\Ispsoft.Mcp.exe --version
```

5. Stage the folders as `ispsoft-mcp-<version>-net48-anycpu` and
   `ispsoft-mcp-<version>-net48-x86`, then zip each folder.
6. Generate `SHA256SUMS.txt` with lowercase SHA-256 hashes and the exact asset
   file names.

Asset names are part of the release contract:

```text
ispsoft-mcp-<version>-net48-anycpu.zip
ispsoft-mcp-<version>-net48-x86.zip
SHA256SUMS.txt
```

## 8. Release notes

Release notes are bilingual:

1. English section first.
2. `---` separator.
3. Persian section wrapped in a right-to-left container:

```html
<div dir="rtl" align="right">

# عنوان فارسی
...

</div>
```

The wrapper is required; without it GitHub renders the Persian text
left-aligned. Keep code and JSON blocks LTR and do not put them in a separate
RTL wrapper.

A release note should contain:

- version and one-line purpose;
- fixes and changes;
- tool/contract implications;
- verification (build, tests, clean clone);
- prebuilt package table and requirements;
- unsigned-binary warning;
- upgrade note for the previous release;
- links to README and the MCP guides.

## 9. Tag and publish

1. Create an annotated tag on the verified commit:

```bat
git tag -a v<version> -m "ISPSoft MCP Server for .NET v<version>"
git push origin v<version>
```

2. Create the GitHub release from that tag.
3. Attach the two zips and `SHA256SUMS.txt`.
4. Use the bilingual release notes with the RTL wrapper.
5. Do not upload the source working tree as an asset; GitHub already provides the
   source archive for the tag.

If `gh` is available:

```bat
gh release create v<version> --title "v<version> — ..." --notes-file release-notes.md ^
  artifacts\ispsoft-mcp-<version>-net48-anycpu.zip ^
  artifacts\ispsoft-mcp-<version>-net48-x86.zip ^
  artifacts\SHA256SUMS.txt
```

Otherwise use the GitHub UI or the REST API. Authenticate through `gh auth login`
or Git Credential Manager; never write a token into the repository or a tracked
file.

## 10. Post-release verification

- Download one asset through the GitHub API with the authenticated token and
  compare its SHA-256 with `SHA256SUMS.txt`.
- Confirm the zip contains `Ispsoft.Mcp.exe`, `content/toolkit/AGENTS.md`, 191
  toolkit data files and no `*.ps1`.
- Confirm `--version` reports the new version.
- Confirm the Persian part of the release note is inside
  `<div dir="rtl" align="right">`.
- Mark the previous release as superseded if it had a defect.
- Keep repository topics current. The expected set includes:
  `csharp`, `dotnet`, `ispsoft`, `json-rpc`, `ladder-logic`, `mcp`, `net48`,
  `plc`, `windows`, `industrial-automation`, `delta-plc`, `delta-electronics`,
  `plc-programming`, `automation`, `dvp-plc`.
- Keep the description explicit about **Delta ISPSoft PLC** and
  **industrial automation** in both languages.

## 11. Security

- The server must never spawn a shell, script host or child process.
- Definitions are data; never execute user input.
- No network client, telemetry or credential reading.
- Preserve `--` path confinement, the plan lifecycle, one-time `planId`,
  `planHash`, `approve=true`, staging-only builds and the exactly-two-file rule.
- Release binaries are unsigned by default; note SmartScreen/AV warnings and
  publish SHA-256 checksums.
- The toolkit is data. Do not add executable content to it.

## 12. Release checklist

- [ ] Version bumped in code and tests.
- [ ] Clean clone built with 0 warnings and 0 errors.
- [ ] All tests pass.
- [ ] No keys, certificates, `.ps1`, `internal/` or local paths tracked.
- [ ] `content/toolkit/AGENTS.md` present; no `.ps1` in package.
- [ ] `--version` and `--doctor` verified on both packages.
- [ ] Zips and `SHA256SUMS.txt` generated.
- [ ] Tag created and pushed.
- [ ] Release created with bilingual notes and RTL wrapper.
- [ ] Assets uploaded and downloaded hash verified.
- [ ] Previous release marked superseded if needed.
- [ ] Topics and description current.
