using System.Text.Json;
using Starcloud.Updater.Contracts.dto;

namespace Starcloud.Updater.Contracts;





/// <summary>
/// Kernel 与独立更新器之间的命令行和结果文件契约，双方只依赖本契约层。
/// </summary>
public static class UpdaterProtocol
{
    public const string StagedOption = "--staged";
    public const string TargetOption = "--target";
    public const string BackupOption = "--backup";
    public const string ResultOption = "--result";
    public const string RestartExecutableOption = "--restart";
    public const string RestartArgumentOption = "--restart-arg";
    public const string WaitProcessIdOption = "--wait-pid";

    public const int ExitSuccess = 0;
    public const int ExitFailure = 1;

    public static readonly TimeSpan WaitForParentTimeout = TimeSpan.FromSeconds(30);

    public static IReadOnlyList<string> BuildArguments(UpdaterRequest request)
    {
        var arguments = new List<string>
        {
            StagedOption, request.StagedDirectory,
            TargetOption, request.TargetDirectory,
            BackupOption, request.BackupDirectory,
            ResultOption, request.ResultFilePath,
        };

        if (!string.IsNullOrWhiteSpace(request.RestartExecutablePath))
        {
            arguments.Add(RestartExecutableOption);
            arguments.Add(request.RestartExecutablePath);
            foreach (var restartArgument in request.RestartArguments)
            {
                arguments.Add(RestartArgumentOption);
                arguments.Add(restartArgument);
            }
        }

        if (request.WaitProcessId is int processId)
        {
            arguments.Add(WaitProcessIdOption);
            arguments.Add(processId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return arguments;
    }

    public static bool TryParse(
        IReadOnlyList<string> arguments,
        out UpdaterRequest? request,
        out string? error)
    {
        request = null;
        error = null;

        string? staged = null;
        string? target = null;
        string? backup = null;
        string? result = null;
        string? restart = null;
        var restartArguments = new List<string>();
        int? waitProcessId = null;

        for (var index = 0; index < arguments.Count; index++)
        {
            var option = arguments[index];
            if (option == RestartArgumentOption)
            {
                if (!TryTakeValue(arguments, ref index, option, out var restartArgument, out error))
                {
                    return false;
                }

                restartArguments.Add(restartArgument);
                continue;
            }

            if (!TryTakeValue(arguments, ref index, option, out var value, out error))
            {
                return false;
            }

            switch (option)
            {
                case StagedOption:
                    staged = value;
                    break;
                case TargetOption:
                    target = value;
                    break;
                case BackupOption:
                    backup = value;
                    break;
                case ResultOption:
                    result = value;
                    break;
                case RestartExecutableOption:
                    restart = value;
                    break;
                case WaitProcessIdOption:
                    if (!int.TryParse(value, out var processId) || processId <= 0)
                    {
                        error = $"Invalid process id for {WaitProcessIdOption}: {value}";
                        return false;
                    }

                    waitProcessId = processId;
                    break;
                default:
                    error = $"Unknown updater option: {option}";
                    return false;
            }
        }

        if (string.IsNullOrWhiteSpace(staged)
            || string.IsNullOrWhiteSpace(target)
            || string.IsNullOrWhiteSpace(backup)
            || string.IsNullOrWhiteSpace(result))
        {
            error = "Updater requires --staged, --target, --backup and --result.";
            return false;
        }

        request = new UpdaterRequest(
            staged,
            target,
            backup,
            result,
            string.IsNullOrWhiteSpace(restart) ? null : restart,
            restartArguments,
            waitProcessId);
        return true;
    }

    private static bool TryTakeValue(
        IReadOnlyList<string> arguments,
        ref int index,
        string option,
        out string value,
        out string? error)
    {
        if (index + 1 >= arguments.Count)
        {
            value = string.Empty;
            error = $"Missing value for {option}.";
            return false;
        }

        index++;
        value = arguments[index];
        error = null;
        return true;
    }
}
