using System.Collections.ObjectModel;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 插件列表与市场数据由 Zygote 插件管理服务经前端 IPC 提供，当前全部为假数据。
public sealed class PluginsRow
{
    public bool CanToggle { get; init; } = true;
    public bool CanUninstall { get; init; }
    public string DescriptionText { get; init; } = "";
    public string IconGlyph { get; init; } = "\uEABC";
    public string Name { get; init; } = "";
    public bool ShowMenu { get; init; } = true;
    public bool ShowStatus { get; init; } = true;
    public bool ShowToggle { get; init; } = true;
    public bool ShowUntrustedChip { get; init; }
    public bool ShowVerifiedChip { get; init; } = true;
    public bool StateError { get; init; }
    public bool StateOk { get; init; } = true;
    public string StateShortText { get; init; } = "已启用";
    public string StateText { get; init; } = "已启用";
    public bool StateWarn { get; init; }
    public bool ToggleChecked { get; init; } = true;
}

public sealed class PluginsPageItem
{
    public PluginsRow Row { get; init; } = new();
}

public sealed class PluginsPageGroup
{
    public string Title { get; init; } = "";
    public string CountText { get; init; } = "";
    public ObservableCollection<PluginsPageItem> Items { get; } = [];
}

public sealed class PluginsPagePanel
{
    public string Title { get; init; } = "";
    public string PluginId { get; init; } = "";
    public string Error { get; init; } = "";
    public bool HasError { get; init; }
    public bool HasRoot { get; init; }
}

public sealed class PluginsMarketSourceOption
{
    public string Name { get; init; } = "";
    public override string ToString() => Name;
}

public sealed class PluginsMarketEntry
{
    public string Name { get; init; } = "";
    public string DescriptionText { get; init; } = "";
    public string IconGlyph { get; init; } = "\uEABC";
    public string SourceName { get; init; } = "";
    public string VersionText { get; init; } = "";
    public string ApiText { get; init; } = "";
    public string MetaText { get; init; } = "";
    public string StatusText { get; init; } = "";
    public bool ShowApiChip { get; init; }
    public bool ShowCommunityChip { get; init; }
    public bool ShowInstall { get; init; } = true;
    public bool ShowManage { get; init; }
    public bool ShowOfficialChip { get; init; }
    public bool ShowSourceChip { get; init; } = true;
    public bool ShowVersionChip { get; init; } = true;
}

public sealed class PluginsMarketGroup
{
    public string Title { get; init; } = "";
    public string CountText { get; init; } = "";
    public ObservableCollection<PluginsMarketEntry> Items { get; } = [];
}

public sealed class PluginsDetailEntry
{
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public bool HasSubtitle => !string.IsNullOrWhiteSpace(Subtitle);
}

public sealed class PluginsDetailSection
{
    public string Title { get; init; } = "";
    public string CountText { get; init; } = "";
    public ObservableCollection<PluginsDetailEntry> Items { get; } = [];
}

public sealed class PluginsPageDetail
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string VersionText { get; init; } = "";
    public string AuthorText { get; init; } = "";
    public string CategoryText { get; init; } = "";
    public string ApiVersionText { get; init; } = "";
    public string SourceText { get; init; } = "";
    public string TrustText { get; init; } = "";
    public string Description { get; init; } = "";
    public string HeaderDescription { get; init; } = "";
    public string DirectoryText { get; init; } = "";
    public string PermissionsText { get; init; } = "";
    public string DependenciesText { get; init; } = "";
    public string PlatformsText { get; init; } = "";
    public string DomainsText { get; init; } = "";
    public string ErrorText { get; init; } = "";
    public string IconGlyph { get; init; } = "\uEABC";
    public string StateText { get; init; } = "";
    public string ToggleText { get; init; } = "";
    public PluginsRow Row { get; init; } = new();
    public PluginsPageItem Item { get; init; } = new();
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
    public bool HasError { get; init; }
    public bool IsAdvancedOpen { get; init; }
    public double AdvancedMaxHeight { get; init; } = 220;
    public double AdvancedOpacity { get; init; } = 1;
    public bool ShowBuiltinHint { get; init; }
    public bool ShowStateChip { get; init; } = true;
    public bool ShowToggle { get; init; } = true;
    public bool ShowUninstall { get; init; } = true;
    public bool ShowVerifiedChip { get; init; } = true;
    public ObservableCollection<PluginsDetailSection> Sections { get; } = [];
}

public sealed class PluginsPageModel
{
    public string SearchText { get; set; } = "";
    public bool HasSearch => !string.IsNullOrWhiteSpace(SearchText);
    public string TotalCount { get; init; } = "3";
    public string InstalledCount { get; init; } = "2";
    public string BuiltinCount { get; init; } = "1";
    public string MinKernelText { get; init; } = "最低内核版本：0.4.0";
    public string PlanText { get; init; } = "";
    public bool HasPlanText => !string.IsNullOrWhiteSpace(PlanText);
    public string EmptyTitle { get; init; } = "没有找到插件";
    public string EmptyHint { get; init; } = "调整筛选条件或搜索其他插件。";
    public string AvailabilityWarning { get; init; } = "";
    public bool HasAvailabilityWarning => !string.IsNullOrWhiteSpace(AvailabilityWarning);
    public bool HasWarnings { get; init; }
    public List<string> Warnings { get; init; } = [];
    public ObservableCollection<PluginsPageGroup> Groups { get; } = [];
    public ObservableCollection<PluginsPagePanel> Panels { get; } = [];
    public bool HasPanels => Panels.Count > 0;
    public PluginsPageDetail? Detail { get; set; }
    public bool CanInteract { get; init; } = true;
    public bool IsDetailOpen { get; init; }
    public bool IsEmpty => Groups.Count == 0;
    public bool IsFilteredEmpty => IsEmpty && HasSearch;
    public bool IsInitialLoading { get; init; }
    public bool IsListVisible => !IsInitialLoading;
    public bool IsListViewOpen { get; init; } = true;
    public bool IsRefreshing { get; init; }
    public bool IsScopeAll { get; init; } = true;
    public bool IsScopeBuiltin { get; init; }
    public bool IsScopeInstalled { get; init; }
    public bool ShowInstalledEmpty { get; init; }
    public bool ShowDisclaimer { get; init; } = true;
    public string MarketSearchText { get; set; } = "";
    public bool MarketHasFilter => !string.IsNullOrWhiteSpace(MarketSearchText);
    public string SelectedMarketSource { get; set; } = "official";
    public ObservableCollection<PluginsMarketSourceOption> MarketSourceOptions { get; } = [];
    public ObservableCollection<PluginsMarketGroup> MarketGroups { get; } = [];
    public string MarketStatusText { get; init; } = "TODO：插件市场尚未接入。";
    public string MarketTotalCount { get; init; } = "0";
    public string MarketOfficialCount { get; init; } = "0";
    public string MarketCommunityCount { get; init; } = "0";
    public string MarketEmptyTitle { get; init; } = "暂无市场内容";
    public string MarketEmptyHint { get; init; } = "从市场源安装插件后，会显示在这里。";
    public bool IsMarketOpen { get; init; }
    public bool IsMarketLoading { get; init; }
    public bool IsMarketEmpty { get; init; }
    public bool IsMarketSkeletonVisible { get; init; }
    public bool IsMarketContentVisible => !IsMarketLoading && !IsMarketEmpty;
    public bool IsMarketScopeAll { get; init; } = true;
    public bool IsMarketScopeOfficial { get; init; }
    public bool IsMarketScopeCommunity { get; init; }
}
