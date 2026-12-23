using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Views.Controls;

public partial class LocalVersionRow : UserControl
{
    public static readonly StyledProperty<bool> DetailedProperty = AvaloniaProperty.Register<LocalVersionRow, bool>(nameof(Detailed));
    public bool Detailed { get => GetValue(DetailedProperty); set => SetValue(DetailedProperty, value); }

    public static readonly StyledProperty<bool> ShowHoverGlowProperty =
        AvaloniaProperty.Register<LocalVersionRow, bool>(nameof(ShowHoverGlow), true);
    public bool ShowHoverGlow { get => GetValue(ShowHoverGlowProperty); set => SetValue(ShowHoverGlowProperty, value); }

    private readonly Border _rowContent;
    private readonly Grid _rowGrid;
    private readonly StackPanel _badges;
    private readonly HoverSurface _glow;

    public LocalVersionRow()
    {
        AvaloniaXamlLoader.Load(this);
        _rowContent = this.FindControl<Border>("RowContent")!;
        _rowGrid = this.FindControl<Grid>("RowGrid")!;
        _badges = this.FindControl<StackPanel>("Badges")!;
        _glow = this.FindControl<HoverSurface>("VersionRowGlow")!;
        _glow.IsVisible = ShowHoverGlow;
        if (ContextMenu is { } menu)
            menu.Closed += (_, _) =>
            {
                menu.PlacementTarget = null;
                menu.Placement = PlacementMode.Pointer;
            };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShowHoverGlowProperty && _glow is not null) _glow.IsVisible = ShowHoverGlow;
        if (change.Property == DetailedProperty)
        {
            if (_rowContent is not null) _rowContent.Padding = new Thickness(Detailed ? 12 : 10, 8);
            InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // 先为右侧固定列留宽，长分类 chip 只能被裁切，不能挤掉名称列。
        var naturalSize = new Size(double.PositiveInfinity, double.PositiveInfinity);
        _badges.Measure(naturalSize);
        var reservedWidth = _rowContent.Padding.Left + _rowContent.Padding.Right + 32 + 12 + 12;
        foreach (var control in _rowGrid.Children)
        {
            if (Grid.GetColumn(control) < 5) continue;
            control.Measure(naturalSize);
            reservedWidth += control.DesiredSize.Width;
        }
        var remainingWidth = Math.Max(0, availableSize.Width - reservedWidth);
        var nameWidth = Math.Min(Detailed ? 300 : 260,
            Math.Max(Math.Min(80, remainingWidth), remainingWidth - _badges.DesiredSize.Width));
        var length = new GridLength(nameWidth);
        if (_rowGrid.ColumnDefinitions[2].Width != length)
            _rowGrid.ColumnDefinitions[2].Width = length;
        return base.MeasureOverride(availableSize);
    }

    private void Launch_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LocalVersionItem item) AppServices.Instance.LaunchVersionAsync(item);
    }

    private void Detail_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LocalVersionItem item) AppServices.Instance.RequestNavigation("version-detail", item.Id);
    }

    private void More_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control button && ContextMenu is { } menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.BottomEdgeAlignedRight;
            menu.Open(this);
        }
        e.Handled = true;
    }

    private void Delete_Click(object? sender, RoutedEventArgs e)
    {
        // TODO(frontend): 真实删除需经 Zygote 版本服务执行。
        if (DataContext is LocalVersionItem item) AppServices.Instance.ReportError($"TODO：删除版本 {item.Id} 尚未接入后端。");
        e.Handled = true;
    }

    private void Pin_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LocalVersionItem item) item.Pinned = !item.Pinned;
    }

    private void Favorite_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is LocalVersionItem item) item.Favorite = !item.Favorite;
    }

    private void OpenFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not LocalVersionItem item) return;
        var kind = (sender as MenuItem)?.Tag as string;
        var gameRoot = item.Isolated ? item.VersionDirectory : item.RootDirectory;
        var path = kind == "saves" ? Path.Combine(gameRoot, "saves")
            : kind == "mods" ? Path.Combine(gameRoot, "mods") : item.VersionDirectory;
        ShellHelper.OpenDirectory(path);
    }

    private void Copy_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not LocalVersionItem item) return;
        _ = PromptVersionOperationAsync(item, copy: true);
    }

    private void Rename_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not LocalVersionItem item) return;
        _ = PromptVersionOperationAsync(item, copy: false);
    }

    private async Task PromptVersionOperationAsync(LocalVersionItem item, bool copy)
    {
        // TODO(frontend): 复制/重命名需要 Zygote 版本服务提供；这里只校验输入并提示。
        var dialog = new Views.Dialogs.ThemedDialog
        {
            Title = copy ? "复制版本" : "重命名版本",
            PrimaryButtonText = copy ? "确认复制" : "确认重命名",
            CloseButtonText = "取消",
            DefaultButton = Views.Dialogs.DialogButton.Primary,
        };
        var input = new TextBox { Text = item.Id };
        dialog.Content = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(24, 14, 24, 10),
            Width = 360,
            Children =
            {
                new TextBlock { Text = "新版本名", FontSize = 12 },
                input,
                new TextBlock { Text = $@"确认后写入：{Path.Combine(item.RootDirectory, "versions", item.Id)}", FontSize = 11 },
            },
        };
        var result = await dialog.ShowAsync(TopLevel.GetTopLevel(this) as Window);
        if (result != Views.Dialogs.DialogResult.Primary) return;
        var name = (input.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name)) { AppServices.Instance.ReportError("请输入版本名。"); return; }
        if (string.Equals(name, item.Id, StringComparison.OrdinalIgnoreCase))
        {
            AppServices.Instance.ReportError("请输入不同的新版本名（不支持仅修改大小写）。");
            return;
        }
        AppServices.Instance.ReportError($"TODO：{(copy ? "复制" : "重命名")}版本 {item.Id} → {name} 尚未接入后端。");
    }
}
