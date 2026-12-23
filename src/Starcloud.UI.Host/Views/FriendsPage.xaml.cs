using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using CommunityToolkit.Mvvm.ComponentModel;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Controls;

namespace Starcloud.UI.Host.Views;

// TODO(frontend): 好友、会话与邀请由 Zygote 好友服务经前端 IPC 提供，当前全部为假数据。
public sealed class FriendInviteUser
{
    public string DisplayName { get; init; } = "";
}

public sealed class FriendInvite
{
    public FriendInviteUser User { get; init; } = new();
    public string ConnectionText { get; init; } = "";
    public string Message { get; init; } = "";
    public string Status { get; init; } = "";
}

public sealed class FriendInvites
{
    public ObservableCollection<FriendInvite> Incoming { get; } = [];
    public ObservableCollection<FriendInvite> Outgoing { get; } = [];
}

public sealed class FriendConversation
{
    public string Initial { get; init; } = "";
    public bool IsSystem { get; init; }
    public bool IsRequest { get; init; }
    public string SystemGlyph { get; init; } = "";
    public bool IsInvite { get; init; }
    public string Name { get; init; } = "";
    public string Preview { get; init; } = "";
    public string TimeText { get; init; } = "";
    public string Unread { get; init; } = "";
    public bool HasUnread => !string.IsNullOrWhiteSpace(Unread);
    public string Id { get; init; } = "";
}

public sealed class FriendMessage
{
    public string TimeText { get; init; } = "";
    public bool IsMine { get; init; }
    public string SenderInitial { get; init; } = "";
    public string Content { get; init; } = "";
}

public sealed class FriendProfile
{
    public string Initial { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string Id { get; init; } = "";
    public bool CanAdd { get; init; } = true;
    public string ActionText { get; init; } = "";
    public bool IsWriting { get; set; }
}

public sealed class FriendRequestRow
{
    public string Initial { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string Message { get; init; } = "";
    public FriendRequest Request { get; init; } = new();
}

public sealed class FriendRequest
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
}

public sealed partial class FriendsPageModel : ObservableObject
{
    public ObservableCollection<FriendConversation> Rows { get; } = [];
    public ObservableCollection<FriendMessage> Messages { get; } = [];
    public ObservableCollection<FriendProfile> SearchResults { get; } = [];
    public ObservableCollection<FriendRequestRow> IncomingRequestRows { get; } = [];
    public FriendInvites Invites { get; } = new();

    [ObservableProperty] private string _filter = "";
    [ObservableProperty] private bool _isSignedIn;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isReading;
    [ObservableProperty] private bool _isSearching;
    [ObservableProperty] private bool _isWriting;
    [ObservableProperty] private string _chatId = "";
    [ObservableProperty] private string _chatInitial = "";
    [ObservableProperty] private string _chatName = "";
    [ObservableProperty] private bool _hasConversation;
    [ObservableProperty] private bool _hasFriendSelected;
    [ObservableProperty] private bool _hasNoFriends;
    [ObservableProperty] private bool _showInvites;
    [ObservableProperty] private bool _showWatermark;
    [ObservableProperty] private bool _canLoadOlder;
    [ObservableProperty] private string _friendCountText = "0 位好友";
    [ObservableProperty] private string _actionText = "";
    [ObservableProperty] private bool _hasNoIncomingRequests;

    public bool CanSend => IsSignedIn && !IsWriting && HasConversation;

    public FriendsPageModel()
    {
        Refresh();
    }

