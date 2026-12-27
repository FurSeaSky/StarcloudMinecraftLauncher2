using Starcloud.Updater.Contracts;
using Starcloud.Updater.Contracts.dto;

namespace Starcloud.KernelCore.Update;

public sealed class KernelRecovery
{
    private readonly string _resultFilePath;
    private readonly Action<string>? _log;

    public KernelRecovery(string resultFilePath, Action<string>? log = null)
    {
        if (string.IsNullOrWhiteSpace(resultFilePath))
        {
            throw new ArgumentException("Result file path is required.", nameof(resultFilePath));
        }

        _resultFilePath = Path.GetFullPath(resultFilePath);
        _log = log;
    }

    public UpdaterResult? RecoverLastAttempt()
    {
        if (!File.Exists(_resultFilePath))
        {
            return null;
        }

        var result = UpdaterResultFile.Read(_resultFilePath);
        File.Delete(_resultFilePath);

        if (result is null)
        {
            _log?.Invoke("上一次独立更新器结果文件无法读取，忽略该结果。");
            return null;
        }

        if (!result.Applied)
        {
            _log?.Invoke($"上一次独立更新器安装失败并已恢复旧文件：{result.Error}");
            return result;
        }

        if (!result.RestartStarted)
        {
            _log?.Invoke("上一次独立更新器已完成文件替换，但未能重启 Kernel。");
        }
        else if (result.RestartError is not null)
        {
            _log?.Invoke($"上一次独立更新器重启 Kernel 失败：{result.RestartError}");
        }

        return result;
    }
}
