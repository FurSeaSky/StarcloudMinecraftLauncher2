using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 版本详情、设置覆盖、内容管理、备份与启动均由 Zygote 版本服务经前端 IPC 提供，当前为假数据。
public partial class VersionDetailPage : UserControl
{
    private sealed class BackupRow
    {
        public string Title { get; init; } = "";
        public string Subtitle { get; init; } = "";
    }

    private LocalVersionItem? _item;
    private bool _loading;

    private readonly TextBlock _versionTitle;
    private readonly Border _categoryBadge;
    private readonly Border _isolatedBadge;
    private readonly Border _runningBadge;
    private readonly Border _runningBanner;
    private readonly Button _changeIconButton;
    private readonly Button _launchButton;
    private readonly ListBox _navList;
    private readonly StackPanel _editor;
    private readonly StackPanel _secOverview;
    private readonly StackPanel _secContent;
    private readonly StackPanel _secSettings;
    private readonly StackPanel _secArgs;
    private readonly StackPanel _secBackup;
    private readonly TextBlock _gameRootText;
    private readonly TextBlock _lastPlayedText;
    private readonly TextBox _categoryInput;
    private readonly TextBox _noteInput;
    private readonly Button _verifyButton;
    private readonly Button _renameButton;
    private readonly Button _copyButton;
    private readonly Button _exportPackButton;
    private readonly Button _deleteButton;
    private readonly ListBox _versionFiles;
    private readonly ListBox _contentCategories;
    private readonly TextBlock _contentPath;
    private readonly TextBlock _contentHint;
    private readonly StackPanel _contentRows;
    private readonly TextBlock _conflictText;
    private readonly Border _settingsRunningBanner;
    private readonly RadioButtons _isolationInput;
    private readonly TextBlock _gameRootPreview;
    private readonly TextBox _gameDirectoryInput;
    private readonly TextBlock _gameDirectoryHint;
    private readonly RadioButtons _memoryModeInput;
    private readonly TextBlock _autoMemoryText;
    private readonly StackPanel _memoryManualPanel;
    private readonly Slider _maximumMemorySlider;
    private readonly TextBlock _maximumMemoryText;
    private readonly TextBlock _memoryAutoHint;
    private readonly Border _memoryAllocationBar;
    private readonly Border _memoryUsedBar;
    private readonly TextBlock _memoryUsageText;
    private readonly RadioButtons _javaModeInput;
    private readonly Grid _javaManualPanel;
    private readonly ComboBox _javaCandidates;
    private readonly TextBlock _javaHintText;
    private readonly RadioButtons _windowModeInput;
    private readonly TextBlock _windowHintText;
    private readonly StackPanel _windowManualPanel;
    private readonly NumberBox _widthInput;
    private readonly NumberBox _heightInput;
    private readonly RadioButtons _fullscreenInput;
    private readonly ComboBox _languageInput;
    private readonly TextBlock _languageHintText;
    private readonly TextBox _serverInput;
    private readonly StackPanel _environmentPanel;
    private readonly TextBlock _environmentWarning;
    private readonly TextBox _preCommandInput;
    private readonly TextBox _postCommandInput;
    private readonly TextBox _jvmArgumentsInput;
    private readonly TextBox _gameArgumentsInput;
    private readonly TextBox _backupNameInput;
    private readonly CheckBox _backupVersionCheck;
    private readonly CheckBox _backupModsCheck;
    private readonly CheckBox _backupConfigCheck;
    private readonly CheckBox _backupResourcePacksCheck;
    private readonly CheckBox _backupShaderPacksCheck;
    private readonly CheckBox _backupSavesCheck;
    private readonly TextBlock _backupStatus;
    private readonly StackPanel _backupRows;
    private readonly TextBlock _backupHint;
    private readonly TextBlock _statusText;

    public string CurrentVersionId => _item?.Id ?? "";
    public bool AutoSavePending { get; private set; }

