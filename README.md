# SentinelForge

[![Integrity](https://github.com/j0hnWeider/SentinelForge/actions/workflows/ci.yml/badge.svg)](https://github.com/j0hnWeider/SentinelForge/actions/workflows/ci.yml)

SentinelForge checks release files against a trusted SHA-256 manifest before deployment. One changed, missing or unexpected file fails the check. The CLI runs locally on Windows and Linux and writes JSON for CI/CD pipelines.

## Try it

Use the .NET 10 SDK and Python 3.12 for tests. No additional packages are required.

```bash
dotnet build src -c Release
python tests/test_cli.py
dotnet publish src -c Release --no-build -o artifacts
dotnet artifacts/SentinelForge.dll manifest artifacts > SHA256SUMS
dotnet artifacts/SentinelForge.dll verify artifacts SHA256SUMS
```

This round trip tests the CLI. For an actual release, run **manifest** on a trusted build worker. Store the resulting file outside the artifact directory in a protected location. At deployment, use an independently trusted copy of SentinelForge and the approved manifest for that release. Never regenerate the baseline from the files under review.

On Windows PowerShell 5.1 replace the manifest command with `dotnet artifacts/SentinelForge.dll manifest artifacts | Set-Content -Encoding ascii SHA256SUMS`. Check `$LASTEXITCODE` before proceeding.

## Enforce the result

| Exit code | Meaning | Pipeline action |
| --- | --- | --- |
| 0 | Successful operation | Continue after verification |
| 1 | Content or file list differs | Block deployment and inspect the JSON |
| 2 | Invalid command, unsupported input or read failure | Block deployment and check stderr |

Only exit code 0 permits deployment. A verification failure can look like this.

```json
{"checked":2,"missing":[],"unexpected":["debug.pdb"],"changed":["app.dll"],"passed":false}
```

`checked` counts the files hashed in the candidate directory. The report includes file names. Keep reports private when names are sensitive.

## Scope

Use a flat directory of regular release files. Put the manifest outside it. See the [design and threat model](docs/design.md) for naming rules, trust assumptions and limitations. The [CI workflow](.github/workflows/ci.yml) builds and exercises the CLI on Windows and Linux.

Planned work includes signed baseline verification, SBOM policy checks and adapters for existing security reports. These features are outside the current CLI.

Built by [John Weider](https://github.com/j0hnWeider).
