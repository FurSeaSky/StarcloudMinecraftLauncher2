using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Stellaria.Controls.Controls;
using Starcloud.UI.Host.Controls;
using Starcloud.UI.Host.Services;
using Starcloud.UI.Host.Shell;
using Starcloud.UI.Host.ViewModels;
using Starcloud.UI.Host.Views;
using Starcloud.UI.Host.Views.Controls;
using Starcloud.UI.Host.Views.Dialogs;

namespace Starcloud.UI.Host;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, Control> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly ShellAccountViewModel _profile = new();
    private List<ShellRoute> _routes = [];
    private List<ShellRoute> _defaultRoutes = [];
    private bool _windowOpened;
    private bool _navigating;
    private bool _nativeBackdropBlur;
    private bool _allowGuardedClose;
    private Task<bool>? _shellNavigation;
    private Task<bool>? _shellClose;
    private bool _shellClosePending;
    private int _shellInputLocks;
    private bool _shellHostWasEnabled;
    private IDisposable? _pendingTransitionSnapshot;
    private string? _lastReturnPageId;
    private ShellRoute? _committedNavigation;
    private ShellRoute? _committedFooter;
    private Border? _backdropBase;
    private Border? _wallpaperLayer;
    private Border? _wallpaperMask;
    private Border? _contentVeil;
    private Grid? _titleBar;
    private TextBlock? _versionBadgeText;
    private Grid? _shellAccount;
    private Button? _minimizeButton;
    private Button? _closeButton;
    private Grid? _navigationPane;
    private Button? _navigationToggle;
    private StellariaList? _navigation;
    private StellariaList? _footer;
    private ContentControl? _pageHost;
    private Border? _navigationDismissLayer;
    private ToastHost? _shellToastHost;
    private ContentControl? _modalOverlayHost;
    private AcrylicBackdrop? _cardBackdrop;
    private Bitmap? _wallpaper;
    private (string? Path, long Ticks, int Width) _wallpaperKey;
    private int _appearanceVersion;
    private Panel? _overlayParent;
    private int _overlayIndex;
    private object? _overlayLocalDataContext;
    private bool _overlayHasLocalDataContext;
    private IInputElement? _overlayPreviousFocus;
    private Control? _overlayInitialFocus;
    private Action? _dismissOverlay;
    private bool _profileAttached;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        // TODO(frontend): 版本号来源改为 Zygote/更新服务结果。
        var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0] ?? "0.0.0";
        _cardBackdrop = this.FindControl<AcrylicBackdrop>("CardBackdrop");
        _backdropBase = this.FindControl<Border>("BackdropBase");
        _wallpaperLayer = this.FindControl<Border>("WallpaperLayer");
        _wallpaperMask = this.FindControl<Border>("WallpaperMask");
        _contentVeil = this.FindControl<Border>("ContentVeil");
        _titleBar = this.FindControl<Grid>("TitleBar");
        _versionBadgeText = this.FindControl<TextBlock>("VersionBadgeText");
        _shellAccount = this.FindControl<Grid>("ShellAccount");
        _minimizeButton = this.FindControl<Button>("MinimizeButton");
        _closeButton = this.FindControl<Button>("CloseButton");
        _navigationPane = this.FindControl<Grid>("NavigationPane");
        _navigationToggle = this.FindControl<Button>("NavigationToggle");
        _navigation = this.FindControl<StellariaList>("NavigationList");
        _footer = this.FindControl<StellariaList>("FooterList");
        _pageHost = this.FindControl<ContentControl>("PageHost");
        _navigationDismissLayer = this.FindControl<Border>("NavigationDismissLayer");
        _shellToastHost = this.FindControl<ToastHost>("ShellToastHost");
        _modalOverlayHost = this.FindControl<ContentControl>("ModalOverlayHost");

        if (_versionBadgeText is not null) _versionBadgeText.Text = $"开发版 V{version}";
        if (_cardBackdrop is not null) AcrylicBorder.SetBackdrop(this, _cardBackdrop);
        TransparencyLevelHint = [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent];
        PropertyChanged += OnMainWindowPropertyChanged;
        _shellAccount.DataContext = _profile;
        if (_navigation is not null) _navigation.SelectionBarAnimationDuration = UiMotion.Scale(TimeSpan.FromMilliseconds(180));
        if (_footer is not null) _footer.SelectionBarAnimationDuration = UiMotion.Scale(TimeSpan.FromMilliseconds(180));

        _routes = BuiltinShellPlugin.PageDefinitions
            .Where(d => !d.Separator)
            .Select(d => new ShellRoute(d.Tag, d.Title, d.Glyph ?? "", d.CreatePage, IconKindOf(d.Tag), d.InNav))
            .ToList();
        _defaultRoutes = _routes;
        if (_navigation is not null)
        {
            _navigation.ItemsSource = _routes.Where(IsNavRoute).ToList();
            _navigation.SelectionChanged += OnNavigationChanged;
        }
        if (_footer is not null)
        {
            _footer.ItemsSource = _routes.Where(r => IsFooterRoute(r.Id)).ToList();
            _footer.SelectionChanged += OnNavigationChanged;
        }

        if (_shellToastHost is not null) Toast.AttachHost(_shellToastHost);
        AppServices.Instance.NavigationRequested += OnPageNavigationRequested;
        AppServices.Instance.SettingsChanged += OnSettingsChanged;
        Closed += OnClosed;
        CurrentPage = "Home";
        NavigateToPage("Home");
        Opened += OnOpened;
    }

    private static string? IconKindOf(string tag) => tag switch
    {
        "Lab" => "lab",
        "Projections" => "projection",
        "Nova" => "nova",
        _ => null,
    };

    private static bool IsFooterRoute(string id) =>
        BuiltinShellPlugin.PageDefinitions.Any(d => d.Footer && string.Equals(d.Tag, id, StringComparison.OrdinalIgnoreCase));

    private static bool IsNavRoute(ShellRoute route) => route.InNav && !IsFooterRoute(route.Id);

    public string CurrentPage { get; private set; } = "Home";

    public bool IsNavigationPaneOpen { get; private set; }

    public bool IsNavigating => _shellNavigation is not null;

    internal TextBlock? VersionBadge => _versionBadgeText;

    internal ContentControl? PageHostControl => _pageHost;

    internal StellariaList? NavigationListControl => _navigation;

    internal StellariaList? FooterListControl => _footer;

    internal Grid? NavigationPaneControl => _navigationPane;

    internal Border? NavigationDismissLayerControl => _navigationDismissLayer;

    internal AcrylicBackdrop? CardBackdropControl => _cardBackdrop;

    internal Border? BackdropBaseControl => _backdropBase;

    internal Border? WallpaperLayerControl => _wallpaperLayer;

    internal Border? WallpaperMaskControl => _wallpaperMask;

    internal Border? ContentVeilControl => _contentVeil;

    internal ContentControl? ModalOverlayHostControl => _modalOverlayHost;

    internal ShellAccountViewModel ShellProfile => _profile;

    internal IReadOnlyList<ShellRoute> Routes => _routes;

    private async void OnOpened(object? sender, EventArgs e)
    {
        _windowOpened = true;
        UpdateBackdropMode();
        ApplyInitialWindowBounds();
        try
        {
            await AppServices.Instance.InitializeAsync();
            ApplyAppearance();
            await _profile.InitializeAsync();
            _ = WarmUpShellAsync();
        }
        catch (Exception error)
        {
            AppServices.Instance.ReportError($"无法加载启动器数据：{error.Message}");
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _shellNavigation = null;
        _shellClose = null;
        AppServices.Instance.NavigationRequested -= OnPageNavigationRequested;
        AppServices.Instance.SettingsChanged -= OnSettingsChanged;
        if (_shellToastHost is not null) Toast.DetachHost(_shellToastHost);
        _wallpaper?.Dispose();
        _wallpaper = null;
        _pendingTransitionSnapshot?.Dispose();
        _pendingTransitionSnapshot = null;
    }

    private void OnMainWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ActualTransparencyLevelProperty && _windowOpened) UpdateBackdropMode();
    }

    private bool ProvidesNativeBackdropBlur(WindowTransparencyLevel level) =>
        level == WindowTransparencyLevel.AcrylicBlur || level == WindowTransparencyLevel.Blur;

    private void UpdateBackdropMode()
    {
        _nativeBackdropBlur = ProvidesNativeBackdropBlur(ActualTransparencyLevel);
        ApplyBackdropSurface(_nativeBackdropBlur);
    }

    private void ApplyBackdropSurface(bool nativeBlur)
    {
        _nativeBackdropBlur = nativeBlur;
        if (nativeBlur)
        {
            Background = Brushes.Transparent;
            if (_backdropBase is not null) _backdropBase.Background = Brushes.Transparent;
        }
        else
        {
            var dark = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
            var fallback = dark ? Color.Parse("#161616") : Color.Parse("#F6F6F6");
            var pane = this.TryFindResource("AppPaneBackgroundBrush", ActualThemeVariant, out var resource) && resource is IBrush brush
                ? brush : new SolidColorBrush(fallback);
            Background = pane;
            if (_backdropBase is not null) _backdropBase.Background = pane;
        }
        _cardBackdrop?.InvalidateBackdrop();
    }

    private void OnSettingsChanged() => Dispatcher.UIThread.Post(async () =>
    {
        try { ApplyAppearance(); await Task.CompletedTask; }
        catch (Exception error) { AppServices.Instance.ReportError($"应用外观失败：{error.Message}"); }
    });

    private void ApplyAppearance()
    {
        var revision = ++_appearanceVersion;
        var settings = AppServices.Instance.Settings;
        new AppearanceService().ApplyTheme(settings.Theme, this);
        HoverSurface.SetIsGlowEnabled(this, settings.UiMotionLevel is "balanced" or "full" or "");
        var path = AppearanceService.ResolveBackgroundPath(settings);
        var decodeWidth = Math.Clamp((int)(Bounds.Width * RenderScaling), 1024, 2560);
        long ticks = 0;
        if (path is not null)
        {
            try { ticks = File.GetLastWriteTimeUtc(path).Ticks; } catch (IOException) { ticks = 0; }
        }
        var key = (path, ticks, decodeWidth);
        if (key != _wallpaperKey)
        {
            var previous = _wallpaper;
            _wallpaper = null;
            _wallpaperKey = key;
            if (path is not null && File.Exists(path))
            {
                var width = decodeWidth;
                _ = Task.Run(() =>
                {
                    Bitmap? decoded = null;
                    try
                    {
                        using var stream = File.OpenRead(path);
                        decoded = Bitmap.DecodeToWidth(stream, width);
                    }
                    catch (Exception error)
                    {
                        System.Diagnostics.Trace.WriteLine($"Wallpaper decode failed: {error.Message}");
                    }
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (revision != _appearanceVersion) { decoded?.Dispose(); return; }
                        _wallpaper?.Dispose();
                        _wallpaper = decoded;
                        ApplyWallpaperLayers();
                    });
                });
            }
            previous?.Dispose();
        }
        ApplyWallpaperLayers();
    }

    private void ApplyWallpaperLayers()
    {
        var settings = AppServices.Instance.Settings;
        if (_wallpaperLayer is not null)
        {
            _wallpaperLayer.Background = _wallpaper is null ? null : CreateWallpaperBrush(_wallpaper, settings.BackgroundFit);
            _wallpaperLayer.Opacity = Math.Clamp(settings.BackgroundImageOpacity, 0.2, 1);
            _wallpaperLayer.Effect = settings.BackgroundBlurRadius > 0
                ? new BlurEffect { Radius = Math.Clamp(settings.BackgroundBlurRadius, 0, 64) } : null;
        }
        var dark = ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        var mask = settings.BackgroundFollowTheme || settings.BackgroundMaskOpacity is null
            ? (dark ? 0.45 : 0.25)
            : Math.Clamp(settings.BackgroundMaskOpacity.Value, 0, 1);
        if (_wallpaperMask is not null)
            _wallpaperMask.Background = new SolidColorBrush(dark ? Colors.Black : Colors.White, _wallpaper is null ? 0 : mask);
        if (_contentVeil is not null)
        {
            if (_wallpaper is null)
            {
                _contentVeil.Background = new SolidColorBrush(dark ? Colors.Black : Colors.White);
                _contentVeil.Opacity = mask;
            }
            else
            {
                _contentVeil.Background = this.TryFindResource("LayerFillColorDefaultBrush", ActualThemeVariant, out var r) && r is IBrush b
                    ? b : Brushes.Transparent;
                _contentVeil.Opacity = 1;
            }
        }
        ApplyCardSurfaceOpacity(settings.CardSurfaceOpacity ?? 1.0);
        ApplyBackdropSurface(_nativeBackdropBlur);
    }

    internal static Brush CreateWallpaperBrush(Bitmap bitmap, string fit) => fit switch
    {
        "fit" => new ImageBrush(bitmap) { Stretch = Stretch.Uniform },
        "tile" => new ImageBrush(bitmap)
        {
            Stretch = Stretch.Fill,
            TileMode = TileMode.Tile,
            DestinationRect = new RelativeRect(0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height, RelativeUnit.Absolute),
        },
        _ => new ImageBrush(bitmap) { Stretch = Stretch.UniformToFill },
    };

    internal static void ApplyCardSurfaceOpacity(double opacity)
    {
        if (Application.Current is not { } app) return;
        var alpha = (byte)Math.Round(Math.Clamp(opacity, 0.4, 1.0) * 255);
        var found = false;
        foreach (var dictionary in app.Resources.ThemeDictionaries.Values)
        {
            if (dictionary is not IResourceNode node || !node.TryGetResource("AppSurfaceBrush", null, out var resource)) continue;
            if (resource is SolidColorBrush brush)
            {
                brush.Color = Color.FromArgb(alpha, brush.Color.R, brush.Color.G, brush.Color.B);
                found = true;
            }
        }
        if (!found && app.TryFindResource("AppSurfaceBrush", out var fallback) && fallback is SolidColorBrush fallbackBrush)
            fallbackBrush.Color = Color.FromArgb(alpha, fallbackBrush.Color.R, fallbackBrush.Color.G, fallbackBrush.Color.B);
    }

    private async Task WarmUpShellAsync()
    {
        foreach (var route in _routes.ToList())
        {
            try
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_pages.ContainsKey(route.Id)) return;
                    _pages[route.Id] = route.CreatePage();
                }, DispatcherPriority.Background);
            }
            catch (Exception error)
            {
                System.Diagnostics.Trace.WriteLine($"Warm-up failed: {error.Message}");
            }
        }
    }

    private void OnPageNavigationRequested(string pageName, string? context)
    {
        _ = NavigateToPageFromEventAsync(pageName, context);
    }

    private async Task NavigateToPageFromEventAsync(string pageName, string? context)
    {
        try { await NavigateToPageAsync(pageName, context); }
        catch (Exception error) { AppServices.Instance.ReportError(error.Message); }
    }

    public void NavigateToPage(string pageName)
    {
        var navigation = NavigateToPageAsync(pageName);
        if (!navigation.IsCompletedSuccessfully) _ = ObserveNavigationAsync(navigation);
    }

    public void NavigateToPage(string pageName, string? context)
    {
        var navigation = NavigateToPageAsync(pageName, context);
        if (!navigation.IsCompletedSuccessfully) _ = ObserveNavigationAsync(navigation);
    }

    private static async Task ObserveNavigationAsync(Task<bool> navigation)
    {
        try { await navigation; }
        catch (Exception error) { AppServices.Instance.ReportError(error.Message); }
    }

    private void OnNavigationChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_navigating) return;
        if (e.AddedItems.Count > 0 && e.AddedItems[0] is ShellRoute route) NavigateToPage(route.Id);
    }

    public Task<bool> NavigateToPageAsync(string pageName, string? context = null)
    {
        ArgumentNullException.ThrowIfNull(pageName);
        var detailRoute = string.Equals(pageName, "version-detail", StringComparison.OrdinalIgnoreCase)
                          || string.Equals(pageName, "VersionDetail", StringComparison.OrdinalIgnoreCase);
        var route = detailRoute
            ? null
            : _routes.FirstOrDefault(r => string.Equals(r.Id, pageName, StringComparison.OrdinalIgnoreCase));
        if (!detailRoute && route is null)
            throw new ArgumentException($"未知页面：{pageName}", nameof(pageName));
        RestoreCommittedSelection();
        if (_shellClosePending || _shellNavigation is not null) return Task.FromResult(false);
        if (detailRoute && string.IsNullOrWhiteSpace(context))
        {
            AppServices.Instance.ReportError("未指定要打开的版本。");
            return Task.FromResult(false);
        }

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _shellNavigation = completion.Task;
        _pendingTransitionSnapshot?.Dispose();
        _pendingTransitionSnapshot = PageTransitionAnimator.CaptureSnapshot(this, _pageHost, _pageHost.Content as Control);
        LockShellContent();
        _ = CompleteNavigationAsync(route, detailRoute ? context : null, completion);
        return completion.Task;
    }

    private async Task CompleteNavigationAsync(ShellRoute? route, string? context, TaskCompletionSource<bool> completion)
    {
        var success = false;
        try
        {
            var oldDetail = _pageHost.Content as VersionDetailPage;
            LocalVersionItem? item = null;
            if (route is null)
            {
                item = FakeVersions.All.FirstOrDefault(v => string.Equals(v.Id, context, StringComparison.Ordinal));
                if (item is null) throw new InvalidOperationException($"未找到已安装版本 {context}。");
            }
            if (oldDetail is not null && !await oldDetail.FlushAutoSaveAsync()) return;

            Control? stagedDetail = null;
            Control target;
            if (item is not null)
            {
                if (oldDetail?.CurrentVersionId == item.Id)
                {
                    SetNavigationPaneOpen(false);
                    success = true;
                    return;
                }
                var page = new VersionDetailPage();
                await page.OpenAsync(item);
                stagedDetail = page;
                target = page;
            }
            else if (route is null)
            {
                throw new InvalidOperationException("无法打开版本页。");
            }
            else
            {
                if (!_pages.TryGetValue(route.Id, out var cached))
                {
                    cached = route.CreatePage();
                    _pages[route.Id] = cached;
                }
                target = cached;
            }

            if (route?.Id == "Logs" && string.Equals(context, "game", StringComparison.OrdinalIgnoreCase) && target is LogsPage logs)
                logs.OpenGameSourceOnNextLoad = true;

            var leavingContent = oldDetail is not null || (FindRoute(CurrentPage)?.InNav == false);
            var transitionKind = route is null || !route.InNav
                ? PageTransitionKind.ContentIn
                : leavingContent ? PageTransitionKind.ContentOut : PageTransitionKind.Vertical;
            AnimatePageTransition(target, IsForwardNavigation(route?.Id ?? "VersionDetail"), transitionKind);
            CurrentPage = route?.Id ?? "VersionDetail";
            if (route is not null && route.InNav && !string.Equals(route.Id, "Tasks", StringComparison.OrdinalIgnoreCase))
                _lastReturnPageId = route.Id;
            if (route is not null)
            {
                _committedNavigation = IsNavRoute(route) ? route : null;
                _committedFooter = IsFooterRoute(route.Id) ? route : null;
            }
            RestoreCommittedSelection();
            if (!ReferenceEquals(oldDetail, target)) oldDetail?.CancelAutoSave();
            SetNavigationPaneOpen(false);
            success = true;
        }
        catch (Exception error)
        {
            AppServices.Instance.ReportError(error.Message);
        }
        finally
        {
            _pendingTransitionSnapshot?.Dispose();
            _pendingTransitionSnapshot = null;
            RestoreCommittedSelection();
            UnlockShellContent();
            _shellNavigation = null;
            completion.TrySetResult(success);
        }
    }

    private void AnimatePageTransition(Control target, bool forward, PageTransitionKind kind)
    {
        var snapshot = _pendingTransitionSnapshot;
        _pendingTransitionSnapshot = null;
        PageTransitionAnimator.Play(this, _pageHost, _pageHost.Content as Control, target, forward, kind, snapshot);
    }

    private ShellRoute? FindRoute(string id) =>
        _routes.FirstOrDefault(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));

    private void RestoreCommittedSelection()
    {
        if (_navigating) return;
        _navigating = true;
        try
        {
            if (_navigation is not null && !ReferenceEquals(_navigation.SelectedItem, _committedNavigation))
                _navigation.SelectedItem = _committedNavigation;
            if (_footer is not null && !ReferenceEquals(_footer.SelectedItem, _committedFooter))
                _footer.SelectedItem = _committedFooter;
        }
        finally { _navigating = false; }
    }

    private void LockShellContent()
    {
        if (_shellInputLocks++ != 0) return;
        _shellHostWasEnabled = _pageHost.IsEnabled;
        _pageHost.IsEnabled = false;
    }

    private void UnlockShellContent()
    {
        if (_shellInputLocks == 0 || --_shellInputLocks != 0) return;
        _pageHost.IsEnabled = _shellHostWasEnabled;
    }

    public void ExitTaskCenter()
    {
        if (!string.Equals(CurrentPage, "Tasks", StringComparison.OrdinalIgnoreCase)) return;
        var target = _lastReturnPageId
                     ?? _routes.FirstOrDefault(r => r.InNav && !IsFooterRoute(r.Id))?.Id
                     ?? "Home";
        NavigateToPage(target);
    }

    private bool IsForwardNavigation(string targetId)
    {
        int IndexOf(string id) => _routes.FindIndex(r => string.Equals(r.Id, id, StringComparison.OrdinalIgnoreCase));
        var from = IndexOf(CurrentPage == "VersionDetail" ? "Versions" : CurrentPage);
        var to = IndexOf(targetId == "VersionDetail" ? "Versions" : targetId);
        return from < 0 || to < 0 || to > from;
    }

    private void ApplyInitialWindowBounds()
    {
        var screen = Screens.ScreenFromWindow(this);
        if (screen is null) return;
        var scale = RenderScaling;
        var work = screen.WorkingArea;
        var fit = Math.Min(1, Math.Min(work.Width * 0.92 / (1280 * scale), work.Height * 0.92 / (800 * scale)));
        var outerWidth = (int)(1280 * scale * fit);
        var outerHeight = (int)(800 * scale * fit);
        var frame = FrameSize ?? ClientSize;
        var frameW = Math.Max(0, (int)(frame.Width - ClientSize.Width));
        var frameH = Math.Max(0, (int)(frame.Height - ClientSize.Height));
        var clientWidth = Math.Max(1, (int)(outerWidth / scale) - frameW);
        var clientHeight = Math.Max(1, (int)(outerHeight / scale) - frameH);
        MinWidth = Math.Min(MinWidth, clientWidth);
        MinHeight = Math.Min(MinHeight, clientHeight);
        Width = clientWidth;
        Height = clientHeight;
        Position = new PixelPoint(work.X + Math.Max(0, (work.Width - outerWidth) / 2), work.Y + Math.Max(0, (work.Height - outerHeight) / 2));
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (_allowGuardedClose || (_pageHost?.Content is not VersionDetailPage && _shellNavigation is null && !_shellClosePending))
        {
            base.OnClosing(e);
            return;
        }
        e.Cancel = true;
        base.OnClosing(e);
        _ = CloseWithFlushAsync();
    }

    private Task<bool> CloseWithFlushAsync()
    {
        if (_shellClose is not null) return _shellClose;
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _shellClose = completion.Task;
        _shellClosePending = true;
        LockShellContent();
        _ = CompleteCloseAsync(completion);
        return completion.Task;
    }

    private async Task CompleteCloseAsync(TaskCompletionSource<bool> completion)
    {
        try
        {
            await Task.Yield();
            if (_shellNavigation is { } navigation) await navigation;
            if (_pageHost.Content is VersionDetailPage detail && !await detail.FlushAutoSaveAsync()) return;
            _allowGuardedClose = true;
            Close();
        }
        catch (Exception error)
        {
            AppServices.Instance.ReportError(error.Message);
        }
        finally
        {
            _shellClosePending = false;
            _shellClose = null;
            UnlockShellContent();
            completion.TrySetResult(true);
        }
    }

    public bool TryShowOverlay(Control overlay, Action dismiss, Control? initialFocus = null)
    {
        var host = _modalOverlayHost;
        if (host is null || host.Content is not null || overlay.Parent is not Panel parent) return false;
        _overlayParent = parent;
        _overlayIndex = parent.Children.IndexOf(overlay);
        _overlayHasLocalDataContext = overlay.IsSet(DataContextProperty);
        _overlayLocalDataContext = overlay.DataContext;
        _overlayPreviousFocus = FocusManager?.GetFocusedElement();
        _overlayInitialFocus = initialFocus;
        _dismissOverlay = dismiss;
        var dataContext = overlay.DataContext;
        parent.Children.Remove(overlay);
        overlay.DataContext = dataContext;
        host.Content = overlay;
        overlay.IsVisible = true;
        host.IsVisible = true;
        AddHandler(KeyDownEvent, Overlay_KeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(GotFocusEvent, Overlay_GotFocus);
        initialFocus?.Focus(NavigationMethod.Unspecified);
        Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(host.Content, overlay) && overlay.IsEffectivelyVisible) initialFocus?.Focus(NavigationMethod.Unspecified);
        }, DispatcherPriority.Input);
        return true;
    }

    public void HideOverlay(Control overlay)
    {
        var host = _modalOverlayHost;
        if (host is null || !ReferenceEquals(host.Content, overlay)) return;
        RemoveHandler(KeyDownEvent, Overlay_KeyDown);
        RemoveHandler(GotFocusEvent, Overlay_GotFocus);
        host.Content = null;
        host.IsVisible = false;
        overlay.IsVisible = false;
        if (_overlayParent is not null)
        {
            var index = Math.Min(_overlayIndex, _overlayParent.Children.Count);
            _overlayParent.Children.Insert(index, overlay);
        }
        if (_overlayHasLocalDataContext) overlay.DataContext = _overlayLocalDataContext;
        else overlay.ClearValue(DataContextProperty);
        var previous = _overlayPreviousFocus as Control;
        if (previous is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && TopLevel.GetTopLevel(previous) == this)
            previous.Focus(NavigationMethod.Unspecified);
        _overlayParent = null;
        _dismissOverlay = null;
    }

    private void Overlay_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        _dismissOverlay?.Invoke();
    }

    private void Overlay_GotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_modalOverlayHost?.Content is null || e.Source is not Visual focused) return;
        if (!_modalOverlayHost.IsVisualAncestorOf(focused)) _overlayInitialFocus?.Focus(NavigationMethod.Unspecified);
    }

    private void Shortcut_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;
        var tag = button.Tag as string;
        if (string.Equals(tag, "Tasks", StringComparison.OrdinalIgnoreCase)) { NavigateToPage("Tasks"); return; }
        if (string.Equals(tag, "Nova", StringComparison.OrdinalIgnoreCase)) { ShowNovaFlyout(button); return; }
        if (tag is not null) NavigateToPage(tag);
    }

    private void ShowNovaFlyout(Button button)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        header.Children.Add(new TextBlock { Text = "Nova", FontSize = 18, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        var settings = new Button { Content = "设置", Classes = { "subtle" } };
        Grid.SetColumn(settings, 1);
        header.Children.Add(settings);
        var panel = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 12, Width = 420, Height = Math.Clamp(Bounds.Height - 110, 300, 650) };
        panel.Children.Add(header);
        var chat = new NovaChatView();
        Grid.SetRow(chat, 1);
        panel.Children.Add(chat);
        var flyout = new Flyout { Content = panel, Placement = PlacementMode.BottomEdgeAlignedRight };
        settings.Click += (_, _) => { flyout.Hide(); NavigateToPage("Nova"); };
        flyout.ShowAt(button);
    }

    private void NavigationToggle_Click(object? sender, RoutedEventArgs e) =>
        SetNavigationPaneOpen(!IsNavigationPaneOpen);

    private void NavigationDismiss_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        SetNavigationPaneOpen(false);
        e.Handled = true;
    }

    public void SetNavigationPaneOpen(bool open)
    {
        IsNavigationPaneOpen = open;
        if (_navigationPane is not null)
        {
            _navigationPane.Width = open ? 232 : 48;
            _navigationPane.Classes.Set("expanded", open);
        }
        if (_navigationDismissLayer is not null) _navigationDismissLayer.IsVisible = open;
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.ClickCount == 1) BeginMoveDrag(e);
        e.Handled = true;
    }

    private void MinimizeButton_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseButton_Click(object? sender, RoutedEventArgs e) => Close();
}