    public VersionDetailPage()
    {
        AvaloniaXamlLoader.Load(this);
        _versionTitle = this.FindControl<TextBlock>("VersionTitle")!;
        _categoryBadge = this.FindControl<Border>("CategoryBadge")!;
        _isolatedBadge = this.FindControl<Border>("IsolatedBadge")!;
        _runningBadge = this.FindControl<Border>("RunningBadge")!;
        _runningBanner = this.FindControl<Border>("RunningBanner")!;
        _changeIconButton = this.FindControl<Button>("ChangeIconButton")!;
        _launchButton = this.FindControl<Button>("LaunchButton")!;
        _navList = this.FindControl<ListBox>("NavList")!;
        _editor = this.FindControl<StackPanel>("Editor")!;
        _secOverview = this.FindControl<StackPanel>("SecOverview")!;
        _secContent = this.FindControl<StackPanel>("SecContent")!;
        _secSettings = this.FindControl<StackPanel>("SecSettings")!;
        _secArgs = this.FindControl<StackPanel>("SecArgs")!;
        _secBackup = this.FindControl<StackPanel>("SecBackup")!;
        _gameRootText = this.FindControl<TextBlock>("GameRootText")!;
        _lastPlayedText = this.FindControl<TextBlock>("LastPlayedText")!;
        _categoryInput = this.FindControl<TextBox>("CategoryInput")!;
        _noteInput = this.FindControl<TextBox>("NoteInput")!;
        _verifyButton = this.FindControl<Button>("VerifyButton")!;
        _renameButton = this.FindControl<Button>("RenameButton")!;
        _copyButton = this.FindControl<Button>("CopyButton")!;
        _exportPackButton = this.FindControl<Button>("ExportPackButton")!;
        _deleteButton = this.FindControl<Button>("DeleteButton")!;
        _versionFiles = this.FindControl<ListBox>("VersionFiles")!;
        _contentCategories = this.FindControl<ListBox>("ContentCategories")!;
        _contentPath = this.FindControl<TextBlock>("ContentPath")!;
        _contentHint = this.FindControl<TextBlock>("ContentHint")!;
        _contentRows = this.FindControl<StackPanel>("ContentRows")!;
        _conflictText = this.FindControl<TextBlock>("ConflictText")!;
        _settingsRunningBanner = this.FindControl<Border>("SettingsRunningBanner")!;
        _isolationInput = this.FindControl<RadioButtons>("IsolationInput")!;
        _gameRootPreview = this.FindControl<TextBlock>("GameRootPreview")!;
        _gameDirectoryInput = this.FindControl<TextBox>("GameDirectoryInput")!;
        _gameDirectoryHint = this.FindControl<TextBlock>("GameDirectoryHint")!;
        _memoryModeInput = this.FindControl<RadioButtons>("MemoryModeInput")!;
        _autoMemoryText = this.FindControl<TextBlock>("AutoMemoryText")!;
        _memoryManualPanel = this.FindControl<StackPanel>("MemoryManualPanel")!;
        _maximumMemorySlider = this.FindControl<Slider>("MaximumMemorySlider")!;
        _maximumMemoryText = this.FindControl<TextBlock>("MaximumMemoryText")!;
        _memoryAutoHint = this.FindControl<TextBlock>("MemoryAutoHint")!;
        _memoryAllocationBar = this.FindControl<Border>("MemoryAllocationBar")!;
        _memoryUsedBar = this.FindControl<Border>("MemoryUsedBar")!;
        _memoryUsageText = this.FindControl<TextBlock>("MemoryUsageText")!;
        _javaModeInput = this.FindControl<RadioButtons>("JavaModeInput")!;
        _javaManualPanel = this.FindControl<Grid>("JavaManualPanel")!;
        _javaCandidates = this.FindControl<ComboBox>("JavaCandidates")!;
        _javaHintText = this.FindControl<TextBlock>("JavaHintText")!;
        _windowModeInput = this.FindControl<RadioButtons>("WindowModeInput")!;
        _windowHintText = this.FindControl<TextBlock>("WindowHintText")!;
        _windowManualPanel = this.FindControl<StackPanel>("WindowManualPanel")!;
        _widthInput = this.FindControl<NumberBox>("WidthInput")!;
        _heightInput = this.FindControl<NumberBox>("HeightInput")!;
        _fullscreenInput = this.FindControl<RadioButtons>("FullscreenInput")!;
        _languageInput = this.FindControl<ComboBox>("LanguageInput")!;
        _languageHintText = this.FindControl<TextBlock>("LanguageHintText")!;
        _serverInput = this.FindControl<TextBox>("ServerInput")!;
        _environmentPanel = this.FindControl<StackPanel>("EnvironmentPanel")!;
        _environmentWarning = this.FindControl<TextBlock>("EnvironmentWarning")!;
        _preCommandInput = this.FindControl<TextBox>("PreCommandInput")!;
        _postCommandInput = this.FindControl<TextBox>("PostCommandInput")!;
        _jvmArgumentsInput = this.FindControl<TextBox>("JvmArgumentsInput")!;
        _gameArgumentsInput = this.FindControl<TextBox>("GameArgumentsInput")!;
        _backupNameInput = this.FindControl<TextBox>("BackupNameInput")!;
        _backupVersionCheck = this.FindControl<CheckBox>("BackupVersionCheck")!;
        _backupModsCheck = this.FindControl<CheckBox>("BackupModsCheck")!;
        _backupConfigCheck = this.FindControl<CheckBox>("BackupConfigCheck")!;
        _backupResourcePacksCheck = this.FindControl<CheckBox>("BackupResourcePacksCheck")!;
        _backupShaderPacksCheck = this.FindControl<CheckBox>("BackupShaderPacksCheck")!;
        _backupSavesCheck = this.FindControl<CheckBox>("BackupSavesCheck")!;
        _backupStatus = this.FindControl<TextBlock>("BackupStatus")!;
        _backupRows = this.FindControl<StackPanel>("BackupRows")!;
        _backupHint = this.FindControl<TextBlock>("BackupHint")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;
        _languageInput.ItemsSource = new[] { "简体中文", "English", "日本語" };
        _languageInput.SelectedIndex = 0;
        _maximumMemorySlider.ValueChanged += (_, _) => UpdateMemoryTexts();
        _widthInput.Value = 854;
        _heightInput.Value = 480;
        _fullscreenInput.SelectedIndex = 0;
        UpdateModePanels();
        RefreshBackups();
    }

