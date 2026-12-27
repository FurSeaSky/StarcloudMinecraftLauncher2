namespace Starcloud.Updater.Contracts.dto;

public sealed record UpdaterRequest(
    string StagedDirectory,
    string TargetDirectory,
    string BackupDirectory,
    string ResultFilePath,
    string? RestartExecutablePath,
    IReadOnlyList<string> RestartArguments,
    int? WaitProcessId);