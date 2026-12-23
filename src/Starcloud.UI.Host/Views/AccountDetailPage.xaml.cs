using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 皮肤库与账户资料由 Zygote 账户服务提供，当前全部为假数据。
public sealed class SkinChoice
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string FilePath { get; init; } = "";
    public IImage? Figure { get; init; }
}

public partial class AccountDetailPage : UserControl
{
    private readonly ListBox _sectionList;
    private readonly Grid _skinPanel;
    private readonly Border _infoPanel;
    private readonly ComboBox _modelBox;
    private readonly TextBlock _skinNameText;
    private readonly TextBlock _skinMetaText;
    private readonly TextBlock _savedSkinCount;
    private readonly ListBox _skinList;
    private readonly ListBox _defaultSkinList;
    private readonly Border _dropZone;
    private readonly TextBlock _serverText;
    private readonly TextBlock _sessionText;
    private readonly Button _setDefaultBtn;
    private readonly Button _deleteBtn;
    private readonly Button _applyBtn;

    public ObservableCollection<SkinChoice> MySkins { get; } =
    [
        new() { Id = "default", Name = "经典皮肤", Description = "默认 · 64×64", FilePath = "skins/default.png" },
        new() { Id = "slim", Name = "纤细皮肤", Description = "纤细 · 64×64", FilePath = "skins/slim.png" },
    ];

    private AccountRow? _account;
    private string _selectedModel = "auto";
    private bool _ready;

    public AccountDetailPage()
    {
        AvaloniaXamlLoader.Load(this);
        _sectionList = this.FindControl<ListBox>("SectionList")!;
        _skinPanel = this.FindControl<Grid>("SkinPanel")!;
        _infoPanel = this.FindControl<Border>("InfoPanel")!;
        _modelBox = this.FindControl<ComboBox>("ModelBox")!;
        _skinNameText = this.FindControl<TextBlock>("SkinNameText")!;
        _skinMetaText = this.FindControl<TextBlock>("SkinMetaText")!;
        _savedSkinCount = this.FindControl<TextBlock>("SavedSkinCount")!;
        _skinList = this.FindControl<ListBox>("SkinList")!;
        _defaultSkinList = this.FindControl<ListBox>("DefaultSkinList")!;
        _dropZone = this.FindControl<Border>("MySkinDropZone")!;
        _serverText = this.FindControl<TextBlock>("ServerText")!;
        _sessionText = this.FindControl<TextBlock>("SessionText")!;
        _setDefaultBtn = this.FindControl<Button>("SetDefaultBtn")!;
        _deleteBtn = this.FindControl<Button>("DeleteBtn")!;
        _applyBtn = this.FindControl<Button>("ApplyBtn")!;
        _skinList.ItemsSource = MySkins;
        _defaultSkinList.ItemsSource = new ObservableCollection<SkinChoice>
        {
            new() { Id = "steve", Name = "Steve", Description = "默认 · 经典", FilePath = "skins/steve.png" },
            new() { Id = "alex", Name = "Alex", Description = "默认 · 纤细", FilePath = "skins/alex.png" },
        };
        _sectionList.SelectedIndex = 0;
        _ready = true;
        Loaded += (_, _) =>
        {
            _savedSkinCount.Text = $"共 {MySkins.Count} 张本地皮肤（假数据）";
            _skinNameText.Text = "未选择皮肤（假数据）";
            _skinMetaText.Text = "导入一张 64×64 PNG 皮肤，或从下方皮肤库选择。";
        };
    }

    public void Open(AccountRow account)
    {
        _account = account;
        DataContext = new
        {
            account.Username,
            account.Uuid,
            account.TypeLabel,
            account.IsDefault,
            account.DefaultActionText,
            account.Initial,
            account.Head,
            account.HasHead,
        };
        _serverText.Text = account.TypeLabel == "微软账户" ? "Microsoft 认证服务（假数据）" : "本地离线档案";
        _sessionText.Text = "TODO：登录状态由 Zygote 账户服务提供（假数据：有效）。";
        _setDefaultBtn.IsEnabled = !account.IsDefault;
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Accounts");

    private void SetDefault_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：设为首选账户尚未接入后端（假数据）。");

    private void Section_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready || !IsLoaded) return;
        var showSkin = _sectionList.SelectedIndex <= 0;
        _skinPanel.IsVisible = showSkin;
        _infoPanel.IsVisible = !showSkin;
    }

    private void Model_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        if ((sender as ComboBox)?.SelectedItem is ComboBoxItem { Tag: string tag }) _selectedModel = tag;
    }

    private void Skin_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        var list = sender as ListBox;
        if (list?.SelectedItem is not SkinChoice choice) return;
        _skinNameText.Text = choice.Name;
        _skinMetaText.Text = choice.Description;
        (_applyBtn).IsEnabled = true;
    }

    private void ApplySkin_Click(object? sender, RoutedEventArgs e)
    {
        var choice = (_skinList.SelectedItem as SkinChoice) ?? (_defaultSkinList.SelectedItem as SkinChoice);
        if (choice is null) { AppServices.Instance.ReportError("请先选择一张皮肤。"); return; }
        // TODO(frontend): 皮肤应用由 Zygote 账户服务提供。
        Toast.Show($"TODO：应用皮肤 {choice.Name}（{_selectedModel}）尚未接入后端。");
    }

    private void ImportSkin_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：导入本地皮肤尚未接入后端。");

    private void ClearSkin_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：取消使用皮肤尚未接入后端。");

    private void RemoteSkin_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：皮肤站衣柜尚未接入后端。");

    private void OpenSkinLocation_Click(object? sender, RoutedEventArgs e)
    {
        if (_skinList.SelectedItem is SkinChoice choice) ShellHelper.OpenDirectory(choice.FilePath);
        else Toast.Show("请先选择一张皮肤。");
    }

    private void CopySkinFile_Click(object? sender, RoutedEventArgs e)
    {
        if (_skinList.SelectedItem is SkinChoice choice) _ = ShellHelper.CopyTextAsync(this, choice.FilePath);
        else Toast.Show("请先选择一张皮肤。");
    }

    private void DeleteSkin_Click(object? sender, RoutedEventArgs e)
    {
        if (_skinList.SelectedItem is not SkinChoice choice) return;
        AppServices.Instance.ReportError($"TODO：删除皮肤 {choice.Name} 尚未接入后端。");
    }

    private void SkinDrop_DragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File)) e.DragEffects = DragDropEffects.Copy;
        else e.DragEffects = DragDropEffects.None;
        _dropZone.Classes.Set("dropActive", e.DragEffects != DragDropEffects.None);
    }

    private void SkinDrop_DragLeave(object? sender, DragEventArgs e) => _dropZone.Classes.Set("dropActive", false);

    private void SkinDrop_Drop(object? sender, DragEventArgs e)
    {
        _dropZone.Classes.Set("dropActive", false);
        // TODO(frontend): 拖入的 PNG 校验与导入由 Zygote 账户服务提供。
        Toast.Show("TODO：导入拖入的皮肤尚未接入后端。");
    }

    private void Reauthenticate_Click(object? sender, RoutedEventArgs e) =>
        Toast.Show("TODO：重新登录账户尚未接入后端。");

    private void Delete_Click(object? sender, RoutedEventArgs e)
    {
        if (_account is null) return;
        AppServices.Instance.ReportError($"TODO：删除账户 {_account.Username} 尚未接入后端。");
    }
}
