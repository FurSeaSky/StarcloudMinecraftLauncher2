using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Starcloud.UI.Host.Services;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 日志源改由 Zygote 日志服务经前端 IPC 提供；当前为假日志数据。
public partial class LogsPage : UserControl
{
    private static readonly string[] FakeLauncherLog =
    [
        "[2026-12-23 20:00:00] [INFO] 启动器启动（假数据）",
        "[2026-12-23 20:00:01] [INFO] 内核监督进程已就绪",
        "[2026-12-23 20:00:02] [WARN] Zygote 尚未接入，页面数据为本地假数据",
        "[2026-12-23 20:00:03] [INFO] 前端 UI 插件宿主已启动",
    ];

    private static readonly string[] FakeGameLog =
    [
        "[20:01:00] [main/INFO] Minecraft 1.20.1 启动（假数据）",
        "[20:01:02] [Render thread/INFO] OpenGL 渲染初始化完成",
        "[20:01:05] [Server thread/INFO] 正在生成世界",
    ];

    private readonly RadioButton _launcherSource;
    private readonly RadioButton _gameSource;
    private readonly ComboBox _gameLogCombo;
    private readonly TextBlock _logText;
    private readonly TextBlock _logStatus;
    private const string LauncherFile = "launcher-2026-12-23.log";

    public bool OpenGameSourceOnNextLoad { get; set; }

    public LogsPage()
    {
        AvaloniaXamlLoader.Load(this);
        _launcherSource = this.FindControl<RadioButton>("LauncherSource")!;
        _gameSource = this.FindControl<RadioButton>("GameSource")!;
        _gameLogCombo = this.FindControl<ComboBox>("GameLogCombo")!;
        _logText = this.FindControl<SelectableTextBlock>("LogText")!;
        _logStatus = this.FindControl<TextBlock>("LogStatus")!;
        _gameLogCombo.ItemsSource = new[] { "2026-12-23-1.log", "2026-12-22-1.log" };
        _gameLogCombo.SelectedIndex = 0;
        Loaded += (_, _) =>
        {
            if (OpenGameSourceOnNextLoad)
            {
                OpenGameSourceOnNextLoad = false;
                _gameSource.IsChecked = true;
            }
            Reload();
        };
    }

    private bool IsGame => _gameSource.IsChecked == true;

    private void Reload()
    {
        _gameLogCombo.IsVisible = IsGame;
        var lines = IsGame ? FakeGameLog : FakeLauncherLog;
        var formatted = lines.Select(FormatLine).ToList();
        _logText.Inlines?.Clear();
        _logText.Inlines?.Add(new Avalonia.Controls.Documents.Run(string.Join(Environment.NewLine, formatted))
        {
            Foreground = Brushes.Gray,
        });
        _logStatus.Text = IsGame
            ? $"{_gameLogCombo.SelectedItem ?? "game.log"} · 最近 {lines.Length} 行（假数据，TODO：读取真实日志）"
            : $"{LauncherFile} · 最近 {lines.Length} 行（假数据，TODO：读取真实日志）";
    }

    private static string FormatLine(string line) => line;

    private void Source_Click(object? sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        Reload();
    }

    private void GameLog_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (IsGame) Reload();
    }

    private void OpenDirectory_Click(object? sender, RoutedEventArgs e) => ShellHelper.OpenDirectory("logs");
}
