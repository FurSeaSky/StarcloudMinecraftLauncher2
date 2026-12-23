using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 服务契约与提供者列表由 Zygote 的 ICommunicationHub 经前端 IPC 提供，当前为假数据。
public sealed class ServicesRow : INotifyPropertyChanged
{
    private string _selected;

    public ServicesRow(string contractName, string title, IReadOnlyList<string> providers, string current,
        Action<string, string>? select)
    {
        ContractName = contractName;
        Title = title;
        Providers = providers;
        _selected = current;
        _select = select;
    }

    private readonly Action<string, string>? _select;

    public string ContractName { get; }
    public string Title { get; }
    public IReadOnlyList<string> Providers { get; }
    public bool CanSelect => Providers.Count > 1;
    public string CurrentText => $"当前：{_selected}";

    public string SelectedProvider
    {
        get => _selected;
        set
        {
            if (string.IsNullOrWhiteSpace(value) || value == _selected) return;
            _selected = value;
            _select?.Invoke(ContractName, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentText));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class ServicesPageModel : INotifyPropertyChanged
{
    public ObservableCollection<ServicesRow> Rows { get; } = [];
    public bool IsEmpty => Rows.Count == 0;

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Reload()
    {
        Rows.Clear();
        Rows.Add(new ServicesRow(
            "Starcloud.DownloadService",
            "下载服务",
            ["starcloud.download.http", "starcloud.download.mirror"],
            "starcloud.download.http",
            (contract, id) => Toast.Show($"TODO：切换 {contract} 提供者为 {id} 尚未接入后端（假数据）。")));
        Rows.Add(new ServicesRow(
            "Starcloud.VersionService",
            "版本服务",
            ["starcloud.version.local"],
            "starcloud.version.local",
            null));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
