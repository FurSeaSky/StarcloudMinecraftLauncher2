using System.Reflection;
using System.Runtime.Loader;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Plugin.Abstractions.Manifest;
using Starcloud.Plugin.Abstractions.Runtime;

namespace ServiceZygote.Runtime;

public sealed class DotNetRuntimeAdapter(PluginRuntimeType runtimeType = PluginRuntimeType.DotNet) : IPluginRuntimeAdapter
{
    public PluginRuntimeType RuntimeType => runtimeType;

    public Task<IRuntimePluginHandle> LoadAsync(PluginDescriptor descriptor, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var entryPath = descriptor.RuntimeEntryPath;
        if (!File.Exists(entryPath))
        {
            throw new FileNotFoundException($"插件程序集不存在：{entryPath}", entryPath);
        }

        var loadContext = new PluginLoadContext(entryPath);
        var assembly = loadContext.LoadFromAssemblyPath(Path.GetFullPath(entryPath));
        var pluginType = assembly.GetTypes().FirstOrDefault(t => typeof(IPlugin).IsAssignableFrom(t) && !t.IsAbstract && !t.IsInterface);
        if (pluginType is null)
        {
            throw new InvalidOperationException($"插件程序集 {entryPath} 中没有实现 IPlugin 的类型");
        }
        if (Activator.CreateInstance(pluginType) is not IPlugin plugin)
        {
            throw new InvalidOperationException($"无法创建插件类型 {pluginType.FullName}");
        }

        return Task.FromResult<IRuntimePluginHandle>(new InProcessRuntimePluginHandle(descriptor, plugin, loadContext));
    }

    private sealed class PluginLoadContext(string mainAssemblyPath) : AssemblyLoadContext(isCollectible: true)
    {
        private readonly AssemblyDependencyResolver _resolver = new(mainAssemblyPath);

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (string.Equals(assemblyName.Name, typeof(IPlugin).Assembly.GetName().Name, StringComparison.Ordinal))
            {
                return null;
            }
            var path = _resolver.ResolveAssemblyToPath(assemblyName);
            return path is null ? null : LoadFromAssemblyPath(path);
        }
    }
}
