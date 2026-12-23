using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 运行状态、性能采样与进程结束由 Zygote 运行状态服务经前端 IPC 提供，当前为假数据。
public partial class RunningStatusPage : UserControl
{
    private sealed class RunningInstance
    {
        public string Name { get; init; } = "";
        public string Session { get; init; } = "";
    }

    private static readonly string[] FakeInstances = ["1.20.1（假数据）", "1.20.1-forge（假数据）"];

    private readonly Border _emptyCard;
    private readonly Border _heroCard;
    private readonly ComboBox _instanceCombo;
    private readonly TextBlock _uptimeText;
    private readonly TextBlock _sessionText;
    private readonly Border _killConfirmation;
    private readonly TextBlock _killPrompt;
    private readonly Grid _perfGrid;
    private readonly TextBlock _cpuValue;
    private readonly TextBlock _cpuSub;
    private readonly Polyline _cpuSpark;
    private readonly TextBlock _memoryValue;
    private readonly TextBlock _memorySub;
    private readonly Polyline _memorySpark;
    private readonly TextBlock _gpuValue;
    private readonly TextBlock _gpuSub;
    private readonly Polyline _gpuSpark;
    private readonly Grid _detailGrid;
    private readonly SelectableTextBlock _configText;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<Point> _cpuPoints = [];
    private readonly List<Point> _memoryPoints = [];
    private readonly List<Point> _gpuPoints = [];
    private int _tick;
    private bool _gpuEnabled = true;

