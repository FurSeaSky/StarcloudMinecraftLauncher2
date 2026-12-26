using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;

public sealed record UpdateManifest(
    string Version,
    UpdateComponent Component,
    UpdateSeverity Severity,
    string MinimumAllowedVersion,
    string DownloadUrl,
    string Sha256,
    long Size,
    string Notes
);