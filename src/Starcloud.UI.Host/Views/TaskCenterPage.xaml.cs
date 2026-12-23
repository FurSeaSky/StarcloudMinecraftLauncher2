using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 任务中心由 Zygote 任务服务经前端 IPC 提供，当前为假任务列表。
public partial class TaskCenterPage : UserControl
{
    private readonly TextBlock _progressValue;
    private readonly TextBlock _speedValue;
    private readonly TextBlock _remainingValue;
    private readonly TextBlock _taskCountText;
    private readonly StackPanel _taskRows;
    private readonly Border _emptyOverlay;

    public TaskCenterPage()
    {
        AvaloniaXamlLoader.Load(this);
        _progressValue = this.FindControl<TextBlock>("ProgressValue")!;
        _speedValue = this.FindControl<TextBlock>("SpeedValue")!;
        _remainingValue = this.FindControl<TextBlock>("RemainingValue")!;
        _taskCountText = this.FindControl<TextBlock>("TaskCountText")!;
        _taskRows = this.FindControl<StackPanel>("TaskRows")!;
        _emptyOverlay = this.FindControl<Border>("EmptyOverlay")!;
        RenderFakeTasks();
    }

    private void RenderFakeTasks()
    {
        _progressValue.Text = "42%";
        _speedValue.Text = "0 B/s";
        _remainingValue.Text = "1";
        _taskCountText.Text = "1 条记录（假数据）";
        _emptyOverlay.IsVisible = false;
        _taskRows.Children.Add(new Border
        {
            Padding = new Avalonia.Thickness(16),
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "下载 1.21.4（假数据）", FontSize = 15, FontWeight = Avalonia.Media.FontWeight.SemiBold },
                    new TextBlock { Text = "TODO：任务进度由 Zygote 任务服务提供。", FontSize = 12 },
                },
            },
        });
    }
}
