using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Views;

public partial class SavesPage : UserControl
{
    private readonly SavesPageViewModel _viewModel = new();

    public SavesPage()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _viewModel;
    }

    private SaveWorldItem? SelectedFrom(object? sender) =>
        (sender as Control)?.DataContext as SaveWorldItem ?? _viewModel.SelectedSave;

    private void Backup_Click(object? sender, RoutedEventArgs e)
    {
        var item = SelectedFrom(sender);
        if (item is null) return;
        // TODO(frontend): 备份世界经 Zygote 存档服务执行。
        Toast.Show($"TODO：备份世界 {item.Name} 尚未接入后端。");
    }

    private void Delete_Click(object? sender, RoutedEventArgs e)
    {
        var item = SelectedFrom(sender);
        if (item is null) return;
        // TODO(frontend): 删除世界经 Zygote 存档服务执行。
        AppServices.Instance.ReportError($"TODO：删除世界 {item.Name} 尚未接入后端。");
    }

    private void ExportShare_Click(object? sender, RoutedEventArgs e)
    {
        var item = SelectedFrom(sender);
        if (item is null) return;
        Toast.Show($"TODO：导出分享包 {item.Name} 尚未接入后端。");
    }

    private void ImportShare_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.ReportError("TODO：导入分享包尚未接入后端。");

    private void LaunchRow_Click(object? sender, RoutedEventArgs e)
    {
        var item = SelectedFrom(sender);
        if (item is null) return;
        _viewModel.SelectedSave = item;
        // TODO(frontend): 启动存档所属版本经 Zygote 启动服务执行。
        Toast.Show($"TODO：启动存档 {item.Name} 尚未接入后端。");
    }

    private void OpenFolder_Click(object? sender, RoutedEventArgs e)
    {
        var item = SelectedFrom(sender);
        if (item is null) return;
        ShellHelper.OpenDirectory(item.WorldPath);
    }

    private void OpenSavesDir_Click(object? sender, RoutedEventArgs e) => ShellHelper.OpenDirectory("saves");

    private void SaveRow_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control control && control.DataContext is SaveWorldItem item)
            _viewModel.SelectedSave = item;
    }
}
