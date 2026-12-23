using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 账户列表、Starcloud ID 会话由 Zygote 账户服务提供，当前全部为假数据。
public sealed class AccountRow
{
    public string Username { get; init; } = "";
    public string Uuid { get; init; } = "";
    public string Initial => string.IsNullOrEmpty(Username) ? "?" : Username[..1].ToUpperInvariant();
    public IImage? Head { get; init; }
    public bool HasHead => Head is not null;
    public string TypeLabel { get; init; } = "";
    public bool IsDefault { get; init; }
    public string DefaultActionText => IsDefault ? "首选账户" : "设为首选";
    public bool HasSkin => !string.IsNullOrEmpty(SkinText);
    public string SkinText { get; init; } = "";
}

public sealed partial class AccountsPageModel : ObservableObject
{
    public ObservableCollection<AccountRow> Rows { get; } =
    [
        new() { Username = "Steve（离线）", Uuid = "00000000000000000000000000000001", TypeLabel = "离线", IsDefault = true },
        new() { Username = "Alex", Uuid = "00000000000000000000000000000002", TypeLabel = "微软账户", SkinText = "默认皮肤 · 纤细" },
    ];

    public bool HasAccounts => Rows.Count > 0;
    public bool IsEmpty => Rows.Count == 0;
    public bool IsLoading { get; set; }
    public string AccountCountText => $"{Rows.Count} 个账户";
    public bool IsStarcloudLoggedIn => true;
    public bool HasStarcloudAvatar => StarcloudAvatar is not null;
    public IImage? StarcloudAvatar => null;
    public string StarcloudInitial => "S";
    public string StarcloudName => "Starcloud 用户（假数据）";
    public string StarcloudUserId => "id: 00000000";
}
