using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.ViewModels;

public partial class NovaActionItem : ObservableObject
{
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _detail = "";
}
