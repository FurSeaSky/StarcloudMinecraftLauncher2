using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Views;

public partial class VersionsPage : UserControl
{
    private readonly VersionsPageViewModel _viewModel = new();
    private readonly ListBox _directoryList;
    private readonly StellariaList _versionList;

    public VersionsPage()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _viewModel;
        _directoryList = this.FindControl<ListBox>("DirectoryList")!;
        _versionList = this.FindControl<StellariaList>("VersionList")!;
        _directoryList.ItemsSource = _viewModel.Directories;
        _directoryList.SelectedItem = _viewModel.SelectedDirectory;
        _versionList.SelectionChanged += (_, _) => _viewModel.VersionsSelection = _versionList.SelectedItem as LocalVersionItem;
        _versionList.Tapped += Version_Tapped;
    }

    private void Directory_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        _viewModel.SelectedDirectory = _directoryList.SelectedItem as VersionDirectoryItem;
    }

    private void AddDirectory_Click(object? sender, RoutedEventArgs e)
    {
        // TODO(frontend): 目录选择对话框与 .minecraft 校验由 Zygote 版本服务提供。
        _viewModel.Directories.Add(new VersionDirectoryItem { Name = $"新目录 {_viewModel.Directories.Count}", Path = $"$HOME/.minecraft-{_viewModel.Directories.Count}" });
        Toast.Show("TODO：添加 .minecraft 文件夹尚未接入后端（已追加假目录）。");
    }

    private void ImportPack_Click(object? sender, RoutedEventArgs e) =>
        AppServices.Instance.ReportError("TODO：导入整合包尚未接入后端。");

    private void RenameDirectory_Click(object? sender, RoutedEventArgs e)
    {
        Toast.Show("TODO：重命名目录尚未接入后端。");
    }

    private void RemoveDirectory_Click(object? sender, RoutedEventArgs e)
    {
        if (_directoryList.SelectedItem is not VersionDirectoryItem item || _viewModel.Directories.Count <= 1)
        {
            AppServices.Instance.ReportError("至少保留一个游戏目录。");
            return;
        }
        // TODO(frontend): 移除目录由 Zygote 版本服务偏好持久化。
        _viewModel.Directories.Remove(item);
        _viewModel.SelectedDirectory = _viewModel.Directories.FirstOrDefault();
        _directoryList.SelectedItem = _viewModel.SelectedDirectory;
        Toast.Show($"TODO：已从界面移除目录 {item.Name} 尚未接入后端。");
    }

    private void Download_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Download");

    private void Version_Tapped(object? sender, TappedEventArgs e)
    {
        if (_versionList.SelectedItem is not LocalVersionItem item) return;
        AppServices.Instance.RequestNavigation("version-detail", item.Id);
        e.Handled = true;
    }
}
