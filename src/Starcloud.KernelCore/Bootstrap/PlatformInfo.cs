using System.Runtime.InteropServices;

namespace Starcloud.KernelCore.Bootstrap;

public static class PlatformInfo
{
    public const string Any = "any";

    public static string Current { get; } = ResolveCurrent();

    public static bool IsCompatible(string? targetPlatform, string currentPlatform)
    {
        if (string.IsNullOrWhiteSpace(targetPlatform))
        {
            return false;
        }

        return string.Equals(targetPlatform.Trim(), Any, StringComparison.OrdinalIgnoreCase)
            || string.Equals(targetPlatform.Trim(), currentPlatform, StringComparison.OrdinalIgnoreCase);
    }

    private static string ResolveCurrent()
    {
        var os = OperatingSystem.IsWindows() ? "win"
            : OperatingSystem.IsLinux() ? "linux"
            : OperatingSystem.IsMacOS() ? "osx"
            : OperatingSystem.IsAndroid() ? "android"
            : OperatingSystem.IsIOS() ? "ios"
            : "unknown";

        var architecture = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.X86 => "x86",
            Architecture.Arm64 => "arm64",
            Architecture.Arm => "arm",
            var other => other.ToString().ToLowerInvariant(),
        };

        return $"{os}-{architecture}";
    }
}
