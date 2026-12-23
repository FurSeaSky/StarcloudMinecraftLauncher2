using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 插件贡献页由 Zygote 插件服务提供视图；当前只渲染占位说明。
public partial class PluginNavPage : UserControl
{
    private readonly TextBlock _titleText;
    private readonly TextBlock _subtitleText;
    private readonly ContentControl _bodyHost;

    public PluginNavPage(string title, string subtitle)
    {
        AvaloniaXamlLoader.Load(this);
        _titleText = this.FindControl<TextBlock>("TitleText")!;
        _subtitleText = this.FindControl<TextBlock>("SubtitleText")!;
        _bodyHost = this.FindControl<ContentControl>("BodyHost")!;
        _titleText.Text = title;
        _subtitleText.Text = subtitle;
        _bodyHost.Content = new TextBlock
        {
            Text = "TODO：插件页面内容尚未接入后端（插件视图未注册）。",
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
        };
    }
}
