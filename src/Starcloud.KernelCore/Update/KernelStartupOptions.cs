using Starcloud.KernelCore.Update.consts;

namespace Starcloud.KernelCore.Update;

public sealed record KernelStartupOptions(
    string DataRoot,
    ReleaseChannel Channel,
    string ManifestUrl,
    string ZygoteExecutable,
    IReadOnlyList<string> ZygoteLeadingArguments,
    string UpdaterExecutable,
    string InstallDirectory,
    IReadOnlyList<string> OriginalArguments)
{
    public const string DataRootOption = "--data-root";
    public const string ChannelOption = "--channel";
    public const string ZygoteOption = "--zygote";
    public const string UpdaterOption = "--updater";

    private static readonly string[] KnownOptions =
    {
        DataRootOption, ChannelOption, ZygoteOption, UpdaterOption,
    };

    public static KernelStartupOptions Resolve(
        string[] args,
        string baseDirectory,
        string? environmentDataRoot = null,
        string? environmentZygotePath = null,
        string? environmentUpdaterPath = null)
    {
        if (args is null)
        {
            throw new ArgumentException("Arguments array is required.", nameof(args));
        }

        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            throw new ArgumentException("Base directory is required.", nameof(baseDirectory));
        }

        var dataRoot = environmentDataRoot;
        ReleaseChannel? channel = null;
        string? zygote = environmentZygotePath;
        string? updater = environmentUpdaterPath;

        for (var index = 0; index < args.Length; index++)
        {
            var option = args[index];
            if (!KnownOptions.Contains(option))
            {
                throw new ArgumentException($"Unknown Kernel argument: {option}");
            }

            if (index + 1 >= args.Length)
            {
                throw new ArgumentException($"Missing value for Kernel argument: {option}");
            }

            var value = args[++index];
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException($"Empty value for Kernel argument: {option}");
            }

            // 值不能是另一个选项名，避免 "--data-root --channel" 被误解析。
            if (KnownOptions.Contains(value))
            {
                throw new ArgumentException($"Value for Kernel argument {option} looks like another option: {value}");
            }

            switch (option)
            {
                case DataRootOption:
                    dataRoot = value;
                    break;
                case ChannelOption:
                    if (!TryParseChannel(value, out var parsedChannel))
                    {
                        throw new ArgumentException($"Unknown release channel: {value}");
                    }
                    channel = parsedChannel;
                    break;
                case ZygoteOption:
                    zygote = value;
                    break;
                case UpdaterOption:
                    updater = value;
                    break;
            }
        }

        dataRoot = string.IsNullOrWhiteSpace(dataRoot)
            ? Path.Combine(baseDirectory, "data")
            : Path.GetFullPath(dataRoot);
        var resolvedChannel = channel ?? ReleaseChannel.Release;

        var (resolvedZygote, zygoteLeadingArguments) = ResolveComponent(
            zygote,
            baseDirectory,
            "Starcloud.Zygote");

        var resolvedUpdater = ResolveComponentExecutable(
            updater,
            baseDirectory,
            "Starcloud.Updater");

        return new KernelStartupOptions(
            dataRoot,
            resolvedChannel,
            UpdateConst.ManifestUrl(resolvedChannel).AbsoluteUri,
            resolvedZygote,
            zygoteLeadingArguments,
            resolvedUpdater,
            Path.GetFullPath(baseDirectory),
            args);
    }

    public static bool TryParseChannel(string value, out ReleaseChannel channel)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "release" or "latest":
                channel = ReleaseChannel.Release;
                return true;
            case "public-beta" or "latest-public-beta":
                channel = ReleaseChannel.PublicBeta;
                return true;
            case "beta" or "latest-beta":
                channel = ReleaseChannel.Beta;
                return true;
            case "alpha" or "latest-alpha":
                channel = ReleaseChannel.Alpha;
                return true;
            case "pre-alpha" or "prealpha" or "latest-pre-alpha":
                channel = ReleaseChannel.PreAlpha;
                return true;
            default:
                channel = ReleaseChannel.Release;
                return false;
        }
    }

    /// <summary>
    /// 解析一个组件（可执行文件 + 前置参数）。
    /// 优先级：显式配置 → apphost → .dll + dotnet host → 预期路径（延迟失败）。
    /// </summary>
    private static (string Executable, IReadOnlyList<string> LeadingArguments) ResolveComponent(
        string? configuredPath,
        string baseDirectory,
        string assemblyName)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return ResolveConfiguredExecutable(configuredPath);
        }

        var candidate = FindExistingCandidate(baseDirectory, assemblyName);
        if (candidate is not null)
        {
            return ToLaunchSpec(candidate);
        }

        return (ExpectedPath(baseDirectory, assemblyName), Array.Empty<string>());
    }

    /// <summary>
    /// 只解析可执行文件路径（不关心前置参数），供 Updater 使用。
    /// </summary>
    private static string ResolveComponentExecutable(
        string? configuredPath,
        string baseDirectory,
        string assemblyName)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            // 配置路径即使不存在也返回全路径，由下游报告失败。
            return Path.GetFullPath(configuredPath);
        }

        var candidate = FindExistingCandidate(baseDirectory, assemblyName);
        if (candidate is not null)
        {
            return candidate;
        }

        return ExpectedPath(baseDirectory, assemblyName);
    }

    private static (string Executable, IReadOnlyList<string> LeadingArguments) ResolveConfiguredExecutable(
        string configuredPath)
    {
        var fullPath = Path.GetFullPath(configuredPath);
        if (!File.Exists(fullPath))
        {
            return (fullPath, Array.Empty<string>());
        }

        return ToLaunchSpec(fullPath);
    }

    /// <summary>
    /// 把已存在的文件转换成启动描述：.dll 用 dotnet host 启动，其余直接执行。
    /// </summary>
    private static (string Executable, IReadOnlyList<string> LeadingArguments) ToLaunchSpec(string fullPath)
    {
        if (string.Equals(Path.GetExtension(fullPath), ".dll", StringComparison.OrdinalIgnoreCase))
        {
            return (ResolveDotnetHost(), new[] { fullPath });
        }

        return (fullPath, Array.Empty<string>());
    }

    /// <summary>
    /// 在 baseDirectory 下按 apphost → .exe → .dll 顺序找第一个存在的候选。
    /// </summary>
    private static string? FindExistingCandidate(string baseDirectory, string assemblyName)
    {
        foreach (var candidate in CandidateFileNames(assemblyName, baseDirectory))
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static IEnumerable<string> CandidateFileNames(string assemblyName, string baseDirectory)
    {
        yield return Path.Combine(baseDirectory, assemblyName);
        yield return Path.Combine(baseDirectory, assemblyName + ".exe");
        yield return Path.Combine(baseDirectory, assemblyName + ".dll");
    }

    private static string ExpectedPath(string baseDirectory, string assemblyName)
    {
        return Path.Combine(
            baseDirectory,
            OperatingSystem.IsWindows() ? assemblyName + ".exe" : assemblyName);
    }

    private static string ResolveDotnetHost()
    {
        return Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
    }
}