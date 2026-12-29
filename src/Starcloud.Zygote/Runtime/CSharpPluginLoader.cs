using System.Reflection;
using System.Runtime.Loader;
using Starcloud.Plugin.Abstractions.Lifecycle;
using Starcloud.Zygote.dto;
using Starcloud.Zygote.Logging;
using Starcloud.Zygote.Logging.Intf;

namespace Starcloud.Zygote.Runtime;


public sealed class CSharpPluginLoader
{
    private readonly IZygoteLogger _logger;

    public CSharpPluginLoader(IZygoteLogger logger)
    {
        _logger = logger;
    }

    public LoadedPlugin Load(PluginDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        var entryPath = descriptor.RuntimeEntryPath;
        if (!File.Exists(entryPath))
        {
            throw new InvalidOperationException($"插件入口文件不存在：{entryPath}");
        }

        _logger.Debug($"加载插件程序集：{entryPath}");
        var context = new PluginLoadContext(entryPath);
        try
        {
            var assembly = context.LoadFromAssemblyPath(entryPath);
            var pluginType = FindPluginType(assembly)
                ?? throw new InvalidOperationException($"插件程序集 {entryPath} 中没有实现 IPlugin 的类型。");

            IPlugin plugin;
            try
            {
                plugin = (IPlugin)Activator.CreateInstance(pluginType)!;
            }
            catch (Exception ex) when (ex is MissingMethodException or TargetInvocationException or MemberAccessException)
            {
                throw new InvalidOperationException($"无法创建插件类型 {pluginType.FullName}：{ex.Message}", ex);
            }

            _logger.Debug($"插件 {descriptor.Id} 已实例化：{pluginType.FullName}。");
            return new LoadedPlugin(plugin, context);
        }
        catch
        {
            context.Unload();
            throw;
        }
    }

    private static Type? FindPluginType(Assembly assembly)
    {
        foreach (var type in GetLoadableTypes(assembly))
        {
            if (!type.IsClass || type.IsAbstract || !typeof(IPlugin).IsAssignableFrom(type))
            {
                continue;
            }

            if (type.GetConstructor(Type.EmptyTypes) is not null)
            {
                return type;
            }
        }

        return null;
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(static t => t is not null)!;
        }
    }

}