    public void Refresh()
    {
        Rows.Clear();
        Rows.Add(new FriendConversation { Initial = "A", IsSystem = false, IsRequest = false, IsInvite = false, Name = "Alex（假数据）", Preview = "晚上一起开黑吗？", TimeText = "21:30" });
        Rows.Add(new FriendConversation { Initial = "4", IsSystem = true, IsRequest = true, IsInvite = false, Name = "好友申请", Preview = "1 条待处理（假数据）", TimeText = "20:12", Unread = "1" });
        Rows.Add(new FriendConversation { Initial = "", IsSystem = true, IsRequest = false, IsInvite = true, SystemGlyph = "\uEB91", Name = "联机邀请", Preview = "来自 Steve 的邀请（假数据）", TimeText = "昨天" });
        FriendCountText = $"{Rows.Count} 位好友（假数据）";
        HasNoFriends = Rows.Count == 0;
        ShowWatermark = !HasConversation;
    }

    public void Select(FriendConversation? row)
    {
        if (row is null)
        {
            HasConversation = false;
            HasFriendSelected = false;
            Messages.Clear();
            ShowWatermark = !ShowInvites;
            return;
        }
        if (row.IsInvite)
        {
            ShowInvites = true;
            ShowWatermark = false;
            return;
        }
        ShowInvites = false;
        ShowWatermark = false;
        ChatName = row.Name;
        ChatId = row.Id.Length == 0 ? "starcloud-id（假数据）" : row.Id;
        ChatInitial = row.Initial;
        HasConversation = true;
        HasFriendSelected = row.IsRequest == false && row.IsSystem == false;
        Messages.Clear();
        Messages.Add(new FriendMessage { TimeText = "21:28", IsMine = false, SenderInitial = row.Initial, Content = "晚上一起开黑吗？" });
        Messages.Add(new FriendMessage { TimeText = "21:30", IsMine = true, Content = "好啊，晚点叫我。" });
        CanLoadOlder = true;
    }

    public void Send(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Messages.Add(new FriendMessage { TimeText = DateTime.Now.ToString("HH:mm"), IsMine = true, Content = text });
    }

    partial void OnIsWritingChanged(bool value) => OnPropertyChanged(nameof(CanSend));
    partial void OnHasConversationChanged(bool value) => OnPropertyChanged(nameof(CanSend));
    partial void OnIsSignedInChanged(bool value) => OnPropertyChanged(nameof(CanSend));
}

public partial class FriendsPage : UserControl
{
    private readonly FriendsPageModel _model = new();
    private readonly ListBox _conversationList;
    private readonly ItemsControl _messageList;
    private readonly TextBox _messageInput;
    private readonly Grid _addFriendPanel;
    private readonly Grid _requestsPanel;
    private readonly TextBox _searchBox;
    private readonly ScrollViewer _messageScroll;

    public FriendsPage()
    {
        AvaloniaXamlLoader.Load(this);
        DataContext = _model;
        _conversationList = this.FindControl<ListBox>("ConversationList")!;
        _messageList = this.FindControl<ItemsControl>("MessageList")!;
        _messageInput = this.FindControl<TextBox>("MessageInput")!;
        _addFriendPanel = this.FindControl<Grid>("AddFriendPanel")!;
        _requestsPanel = this.FindControl<Grid>("RequestsPanel")!;
        _searchBox = this.FindControl<TextBox>("SearchBox")!;
        _messageScroll = this.FindControl<ScrollViewer>("MessageScroll")!;
        _model.Invites.Incoming.Add(new FriendInvite { User = new FriendInviteUser { DisplayName = "Steve（假数据）" }, ConnectionText = "局域网 · 192.168.1.20:25565", Message = "来我的世界坐坐？", Status = "待处理（假数据）" });
        _model.Invites.Outgoing.Add(new FriendInvite { User = new FriendInviteUser { DisplayName = "Alex（假数据）" }, ConnectionText = "中继 · 房间 #1024", Message = "", Status = "已发送（假数据）" });
        _model.IncomingRequestRows.Add(new FriendRequestRow { Initial = "S", DisplayName = "Steve（假数据）", Message = "想加你为好友", Request = new FriendRequest { Id = "steve", Name = "Steve" } });
        _model.HasNoIncomingRequests = _model.IncomingRequestRows.Count == 0;
        _model.IsSignedIn = true;
        _model.Refresh();
    }

