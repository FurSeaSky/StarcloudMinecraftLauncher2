using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Starcloud.UI.Host.Shell;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 实验室工具的数据与执行由 Zygote 实验服务经前端 IPC 提供，当前各工具使用假数据。
public partial class LabPage : UserControl
{
    private readonly Grid _labRoot;
    private readonly ListBox _toolList;
    private readonly ContentControl _toolHost;
    private readonly Dictionary<string, UserControl> _tools = new(StringComparer.OrdinalIgnoreCase);
    private Control? _current;
    private bool _ready;

    public LabPage()
    {
        AvaloniaXamlLoader.Load(this);
        _labRoot = this.FindControl<Grid>("LabRoot")!;
        _toolList = this.FindControl<ListBox>("ToolList")!;
        _toolHost = this.FindControl<ContentControl>("ToolHost")!;
        Loaded += (_, _) =>
        {
            if (_ready) return;
            _ready = true;
            ShowSelectedTool();
        };
    }

    private void Tool_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        ShowSelectedTool();
    }

    private async void ShowSelectedTool()
    {
        if ((_toolList.SelectedItem as ListBoxItem)?.Tag is not string tag) return;
        if (!_tools.TryGetValue(tag, out var tool))
        {
            tool = CreateTool(tag);
            if (tool is null) return;
            _tools[tag] = tool;
        }

        tool.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        _toolHost.Content = tool;
        await SectionTransition.PlayAsync(_current as Control, _toolHost, true);
        _current = _toolHost;
    }

    private UserControl? CreateTool(string tag)
    {
        switch (tag)
        {
            case "projection":
                var projection = new LabProjectionTool();
                projection.SpaceLayoutChanged += ApplyProjectionLayout;
                return projection;
            case "projection-community": return new LabProjectionCommunityTool();
            case "text": return new LabTextTool();
            case "command": return new LabCommandTool();
            case "seedmap": return new SeedMapPage();
            default: return null;
        }
    }

    private void ApplyProjectionLayout(bool workshop)
    {
        _labRoot.MaxWidth = workshop ? double.PositiveInfinity : 1280;
        _labRoot.Margin = workshop ? new Avalonia.Thickness(0) : new Avalonia.Thickness(24);
    }
}
