using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Starcloud.UI.Host.ViewModels;

namespace Starcloud.UI.Host.Services;

// TODO(frontend): 接入 Zygote 的 Nova 服务与模型配置；当前回复与计划均为假数据。
public partial class NovaRuntime : ObservableObject
{
    public static NovaRuntime Instance { get; } = new();

    public ObservableCollection<NovaChatMessageViewModel> Messages { get; } = [];

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasError;
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _providerText = "本地模式（假数据）";
    [ObservableProperty] private string _stateText = "本地模式";

    public bool IsEmpty => Messages.Count == 0;

    public event Action<string>? InputRequested;
    public event Action<NovaChatMessageViewModel>? MessageUpdated;

    public NovaRuntime()
    {
        Messages.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task<bool> SendAsync(string text, bool includeFullLog)
    {
        if (IsBusy || string.IsNullOrWhiteSpace(text)) return Task.FromResult(false);
        Messages.Add(new NovaChatMessageViewModel { Role = "user", Content = text });
        var plan = new NovaPlan
        {
            Title = "（假数据）建议执行以下操作",
            Items = [new NovaActionItem { Title = "启动游戏", Detail = "版本：1.20.1" }],
        };
        var reply = new NovaChatMessageViewModel { Role = "assistant", Content = "这是前端假数据回复，真实 Nova 服务尚未接入。", Plan = plan };
        Messages.Add(reply);
        return Task.FromResult(true);
    }

    public void CancelCurrent() => IsBusy = false;

    public void ClearConversation() => Messages.Clear();

    public Task ConfirmPlanAsync(NovaChatMessageViewModel message)
    {
        // TODO(frontend): 真实计划执行由 Nova 服务完成。
        message.PlanState = "done";
        message.ResultText = "（假数据）已完成";
        return Task.CompletedTask;
    }

    public void CancelPlan(NovaChatMessageViewModel message) => message.PlanState = "cancelled";
}