    public Task OpenAsync(LocalVersionItem item)
    {
        _item = item;
        _loading = true;
        _versionTitle.Text = item.Id;
        _categoryBadge.IsVisible = item.HasCategory;
        _categoryBadge.Child = new TextBlock { Text = item.Category, FontSize = 12 };
        _isolatedBadge.IsVisible = item.Isolated;
        _runningBadge.IsVisible = false;
        _runningBanner.IsVisible = false;
        _settingsRunningBanner.IsVisible = false;
        _gameRootText.Text = item.RootDirectory.Length > 0 ? item.RootDirectory : $"versions/{item.Id}（假数据）";
        _gameRootPreview.Text = $"当前目录：{_gameRootText.Text}";
        _lastPlayedText.Text = item.LastPlayedText;
        _categoryInput.Text = item.Category;
        _noteInput.Text = "";
        _editor.IsEnabled = true;
        _changeIconButton.IsEnabled = true;
        _launchButton.IsEnabled = true;
        _verifyButton.IsEnabled = true;
        _renameButton.IsEnabled = true;
        _copyButton.IsEnabled = true;
        _exportPackButton.IsEnabled = true;
        _deleteButton.IsEnabled = true;
        _versionFiles.ItemsSource = new[] { $"{item.Id}.json（假数据）", $"{item.Id}.jar（假数据）" };
        _gameDirectoryHint.Text = "TODO：自定义游戏目录由版本服务管理（假数据）。";
        _javaCandidates.ItemsSource = new[] { "Java 21（假数据）", "Java 17（假数据）" };
        _javaCandidates.SelectedIndex = -1;
        _javaHintText.Text = "TODO：Java 探测尚未接入后端（假数据）。";
        _windowHintText.Text = "TODO：窗口设置保存尚未接入后端（假数据）。";
        _languageHintText.Text = "TODO：游戏语言设置尚未接入后端（假数据）。";
        _statusText.Text = "TODO：版本设置尚未接入后端，当前为假数据。";
        SelectSection(0);
        _loading = false;
        return Task.CompletedTask;
    }

