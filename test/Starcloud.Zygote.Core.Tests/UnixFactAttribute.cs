using Xunit;

namespace Starcloud.Zygote.Core.Tests;

/// <summary>Marks tests that require Unix file-system semantics as skipped on Windows.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnixFactAttribute : FactAttribute
{
    public UnixFactAttribute()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip = "Requires Unix file permissions or symbolic-link semantics.";
        }
    }
}
