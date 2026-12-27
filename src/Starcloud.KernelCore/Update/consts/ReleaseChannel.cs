namespace Starcloud.KernelCore.Update.consts;

/// <summary>
/// 发布渠道只决定从哪个清单地址获取更新信息，与清单中的更新严重程度无关。
/// </summary>
public enum ReleaseChannel
{
    Release,
    PublicBeta,
    Beta,
    Alpha,
    PreAlpha,
}
