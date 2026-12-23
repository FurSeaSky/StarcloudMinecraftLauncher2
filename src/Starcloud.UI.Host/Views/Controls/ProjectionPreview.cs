using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Starcloud.UI.Host.Views.Controls;

// TODO(frontend): 投影体素预览由 Zygote 投影服务解析 .litematic/.nbt/.schem 后提供，当前仅占位展示。
public sealed class ProjectionPreview : Border
{
    public ProjectionPreview()
    {
        CornerRadius = new CornerRadius(10);
        Background = new SolidColorBrush(Color.Parse("#0B1220"));
        ClipToBounds = true;
        Child = new TextBlock
        {
            Text = "TODO：3D 投影预览尚未接入后端（假数据）",
            Foreground = Brushes.White,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }
}
