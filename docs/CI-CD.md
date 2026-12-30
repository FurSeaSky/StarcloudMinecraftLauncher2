# CI/CD

## Continuous integration

Pushes and pull requests targeting `master` or `feat/zygote` run `.github/workflows/verify.yml`.

- Linux: formatting check, Release build, all .NET tests, plugin manifest/deployment script tests, and the KernelEntry process-level verification script.
- Windows: Release build and the platform-independent KernelCore test subset. The Zygote IPC suite currently uses Unix-domain sockets and is exercised on Linux.

The Linux suite includes:
- unit tests for manifest validation, dependency resolution, lifecycle, IPC framing, and reliability;
- publish/deploy integration coverage for the concrete TestPlugin;
- socket-level plugin IPC coverage for authentication, service invocation, and shutdown;
- process-level KernelEntry startup/exit-code gates.

## Release packaging

Create and push a version tag to publish a release:

```bash
git tag v1.2.3
git push origin v1.2.3
```

The release workflow first runs the complete Linux verification suite. Only after it passes does it publish self-contained application packages for:

| RID | Package |
| --- | --- |
| `linux-x64` | `.tar.gz` |
| `win-x64` | `.zip` |

Each archive has a corresponding SHA-256 checksum file. The workflow then creates a GitHub Release for the tag, generates release notes, and uploads all platform packages and checksums.

Pull requests and ordinary branch pushes never create a GitHub Release. A failed verification or package job prevents publication.

## Local verification

On Linux with .NET 10 and `jq` installed:

```bash
bash scripts/verify.sh
```

The publish integration test also invokes `dotnet publish` for TestPlugin and loads the resulting output through Zygote.
