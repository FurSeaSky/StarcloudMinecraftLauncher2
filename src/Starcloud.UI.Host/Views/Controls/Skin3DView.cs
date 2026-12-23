using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Starcloud.UI.Host.Views.Controls;

// TODO(frontend): 真实 Minecraft 皮肤 3D 渲染由 Zygote 账户服务提供模型与材质，当前仅占位展示。
public sealed class Skin3DView : Border
{
    public Skin3DView()
    {
        CornerRadius = new CornerRadius(10);
        Background = new SolidColorBrush(Color.Parse("#14000000"));
        ClipToBounds = true;
        Child = new TextBlock
        {
            Text = "TODO：3D 皮肤预览尚未接入后端（假数据）",
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.6,
        };
    }
}
