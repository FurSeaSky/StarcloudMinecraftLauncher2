using System.Text.Json.Serialization;

namespace Starcloud.Kernel.KernelFeatures.KernelUpdate;

public sealed record UpdateArtifact
{
    [JsonPropertyName("file")]
    public required string File { get; init; }

    [JsonPropertyName("sha256")]
    public required string Sha256 { get; init; }

    [JsonPropertyName("size")]
    public required long Size { get; init; }
}

public sealed record UpdateManifest
{
    [JsonPropertyName("version")]
    public required string Version { get; init; }

    [JsonPropertyName("notes")]
    public string Notes { get; init; } = string.Empty;

    [JsonPropertyName("notes_en")]
    public string? NotesEn { get; init; }

    [JsonPropertyName("published_at")]
    public string? PublishedAt { get; init; }

    [JsonPropertyName("setup")]
    public UpdateArtifact? Setup { get; init; }

    [JsonPropertyName("portable")]
    public UpdateArtifact? Portable { get; init; }
}

public sealed record UpdateManifestFetchResult(UpdateManifest Manifest, Uri ManifestUrl, bool FellBackToRelease);
