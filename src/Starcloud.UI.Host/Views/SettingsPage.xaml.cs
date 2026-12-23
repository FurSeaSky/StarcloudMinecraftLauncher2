using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 设置读取/写入由 Zygote 设置服务经前端 IPC 提供，当前绑定本地 LauncherSettings 假数据。
public partial class SettingsPage : UserControl
{
    private readonly ListBox _categoryList;
    private readonly StackPanel _sections;
    private readonly Dictionary<string, StackPanel> _sectionPanels;
    private readonly LauncherSettings _settings = AppServices.Instance.Settings;
    private bool _loading;

    public SettingsPage()
    {
        AvaloniaXamlLoader.Load(this);
        _categoryList = this.FindControl<ListBox>("CategoryList")!;
        _sections = this.FindControl<StackPanel>("SettingsSections")!;
        _sectionPanels = new Dictionary<string, StackPanel>(StringComparer.OrdinalIgnoreCase)
        {
            ["General"] = this.FindControl<StackPanel>("SectionGeneral")!,
            ["Game"] = this.FindControl<StackPanel>("SectionGame")!,
            ["Java"] = this.FindControl<StackPanel>("SectionJava")!,
            ["Download"] = this.FindControl<StackPanel>("SectionDownload")!,
            ["Cross"] = this.FindControl<StackPanel>("SectionCross")!,
            ["Services"] = this.FindControl<StackPanel>("SectionServices")!,
        };
        var servicesHost = this.FindControl<ContentControl>("ServicesHost")!;
        servicesHost.Content = new ServicesPage();
        _sections.IsEnabled = true;
        Loaded += (_, _) => ApplySettings();
    }

    private void ApplySettings()
    {
        _loading = true;
        try
        {
            SelectTag(this.FindControl<ComboBox>("ThemeCombo")!, _settings.Theme);
            SelectTag(this.FindControl<ComboBox>("MotionCombo")!, string.IsNullOrEmpty(_settings.UiMotionLevel) ? "balanced" : _settings.UiMotionLevel);
            SelectTag(this.FindControl<ComboBox>("AnimationSpeedCombo")!, UiMotion.Speed.ToString());
            SelectTag(this.FindControl<ComboBox>("LanguageCombo")!, _settings.Language.Replace('_', '-'));
            SelectTag(this.FindControl<ComboBox>("BackgroundCombo")!, _settings.BackgroundMode);
            SelectTag(this.FindControl<ComboBox>("BackgroundFitCombo")!, _settings.BackgroundFit);
            UpdateBackgroundPanels();
            var blur = this.FindControl<Slider>("BlurSlider")!;
            var opacity = this.FindControl<Slider>("OpacitySlider")!;
            var mask = this.FindControl<Slider>("MaskSlider")!;
            var card = this.FindControl<Slider>("CardOpacitySlider")!;
            blur.Value = _settings.BackgroundBlurRadius;
            opacity.Value = _settings.BackgroundImageOpacity;
            mask.Value = _settings.BackgroundMaskOpacity ?? (_settings.BackgroundFollowTheme ? 0.45 : 0.25);
            card.Value = _settings.CardSurfaceOpacity ?? 1.0;
            this.FindControl<TextBlock>("BlurText")!.Text = $"{blur.Value:0} px";
            this.FindControl<TextBlock>("OpacityText")!.Text = $"{opacity.Value:0%}";
            this.FindControl<TextBlock>("CardOpacityText")!.Text = $"{card.Value:0%}";
            this.FindControl<CheckBox>("MaskFollowCheck")!.IsChecked = _settings.BackgroundFollowTheme;
            this.FindControl<TextBlock>("ImagePathText")!.Text = _settings.BackgroundImagePath ?? "（未选择）";
        }
        finally { _loading = false; }
    }

    private static void SelectTag(ComboBox box, string tag)
    {
        for (var i = 0; i < box.ItemCount; i++)
        {
            if (box.Items[i] is ComboBoxItem { Tag: string itemTag } && string.Equals(itemTag, tag, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                return;
            }
        }
        box.SelectedIndex = 0;
    }

    private static string? SelectedTag(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag as string;

    private void UpdateBackgroundPanels()
    {
        var isFile = _settings.BackgroundMode == "file";
        this.FindControl<StackPanel>("LocalImagePanel")!.IsVisible = isFile;
        this.FindControl<StackPanel>("FitPanel")!.IsVisible = isFile;
    }

    private void Category_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        var tag = (_categoryList.SelectedItem as ListBoxItem)?.Tag as string ?? "General";
        foreach (var (key, panel) in _sectionPanels) panel.IsVisible = string.Equals(key, tag, StringComparison.OrdinalIgnoreCase);
    }

    private void PickImage_Click(object? sender, RoutedEventArgs e)
    {
        // TODO(frontend): 文件选择对话框由 Zygote 前端服务提供；当前只切换假路径。
        _settings.BackgroundMode = "file";
        _settings.BackgroundImagePath = "/path/to/wallpaper.png";
        ApplySettings();
        AppServices.Instance.RaiseSettingsChanged();
        Toast.Show("TODO：选择壁纸文件尚未接入后端（已写入假路径）。");
    }

    private void ScanJava_Click(object? sender, RoutedEventArgs e)
    {
        // TODO(frontend): Java 扫描由 Zygote 运行时服务提供。
        var combo = this.FindControl<ComboBox>("JavaRuntimeCombo")!;
        combo.ItemsSource = new[] { "Java 21（假数据）", "Java 17（假数据）" };
        combo.IsVisible = true;
        this.FindControl<TextBlock>("JavaStatus")!.Text = "TODO：扫描本机 Java 尚未接入后端（假数据）。";
    }

    private void JavaRuntime_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
    }
}
