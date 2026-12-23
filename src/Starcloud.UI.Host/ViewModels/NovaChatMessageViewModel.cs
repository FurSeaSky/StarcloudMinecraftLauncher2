using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Layout;

namespace Starcloud.UI.Host.ViewModels;

public sealed class NovaPlan
{
    public string Title { get; init; } = "";
    public IReadOnlyList<NovaActionItem> Items { get; init; } = [];
}

public sealed class NovaChatMessageViewModel : INotifyPropertyChanged
{
    private string _content = "";
    private string _detail = "";
    private string _notice = "";
    private string _toolStatus = "";
    private string _planState = "pending";
    private string _resultText = "";
    private bool _isPending;
    private bool _runtimeBusy;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Role { get; init; } = "assistant";
    public bool IsMine => Role == "user";
    public bool IsSeparator => Role == "separator";
    public string Speaker => IsMine ? "你" : "Nova";
    public HorizontalAlignment Align => IsMine ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    public string TimeText { get; init; } = DateTime.Now.ToString("HH:mm");
    public NovaPlan? Plan { get; init; }

    public bool HasPlan => Plan is not null;
    public bool HasContent => !string.IsNullOrWhiteSpace(Content);
    public bool HasNotice => !string.IsNullOrWhiteSpace(Notice);
    public bool HasToolStatus => !string.IsNullOrWhiteSpace(ToolStatus);
    public bool CanConfirm => IsPlanPending && !_runtimeBusy;
    public bool IsPlanPending => HasPlan && _planState == "pending";
    public bool IsPlanRunning => HasPlan && _planState == "running";
    public bool IsPending { get => _isPending; internal set => Set(ref _isPending, value); }
    public bool RuntimeBusy { get => _runtimeBusy; internal set { if (Set(ref _runtimeBusy, value)) OnPropertyChanged(nameof(CanConfirm)); } }

    public string Content { get => _content; internal set { if (Set(ref _content, value)) OnPropertyChanged(nameof(HasContent)); } }
    public string Detail { get => _detail; internal set => Set(ref _detail, value); }
    public string Notice { get => _notice; internal set { if (Set(ref _notice, value)) OnPropertyChanged(nameof(HasNotice)); } }
    public string ToolStatus { get => _toolStatus; internal set { if (Set(ref _toolStatus, value)) OnPropertyChanged(nameof(HasToolStatus)); } }
    public string ResultText { get => _resultText; internal set { if (Set(ref _resultText, value)) OnPropertyChanged(nameof(PlanStateText)); } }

    public string PlanState
    {
        get => _planState;
        internal set
        {
            if (!Set(ref _planState, value)) return;
            OnPropertyChanged(nameof(IsPlanPending));
            OnPropertyChanged(nameof(IsPlanRunning));
            OnPropertyChanged(nameof(CanConfirm));
            OnPropertyChanged(nameof(PlanStateText));
        }
    }

    public string PlanStateText => _planState switch
    {
        "pending" => "确认后才会执行以上操作。",
        "running" => "正在执行…",
        "done" => "已完成：" + ResultText,
        "cancelled" => "已取消",
        "expired" => "实例或游戏目录已改变，请重新提出请求。",
        _ => "执行失败：" + ResultText,
    };

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
