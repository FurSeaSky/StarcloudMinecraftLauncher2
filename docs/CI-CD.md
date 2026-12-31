# CI/CD

## Continuous integration

Pushes and pull requests targeting `master` or `feat/zygote` run
`.github/workflows/verify.yml`.

The shared verification job runs on all supported CI operating systems:

| Runner | Shared checks |
| --- | --- |
| `ubuntu-latest` | Restore, Release build, complete .NET unit/integration suite |
| `windows-latest` | Restore, Release build, complete .NET unit/integration suite |
| `macos-latest` | Restore, Release build, complete .NET unit/integration suite |

The shared .NET test suite runs on every runner. Tests that require Unix file
permissions or Unix symbolic-link semantics use `UnixFactAttribute`; on Windows
xUnit reports them as skipped instead of counting an early-return no-op as
passed. Shared behavior remains covered by the same contracts on every runner.
The active test-project list is documented in `docs/testing-scope.md`.

Every runner also executes the same KernelEntry process integration
contracts through `.NET ProcessStartInfo`. The tests launch the real
KernelEntry assembly and a helper Zygote, then verify normal exit, unexpected
exit, launch failure, and mandatory-update blocking. The helper mode is
selected through an environment variable; no shell wrapper or OS-specific
executable name is involved.

Each runner additionally performs a self-contained publish smoke test for its
native RID and verifies that the publish output contains the KernelEntry
assembly, Zygote assembly, and native apphost.

Linux additionally runs the shell-based plugin Manifest generation and
deployment script tests. Missing `jq` is a hard failure; the test script must
not silently return success when a required test dependency is absent.

Every CI runner validates that both active test projects produce a non-empty
TRX report. Missing reports, zero-test reports, inconsistent counters, or
failed tests fail the job. Reports are uploaded as required artifacts rather
than silently ignored.

CI also checks that every `*.Tests.csproj` under `test/` is registered in the solution, preventing an unregistered test project from silently falling outside the test run. The same check is part of local verification.\n\nC# whitespace formatting is verified across the solution in CI, release
verification, and `scripts/verify.sh`. The local script remains a Linux
maintenance script and does not own KernelEntry process lifecycle coverage.

## Release packaging

A `v*` tag starts release verification on Linux, Windows, and macOS. Packaging
starts only after all three verification jobs pass. The workflow also supports
`workflow_dispatch`: a manual run performs the same verification and packaging
for all three RIDs, uploads the archives and checksums as Actions Artifacts, and
does not create a GitHub Release. Manual packages use a `0.0.0-ci.<run>` version.
Only a `v*` tag push can reach the GitHub Release publication job.

| RID | Runner | Package |
| --- | --- | --- |
| `linux-x64` | `ubuntu-latest` | `.tar.gz` |
| `win-x64` | `windows-latest` | `.zip` |
| `osx-arm64` | `macos-latest` | `.tar.gz` |

Each archive has a corresponding SHA-256 checksum file. The workflow then
creates a GitHub Release, generates release notes, and uploads all platform
packages and checksums.

The macOS job and package target establish CI/build coverage for Apple Silicon;
they do not by themselves establish a signed, notarized end-user distribution.
Developer ID signing, Hardened Runtime, notarization, stapling, and a real
macOS launch/update smoke test remain separate release-readiness work.

Pull requests and ordinary branch pushes never create a GitHub Release. A
failed verification or package job prevents publication.

## Local verification

On Linux with .NET 10, Bash, GNU coreutils `timeout`, and `jq` installed:

```bash
bash scripts/verify.sh
```

The publish integration test also invokes `dotnet publish` for TestPlugin and
loads the resulting output through Zygote.
