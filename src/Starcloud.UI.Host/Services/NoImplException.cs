namespace Starcloud.UI.Host.Services;

// 前端尚未接入真实后端时抛出：对应区域没有可用的假数据，只能显式失败。
public sealed class NoImplException : NotSupportedException
{
    public NoImplException(string feature) : base($"尚未实现：{feature}")
    {
    }
}
