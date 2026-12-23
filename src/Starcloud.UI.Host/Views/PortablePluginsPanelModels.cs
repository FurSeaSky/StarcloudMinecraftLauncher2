using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 跨端插件的安装与执行由 Zygote 插件服务提供，当前为假数据。
public sealed class PortableWidgetRow : ObservableObject
{
    private bool _value;
    public string Text { get; init; } = "";
    public bool IsText { get; init; }
    public bool IsButton { get; init; }
    public bool IsLink { get; init; }
    public bool IsSwitch { get; init; }
    public bool Enabled { get; init; } = true;
    public string Hint { get; init; } = "";
    public bool HasHint => !string.IsNullOrWhiteSpace(Hint);
    public bool Value { get => _value; set => SetProperty(ref _value, value); }
}

public sealed class PortableEntryRow
{
    public string Title { get; init; } = "";
    public ObservableCollection<PortableWidgetRow> Widgets { get; } = [];
}

public sealed partial class PortablePluginRow : ObservableObject
{
    private bool _enabled = true;
    public string Title { get; init; } = "";
    public string CompatibilityText { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public bool Enabled { get => _enabled; set => SetProperty(ref _enabled, value); }
    public string PermissionText { get; init; } = "";
    public string ErrorText { get; init; } = "";
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);
    public string WarningText { get; init; } = "";
    public bool HasWarning => !string.IsNullOrWhiteSpace(WarningText);
    public ObservableCollection<PortableEntryRow> Entries { get; } = [];
}

public sealed partial class PortablePluginsPanelModel : ObservableObject
{
    public ObservableCollection<PortablePluginRow> Plugins { get; } = [];
    public bool IsEmpty => Plugins.Count == 0;

    public PortablePluginsPanelModel()
    {
        Plugins.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        Plugins.Add(new PortablePluginRow
        {
            Title = "示例跨端插件",
            CompatibilityText = "Windows · HarmonyOS · Android",
            Subtitle = "声明式面板示例（假数据）",
            PermissionText = "权限：launcher:events（已授予）",
            WarningText = "TODO：真实跨端插件宿主尚未接入。",
            Entries =
            {
                new PortableEntryRow
                {
                    Title = "控制面板",
                    Widgets =
                    {
                        new PortableWidgetRow { Text = "当前状态：假数据", IsText = true },
                        new PortableWidgetRow { Text = "执行动作", IsButton = true },
                        new PortableWidgetRow { Text = "打开文档", IsLink = true },
                        new PortableWidgetRow { Text = "启用悬浮窗", IsSwitch = true, Value = true },
                    },
                },
            },
        });
    }
}
