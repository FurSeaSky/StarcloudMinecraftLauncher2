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

The .NET test suite is not filtered by operating system. A test that needs to
exercise a specific platform must inject an explicit platform context or use a
platform contract fixture; it must not infer its expected result from the host
running the test. Platform-specific implementation tests are allowed only for
genuine operating-system capabilities, while shared behavior remains covered
by the same contracts on every runner.

Every runner also executes the same KernelEntry process integration
contracts through `.NET ProcessStartInfo`. The tests launch the real
KernelEntry assembly and a helper Zygote, then verify normal exit, unexpected
exit, launch failure, and mandatory-update blocking. The helper mode is
selected through an environment variable; no shell wrapper or OS-specific
executable name is involved.

Each runner additionally performs a self-contained publish smoke test for its
native RID and verifies that the publish output contains the KernelEntry
assembly, Zygote assembly, and native apphost.

Linux additionally runs the existing shell-based plugin Manifest generation
and deployment script tests. These remain supplementary checks for the
deployment scripts themselves, not substitutes for the shared .NET contracts.
The local `scripts/verify.sh` remains a Linux maintenance script and no
longer owns KernelEntry process lifecycle coverage.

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
