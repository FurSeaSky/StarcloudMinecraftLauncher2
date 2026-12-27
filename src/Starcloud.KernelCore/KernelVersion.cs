using System.Reflection;

namespace Starcloud.KernelCore;

public static class KernelVersion
{
    private static readonly Lazy<string> Cached = new(ReadCurrentVersion);
    public static string Current => Cached.Value;
    private static string ReadCurrentVersion()
    {
        var assembly = typeof(KernelVersion).Assembly;
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(informational))
        {
            return assembly.GetName().Version?.ToString() ?? "0.0.0";
        }

        var plus = informational.IndexOf('+');
        return plus >= 0 ? informational[..plus] : informational;
    }
}
