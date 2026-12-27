using System.Text.Json.Serialization;
using Starcloud.KernelCore.Bootstrap.enums;

namespace Starcloud.KernelCore.Bootstrap;

public sealed record UpdateManifest(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("component")] UpdateComponent? Component,
    [property: JsonPropertyName("severity")] UpdateSeverity? Severity,
    [property: JsonPropertyName("minimumAllowedVersion")] string? MinimumAllowedVersion,
    [property: JsonPropertyName("downloadUrl")] string DownloadUrl,
    [property: JsonPropertyName("sha256")] string Sha256,
    [property: JsonPropertyName("size")] long Size,
    [property: JsonPropertyName("notes")] string? Notes,
    [property: JsonPropertyName("targetPlatform")] string? TargetPlatform
);