    public Task<bool> FlushAutoSaveAsync()
    {
        AutoSavePending = false;
        return Task.FromResult(true);
    }

    public void CancelAutoSave() => AutoSavePending = false;

    private void SelectSection(int index)
    {
        _secOverview.IsVisible = index == 0;
        _secContent.IsVisible = index == 1;
        _secSettings.IsVisible = index == 2;
        _secArgs.IsVisible = index == 3;
        _secBackup.IsVisible = index == 4;
    }

    private void UpdateMemoryTexts()
    {
        var value = (int)Math.Round(_maximumMemorySlider.Value);
        _maximumMemoryText.Text = $"{value} GB";
        _memoryAllocationBar.Width = 260.0 * value / Math.Max(1, _maximumMemorySlider.Maximum);
        _memoryUsedBar.Width = _memoryAllocationBar.Width * 0.4;
        _memoryUsageText.Text = $"TODO：内存占用由运行状态服务提供（假数据显示约 40%）。";
    }

    private void UpdateModePanels()
    {
        var manual = _memoryModeInput.SelectedIndex == 2;
        _memoryManualPanel.IsVisible = manual;
        _autoMemoryText.IsVisible = _memoryModeInput.SelectedIndex == 1;
        _autoMemoryText.Text = "自动配置：按系统内存推荐（假数据）。";
        _memoryAutoHint.Text = "TODO：自动内存由版本服务计算（假数据）。";
        _javaManualPanel.IsVisible = _javaModeInput.SelectedIndex == 2;
        _windowManualPanel.IsVisible = _windowModeInput.SelectedIndex == 2;
        UpdateMemoryTexts();
    }

    private void RefreshBackups()
    {
        _backupRows.Children.Clear();
        _backupRows.Children.Add(new TextBlock { Text = "更新模组前（假数据） · 2026-12-20 21:00", FontSize = 12 });
        _backupHint.Text = "TODO：备份历史由版本服务读取（假数据）。";
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Versions");

    private void Launch_Click(object? sender, RoutedEventArgs e)
    {
        if (_item is not null) AppServices.Instance.LaunchVersionAsync(_item);
    }

    private void ChangeIcon_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：更换版本图标尚未接入后端（假数据）。");

    private void Nav_SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        SelectSection(Math.Max(0, _navList.SelectedIndex));

    private void Category_SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        Toast.Show("TODO：切换内容分类尚未接入后端（假数据）。");

    private void Folder_Click(object? sender, RoutedEventArgs e)
    {
        var tag = (sender as Control)?.Tag as string ?? "version";
        var path = _item is null ? "" : tag switch
        {
            "saves" => $"saves（版本 {_item.Id}，假数据）",
            "mods" => $"mods（版本 {_item.Id}，假数据）",
            "screenshots" => $"screenshots（版本 {_item.Id}，假数据）",
            "backups" => $".minecraft/starcloud/backups（版本 {_item.Id}，假数据）",
            "content" => $"versions/{_item.Id}（假数据）",
            _ => $"versions/{_item.Id}（假数据）",
        };
        ShellHelper.OpenDirectory(path);
    }

    private void Verify_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：验证版本文件尚未接入后端（假数据）。");

    private void Rename_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：重命名版本尚未接入后端（假数据）。");

    private void Copy_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：复制版本尚未接入后端（假数据）。");

    private void ExportPack_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：导出整合包尚未接入后端（假数据）。");

    private void Delete_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：删除版本尚未接入后端（假数据）。");

    private void Download_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：下载内容尚未接入后端（假数据）。");

    private void CheckUpdates_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：检查本地模组更新尚未接入后端（假数据）。");

    private void Conflict_Click(object? sender, RoutedEventArgs e)
    {
        _conflictText.Text = "TODO：冲突扫描尚未接入后端（假数据：未发现冲突）。";
        Toast.Show(_conflictText.Text);
    }

    private void RefreshContent_Click(object? sender, RoutedEventArgs e)
    {
        _contentPath.Text = _item is null ? "" : $"versions/{_item.Id}（假数据）";
        _contentHint.Text = "TODO：本地内容列表尚未接入后端（假数据）。";
        _contentRows.Children.Clear();
        _contentRows.Children.Add(new TextBlock { Text = "示例模组.jar（假数据）", FontSize = 12 });
    }

    private void Mode_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        UpdateModePanels();
        AutoSavePending = true;
    }

