using Starcloud.Kernel.KernelConsts;
using Starcloud.Kernel.KernelFeatures.KernelUpdate;

namespace Starcloud.Kernel.KernelFeatures;

public sealed record UpdateCheckResult(
    UpdateManifest Manifest,
    Uri ManifestUrl,
    bool FellBackToRelease,
    string CurrentVersion,
    bool HasUpdate);

public interface IUpdateChecker
{
    Task<UpdateCheckResult> CheckAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default);
}

public sealed class CheckUpdate : IUpdateChecker
{
    private readonly IUpdateManifestSource _source;
    private readonly Func<string> _currentVersion;

    public CheckUpdate(IUpdateManifestSource source, Func<string> currentVersion)
    {
        _source = source;
        _currentVersion = currentVersion;
    }

    public async Task<UpdateCheckResult> CheckAsync(KernelWebAddressConsts.UpdateType type, CancellationToken cancellationToken = default)
    {
        var fetched = await _source.FetchAsync(type, cancellationToken);
        var current = _currentVersion();
        return new UpdateCheckResult(
            fetched.Manifest,
            fetched.ManifestUrl,
            fetched.FellBackToRelease,
            current,
            UpdateVersionComparer.IsNewer(fetched.Manifest.Version, current));
    }
}
