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

Linux additionally runs the existing shell-based integration gates:

- plugin Manifest generation and deployment script tests;
- publish/deploy integration coverage for the concrete TestPlugin;
- KernelEntry process-level startup and exit-code gates.

These shell/process gates are explicitly Linux-specific today. They are
additional coverage, not a reason to exclude shared .NET tests from Windows or
macOS. The Linux verification script currently relies on GNU `timeout` and
Unix process behavior; it must be ported to a cross-platform process test
harness before being treated as a shared cross-platform gate.

## Release packaging

A `v*` tag starts release verification on Linux, Windows, and macOS. Packaging
starts only after all three verification jobs pass.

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
