using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 服务提供者列表与切换走前端 IPC，当前使用 ServicesPageModel 假数据。
public partial class ServicesPage : UserControl
{
    private readonly ServicesPageModel _model = new();

    public ServicesPage()
    {
        AvaloniaXamlLoader.Load(this);
        _model.Reload();
        DataContext = _model;
    }
}
