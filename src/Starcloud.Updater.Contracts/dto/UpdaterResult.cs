namespace Starcloud.Updater.Contracts.dto;

public sealed record UpdaterResult(
    bool Applied,
    string? Error,
    bool RestartStarted,
    string? RestartError);