    private void ResetMode_Click(object? sender, RoutedEventArgs e)
    {
        var tag = (sender as Control)?.Tag as string;
        switch (tag)
        {
            case "isolation": _isolationInput.SelectedIndex = 0; break;
            case "memory":
                _memoryModeInput.SelectedIndex = 0;
                _memoryManualPanel.IsVisible = false;
                _autoMemoryText.IsVisible = false;
                break;
            case "java": _javaModeInput.SelectedIndex = 0; _javaManualPanel.IsVisible = false; break;
            case "window": _windowModeInput.SelectedIndex = 0; _windowManualPanel.IsVisible = false; break;
            case "language": _languageInput.SelectedIndex = 0; break;
        }
        Toast.Show("TODO：恢复跟随全局设置尚未持久化（假数据）。");
    }

    private void GameDirectoryBrowse_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：选择自定义游戏目录尚未接入后端。");

    private void GameDirectoryClear_Click(object? sender, RoutedEventArgs e)
    {
        _gameDirectoryInput.Text = "";
        _gameDirectoryHint.Text = "已清除自定义游戏目录（假数据，尚未持久化）。";
    }

    private void JavaBrowse_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：选择 Java 可执行文件尚未接入后端。");

    private void JavaCandidates_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        _javaHintText.Text = $"TODO：已选择 {_javaCandidates.SelectedItem ?? "（自动匹配）"}（假数据）。";
    }

    private void Language_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        _languageHintText.Text = $"TODO：游戏语言 {_languageInput.SelectedItem} 尚未持久化（假数据）。";
    }

    private void EnvironmentAdd_Click(object? sender, RoutedEventArgs e)
    {
        _environmentPanel.Children.Add(new TextBox { Watermark = "KEY=VALUE（假数据）" });
        _environmentWarning.IsVisible = true;
        _environmentWarning.Text = "TODO：环境变量尚未接入后端（假数据）。";
    }

    private void CreateBackup_Click(object? sender, RoutedEventArgs e)
    {
        _backupStatus.Text = "TODO：创建备份尚未接入后端（假数据）。";
        _backupRows.Children.Insert(0, new TextBlock
        {
            Text = $"{_backupNameInput.Text ?? "未命名"}（假数据） · {DateTime.Now:yyyy-MM-dd HH:mm}",
            FontSize = 12,
        });
        Toast.Show(_backupStatus.Text);
    }

    private void RefreshBackups_Click(object? sender, RoutedEventArgs e)
    {
        RefreshBackups();
        Toast.Show("TODO：刷新备份历史尚未接入后端（假数据）。");
    }
}
