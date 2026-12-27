using Starcloud.Logger.@enum;

namespace Starcloud.Logger.dto;

public sealed record LoggerOptions
{
    /// <summary>
    /// 是否输出到控制台
    /// </summary>
    public bool WriteToConsole { get; init; } = true;

    /// <summary>
    /// 是否写入文件
    /// </summary>
    public bool WriteToFile { get; init; } = true;

    /// <summary>
    /// 最低日志等级
    /// </summary>
    public LogLevel MinimumLevel { get; init; } = LogLevel.Info;

    /// <summary>
    /// 日志存储目录
    /// </summary>
    public string LogDirectory { get; init; } =
        Path.Combine(AppContext.BaseDirectory, "logs");
}
