using System.Text.Json;

namespace Starcloud.Kernel.Supervision;

public sealed class FileCrashDiagnosticsCollector : ICrashDiagnosticsCollector
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string[] _patterns;
    private readonly string _sourceDirectory;
    private readonly string _outputRoot;

    public FileCrashDiagnosticsCollector(IEnumerable<string> patterns, string outputRoot, string? sourceDirectory = null)
    {
        _patterns = patterns.ToArray();
        _outputRoot = outputRoot;
        _sourceDirectory = sourceDirectory ?? Path.GetTempPath();
    }

    public Task<CrashDiagnostics> CollectAsync(ZygoteExitInfo exitInfo, CancellationToken cancellationToken = default)
    {
        var outputDirectory = Path.Combine(
            _outputRoot,
            $"{exitInfo.ExitedAt:yyyyMMdd-HHmmss}-{exitInfo.ProcessId}");
        Directory.CreateDirectory(outputDirectory);

        var collected = new List<string>();
        if (Directory.Exists(_sourceDirectory))
        {
            foreach (var pattern in _patterns)
            {
                foreach (var source in Directory.EnumerateFiles(_sourceDirectory, pattern))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var destination = Path.Combine(outputDirectory, Path.GetFileName(source));
                    File.Copy(source, destination, overwrite: true);
                    collected.Add(destination);
                }
            }
        }

        var report = new CrashDiagnostics(
            exitInfo.ProcessId,
            exitInfo.ExitCode,
            DateTimeOffset.UtcNow,
            outputDirectory,
            collected);
        File.WriteAllText(
            Path.Combine(outputDirectory, "crash.json"),
            JsonSerializer.Serialize(new { exitInfo, report.CollectedAt, report.CollectedFiles }, JsonOptions));
        return Task.FromResult(report);
    }
}
