namespace Starcloud.Plugin.Abstractions.Services;

public sealed record ServiceRegistration(
    Type Contract,
    string ProviderId,
    int Priority,
    object Instance,
    string OwnerPluginId);
