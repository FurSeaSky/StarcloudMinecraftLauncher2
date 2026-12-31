# Test suite scope

The checked-in solution file, `Starcloud-Minecraft-Launcher.slnx`, is the authoritative test-suite manifest.

## Test projects executed by CI

- `test/Starcloud.KernelCore.Tests/Starcloud.KernelCore.Tests.csproj`
- `test/Starcloud.Zygote.Core.Tests/Starcloud.Zygote.Core.Tests.csproj`

The CI workflow runs `dotnet test Starcloud-Minecraft-Launcher.slnx` on Linux, Windows, and macOS. It must produce one TRX report per test project on every runner. Missing reports or empty test runs fail the job.

## Test support projects

The following projects provide helper executables or plugin assemblies. They are build dependencies of the active test projects, not independent test suites:

- `test/Starcloud.KernelCore.Tests.Helper/Starcloud.KernelCore.Tests.Helper.csproj`
- `test/Starcloud.Zygote.Core.Tests.HelperPlugin/Starcloud.Zygote.Core.Tests.HelperPlugin.csproj`

## Platform-specific tests

Tests requiring Unix file permissions or Unix symbolic-link semantics use `UnixFactAttribute`. On Windows, xUnit reports these tests as skipped instead of counting a no-op test method as passed. Do not replace platform skips with early `return` statements.

## Retired test projects

Obsolete test projects that are not in the solution must not remain as apparently active test suites. If a new test project is added, it must be added to the solution and therefore to the CI test run in the same change.

## Required test hygiene

- A test must fail when its asserted behavior is broken.
- Do not swallow assertion failures or exceptions to keep a test green.
- Do not silently skip a required test because a local dependency is missing.
- Test prerequisites must be installed by CI or cause an explicit failure.
- Integration tests must use bounded timeouts and clean up child processes and temporary files.
- Test reports must be retained as CI artifacts; missing reports are failures.