    public RunningStatusPage()
    {
        AvaloniaXamlLoader.Load(this);
        _emptyCard = this.FindControl<Border>("EmptyCard")!;
        _heroCard = this.FindControl<Border>("HeroCard")!;
        _instanceCombo = this.FindControl<ComboBox>("InstanceCombo")!;
        _uptimeText = this.FindControl<TextBlock>("UptimeText")!;
        _sessionText = this.FindControl<TextBlock>("SessionText")!;
        _killConfirmation = this.FindControl<Border>("KillConfirmation")!;
        _killPrompt = this.FindControl<TextBlock>("KillPrompt")!;
        _perfGrid = this.FindControl<Grid>("PerfGrid")!;
        _cpuValue = this.FindControl<TextBlock>("CpuValue")!;
        _cpuSub = this.FindControl<TextBlock>("CpuSub")!;
        _cpuSpark = this.FindControl<Polyline>("CpuSpark")!;
        _memoryValue = this.FindControl<TextBlock>("MemoryValue")!;
        _memorySub = this.FindControl<TextBlock>("MemorySub")!;
        _memorySpark = this.FindControl<Polyline>("MemorySpark")!;
        _gpuValue = this.FindControl<TextBlock>("GpuValue")!;
        _gpuSub = this.FindControl<TextBlock>("GpuSub")!;
        _gpuSpark = this.FindControl<Polyline>("GpuSpark")!;
        _detailGrid = this.FindControl<Grid>("DetailGrid")!;
        _configText = this.FindControl<SelectableTextBlock>("ConfigText")!;
        var contentText = this.FindControl<TextBlock>("ContentText")!;
        var logText = this.FindControl<SelectableTextBlock>("LiveLogText")!;
        _instanceCombo.ItemsSource = FakeInstances;
        _instanceCombo.SelectedIndex = 0;
        ShowIdleFake();
        contentText.Text = "TODO：实时内容与日志由后端提供（假数据）。";
        logText.Text = "[假数据] 运行状态服务尚未接入。";
        _configText.Text = "TODO：启动配置与 JVM 参数由后端提供（假数据）。";
        _timer.Tick += (_, _) => SampleFakePerformance();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private void ShowIdleFake()
    {
        _emptyCard.IsVisible = true;
        _heroCard.IsVisible = false;
        _perfGrid.IsVisible = false;
        _detailGrid.IsVisible = false;
    }

    private void ShowRunningFake()
    {
        _emptyCard.IsVisible = false;
        _heroCard.IsVisible = true;
        _perfGrid.IsVisible = true;
        _detailGrid.IsVisible = true;
        _sessionText.Text = $"实例：{_instanceCombo.SelectedItem} · TODO：运行状态尚未接入后端（假数据）。";
        _uptimeText.Text = "00:00:03";
        SampleFakePerformance();
    }

    private void SampleFakePerformance()
    {
        if (!_heroCard.IsVisible) return;
        _tick++;
        _uptimeText.Text = TimeSpan.FromSeconds(_tick * 2).ToString(@"hh\:mm\:ss");
        var cpu = 20 + (_tick * 7) % 40;
        var memory = 1800 + (_tick * 37) % 600;
        var gpu = 15 + (_tick * 11) % 50;
        _cpuValue.Text = $"{cpu}%";
        _cpuSub.Text = "假数据采样";
        _memoryValue.Text = $"{memory} MB";
        _memorySub.Text = "假数据采样";
        _gpuValue.Text = _gpuEnabled ? $"{gpu}%" : "--";
        _gpuSub.Text = _gpuEnabled ? "假数据采样" : "未启用 GPU 采样";
        AppendPoint(_cpuPoints, cpu / 100.0);
        AppendPoint(_memoryPoints, memory / 4096.0);
        AppendPoint(_gpuPoints, gpu / 100.0);
        _cpuSpark.Points = BuildPoints(_cpuPoints, _cpuSpark.Bounds.Width, _cpuSpark.Bounds.Height);
        _memorySpark.Points = BuildPoints(_memoryPoints, _memorySpark.Bounds.Width, _memorySpark.Bounds.Height);
        _gpuSpark.Points = BuildPoints(_gpuPoints, _gpuSpark.Bounds.Width, _gpuSpark.Bounds.Height);
    }

    private void AppendPoint(List<Point> points, double normalized)
    {
        points.Add(new Point(points.Count, 1 - Math.Clamp(normalized, 0, 1)));
        if (points.Count > 60) points.RemoveAt(0);
    }

    private static List<Point> BuildPoints(List<Point> points, double width, double height)
    {
        if (points.Count == 0 || width <= 0 || height <= 0) return [];
        var step = width / Math.Max(1, points.Count - 1);
        return points.Select((p, i) => new Point(i * step, p.Y * height)).ToList();
    }

    private void Retry_Click(object? sender, RoutedEventArgs e)
    {
        _tick = 0;
        _cpuPoints.Clear();
        _memoryPoints.Clear();
        _gpuPoints.Clear();
        ShowRunningFake();
        Toast.Show("TODO：重新开始采样尚未接入后端（假数据）。");
    }

    private void SampleMenu_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：采样设置尚未接入后端（假数据）。");

    private void Interval_Click(object? sender, RoutedEventArgs e)
    {
        if (!int.TryParse((sender as MenuItem)?.Tag as string, out var ms)) return;
        _timer.Interval = TimeSpan.FromMilliseconds(ms);
        Toast.Show($"TODO：采样间隔 {ms}ms 仅作用于假数据。");
    }

    private void Gpu_Click(object? sender, RoutedEventArgs e)
    {
        _gpuEnabled = !_gpuEnabled;
        Toast.Show(_gpuEnabled ? "TODO：GPU 采样设置尚未持久化（假数据）。" : "GPU 采样已关闭（假数据）。");
    }

    private void Instance_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_heroCard.IsVisible) ShowRunningFake();
    }

    private void Kill_Click(object? sender, RoutedEventArgs e)
    {
        _killPrompt.Text = $"TODO：结束 {_instanceCombo.SelectedItem} 的进程尚未接入后端（假数据）。";
        _killConfirmation.IsVisible = true;
    }

    private void ConfirmKill_Click(object? sender, RoutedEventArgs e)
    {
        _killConfirmation.IsVisible = false;
        ShowIdleFake();
        Toast.Show("TODO：结束游戏进程尚未接入后端（假数据）。");
    }

    private void CancelKill_Click(object? sender, RoutedEventArgs e) => _killConfirmation.IsVisible = false;

    private void GoHome_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Home");

    private void OpenLogs_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Logs", "game");

    private void Spark_SizeChanged(object? sender, SizeChangedEventArgs e) => SampleFakePerformance();
}
