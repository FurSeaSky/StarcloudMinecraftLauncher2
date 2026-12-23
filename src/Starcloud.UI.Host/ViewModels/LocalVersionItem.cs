using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.ViewModels;

// TODO(frontend): 版本元数据与图标由 Zygote 版本服务提供，当前为假数据。
public partial class LocalVersionItem : ObservableObject
{
    [ObservableProperty] private string _id = "";
    [ObservableProperty] private string _kindText = "原版";
    [ObservableProperty] private string _category = "";
    [ObservableProperty] private bool _isolated;
    [ObservableProperty] private string _lastPlayedText = "从未";
    [ObservableProperty] private string _sizeText = "0 MB";
    [ObservableProperty] private bool _pinned;
    [ObservableProperty] private bool _favorite;
    [ObservableProperty] private IImage? _icon;

    public bool HasCategory => !string.IsNullOrWhiteSpace(Category);
    public bool HasIcon => Icon is not null;
    public string PinLabel => Pinned ? "取消置顶" : "置顶";
    public string FavoriteLabel => Favorite ? "取消收藏" : "收藏";
    public string RootDirectory { get; set; } = "";
    public string VersionDirectory { get; set; } = "";

    partial void OnCategoryChanged(string value) => OnPropertyChanged(nameof(HasCategory));
    partial void OnIconChanged(IImage? value) => OnPropertyChanged(nameof(HasIcon));
    partial void OnPinnedChanged(bool value) => OnPropertyChanged(nameof(PinLabel));
    partial void OnFavoriteChanged(bool value) => OnPropertyChanged(nameof(FavoriteLabel));
}