    private void GoLogin_Click(object? sender, RoutedEventArgs e) => AppServices.Instance.RequestNavigation("Accounts");

    private void OpenAdd_Click(object? sender, RoutedEventArgs e) => _addFriendPanel.IsVisible = true;

    private void CloseAdd_Click(object? sender, RoutedEventArgs e) => _addFriendPanel.IsVisible = false;

    private void OpenRequests_Click(object? sender, RoutedEventArgs e) => _requestsPanel.IsVisible = true;

    private void CloseRequests_Click(object? sender, RoutedEventArgs e) => _requestsPanel.IsVisible = false;

    private void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        _model.IsLoading = true;
        _model.Refresh();
        _model.IsLoading = false;
        Toast.Show("TODO：刷新好友与申请尚未接入后端（假数据）。");
    }

    private void Conversation_SelectionChanged(object? sender, SelectionChangedEventArgs e) =>
        _model.Select(_conversationList.SelectedItem as FriendConversation);

    private void LoadOlder_Click(object? sender, RoutedEventArgs e)
    {
        _model.Messages.Insert(0, new FriendMessage { TimeText = "更早", IsMine = false, SenderInitial = _model.ChatInitial, Content = "TODO：更早消息尚未接入后端（假数据）。" });
        _model.CanLoadOlder = false;
    }

    private void MarkRead_Click(object? sender, RoutedEventArgs e) => Toast.Show("TODO：标记已读尚未接入后端（假数据）。");

    private void RemoveFriend_Click(object? sender, RoutedEventArgs e)
    {
        if (_conversationList.SelectedItem is not FriendConversation row) return;
        _model.Rows.Remove(row);
        _model.Select(null);
        Toast.Show($"TODO：删除好友 {row.Name} 尚未接入后端。");
    }

    private void Send_Click(object? sender, RoutedEventArgs e)
    {
        _model.Send(_messageInput.Text ?? "");
        _messageInput.Text = "";
        _messageScroll.ScrollToEnd();
    }

    private void Search_Click(object? sender, RoutedEventArgs e)
    {
        var query = _searchBox.Text?.Trim() ?? "";
        _model.IsSearching = true;
        _model.SearchResults.Clear();
        if (query.Length > 0)
        {
            _model.SearchResults.Add(new FriendProfile { Initial = query[..1].ToUpperInvariant(), DisplayName = $"{query}（假数据）", Id = query, CanAdd = true });
        }
        _model.IsSearching = false;
    }

    private void SearchBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        Search_Click(sender, new RoutedEventArgs());
        e.Handled = true;
    }

    private void AddFriend_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Control)?.DataContext is not FriendProfile profile) return;
        _model.IsWriting = true;
        _model.ActionText = "";
        _addFriendPanel.IsVisible = false;
        Toast.Show($"TODO：发送好友申请给 {profile.DisplayName} 尚未接入后端。");
    }

    private void AcceptRequest_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not FriendRequest request) return;
        _model.IsWriting = true;
        _model.IncomingRequestRows.Remove(_model.IncomingRequestRows.FirstOrDefault(r => r.Request == request)!);
        _model.HasNoIncomingRequests = _model.IncomingRequestRows.Count == 0;
        Toast.Show($"TODO：同意 {request.Name} 的好友申请尚未接入后端。");
    }

    private void RejectRequest_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not FriendRequest request) return;
        _model.IsWriting = true;
        _model.IncomingRequestRows.Remove(_model.IncomingRequestRows.FirstOrDefault(r => r.Request == request)!);
        _model.HasNoIncomingRequests = _model.IncomingRequestRows.Count == 0;
        Toast.Show($"TODO：拒绝 {request.Name} 的好友申请尚未接入后端。");
    }

    private void Section_SelectionChanged(object? sender, SelectionChangedEventArgs e) { }
}
