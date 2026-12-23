using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Starcloud.UI.Host.ViewModels;

// TODO(frontend): 账户会话与头像由 Zygote 账户服务提供，当前为假数据。
public partial class ShellAccountViewModel : ObservableObject
{
    [ObservableProperty] private Bitmap? _avatar;
    [ObservableProperty] private string _initial = "?";
    [ObservableProperty] private bool _hasSession;

    public bool HasAvatar => Avatar is not null;

    partial void OnAvatarChanged(Bitmap? value) => OnPropertyChanged(nameof(HasAvatar));

    public Task InitializeAsync()
    {
        HasSession = true;
        Initial = "S";
        return Task.CompletedTask;
    }
}
