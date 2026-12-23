using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.ViewModels;

// TODO(frontend): 真实搜索结果由 Zygote 下载服务经前端 IPC 提供；当前全部为假数据。
public sealed class LoaderViewFactory
{
    public static IImage? LoadIcon(string kind)
    {
        _ = kind;
        return null;
    }
}

public sealed class LoaderBuildRow : ObservableObject
{
    private bool _selected;
    public LoaderBuildRow(string kind, string version, string sub, bool selected = false)
    {
        Kind = kind;
        Version = version;
        Sub = sub;
        _selected = selected;
    }

    public string Kind { get; }
    public string Version { get; }
    public string Sub { get; }
    public IImage? Icon => LoaderViewFactory.LoadIcon(Kind);
    public bool Selected { get => _selected; set => SetProperty(ref _selected, value); }
}

public sealed class DownloadEntry : ObservableObject
{
    private string _description;
    private IImage? _icon;
    private bool _selected;

    public DownloadEntry(string id, string title, string description, string url, bool isVanilla, IImage? icon)
    {
        Id = id;
        Title = title;
        _description = description;
        Url = url;
        IsVanilla = isVanilla;
        _icon = icon;
    }

    public string Id { get; }
    public string Title { get; }
    public string Description { get => _description; set => SetProperty(ref _description, value); }
    public string Url { get; }
    public bool IsVanilla { get; }
    public IImage? Icon { get => _icon; set => SetProperty(ref _icon, value); }
    public bool Selected { get => _selected; set => SetProperty(ref _selected, value); }
    public string Badge { get; init; } = "";
    public string Metadata { get; init; } = "";
    public string ActionLabel => IsVanilla ? "安装" : "查看可安装版本";
}

public sealed class DownloadBrowserViewModel : ObservableObject
{
    private string _query = "";
    private string _status = "";
    private string _gameVersion = "";
    private int _filterIndex;
    private int _loaderIndex;
    private int _sortIndex;
    private int _communityCategoryIndex;
    private int _sourceIndex;
    private bool _loading;
    private bool _hasMore;
    private string _category = "vanilla";

    public DownloadBrowserViewModel()
    {
        CommunityCategories.Add("全部");
        CommunityCategories.Add("科技");
        CommunityCategories.Add("冒险");
    }

    public ObservableCollection<DownloadEntry> Entries { get; } = [];
    public ObservableCollection<string> CommunityCategories { get; } = [];

    public string Query { get => _query; set { if (SetProperty(ref _query, value) && IsVanilla) ApplyVanillaFilter(); } }
    public int FilterIndex { get => _filterIndex; set { if (SetProperty(ref _filterIndex, value)) ApplyVanillaFilter(); } }
    public int LoaderIndex { get => _loaderIndex; set => SetProperty(ref _loaderIndex, value); }
    public int SortIndex { get => _sortIndex; set => SetProperty(ref _sortIndex, value); }
    public int CommunityCategoryIndex { get => _communityCategoryIndex; set => SetProperty(ref _communityCategoryIndex, value); }
    public int SourceIndex { get => _sourceIndex; set { if (SetProperty(ref _sourceIndex, value)) OnPropertyChanged(nameof(CommunityCategoryEnabled)); } }
    public bool CommunityCategoryEnabled => SourceIndex != 1;
    public string GameVersion { get => _gameVersion; set => SetProperty(ref _gameVersion, value); }
    public bool IsVanilla => _category == "vanilla";
    public bool IsCommunity => !IsVanilla;
    public bool IsMod => _category == "mod";
    public bool IsLoading { get => _loading; private set { if (SetProperty(ref _loading, value)) { OnPropertyChanged(nameof(IsEmpty)); OnPropertyChanged(nameof(EmptyMessage)); } } }
    public bool IsEmpty => !IsLoading && Entries.Count == 0;
    public string EmptyMessage => string.IsNullOrWhiteSpace(Status) ? "没有匹配的内容" : Status;
    public string Status { get => _status; private set { if (SetProperty(ref _status, value)) OnPropertyChanged(nameof(EmptyMessage)); } }
    public bool HasMore { get => _hasMore; private set => SetProperty(ref _hasMore, value); }

    // TODO(frontend): 最新版本号来自 Zygote 版本清单服务，当前为假数据。
    public string LatestRelease => "1.21.4";
    public string LatestSnapshot => "25w03a";
    public bool HasLatestRelease => !string.IsNullOrWhiteSpace(LatestRelease);
    public bool HasLatestSnapshot => !string.IsNullOrWhiteSpace(LatestSnapshot);
    public string LatestReleaseDate => "2026-12-10";
    public string LatestSnapshotDate => "2026-12-18";
    public IImage? ReleaseIcon => null;
    public IImage? SnapshotIcon => null;
    public string TranslatedHint => "";
    public bool HasTranslatedHint => !string.IsNullOrWhiteSpace(TranslatedHint);

    public Task ChangeCategoryAsync(string category)
    {
        _category = category;
        OnPropertyChanged(nameof(IsVanilla));
        OnPropertyChanged(nameof(IsCommunity));
        OnPropertyChanged(nameof(IsMod));
        return LoadAsync(false);
    }

    public Task LoadAsync(bool refresh)
    {
        _ = refresh;
        if (IsVanilla) ApplyVanillaFilter();
        else ApplyCommunityFilter();
        return Task.CompletedTask;
    }

    public Task LoadMoreAsync() => IsCommunity && HasMore && !IsLoading ? Task.CompletedTask : Task.CompletedTask;

    private void ApplyVanillaFilter()
    {
        Entries.Clear();
        var all = new (string Id, string Title, string Description, string Badge)[]
        {
            ("1.21.4", "Minecraft 1.21.4", "正式版 · 2026-12-10", "正式版"),
            ("1.21.1", "Minecraft 1.21.1", "正式版 · 2024-08-08", "正式版"),
            ("1.20.1", "Minecraft 1.20.1", "正式版 · 2023-06-12", "正式版"),
            ("25w03a", "Minecraft 25w03a", "快照版 · 2026-12-18", "快照"),
        };
        foreach (var item in all)
        {
            if (!string.IsNullOrWhiteSpace(Query) && !item.Title.Contains(Query, StringComparison.OrdinalIgnoreCase)
                && !item.Id.Contains(Query, StringComparison.OrdinalIgnoreCase)) continue;
            Entries.Add(new DownloadEntry(item.Id, item.Title, item.Description, "", true, null) { Badge = item.Badge });
        }
        HasMore = false;
        Status = Entries.Count == 0 ? "没有匹配的版本" : "";
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyMessage));
    }

    private void ApplyCommunityFilter()
    {
        Entries.Clear();
        // TODO(frontend): 社区资源搜索接入 Zygote 下载服务，这里仅提供假数据。
        if (IsMod || string.Equals(Query, "sodium", StringComparison.OrdinalIgnoreCase))
        {
            Entries.Add(new DownloadEntry("sodium", "Sodium", "高性能渲染优化模组（假数据）", "https://modrinth.com/mod/sodium", false, null)
            {
                Badge = "1.21.4",
                Metadata = "Fabric · 12,345 下载 · CaffeineMC · 更新 2026-12-01",
            });
            Entries.Add(new DownloadEntry("iris", "Iris Shaders", "光影加载器（假数据）", "https://modrinth.com/mod/iris", false, null)
            {
                Badge = "1.21.4",
                Metadata = "Fabric / NeoForge · 8,765 下载 · IrisShaders · 更新 2026-11-20",
            });
        }
        HasMore = false;
        Status = Entries.Count == 0 ? "没有匹配的内容" : "";
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyMessage));
    }
}
