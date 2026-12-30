using System.Reflection;
using System.Runtime.Loader;

namespace Starcloud.Zygote.Runtime;


internal sealed class PluginLoadContext : AssemblyLoadContext
{
    private static readonly string[] SharedAssemblies =
    {
        "Starcloud.PlPluginLoadContextugin.Abstractions",
        "Starcloud.Ipc",
    };

    private readonly AssemblyDependencyResolver _resolver;

    private readonly string _entryDirectory;

    public PluginLoadContext(string entryPath)
        : base($"plugin:{Path.GetFileNameWithoutExtension(entryPath)}", isCollectible: true)
    {
        _resolver = new AssemblyDependencyResolver(entryPath);
        _entryDirectory = Path.GetDirectoryName(Path.GetFullPath(entryPath)) ?? string.Empty;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (SharedAssemblies.Contains(assemblyName.Name, StringComparer.Ordinal))
        {
            return null;
        }

        var path = _resolver.ResolveAssemblyToPath(assemblyName);
        if (path is null && assemblyName.Name is not null)
        {
            var candidate = Path.Combine(_entryDirectory, assemblyName.Name + ".dll");
            if (File.Exists(candidate))
            {
                path = candidate;
            }
        }

        return path is null ? null : LoadFromAssemblyPath(path);
    }

    protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
    {
        var path = _resolver.ResolveUnmanagedDllToPath(unmanagedDllName);
        return path is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(path);
    }
}
