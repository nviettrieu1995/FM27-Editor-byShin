using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Main application shell with live FM27 auto-loader, unified Ctrl+K search, Undo/Redo, Save, VI/EN, and workspace tabs.</summary>
public sealed class MainShellWindow : Window
{
    public WorkspaceState State { get; }
    readonly Dictionary<int, (Button TabBtn, PlayerProfileEditorView View)> _playerTabs = [];
    readonly StackPanel _railPanel = new() { Spacing = 4, Margin = new Thickness(14, 12) };
    readonly Border _railFooterCard = new() { Margin = new Thickness(14, 0, 14, 14) };
    readonly WrapPanel _playerTabStrip = new() { ItemSpacing = 6, LineSpacing = 6 };
    readonly Border _playerTabStripHost = new() { IsVisible = false, Padding = new Thickness(12, 6), BorderThickness = new Thickness(0, 0, 0, 1) };
    readonly List<(int Idx, Button Btn, Border Strip)> _navButtons = [];
    readonly ContentControl _sectionHost = new();
    readonly TextBlock _statusText = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 };
    readonly TextBlock _dirtyBadge = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.AccentAmber, VerticalAlignment = VerticalAlignment.Center };
    readonly Button _dirtyBadgeBtn = new() { Classes = { "ghost" }, Height = 24, Padding = new Thickness(8, 1), VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _freezeBadge = new() { FontSize = 11.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    readonly Button _freezeBadgeBtn = new() { Classes = { "ghost" }, Height = 24, Padding = new Thickness(8, 1), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
    Button? _compareTrayBtn;
    readonly Border _diffOverlay = new()
    {
        IsVisible = false,
        Width = 540,
        MaxHeight = 420,
        Margin = new Thickness(18, 0, 0, 42),
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Bottom,
        CornerRadius = new CornerRadius(10),
        BorderThickness = new Thickness(1.2),
        Padding = new Thickness(14, 12),
    };
    readonly TextBlock _toastText = new() { FontSize = 12.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 560, TextWrapping = TextWrapping.Wrap };
    readonly Border _toastBanner = new()
    {
        IsVisible = false,
        IsHitTestVisible = false,
        CornerRadius = new CornerRadius(8),
        BorderThickness = new Thickness(1.5),
        Padding = new Thickness(14, 9),
        Margin = new Thickness(0, 0, 18, 40),
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Bottom,
    };
    readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(3.2) };
    Button? _searchBtn;
    Button? _loadLiveBtn;
    Button? _topEditionBtn;
    Button? _editionBtn;
    Button? _footerLangBtn;
    MenuItem? _langMenuViItem;
    MenuItem? _langMenuEnItem;
    MenuItem? _langMenuPickerItem;
    Button? _undoBtn;
    Button? _redoBtn;
    Button? _saveBtn;
    Border? _topDivider;
    bool _autoConnectLiveEnabled;
    Avalonia.Controls.Shapes.Ellipse? _modeDot;
    Action? _applyChromeTheme;
    DateTime _editionSwitchConfirmArmedUntil = DateTime.MinValue;
    DateTime _closeConfirmArmedUntil = DateTime.MinValue;

    int _activeSectionIdx = 3; // Tactics & Data Hub default
    int? _activePlayerId;
    bool _isConnectingLive;
    bool _hasEnteredWorkspace;
    bool _firstTimeLanguagePickerActive;
    bool _firstTimeOnboardingActive;
    bool _onboardingPausedForLiveTools;
    bool _desktopGameDetected;
    bool _hasProbedStartupUsbOnce;
    bool _pendingForceUsbRescan;
    string? _lastConnectionError;
    readonly Border _onboardingOverlay = new() { IsVisible = false, IsHitTestVisible = true };

    DateOnly? _detectedNewerGameDate;
    int _dateCheckInFlight;
    readonly DispatcherTimer _liveDateTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    bool _isWindowOpened;
    bool _isClosed;
    bool _suppressNextDisconnectToast;
    int _waitingUsbPollInFlight;
    string _lastWaitingUsbSignature = "";
    readonly DispatcherTimer _waitingUsbPollTimer = new() { Interval = TimeSpan.FromSeconds(3) };

    PlayersBrowserView? _playersView;
    ClubsAndWorldView? _clubsView;
    SquadBuilderView? _squadBuilderView;
    TacticsRatingView? _tacticsView;
    ScoutingHubView? _scoutingView;
    LiveToolsView? _liveToolsView;
    RegenLabView? _regenLabView;
    IDisposable? _locSub;

    public MainShellWindow() : this(new WorkspaceState(), suppressAutoOnboarding: false, autoConnectLive: true) { }

    public MainShellWindow(WorkspaceState state, bool suppressAutoOnboarding = false, bool autoConnectLive = true)
    {
        State = state;
        _autoConnectLiveEnabled = autoConnectLive;
        _firstTimeLanguagePickerActive = !suppressAutoOnboarding && !State.Preferences.LanguageChosen;
        _firstTimeOnboardingActive = !suppressAutoOnboarding && !State.Preferences.OnboardingCompleted;
        if (_firstTimeOnboardingActive || _firstTimeLanguagePickerActive) _activeSectionIdx = 0;
        _hasEnteredWorkspace = State.World.Players.Count > 0 && !_firstTimeOnboardingActive && !_firstTimeLanguagePickerActive;
        Loc.SetLanguage(state.Preferences.Language);
        OriginTheme.SetMode(state.Preferences.Theme);
        MediaAssetResolver.SetCustomDirectory(state.Preferences.GraphicsDirectory);
        MediaAssetResolver.EnsureIndexedAsync();

        Title = "ShinryoFM27-Origin";
        Width = 1480;
        Height = 920;
        MinWidth = 1080;
        MinHeight = 680;
        Background = OriginTheme.CanvasBg;

        BuildLayout();
        RefreshStatusBar();

        Opened += (_, _) =>
        {
            _isWindowOpened = true;
            _liveDateTimer.Start();
            SyncWaitingUsbPollTimer();
            // Never auto-attach and yank away the Start Hub / Onboarding mode picker before the user confirms Desktop vs FM Touch.
            // Instead run a fast read-only readiness probe so live status lights update calmly in place.
            if (_autoConnectLiveEnabled && !State.World.IsLiveProcess && State.LiveSession is null)
            {
                Dispatcher.UIThread.Post(() => _ = ProbeStartupReadinessAsync(forceUsb: true));
            }
        };

        Activated += (_, _) => CheckLiveGameDateAsync(forceEvenIfInactive: true);
        _liveDateTimer.Tick += (_, _) => CheckLiveGameDateAsync(forceEvenIfInactive: false);
        _waitingUsbPollTimer.Tick += (_, _) => _ = ProbeStartupReadinessAsync();

        void OnAssetsIndexed()
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (_isClosed) return;
                if (_firstTimeOnboardingActive && !_firstTimeLanguagePickerActive)
                    RefreshOnboardingOverlay();
            });
        }
        MediaAssetResolver.AssetsIndexed += OnAssetsIndexed;

        void OnWorldReloaded()
        {
            _detectedNewerGameDate = null;
            SyncWaitingUsbPollTimer();
            RefreshStatusBar();
            RebindPlayerTabsForWorld();
            RefreshSidebarFooter();
            UpdateLoadLiveButtonStyle();
        }
        void OnLiveDisconnected()
        {
            SyncWaitingUsbPollTimer();
            RefreshStatusBar();
            RefreshSidebarFooter();
            UpdateLoadLiveButtonStyle();
            if (_suppressNextDisconnectToast)
            {
                _suppressNextDisconnectToast = false;
                return;
            }
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            State.NotifyToast(State.IsTouchMode
                ? Loc.T($"FM Touch USB connection lost — reconnect the cable and press {reloadKey}.", $"Mất kết nối USB FM Touch — hãy kiểm tra lại cáp USB rồi bấm {reloadKey}.")
                : Loc.T($"FM27 process closed or save unloaded — press {reloadKey} after reopening a save.", $"FM27 đã tắt hoặc thoát save — hãy mở lại save rồi bấm {reloadKey} để kết nối lại."), isWarning: true);
        }
        void OnUsbDevicesChanged()
        {
            if (_isClosed || _firstTimeLanguagePickerActive) return;
            RefreshOnboardingOverlay();
            if (!IsShowingWorkspaceContent && _activeSectionIdx != 5)
                SelectSection(_activeSectionIdx);
        }
        void OnEditionModeChanged()
        {
            _detectedNewerGameDate = null;
            _lastConnectionError = null;
            UpdateEditionSwitchChrome();
            UpdateLoadLiveButtonStyle();
            RefreshStatusBar();
            RefreshSidebarFooter();
            RefreshOnboardingOverlay();
            if (!IsShowingWorkspaceContent && _activeSectionIdx != 5)
                SelectSection(_activeSectionIdx);
            SyncWaitingUsbPollTimer();
            if (_isWindowOpened && _autoConnectLiveEnabled && State.LiveSession is null && State.World.Players.Count == 0 && !IsShowingWorkspaceContent && _activeSectionIdx != 5)
                _ = ProbeStartupReadinessAsync(forceUsb: State.IsTouchMode);
        }
        void OnConnectionBusyChanged()
        {
            bool busy = State.IsConnectingLive || _isConnectingLive || State.IsLedgerBusy;
            if (_loadLiveBtn is not null) _loadLiveBtn.IsEnabled = !busy;
            if (_topEditionBtn is not null) _topEditionBtn.IsEnabled = !busy;
            if (_editionBtn is not null) _editionBtn.IsEnabled = !busy;
            UpdateLoadLiveButtonStyle();
            SyncWaitingUsbPollTimer();
        }
        State.WorldReloaded += OnWorldReloaded;
        State.LiveSessionDisconnected += OnLiveDisconnected;
        State.EditionModeChanged += OnEditionModeChanged;
        State.ConnectionBusyChanged += OnConnectionBusyChanged;
        State.UsbDevicesChanged += OnUsbDevicesChanged;
        State.Ledger.Changed += RefreshStatusBar;
        State.LedgerBusyChanged += RefreshStatusBar;
        State.LedgerBusyChanged += OnConnectionBusyChanged;
        State.TacticsStateChanged += RefreshSidebarFooter;
        State.FreezeStateChanged += RefreshStatusBar;
        State.CompareTrayChanged += RefreshCompareTrayButton;
        State.ToastRequested += ShowToast;
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            _toastBanner.IsVisible = false;
        };

        Closing += (_, e) =>
        {
            if (e.IsProgrammatic) return;
            if (State.IsLedgerBusy)
            {
                e.Cancel = true;
                State.NotifyToast(Loc.T(
                    "USB RAM write/undo is in progress — wait a moment before closing so your save stays intact.",
                    "Đang ghi/hoàn tác RAM qua USB — hãy đợi xong trước khi đóng ứng dụng để tránh lỗi save."), isWarning: true);
                return;
            }
            if (_isConnectingLive || State.IsConnectingLive)
            {
                e.Cancel = true;
                State.NotifyToast(Loc.T(
                    "Connecting to game memory — wait a moment before closing.",
                    "Đang kết nối bộ nhớ game — hãy đợi hoàn tất rồi mới đóng ứng dụng."), isWarning: true);
                return;
            }
            if (State.Ledger.PendingCount > 0 && DateTime.UtcNow > _closeConfirmArmedUntil)
            {
                e.Cancel = true;
                _closeConfirmArmedUntil = DateTime.UtcNow.AddSeconds(4.5);
                State.NotifyToast(Loc.T(
                    $"{State.Ledger.PendingCount} unsaved edit(s) pending! Click Close again within 4s to discard and exit.",
                    $"Đang có {State.Ledger.PendingCount} thay đổi chưa lưu! Bấm Đóng lần nữa trong 4 giây để xác nhận bỏ & thoát."), isWarning: true);
            }
        };

        Closed += (_, _) =>
        {
            _isClosed = true;
            _isWindowOpened = false;
            _toastTimer.Stop();
            _liveDateTimer.Stop();
            _waitingUsbPollTimer.Stop();
            MediaAssetResolver.AssetsIndexed -= OnAssetsIndexed;
            State.WorldReloaded -= OnWorldReloaded;
            State.LiveSessionDisconnected -= OnLiveDisconnected;
            State.EditionModeChanged -= OnEditionModeChanged;
            State.ConnectionBusyChanged -= OnConnectionBusyChanged;
            State.UsbDevicesChanged -= OnUsbDevicesChanged;
            State.Ledger.Changed -= RefreshStatusBar;
            State.LedgerBusyChanged -= RefreshStatusBar;
            State.LedgerBusyChanged -= OnConnectionBusyChanged;
            State.TacticsStateChanged -= RefreshSidebarFooter;
            State.FreezeStateChanged -= RefreshStatusBar;
            State.CompareTrayChanged -= RefreshCompareTrayButton;
            State.ToastRequested -= ShowToast;
            _locSub?.Dispose();
            _locSub = null;
            _playersView?.Detach();
            _clubsView?.Detach();
            _squadBuilderView?.Detach();
            _tacticsView?.Detach();
            _scoutingView?.Detach();
            _liveToolsView?.Detach();
            _regenLabView?.Detach();
            State.Dispose();
        };

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _diffOverlay.IsVisible)
            {
                TogglePendingDiffInspector(false);
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F1)
            {
                if (!_firstTimeLanguagePickerActive)
                    _ = OpenHelpShortcutsAsync();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F5)
            {
                if (!(_firstTimeLanguagePickerActive || (_firstTimeOnboardingActive && !_onboardingPausedForLiveTools)))
                    _ = RequestReloadLiveFm27Async();
                e.Handled = true;
                return;
            }
            if (e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return;
            bool hasActionMod = OperatingSystem.IsMacOS()
                ? e.KeyModifiers.HasFlag(KeyModifiers.Meta) || e.KeyModifiers.HasFlag(KeyModifiers.Control)
                : e.KeyModifiers.HasFlag(KeyModifiers.Control);
            if (!hasActionMod) return;

            bool insideTextInput = FocusManager?.GetFocusedElement() is Control fc
                && (fc is TextBox || fc is NumericUpDown || fc.GetVisualAncestors().OfType<TextBox>().Any() || fc.GetVisualAncestors().OfType<NumericUpDown>().Any());
            bool onboardingBlocking = _firstTimeLanguagePickerActive || (_firstTimeOnboardingActive && !_onboardingPausedForLiveTools);

            switch (e.Key)
            {
                case Key.R:
                    if (!onboardingBlocking) _ = RequestReloadLiveFm27Async();
                    e.Handled = true;
                    break;
                case Key.K:
                    if (!onboardingBlocking && State.World.Players.Count > 0) _ = OpenQuickJumpAsync();
                    e.Handled = true;
                    break;
                case Key.D:
                    if (!onboardingBlocking && State.World.Players.Count > 0) _ = OpenCompareTrayDialogAsync();
                    e.Handled = true;
                    break;
                case Key.W:
                    if (!onboardingBlocking && _activePlayerId is { } closePid && _playerTabs.Remove(closePid))
                    {
                        SelectSection(_activeSectionIdx);
                        RebuildPlayerTabStrip();
                        e.Handled = true;
                    }
                    break;
                case Key.Tab:
                    if (!onboardingBlocking && _playerTabs.Count > 0)
                    {
                        var keys = _playerTabs.Keys.ToList();
                        int cur = _activePlayerId is { } ap ? keys.IndexOf(ap) : -1;
                        int nextIdx = (cur + 1) % keys.Count;
                        if (State.World.Players.FirstOrDefault(p => p.Id == keys[nextIdx]) is { } nextP)
                            OpenPlayerProfile(nextP);
                        e.Handled = true;
                    }
                    break;
                case Key.Z:
                    if (insideTextInput) return;
                    if (!onboardingBlocking && State.World.Players.Count > 0)
                    {
                        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                        {
                            if (State.Ledger.CanRedo) _ = RunSafeAsync(PerformRedoAsync);
                        }
                        else if (State.Ledger.CanUndo)
                        {
                            _ = RunSafeAsync(PerformUndoAsync);
                        }
                    }
                    e.Handled = true;
                    break;
                case Key.Y:
                    if (insideTextInput) return;
                    if (!onboardingBlocking && State.World.Players.Count > 0 && State.Ledger.CanRedo)
                        _ = RunSafeAsync(PerformRedoAsync);
                    e.Handled = true;
                    break;
                case Key.S:
                    if (!onboardingBlocking && State.World.Players.Count > 0)
                        _ = RunSafeAsync(PerformCommitPendingEditsAsync);
                    e.Handled = true;
                    break;
                case Key.D1: if (!onboardingBlocking && State.World.Players.Count > 0) EnterSection(0); e.Handled = true; break;
                case Key.D2: if (!onboardingBlocking && State.World.Players.Count > 0) EnterSection(1); e.Handled = true; break;
                case Key.D3: if (!onboardingBlocking && State.World.Players.Count > 0) EnterSection(2); e.Handled = true; break;
                case Key.D4: if (!onboardingBlocking && State.World.Players.Count > 0) EnterSection(3); e.Handled = true; break;
                case Key.D5: if (!onboardingBlocking && State.World.Players.Count > 0) EnterSection(4); e.Handled = true; break;
                case Key.D6:
                    if (_firstTimeLanguagePickerActive)
                    {
                        e.Handled = true;
                        break;
                    }
                    if (_firstTimeOnboardingActive)
                    {
                        _onboardingPausedForLiveTools = true;
                        RefreshOnboardingOverlay();
                    }
                    SelectSection(5);
                    e.Handled = true;
                    break;
                case Key.D7: if (!onboardingBlocking && State.World.Players.Count > 0) EnterSection(6); e.Handled = true; break;
            }
        };
    }

    void BuildLayout()
    {
        // Top Header Bar
        _modeDot = new Avalonia.Controls.Shapes.Ellipse
        {
            Width = 8,
            Height = 8,
            Fill = OriginTheme.AccentCyan,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var brandTitle = new TextBlock
        {
            Text = "SHINRYO FM27",
            FontSize = 14,
            FontWeight = FontWeight.Black,
            Foreground = OriginTheme.TextPrimary,
            LetterSpacing = 0.6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _topEditionBtn = new Button
        {
            Name = "TopEditionSwitchBtn",
            Height = 24,
            Padding = new Thickness(9, 1),
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            CornerRadius = new CornerRadius(12),
            Classes = { "chip" },
            VerticalAlignment = VerticalAlignment.Center,
        };
        _topEditionBtn.Click += (_, _) => ToggleEditionMode();

        var brandBadge = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            Children =
            {
                _modeDot,
                brandTitle,
                OriginTheme.Pill("v3.11.2", OriginTheme.AccentCyan, 10.5),
                _topEditionBtn,
            },
        };

        var searchPlaceholder = new TextBlock
        {
            FontSize = 12.5,
            Foreground = OriginTheme.TextMuted,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var searchKbdText = new TextBlock
        {
            Text = OperatingSystem.IsMacOS() ? "⌘K" : "Ctrl+K",
            FontSize = 10.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = OriginTheme.TextSecondary,
        };
        var searchKbdBadge = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = searchKbdText,
        };
        _searchBtn = new Button
        {
            MinWidth = 280,
            MaxWidth = 420,
            Height = 34,
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = OriginTheme.RailBg,
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 9,
                Children =
                {
                    OriginTheme.NavGlyph("M15.5,14H14.71L14.43,13.73A6.5,6.5 0 1,0 13.73,14.43L14,14.71V15.5L19,20.5L20.5,19L15.5,14M9.5,14A4.5,4.5 0 1,1 14,9.5A4.5,4.5 0 0,1 9.5,14Z", OriginTheme.TextMuted, 14),
                    SetCol(searchPlaceholder, 1),
                    SetCol(searchKbdBadge, 2),
                },
            },
        };
        _searchBtn.Click += async (_, _) => await RunSafeAsync(async () => { if (State.World.Players.Count > 0) await OpenQuickJumpAsync(); });

        _loadLiveBtn = new Button { Height = 32, Classes = { "accent" } };
        _loadLiveBtn.Click += async (_, _) => await RunSafeAsync(RequestReloadLiveFm27Async);

        _undoBtn = new Button { Height = 32, Classes = { "ghost" } };
        _undoBtn.Click += async (_, _) => await RunSafeAsync(PerformUndoAsync);

        _redoBtn = new Button { Height = 32, Classes = { "ghost" } };
        _redoBtn.Click += async (_, _) => await RunSafeAsync(PerformRedoAsync);

        _saveBtn = new Button { Height = 32, Classes = { "primary-emerald" } };
        _saveBtn.Click += async (_, _) => await RunSafeAsync(PerformCommitPendingEditsAsync);

        _dirtyBadgeBtn.Content = _dirtyBadge;
        _dirtyBadgeBtn.Click += (_, _) => TogglePendingDiffInspector();

        _freezeBadgeBtn.Content = _freezeBadge;
        _freezeBadgeBtn.Click += (_, _) =>
        {
            if (State.Freezes.Entries.Count == 0) return;
            if (State.IsDisconnectedLiveWorld || (!State.IsSandboxMode && State.LiveSession is null))
            {
                string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
                string gameName = State.IsTouchMode ? "FM Touch USB" : "FM27";
                State.NotifyToast(Loc.T($"{gameName} disconnected — press {reloadKey} to reconnect before resuming Auto-Freeze.", $"Đã mất kết nối {gameName} — hãy bấm {reloadKey} để kết nối lại trước khi bật Tự giữ."), isWarning: true);
                return;
            }
            bool next = !State.AutoFreezeEnabled;
            State.SetAutoFreeze(next);
            int sec = State.IsUsbLiveSession || State.IsTouchMode ? 4 : 2;
            State.NotifyToast(next
                ? Loc.T($"Auto-freeze resumed (every {sec}s).", $"Đã bật lại Tự giữ thể lực (mỗi {sec} giây).")
                : Loc.T("Auto-freeze paused.", "Đã tạm dừng Tự giữ thể lực."));
        };

        var clearPinsItem = new MenuItem { Header = Loc.T("Clear Compare Pins", "Xóa ghim so sánh") };
        clearPinsItem.Click += (_, _) => State.ClearComparePins();
        _compareTrayBtn = new Button
        {
            Height = 30,
            Classes = { "chip" },
            IsVisible = false,
            Foreground = OriginTheme.AccentCyan,
            ContextMenu = new ContextMenu { Items = { clearPinsItem } },
        };
        _compareTrayBtn.Click += async (_, _) => await RunSafeAsync(OpenCompareTrayDialogAsync);
        RefreshCompareTrayButton();

        _langMenuViItem = new MenuItem { Header = "Tiếng Việt" };
        _langMenuViItem.Click += (_, _) => SwitchLanguage(UiLanguage.Vietnamese);
        _langMenuEnItem = new MenuItem { Header = "English" };
        _langMenuEnItem.Click += (_, _) => SwitchLanguage(UiLanguage.English);
        _langMenuPickerItem = new MenuItem { Header = Loc.T("Open Flag Language Picker…", "Mở bảng chọn cờ ngôn ngữ…") };
        _langMenuPickerItem.Click += (_, _) => ReopenLanguagePicker();

        _footerLangBtn = new Button
        {
            Name = "FooterLangBtn",
            Height = 26,
            Padding = new Thickness(9, 2),
            Classes = { "chip" },
            ContextMenu = new ContextMenu
            {
                Items =
                {
                    _langMenuViItem,
                    _langMenuEnItem,
                    new Separator(),
                    _langMenuPickerItem,
                },
            },
        };
        var themeBtn = new Button { Height = 26, MinWidth = 44, Padding = new Thickness(8, 2), FontSize = 11.5, Classes = { "ghost" } };
        _editionBtn = new Button { Name = "EditionSwitchBtn", Height = 26, MinWidth = 86, Padding = new Thickness(9, 2), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Classes = { "ghost" } };
        var graphicsBtn = new Button { Height = 26, Padding = new Thickness(9, 2), FontSize = 11.5, Classes = { "ghost" } };
        var guideBtn = new Button { Height = 26, Padding = new Thickness(9, 2), FontSize = 11.5, Classes = { "ghost" } };

        _editionBtn.Click += (_, _) => ToggleEditionMode();

        _footerLangBtn.Click += (_, _) =>
            SwitchLanguage(Loc.IsVi ? UiLanguage.English : UiLanguage.Vietnamese);

        themeBtn.Click += (_, _) =>
        {
            var next = OriginTheme.IsDark ? UiThemeMode.Light : UiThemeMode.Dark;
            OriginTheme.SetMode(next);
            themeBtn.Content = OriginTheme.IsDark ? Loc.T("Dark", "Tối") : Loc.T("Light", "Sáng");
            State.Preferences.Theme = next;
            State.Preferences.Save();
            _applyChromeTheme?.Invoke();
            RebuildWorkspaceTabs();
            RefreshStatusBar();
            RefreshOnboardingOverlay();
            if (_diffOverlay.IsVisible) RefreshDiffInspector();
        };

        _locSub?.Dispose();
        _locSub = Loc.Bind(() =>
        {
            searchPlaceholder.Text = Loc.T("Quick jump player or club…", "Tìm nhanh cầu thủ hoặc CLB…");
            clearPinsItem.Header = Loc.T("Clear Compare Pins", "Xóa ghim so sánh");
            UpdateEditionSwitchChrome();
            UpdateLoadLiveButtonStyle();
            RefreshCompareTrayButton();
            RefreshStatusBar();
            UpdateLanguageChrome();
            themeBtn.Content = OriginTheme.IsDark ? Loc.T("Dark", "Tối") : Loc.T("Light", "Sáng");
            graphicsBtn.Content = Loc.T("Faces/Logos…", "Ảnh/Logo…");
            guideBtn.Content = Loc.T("Guide", "Hướng dẫn");
        });
        guideBtn.Click += async (_, _) => await RunSafeAsync(() => OpenOnboardingAsync(State.World.Players.Count > 0 ? 2 : 0));
        graphicsBtn.Click += async (_, _) => await RunSafeAsync(PickGraphicsFolderAsync);

        var helpBtn = new Button { Content = "?", Height = 26, Width = 28, Padding = new Thickness(0), FontSize = 11.5, Classes = { "ghost" } };
        helpBtn.Click += async (_, _) => await RunSafeAsync(OpenHelpShortcutsAsync);

        _topDivider = new Border
        {
            Width = 1,
            Height = 18,
            Background = OriginTheme.BorderSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0),
        };

        // TopBar: Left = Brand ONLY | Center = Search | Right = Undo/Redo/Save + Reload FM27
        var topBar = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(20, 10),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 16,
                Children =
                {
                    brandBadge,
                    SetCol(_searchBtn, 1),
                    SetCol(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _compareTrayBtn!, _undoBtn, _redoBtn, _saveBtn, _topDivider, _loadLiveBtn } }, 2),
                },
            },
        };

        RebuildWorkspaceTabs();

        var railContent = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        railContent.Children.Add(new ScrollViewer { Content = _railPanel });
        Grid.SetRow(_railFooterCard, 1);
        railContent.Children.Add(_railFooterCard);
        RefreshSidebarFooter();

        var rail = new Border
        {
            Width = 232,
            Background = OriginTheme.RailBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = railContent,
        };

        _playerTabStripHost.Background = OriginTheme.RailBg;
        _playerTabStripHost.BorderBrush = OriginTheme.BorderSubtle;
        _playerTabStripHost.Child = _playerTabStrip;

        var contentArea = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        contentArea.Children.Add(_playerTabStripHost);
        Grid.SetRow(_sectionHost, 1);
        contentArea.Children.Add(_sectionHost);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        body.Children.Add(rail);
        Grid.SetColumn(contentArea, 1);
        body.Children.Add(contentArea);

        var footerDivider = new Border
        {
            Width = 1,
            Height = 14,
            Background = OriginTheme.BorderSubtle,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0),
        };

        // Footer bar: Left = live connection status + save badge | Right = utility strip moved out of TopBar
        var statusBar = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(16, 6),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                        ColumnSpacing = 10,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children = { _statusText, SetCol(_dirtyBadgeBtn, 1), SetCol(_freezeBadgeBtn, 2) },
                    },
                    SetCol(new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 4,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children = { graphicsBtn, _footerLangBtn!, themeBtn, _editionBtn!, footerDivider, guideBtn, helpBtn },
                    }, 1),
                },
            },
        };

        _applyChromeTheme = () =>
        {
            Background = OriginTheme.CanvasBg;
            topBar.Background = OriginTheme.SurfaceBg;
            topBar.BorderBrush = OriginTheme.BorderSubtle;
            brandTitle.Foreground = OriginTheme.TextPrimary;
            if (_searchBtn is not null) _searchBtn.Background = OriginTheme.RailBg;
            searchPlaceholder.Foreground = OriginTheme.TextMuted;
            searchKbdBadge.Background = OriginTheme.SurfaceBg;
            searchKbdBadge.BorderBrush = OriginTheme.BorderSubtle;
            searchKbdText.Foreground = OriginTheme.TextSecondary;
            if (_topDivider is not null) _topDivider.Background = OriginTheme.BorderSubtle;
            rail.Background = OriginTheme.RailBg;
            rail.BorderBrush = OriginTheme.BorderSubtle;
            _playerTabStripHost.Background = OriginTheme.RailBg;
            _playerTabStripHost.BorderBrush = OriginTheme.BorderSubtle;
            footerDivider.Background = OriginTheme.BorderSubtle;
            statusBar.Background = OriginTheme.SurfaceBg;
            statusBar.BorderBrush = OriginTheme.BorderSubtle;
            _statusText.Foreground = OriginTheme.TextMuted;
            if (_compareTrayBtn is not null) _compareTrayBtn.Foreground = OriginTheme.AccentCyan;
            UpdateEditionSwitchChrome();
            UpdateLanguageChrome();
            RefreshSidebarFooter();
        };

        _toastBanner.Child = _toastText;
        Grid.SetRowSpan(_toastBanner, 3);
        Grid.SetRowSpan(_diffOverlay, 3);
        Grid.SetRowSpan(_onboardingOverlay, 3);

        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Children = { topBar, SetRow(body, 1), SetRow(statusBar, 2), _onboardingOverlay, _diffOverlay, _toastBanner },
        };
        RefreshOnboardingOverlay();
    }

    void RebuildWorkspaceTabs()
    {
        _playersView?.Detach();
        _clubsView?.Detach();
        _squadBuilderView?.Detach();
        _tacticsView?.Detach();
        _scoutingView?.Detach();
        _liveToolsView?.Detach();
        _regenLabView?.Detach();

        _playersView = new PlayersBrowserView(State, OpenPlayerProfile, OpenTestInXi);
        _clubsView = new ClubsAndWorldView(
            State,
            OpenPlayerProfile,
            openGoldenGenForNation: nat =>
            {
                EnterSection(6);
                _regenLabView?.OpenGoldenGenerationForNation(nat);
            },
            openScoutNationU21: nat =>
            {
                EnterSection(4);
                _scoutingView?.OpenSearchForNationWonderkids(nat);
            });
        _squadBuilderView = new SquadBuilderView(State, OpenPlayerProfile, () => SelectSection(3));
        _tacticsView = new TacticsRatingView(
            State,
            OpenPlayerProfile,
            findInScouting: (slot, role, youth) =>
            {
                EnterSection(4);
                _scoutingView?.OpenSearchForSlot(slot, role, youth);
            });
        _scoutingView = new ScoutingHubView(State, OpenPlayerProfile, OpenTestInXi);
        _liveToolsView = new LiveToolsView(State, RefreshAfterLedgerMutation, world =>
        {
            if (!_isClosed)
                OnExternalLiveSessionConnected(world);
        });
        _regenLabView = new RegenLabView(State, OpenPlayerProfile);

        // Refresh open player tabs so theme/language toggles update cleanly
        foreach (int tabPid in _playerTabs.Keys.ToArray())
        {
            var p = State.World.Players.FirstOrDefault(x => x.Id == tabPid);
            if (p is not null)
                _playerTabs[tabPid] = (_playerTabs[tabPid].TabBtn, new PlayerProfileEditorView(State, p, OpenTestInXi));
            else
                _playerTabs.Remove(tabPid);
        }

        _railPanel.Children.Clear();
        _navButtons.Clear();

        void AddSectionHeader(string en, string vi) => _railPanel.Children.Add(new TextBlock
        {
            Text = Loc.T(en, vi).ToUpperInvariant(),
            FontSize = 10.5,
            FontWeight = FontWeight.Bold,
            Foreground = OriginTheme.TextMuted,
            LetterSpacing = 0.8,
            Margin = new Thickness(10, 14, 8, 4),
        });

        void AddNav(string en, string vi, int idx, string glyphPath)
        {
            var strip = new Border
            {
                Width = 3,
                Height = 16,
                CornerRadius = new CornerRadius(2),
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var icon = OriginTheme.NavGlyph(glyphPath, OriginTheme.TextSecondary, 15);
            var text = new TextBlock
            {
                Text = Loc.T(en, vi),
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var btn = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children = { strip, icon, text },
                },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Height = 40,
                Classes = { "nav-btn" },
                Tag = idx,
            };
            int target = idx;
            btn.Click += (_, _) => SelectSection(target);
            _navButtons.Add((idx, btn, strip));
            _railPanel.Children.Add(btn);
        }

        AddSectionHeader("Squad & World", "Đội hình & Dữ liệu");
        AddNav("Players", "Cầu thủ", 0, "M16,17V19H2V17S2,13 9,13 16,17 16,17M12.5,7.5A3.5,3.5 0 1,0 9,11A3.5,3.5 0 0,0 12.5,7.5M15.94,13A5.32,5.32 0 0,1 18,17V19H22V17S22,13.37 15.94,13M15,4A3.39,3.39 0 0,0 13.07,4.59A5,5 0 0,1 13.07,10.41A3.39,3.39 0 0,0 15,11A3.5,3.5 0 0,0 18.5,7.5A3.5,3.5 0 0,0 15,4Z");
        AddNav("Clubs & World", "CLB & Thế giới", 1, "M12,2L2,7V9H22V7M4,11V18H7V11M10.5,11V18H13.5V11M17,11V18H20V11M2,20V22H22V20H2Z");

        AddSectionHeader("Tactics & Scouting", "Chiến thuật & Tuyển trạch");
        AddNav("Squad Builder", "Xếp đội hình", 2, "M3,3H21V21H3V3M5,5V19H19V5H5M12,7A2,2 0 0,1 14,9A2,2 0 0,1 12,11A2,2 0 0,1 10,9A2,2 0 0,1 12,7M7,14A2,2 0 0,1 9,16A2,2 0 0,1 7,18A2,2 0 0,1 5,16A2,2 0 0,1 7,14M17,14A2,2 0 0,1 19,16A2,2 0 0,1 17,18A2,2 0 0,1 15,16A2,2 0 0,1 17,14Z");
        AddNav("Tactics & Data Hub", "Đánh giá chiến thuật", 3, "M3,13H7V21H3V13M10,7H14V21H10V7M17,2H21V21H17V2Z");
        AddNav("Scouting Hub", "Tuyển trạch", 4, "M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2M12,20A8,8 0 0,1 4,12A8,8 0 0,1 12,4A8,8 0 0,1 20,12A8,8 0 0,1 12,20M12,7A5,5 0 0,0 7,12A5,5 0 0,0 12,17A5,5 0 0,0 17,12A5,5 0 0,0 12,7M12,15A3,3 0 0,1 9,12A3,3 0 0,1 12,9A3,3 0 0,1 15,12A3,3 0 0,1 12,15Z");
        AddNav("Regen & Wonderkids", "Lò Đào tạo & Regen", 6, "M12,2L14.8,8.5L22,9.3L16.5,14L18.2,21L12,17.3L5.8,21L7.5,14L2,9.3L9.2,8.5L12,2Z");

        AddSectionHeader("Live Tools", "Kết nối & Tiện ích");
        AddNav("Live Tools", "Công cụ Live", 5, "M7,2V13H10V22L17,10H13L17,2H7Z");

        if (_activePlayerId is { } pid && _playerTabs.TryGetValue(pid, out var pEntry))
        {
            _sectionHost.Content = pEntry.View;
            UpdateSidebarHighlight();
        }
        else
            SelectSection(_activeSectionIdx);

        RebuildPlayerTabStrip();
        RefreshSidebarFooter();
    }

    bool IsShowingWorkspaceContent => State.World.Players.Count > 0 && _hasEnteredWorkspace;

    public void EnterSection(int index)
    {
        if (_firstTimeOnboardingActive)
            CompleteFirstTimeOnboarding(enterPlayersIfLoaded: false);
        else if (State.World.Players.Count > 0)
            _hasEnteredWorkspace = true;
        SelectSection(index);
    }

    public void SelectSection(int index)
    {
        _activePlayerId = null;
        _activeSectionIdx = Math.Clamp(index, 0, 6);
        bool showWaitingView = State.World.Players.Count == 0 && _activeSectionIdx != 5;
        _sectionHost.Content = showWaitingView
            ? BuildWaitingForLiveView()
            : (_firstTimeOnboardingActive && !_onboardingPausedForLiveTools && State.World.Players.Count > 0
                ? _playersView
                : _activeSectionIdx switch
                {
                    0 => _playersView,
                    1 => _clubsView,
                    2 => _squadBuilderView,
                    3 => _tacticsView,
                    4 => _scoutingView,
                    6 => _regenLabView,
                    _ => _liveToolsView,
                });

        bool hasData = State.World.Players.Count > 0;
        foreach (var (idx, btn, strip) in _navButtons)
        {
            btn.Classes.Clear();
            btn.Classes.Add("nav-btn");
            bool unlocked = hasData || idx == 5;
            btn.IsEnabled = unlocked;
            btn.Opacity = unlocked ? 1.0 : 0.35;
            bool isActive = !showWaitingView && idx == _activeSectionIdx;
            if (isActive) btn.Classes.Add("nav-active");
            strip.Background = isActive ? OriginTheme.AccentCyan : Brushes.Transparent;
        }
        UpdateLoadLiveButtonStyle();
        if (_searchBtn is not null)
        {
            _searchBtn.IsEnabled = hasData;
            _searchBtn.Opacity = hasData ? 1.0 : 0.42;
        }
        RebuildPlayerTabStrip();
        RefreshOnboardingOverlay();
        SyncWaitingUsbPollTimer();
    }

    public void ToggleEditionMode() =>
        RequestSwitchEditionMode(State.IsTouchMode ? FmEditionMode.Desktop : FmEditionMode.Touch);

    public void RequestSwitchEditionMode(FmEditionMode next)
    {
        if (State.EditionMode == next) return;
        if (_isConnectingLive || State.IsConnectingLive) return;
        if (State.IsLedgerBusy)
        {
            State.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before switching mode.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chuyển chế độ."), isWarning: true);
            return;
        }

        bool hasMismatchedLive = State.IsSessionMismatchedFor(next);
        if (hasMismatchedLive && State.Ledger.PendingCount > 0 && DateTime.UtcNow > _editionSwitchConfirmArmedUntil)
        {
            _editionSwitchConfirmArmedUntil = DateTime.UtcNow.AddSeconds(4.5);
            State.NotifyToast(Loc.T(
                $"{State.Ledger.PendingCount} unsaved edit(s) pending! Click the mode switch again within 4s to disconnect and switch to {(next == FmEditionMode.Touch ? "FM Touch" : "Desktop")}.",
                $"Đang có {State.Ledger.PendingCount} thay đổi chưa lưu! Bấm chuyển chế độ lần nữa trong 4 giây để ngắt kết nối hiện tại và chuyển sang {(next == FmEditionMode.Touch ? "FM Touch" : "Desktop")}."),
                isWarning: true);
            return;
        }
        _editionSwitchConfirmArmedUntil = DateTime.MinValue;
        State.SetEditionMode(next);
        State.NotifyToast(next == FmEditionMode.Touch
            ? Loc.T("Switched to FM Touch (USB iOS / Android) mode — plug in your cable and connect.", "Đã chuyển sang chế độ FM Touch (USB iOS / Android) — cắm cáp USB rồi bấm Kết nối.")
            : Loc.T("Switched to FM27 Desktop (PC / Mac) mode.", "Đã chuyển sang chế độ FM27 Desktop (PC / Mac)."));
    }

    public void OnExternalLiveSessionConnected(WorldSnapshot world)
    {
        bool wasInWorkspace = _hasEnteredWorkspace;
        if (_firstTimeOnboardingActive && _onboardingPausedForLiveTools && world.Players.Count > 0)
        {
            CompleteFirstTimeOnboarding(enterPlayersIfLoaded: true);
            UpdateEditionSwitchChrome();
            UpdateLoadLiveButtonStyle();
            RefreshStatusBar();
            RefreshSidebarFooter();
            return;
        }
        _onboardingPausedForLiveTools = false;
        if (!_firstTimeOnboardingActive)
        {
            _hasEnteredWorkspace = true;
            if (!wasInWorkspace)
                _activeSectionIdx = 0;
        }
        if (_activePlayerId is { } activePid && _playerTabs.ContainsKey(activePid))
            UpdateSidebarHighlight();
        else
            SelectSection(_activeSectionIdx);
        UpdateEditionSwitchChrome();
        UpdateLoadLiveButtonStyle();
        RefreshStatusBar();
        RefreshSidebarFooter();
        RefreshOnboardingOverlay();
    }

    void UpdateEditionSwitchChrome()
    {
        bool isTouch = State.IsTouchMode;
        if (_topEditionBtn is not null)
        {
            _topEditionBtn.Content = isTouch
                ? Loc.T("FM TOUCH · USB", "FM TOUCH · USB")
                : Loc.T("DESKTOP", "DESKTOP");
            _topEditionBtn.Foreground = isTouch ? OriginTheme.AccentViolet : OriginTheme.AccentCyan;
            _topEditionBtn.BorderBrush = isTouch ? OriginTheme.AccentViolet : OriginTheme.BorderSubtle;
            ToolTip.SetTip(_topEditionBtn, Loc.T(
                "Click to switch between FM27 Desktop (PC/Mac) and FM Touch (USB iOS & Android).",
                "Bấm để chuyển đổi nhanh giữa chế độ FM27 Desktop (PC/Mac) và FM Touch (USB iOS & Android)."));
        }
        if (_editionBtn is not null)
        {
            _editionBtn.Content = isTouch
                ? Loc.T("Touch USB", "FM Touch")
                : Loc.T("Desktop", "Desktop");
            _editionBtn.Foreground = isTouch ? OriginTheme.AccentViolet : OriginTheme.AccentCyan;
            ToolTip.SetTip(_editionBtn, Loc.T(
                "Mode switch: Desktop (PC/Mac) ↔ FM Touch (USB iOS & Android)",
                "Công tắc chế độ: Desktop (PC/Mac) ↔ FM Touch (USB iOS & Android)"));
        }
    }

    void UpdateLoadLiveButtonStyle()
    {
        if (_loadLiveBtn is null) return;
        bool hasData = State.World.Players.Count > 0;
        bool isDisconnected = State.IsDisconnectedLiveWorld;
        bool isTouch = State.IsTouchMode;
        _loadLiveBtn.Classes.Clear();
        _loadLiveBtn.Classes.Add((!hasData || isDisconnected) ? "accent" : "ghost");

        if (_isConnectingLive || State.IsConnectingLive)
        {
            _loadLiveBtn.ClearValue(Button.BorderBrushProperty);
            ToolTip.SetTip(_loadLiveBtn, null);
            _loadLiveBtn.Content = isTouch
                ? Loc.T("Connecting USB…", "Đang kết nối USB…")
                : Loc.T("Loading FM27…", "Đang tải FM27…");
            return;
        }

        if (isDisconnected)
        {
            _detectedNewerGameDate = null;
            _loadLiveBtn.ClearValue(Button.BorderBrushProperty);
            ToolTip.SetTip(_loadLiveBtn, isTouch
                ? Loc.T("FM Touch USB connection lost — click to reconnect.", "Mất kết nối USB FM Touch — bấm để kết nối lại.")
                : Loc.T("FM27 connection lost — click to re-attach to running FM27.", "Mất kết nối RAM FM27 — bấm để kết nối lại với game đang chạy."));
            _loadLiveBtn.Content = isTouch
                ? Loc.T("Reconnect USB", "Kết nối lại USB")
                : Loc.T("Reconnect FM27", "Kết nối lại FM27");
            return;
        }

        if (hasData && _detectedNewerGameDate is { } nd)
        {
            _loadLiveBtn.BorderBrush = OriginTheme.AccentEmerald;
            _loadLiveBtn.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new Avalonia.Controls.Shapes.Ellipse
                    {
                        Width = 7,
                        Height = 7,
                        Fill = OriginTheme.AccentEmerald,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = isTouch
                            ? Loc.T("Reload Touch (New Day)", "Tải lại Touch (Ngày mới)")
                            : Loc.T("Reload FM27 (New Day)", "Tải lại FM27 (Ngày mới)"),
                        Foreground = OriginTheme.AccentEmerald,
                        FontWeight = FontWeight.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
            ToolTip.SetTip(_loadLiveBtn, Loc.T(
                $"Save advanced to {nd:dd-MM-yyyy} (loaded: {State.World.GameDate:dd-MM-yyyy}) — click to sync.",
                $"Save đã sang ngày {nd:dd-MM-yyyy} (đang xem: {State.World.GameDate:dd-MM-yyyy}) — bấm để đồng bộ mới nhất."));
            return;
        }

        _loadLiveBtn.ClearValue(Button.BorderBrushProperty);
        ToolTip.SetTip(_loadLiveBtn, null);
        _loadLiveBtn.Content = isTouch
            ? (hasData ? Loc.T("Reload FM Touch", "Tải lại FM Touch") : Loc.T("Connect USB (Touch)", "Kết nối USB (Touch)"))
            : (hasData ? Loc.T("Reload FM27", "Tải lại FM27") : Loc.T("Attach FM27", "Kết nối FM27"));
    }

    public void ApplyDetectedLiveDate(DateOnly? liveDate, bool notifyToast = true)
    {
        if (liveDate is { } d && d != State.World.GameDate)
        {
            bool isFirstNotice = _detectedNewerGameDate != d;
            _detectedNewerGameDate = d;
            UpdateLoadLiveButtonStyle();
            if (notifyToast && isFirstNotice)
            {
                State.NotifyToast(State.IsTouchMode
                    ? Loc.T($"FM Touch save advanced to {d:dd-MM-yyyy} — click Reload FM Touch to sync.", $"Save FM Touch đã sang ngày {d:dd-MM-yyyy} — bấm Tải lại FM Touch để đồng bộ.")
                    : Loc.T($"FM27 save advanced to {d:dd-MM-yyyy} — click Reload FM27 to sync.", $"Save FM27 đã sang ngày {d:dd-MM-yyyy} — bấm Tải lại FM27 để đồng bộ."));
            }
        }
        else if (liveDate == State.World.GameDate && _detectedNewerGameDate is not null)
        {
            _detectedNewerGameDate = null;
            UpdateLoadLiveButtonStyle();
        }
    }

    public void CheckLiveGameDateAsync(bool forceEvenIfInactive = false)
    {
        if (!_isWindowOpened) return;
        if (!forceEvenIfInactive && !IsActive) return;
        if (_isConnectingLive || State.IsConnectingLive || State.IsLedgerBusy || State.LiveSession is not { } session || !State.World.IsLiveProcess) return;
        if (Interlocked.CompareExchange(ref _dateCheckInFlight, 1, 0) != 0) return;

        Task.Run(() =>
        {
            try
            {
                if (!session.Memory.IsAlive)
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (!ReferenceEquals(State.LiveSession, session)) return;
                        State.DetachDeadLiveSession();
                        UpdateLoadLiveButtonStyle();
                        RefreshStatusBar();
                        RefreshSidebarFooter();
                    });
                    return;
                }
                DateOnly? liveDate = session.TryReadLiveGameDate();
                Dispatcher.UIThread.Post(() =>
                {
                    if (!ReferenceEquals(State.LiveSession, session)) return;
                    ApplyDetectedLiveDate(liveDate, notifyToast: true);
                });
            }
            finally
            {
                Interlocked.Exchange(ref _dateCheckInFlight, 0);
            }
        });
    }

    public void TogglePendingDiffInspector(bool? forceOpen = null)
    {
        bool open = forceOpen ?? !_diffOverlay.IsVisible;
        if (!open)
        {
            _diffOverlay.IsVisible = false;
            return;
        }
        if (State.Ledger.PendingCount == 0)
        {
            _diffOverlay.IsVisible = false;
            State.NotifyToast(Loc.T("No pending RAM patches to inspect.", "Không có thay đổi nào đang chờ ghi xuống RAM."));
            return;
        }
        RefreshDiffInspector();
        _diffOverlay.IsVisible = true;
    }

    void RefreshDiffInspector()
    {
        var patches = State.Ledger.PendingPatches;
        if (patches.Count == 0)
        {
            _diffOverlay.IsVisible = false;
            return;
        }

        _diffOverlay.Background = OriginTheme.CardElevatedBg;
        _diffOverlay.BorderBrush = new SolidColorBrush(OriginTheme.AccentAmber.Color, 0.55);
        _diffOverlay.BoxShadow = OriginTheme.CardShadow();

        var listStack = new StackPanel { Spacing = 6 };
        foreach (var p in patches)
        {
            var captured = p;
            var removeBtn = new Button
            {
                Content = "✕",
                Classes = { "ghost" },
                Width = 24,
                Height = 24,
                Padding = new Thickness(0),
                FontSize = 11,
                Foreground = OriginTheme.AccentRed,
                IsEnabled = !State.IsLedgerBusy,
            };
            removeBtn.Click += (_, _) =>
            {
                if (State.IsLedgerBusy) return;
                State.Ledger.DiscardPending(captured);
                RefreshAfterLedgerMutation();
            };

            string addrTag = captured.IsRamBacked && captured.Address >= 0x10000 ? $"0x{captured.Address:X}" : "SIM";
            var row = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 6),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new TextBlock { Text = captured.Timestamp.ToLocalTime().ToString("HH:mm:ss"), FontSize = 10.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                        SetCol(new TextBlock { Text = captured.Summary, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, 1),
                        SetCol(OriginTheme.Pill(addrTag, OriginTheme.TextSecondary, 9.5), 2),
                        SetCol(removeBtn, 3),
                    },
                },
            };
            listStack.Children.Add(row);
        }

        var closeBtn = new Button { Content = "✕", Classes = { "ghost" }, Width = 26, Height = 26, Padding = new Thickness(0) };
        closeBtn.Click += (_, _) => TogglePendingDiffInspector(false);

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 8,
            Children =
            {
                OriginTheme.Pill(Loc.T("LIVE DIFF", "KIỂM TRA THAY ĐỔI"), OriginTheme.AccentAmber, 10),
                SetCol(new TextBlock
                {
                    Text = Loc.T($"{patches.Count} staged change(s) pending RAM write", $"{patches.Count} thay đổi sắp ghi xuống RAM"),
                    FontSize = 12.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = OriginTheme.TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                }, 1),
                SetCol(closeBtn, 2),
            },
        };

        var discardAllBtn = new Button { Content = Loc.T("Discard All", "Hủy tất cả"), Classes = { "ghost" }, Height = 30, Foreground = OriginTheme.AccentRed, IsEnabled = !State.IsLedgerBusy };
        discardAllBtn.Click += (_, _) =>
        {
            if (State.IsLedgerBusy) return;
            int dropped = State.Ledger.DiscardAllPending();
            RefreshAfterLedgerMutation();
            State.NotifyToast(Loc.T($"Discarded {dropped} pending edit(s).", $"Đã hủy {dropped} thay đổi đang chờ."));
        };

        string commitLabel = State.IsDisconnectedLiveWorld
            ? (State.IsTouchMode ? Loc.T("USB Disconnected", "Mất kết nối USB") : Loc.T("FM27 Disconnected", "Mất kết nối FM27"))
            : State.IsSandboxMode
                ? Loc.T($"Save Demo ({patches.Count})", $"Lưu nháp Sandbox ({patches.Count})")
                : State.IsTouchMode
                    ? Loc.T($"Save to FM Touch ({patches.Count})", $"Lưu vào FM Touch ({patches.Count})")
                    : Loc.T($"Save to FM27 ({patches.Count})", $"Lưu vào FM27 ({patches.Count})");
        var commitNowBtn = new Button { Content = commitLabel, Classes = { "primary-emerald" }, Height = 30, IsEnabled = !State.IsDisconnectedLiveWorld && !State.IsLedgerBusy };
        commitNowBtn.Click += async (_, _) => await RunSafeAsync(PerformCommitPendingEditsAsync);

        var footer = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { discardAllBtn, commitNowBtn },
        };

        _diffOverlay.Child = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                header,
                new ScrollViewer { MaxHeight = 280, Content = listStack },
                footer,
            },
        };
    }

    async Task PerformCommitPendingEditsAsync()
    {
        if (State.IsLedgerBusy) return;
        FocusManager?.ClearFocus();
        if (State.IsUsbLiveSession)
            _statusText.Text = Loc.T("Writing edits to FM Touch RAM over USB…", "Đang ghi thay đổi vào RAM FM Touch qua USB…");
        var res = await State.CommitPendingEditsWithMessageAsync(Loc.IsVi);
        RefreshAfterLedgerMutation();
        _statusText.Text = res.Message;
        State.NotifyToast(res.Message, isWarning: res.IsWarning);
    }

    async Task PerformUndoAsync()
    {
        if (State.IsLedgerBusy) return;
        FocusManager?.ClearFocus();
        bool hadUndo = State.Ledger.CanUndo;
        var undone = await State.UndoAsync();
        if (undone is null)
        {
            if (hadUndo)
            {
                string gameName = State.IsTouchMode ? "FM Touch" : "FM27";
                string warn = Loc.T(
                    $"Cannot undo committed RAM edit while {gameName} is disconnected or memory pointer changed.",
                    $"Không thể hoàn tác thay đổi đã ghi RAM khi {gameName} đã ngắt kết nối hoặc vùng nhớ đã thay đổi.");
                _statusText.Text = warn;
                State.NotifyToast(warn, isWarning: true);
            }
            return;
        }
        RefreshAfterLedgerMutation();
        string msg = Loc.T($"Undid: {undone.Summary}", $"Đã hoàn tác: {undone.Summary}");
        _statusText.Text = msg;
        State.NotifyToast(msg);
    }

    async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            State.NotifyToast(Loc.T($"Action failed: {ex.Message}", $"Thao tác gặp lỗi: {ex.Message}"), isWarning: true);
        }
    }

    async Task PerformRedoAsync()
    {
        if (State.IsLedgerBusy) return;
        FocusManager?.ClearFocus();
        bool hadRedo = State.Ledger.CanRedo;
        var redone = await State.RedoAsync();
        if (redone is null)
        {
            if (hadRedo)
                State.NotifyToast(Loc.T("Could not redo patch in live RAM.", "Không thể làm lại thay đổi vào RAM trực tiếp."), isWarning: true);
            return;
        }
        RefreshAfterLedgerMutation();
        string msg = Loc.T($"Redid: {redone.Summary}", $"Đã làm lại: {redone.Summary}");
        _statusText.Text = msg;
        State.NotifyToast(msg);
    }

    void SyncWaitingUsbPollTimer()
    {
        bool shouldPoll = _isWindowOpened
            && !_isClosed
            && _autoConnectLiveEnabled
            && State.LiveSession is null
            && State.World.Players.Count == 0
            && !_isConnectingLive
            && !State.IsConnectingLive
            && !IsShowingWorkspaceContent
            && _activeSectionIdx != 5;
        if (shouldPoll)
        {
            if (!_waitingUsbPollTimer.IsEnabled)
                _waitingUsbPollTimer.Start();
        }
        else
        {
            _waitingUsbPollTimer.Stop();
        }
    }

    static string BuildWaitingUsbSignature(IReadOnlyList<UsbMobileDevice> devices, bool gdbOpen)
    {
        var sb = new System.Text.StringBuilder(128);
        sb.Append(gdbOpen ? '1' : '0').Append('|');
        foreach (var d in devices)
            sb.Append(d.Id).Append(':').Append(d.State).Append(':').Append(d.IsAuthorized ? '1' : '0').Append(':').Append(d.HasRootOrDebugBridge ? '1' : '0').Append(':').Append(d.DetectedGamePid ?? 0).Append(';');
        return sb.ToString();
    }

    async Task ProbeStartupReadinessAsync(bool forceUsb = false)
    {
        if (!_isWindowOpened || _isClosed || State.IsDisposed || !_autoConnectLiveEnabled || State.LiveSession is not null || State.World.Players.Count > 0 || _isConnectingLive || State.IsConnectingLive || _activeSectionIdx == 5)
            return;
        if (Interlocked.CompareExchange(ref _waitingUsbPollInFlight, 1, 0) != 0)
        {
            if (forceUsb)
                _pendingForceUsbRescan = true;
            return;
        }
        bool rerunForceUsb = false;
        try
        {
            string host = string.IsNullOrWhiteSpace(State.DraftUsbHost) ? State.Preferences.LastUsbHost : State.DraftUsbHost!;
            int port = int.TryParse(State.DraftUsbPort, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int p) && p is >= 1 and <= 65535
                ? p
                : State.Preferences.LastUsbPort;
            bool shouldScanUsb = forceUsb || _pendingForceUsbRescan || State.IsTouchMode || !_hasProbedStartupUsbOnce;
            _pendingForceUsbRescan = false;

            var (desktopRunning, diag) = await Task.Run(() =>
            {
                bool running = Fm27LiveSession.IsDesktopGameProcessRunning();
                UsbEnvironmentDiagnostics? usb = shouldScanUsb
                    ? UsbMobileDiscovery.DiagnoseEnvironment(probePort: port, probeHost: host, allowCachedRoot: true)
                    : null;
                return (running, usb);
            });

            if (!_isWindowOpened || _isClosed || State.IsDisposed || State.LiveSession is not null || State.World.Players.Count > 0 || _isConnectingLive || State.IsConnectingLive || _activeSectionIdx == 5)
                return;

            bool desktopChanged = _desktopGameDetected != desktopRunning;
            _desktopGameDetected = desktopRunning;

            bool usbChanged = false;
            if (diag is not null)
            {
                _hasProbedStartupUsbOnce = true;
                State.LastUsbDiagnostics = diag;
                string sig = BuildWaitingUsbSignature(diag.Devices, diag.LocalGdbPortOpen);
                usbChanged = !string.Equals(sig, _lastWaitingUsbSignature, StringComparison.Ordinal);
                _lastWaitingUsbSignature = sig;
                State.CachedUsbDevices = diag.Devices;
            }

            if (_firstTimeLanguagePickerActive)
                return;

            if (usbChanged)
            {
                State.NotifyUsbDevicesChanged();
            }
            else if (desktopChanged)
            {
                RefreshOnboardingOverlay();
                if (!IsShowingWorkspaceContent && _activeSectionIdx != 5)
                    SelectSection(_activeSectionIdx);
            }
        }
        catch
        {
            // Quiet readiness probe; ignore transient errors
        }
        finally
        {
            rerunForceUsb = _pendingForceUsbRescan;
            _pendingForceUsbRescan = false;
            Interlocked.Exchange(ref _waitingUsbPollInFlight, 0);
        }
        if (rerunForceUsb && _isWindowOpened && !_isClosed && State.LiveSession is null && State.World.Players.Count == 0 && !_isConnectingLive && !State.IsConnectingLive && _activeSectionIdx != 5)
            _ = ProbeStartupReadinessAsync(forceUsb: true);
    }

    void RefreshAfterLedgerMutation()
    {
        foreach (var entry in _playerTabs.Values.ToArray())
            entry.View.RefreshFromEntity();
        State.NotifyLedgerMutated();
        State.NotifyTacticsChanged();
        RefreshStatusBar();
        if (_diffOverlay.IsVisible)
            RefreshDiffInspector();
    }

    internal async Task PickGraphicsFolderAsync()
    {
        try
        {
            if (StorageProvider is null) return;
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = Loc.T("Select FM Graphics Folder (faces / logos)", "Chọn thư mục Graphics FM (faces / logos)"),
                AllowMultiple = false,
            });
            if (picked.Count == 0) return;
            string? path = picked[0].TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(path)) return;
            State.Preferences.GraphicsDirectory = path;
            State.Preferences.Save();
            MediaAssetResolver.SetCustomDirectory(path);
            RebuildWorkspaceTabs();
            State.NotifyToast(Loc.T(
                $"Graphics folder linked ({MediaAssetResolver.SummaryText(false)}).",
                $"Đã liên kết thư mục Ảnh/Logo FM ({MediaAssetResolver.SummaryText(true)})."));
        }
        catch (Exception ex)
        {
            State.NotifyToast(Loc.T($"Could not open folder: {ex.Message}", $"Không mở được thư mục: {ex.Message}"), isWarning: true);
        }
    }

    public void SwitchLanguage(UiLanguage chosen)
    {
        if (_isClosed) return;
        bool isVi = chosen == UiLanguage.Vietnamese;
        if (!_firstTimeLanguagePickerActive && Loc.IsVi == isVi && State.Preferences.Language == chosen && State.Preferences.LanguageChosen)
            return;

        _firstTimeLanguagePickerActive = false;
        State.Preferences.Language = chosen;
        State.Preferences.LanguageChosen = true;
        State.Preferences.Save();
        Loc.SetLanguage(chosen);
        if (!_firstTimeOnboardingActive && State.World.Players.Count > 0)
            _hasEnteredWorkspace = true;

        RebuildWorkspaceTabs();
        RefreshCompareTrayButton();
        RefreshSidebarFooter();
        RefreshStatusBar();
        UpdateLanguageChrome();
        RefreshOnboardingOverlay();
        if (_diffOverlay.IsVisible) RefreshDiffInspector();
        SyncWaitingUsbPollTimer();
    }

    public void ReopenLanguagePicker()
    {
        if (_isClosed) return;
        _diffOverlay.IsVisible = false;
        _firstTimeLanguagePickerActive = true;
        RefreshOnboardingOverlay();
    }

    void UpdateLanguageChrome()
    {
        if (_footerLangBtn is not null)
        {
            bool isVi = Loc.IsVi;
            _footerLangBtn.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    isVi
                        ? FlagBadgeControl.CreateVietnamFlag(18, 12, cornerRadius: 2.5, withShadow: false)
                        : FlagBadgeControl.CreateUsaFlag(18, 12, cornerRadius: 2.5, withShadow: false),
                    new TextBlock
                    {
                        Text = isVi ? "Tiếng Việt" : "English",
                        FontSize = 11.5,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = OriginTheme.TextPrimary,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            };
            ToolTip.SetTip(_footerLangBtn, Loc.T(
                "Click to switch English ↔ Tiếng Việt (Right-click for Flag Picker)",
                "Bấm để đổi nhanh Tiếng Việt ↔ English (Chuột phải để mở bảng chọn cờ)"));
        }
        if (_langMenuViItem is not null)
            _langMenuViItem.Header = Loc.IsVi ? "✓ Tiếng Việt" : "Tiếng Việt";
        if (_langMenuEnItem is not null)
            _langMenuEnItem.Header = Loc.IsVi ? "English" : "✓ English";
        if (_langMenuPickerItem is not null)
            _langMenuPickerItem.Header = Loc.T("Open Flag Language Picker…", "Mở bảng chọn cờ ngôn ngữ…");
    }

    Control BuildInlineLanguageSwitcher(string viBtnName, string enBtnName, bool compact = false)
    {
        bool isVi = Loc.IsVi;
        double fw = compact ? 18 : 20;
        double fh = compact ? 12 : 14;
        Button MakeLangPill(string btnName, Control flag, string label, bool active, UiLanguage targetLang) => new()
        {
            Name = btnName,
            Height = compact ? 26 : 30,
            Padding = new Thickness(compact ? 8 : 10, 2),
            Classes = { active ? "accent" : "ghost" },
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    flag,
                    new TextBlock
                    {
                        Text = label,
                        FontSize = compact ? 11 : 12,
                        FontWeight = active ? FontWeight.Bold : FontWeight.SemiBold,
                        Foreground = active ? Brushes.White : OriginTheme.TextSecondary,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };

        var viBtn = MakeLangPill(
            viBtnName,
            FlagBadgeControl.CreateVietnamFlag(fw, fh, cornerRadius: 2.5, withShadow: false),
            compact ? "VI" : "Tiếng Việt",
            isVi,
            UiLanguage.Vietnamese);
        viBtn.Click += (_, _) => SwitchLanguage(UiLanguage.Vietnamese);

        var enBtn = MakeLangPill(
            enBtnName,
            FlagBadgeControl.CreateUsaFlag(fw, fh, cornerRadius: 2.5, withShadow: false),
            compact ? "EN" : "English",
            !isVi,
            UiLanguage.English);
        enBtn.Click += (_, _) => SwitchLanguage(UiLanguage.English);

        return new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(3),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 3,
                Children = { viBtn, enBtn },
            },
        };
    }

    void SelectInitialLanguage(UiLanguage chosen)
    {
        SwitchLanguage(chosen);
        if (_autoConnectLiveEnabled && State.LiveSession is null && State.World.Players.Count == 0)
            Dispatcher.UIThread.Post(() => _ = ProbeStartupReadinessAsync(forceUsb: false));
    }

    void CompleteFirstTimeOnboarding(bool enterPlayersIfLoaded)
    {
        State.Preferences.OnboardingCompleted = true;
        State.Preferences.Save();
        _firstTimeOnboardingActive = false;
        _onboardingPausedForLiveTools = false;
        if (State.World.Players.Count > 0)
            _hasEnteredWorkspace = true;

        RefreshOnboardingOverlay();
        if (enterPlayersIfLoaded)
            SelectSection(State.World.Players.Count > 0 ? 0 : _activeSectionIdx);
    }

    (string PillText, ISolidColorBrush PillBrush, bool IsReady) DescribeTouchUsbReadiness()
    {
        var cachedDevs = State.CachedUsbDevices;
        var diag = State.LastUsbDiagnostics;
        var primary = cachedDevs.FirstOrDefault(d => d.IsAuthorized && ((d.HasRootOrDebugBridge && d.DetectedGamePid is > 0) || (d.Platform == UsbDevicePlatform.Ios && (diag?.LocalGdbPortOpen == true))))
            ?? cachedDevs.FirstOrDefault();

        if (primary is null)
        {
            if (diag?.LocalGdbPortOpen == true)
                return (Loc.T($"USB Bridge Ready · 127.0.0.1:{diag.ProbedPort}", $"Cầu nối USB sẵn sàng · 127.0.0.1:{diag.ProbedPort}"), OriginTheme.AccentEmerald, true);
            return (Loc.T("USB iOS & Android", "USB iOS & Android"), OriginTheme.AccentViolet, false);
        }
        if (!primary.IsAuthorized)
            return (Loc.T($"Tap 'Allow' on {primary.DisplayName}", $"Bấm 'Cho phép' trên {primary.DisplayName}"), OriginTheme.AccentAmber, false);
        if ((primary.Platform == UsbDevicePlatform.Android && primary.HasRootOrDebugBridge && primary.DetectedGamePid is > 0)
            || (diag?.LocalGdbPortOpen == true))
            return (Loc.T($"USB Ready ✓ {primary.DisplayName}", $"USB sẵn sàng ✓ {primary.DisplayName}"), OriginTheme.AccentEmerald, true);
        return (Loc.T($"USB Connected ({primary.DisplayName})", $"Đã cắm USB ({primary.DisplayName})"), OriginTheme.AccentCyan, false);
    }

    Control BuildPlatformModeCards(bool isTouch, string usbBadgeText, ISolidColorBrush usbBadgeBrush, bool touchReady, string cardPrefix = "Start")
    {
        bool modeSwitchEnabled = !_isConnectingLive && !State.IsConnectingLive && !State.IsLedgerBusy;
        Button MakePlatformCard(string name, string badge, ISolidColorBrush badgeBrush, string title, string sub, bool selected, ISolidColorBrush selectedAccent, FmEditionMode targetMode)
        {
            var cardBtn = new Button
            {
                Name = name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(14, 12),
                Background = selected ? OriginTheme.CardElevatedBg : OriginTheme.SurfaceBg,
                BorderBrush = selected ? selectedAccent : OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(selected ? 1.8 : 1),
                CornerRadius = new CornerRadius(10),
                IsEnabled = modeSwitchEnabled,
                Cursor = new Cursor(StandardCursorType.Hand),
                Content = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        OriginTheme.Pill(badge, badgeBrush, 10),
                        new TextBlock { Text = title, FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = sub, FontSize = 11.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    },
                },
            };
            cardBtn.Resources["ButtonBackgroundPointerOver"] = OriginTheme.HoverBg;
            cardBtn.Resources["ButtonBackgroundPressed"] = OriginTheme.CardElevatedBg;
            cardBtn.Resources["ButtonBorderBrushPointerOver"] = selected ? selectedAccent : OriginTheme.BorderFocus;
            cardBtn.Resources["ButtonBorderBrushPressed"] = selectedAccent;
            cardBtn.Click += (_, _) => RequestSwitchEditionMode(targetMode);
            return cardBtn;
        }

        string desktopBadge = _desktopGameDetected
            ? Loc.T("✓ FM27 detected", "✓ Đã thấy FM27")
            : Loc.T("PC / MAC", "PC / MAC");
        ISolidColorBrush desktopBadgeBrush = _desktopGameDetected
            ? OriginTheme.AccentEmerald
            : (!isTouch ? OriginTheme.AccentCyan : OriginTheme.TextMuted);
        ISolidColorBrush desktopSelectedAccent = _desktopGameDetected ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan;
        ISolidColorBrush touchSelectedAccent = touchReady ? OriginTheme.AccentEmerald : OriginTheme.AccentViolet;

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 10,
            Children =
            {
                MakePlatformCard(
                    $"{cardPrefix}ModeDesktopBtn",
                    desktopBadge,
                    desktopBadgeBrush,
                    "Football Manager 27 · Desktop",
                    Loc.T("Game running on this computer", "Game FM27 đang chạy trên máy tính này"),
                    !isTouch,
                    desktopSelectedAccent,
                    FmEditionMode.Desktop),
                SetCol(MakePlatformCard(
                    $"{cardPrefix}ModeTouchBtn",
                    usbBadgeText,
                    touchReady || State.CachedUsbDevices.Count > 0 || isTouch ? usbBadgeBrush : OriginTheme.TextMuted,
                    Loc.T("FM Touch · USB Live", "FM Touch · USB Live"),
                    Loc.T("Plug in iPhone, iPad, or Android via USB cable", "Cắm cáp USB iPhone, iPad hoặc Android để chỉnh live"),
                    isTouch,
                    touchSelectedAccent,
                    FmEditionMode.Touch), 1),
            },
        };
    }

    Control BuildWaitingForLiveView()
    {
        bool isTouch = State.IsTouchMode;
        var (usbPillText, usbPillBrush, touchReady) = DescribeTouchUsbReadiness();
        bool selectedTargetReady = isTouch ? touchReady : _desktopGameDetected;

        var connectBtn = new Button
        {
            Name = "StartConnectBtn",
            Content = new TextBlock
            {
                Text = _isConnectingLive
                    ? (isTouch ? Loc.T("Scanning USB…", "Đang quét USB…") : Loc.T("Loading FM27…", "Đang tải FM27…"))
                    : (isTouch
                        ? (touchReady ? Loc.T("Connect USB (FM Touch) now", "Kết nối USB (FM Touch) ngay") : Loc.T("Connect USB (FM Touch)", "Kết nối USB (FM Touch)"))
                        : (_desktopGameDetected ? Loc.T("Connect FM27 Desktop now", "Kết nối FM27 Desktop ngay") : Loc.T("Connect FM27", "Kết nối FM27"))),
                TextWrapping = TextWrapping.NoWrap,
                VerticalAlignment = VerticalAlignment.Center,
            },
            Height = 36,
            Padding = new Thickness(18, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = !_isConnectingLive,
            Classes = { selectedTargetReady ? "primary-emerald" : "accent" },
        };
        connectBtn.Click += async (_, _) => await ConnectToLiveFm27Async(quietIfMissing: false);

        var toolsBtn = new Button
        {
            Content = isTouch ? Loc.T("Open USB Mobile Hub →", "Mở Trung tâm USB →") : Loc.T("Live Tools", "Công cụ Live"),
            Height = 36,
            Classes = { "ghost" },
        };
        toolsBtn.Click += (_, _) =>
        {
            SelectSection(5);
            if (isTouch && State.CachedUsbDevices.Count == 0)
                _ = _liveToolsView?.RefreshUsbDevicesAsync(quiet: false);
        };

        string hint = string.IsNullOrWhiteSpace(_lastConnectionError)
            ? (isTouch
                ? Loc.T("Plug in Android or iPhone/iPad via USB, open FM Touch and load your save, then click Connect USB (or switch mode/language above).", "Cắm cáp USB Android hoặc iPhone/iPad, mở FM Touch và vào sẵn file save rồi bấm Kết nối USB (hoặc đổi chế độ / ngôn ngữ ở trên).")
                : (_desktopGameDetected
                    ? Loc.T("FM27 Desktop is running — load your save and click Connect FM27 Desktop, or switch to FM Touch / change language above.", "Đã thấy FM27 đang chạy — vào sẵn file save rồi bấm Kết nối FM27 Desktop, hoặc chuyển sang FM Touch / đổi ngôn ngữ ở trên.")
                    : Loc.T("Open Football Manager 27 and load your save, then click Connect — or switch to FM Touch USB above.", "Mở Football Manager 27 và vào sẵn file save rồi bấm Kết nối — hoặc chọn FM Touch USB ở trên.")))
            : _lastConnectionError!;

        var headerRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = isTouch
                        ? Loc.T("CHOOSE MODE · FM TOUCH USB (iOS & ANDROID)", "CHỌN CHẾ ĐỘ · FM TOUCH USB (iOS & ANDROID)")
                        : Loc.T("CHOOSE MODE & CONNECT · FM27 EDITOR", "CHỌN CHẾ ĐỘ & KẾT NỐI · FM27 EDITOR"),
                    FontSize = 11.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = OriginTheme.TextMuted,
                    LetterSpacing = 0.7,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                },
                SetCol(BuildInlineLanguageSwitcher("StartLangViBtn", "StartLangEnBtn", compact: false), 1),
            },
        };

        var waitingBody = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                headerRow,
                BuildPlatformModeCards(isTouch, usbPillText, usbPillBrush, touchReady),
                new TextBlock
                {
                    Text = hint,
                    FontSize = 13,
                    Foreground = string.IsNullOrWhiteSpace(_lastConnectionError) ? OriginTheme.TextSecondary : OriginTheme.AccentAmber,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children = { connectBtn, toolsBtn },
                },
            },
        };

        var waitingCard = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = selectedTargetReady
                ? OriginTheme.AccentEmerald
                : (isTouch ? OriginTheme.AccentViolet : OriginTheme.AccentCyan),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20, 18),
            BoxShadow = OriginTheme.CardShadow(),
            Child = waitingBody,
        };

        return new ScrollViewer
        {
            Content = new Grid
            {
                Children =
                {
                    new StackPanel
                    {
                        MaxWidth = 660,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(24),
                        Children = { waitingCard },
                    },
                },
            },
        };
    }

    void RefreshOnboardingOverlay()
    {
        if (_firstTimeLanguagePickerActive)
        {
            Button BuildFlagCard(
                string name,
                Control flag,
                string title,
                ISolidColorBrush accent,
                UiLanguage lang)
            {
                var btn = new Button
                {
                    Name = name,
                    Content = new StackPanel
                    {
                        Spacing = 14,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Children =
                        {
                            flag,
                            new TextBlock
                            {
                                Text = title,
                                FontSize = 16,
                                FontWeight = FontWeight.Bold,
                                Foreground = OriginTheme.TextPrimary,
                                HorizontalAlignment = HorizontalAlignment.Center,
                            },
                        },
                    },
                    Background = OriginTheme.CardElevatedBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(20, 20),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Cursor = new Cursor(StandardCursorType.Hand),
                };
                btn.PointerEntered += (_, _) => btn.BorderBrush = accent;
                btn.PointerExited += (_, _) => btn.BorderBrush = OriginTheme.BorderSubtle;
                btn.Click += (_, _) => SelectInitialLanguage(lang);
                return btn;
            }

            var flagGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                ColumnSpacing = 18,
                Children =
                {
                    BuildFlagCard(
                        name: "LangFlagViBtn",
                        flag: FlagBadgeControl.CreateVietnamFlag(180, 120),
                        title: "Tiếng Việt",
                        accent: OriginTheme.AccentAmber,
                        lang: UiLanguage.Vietnamese),
                    SetCol(BuildFlagCard(
                        name: "LangFlagEnBtn",
                        flag: FlagBadgeControl.CreateUsaFlag(180, 120),
                        title: "English",
                        accent: OriginTheme.AccentCyan,
                        lang: UiLanguage.English), 1),
                },
            };

            var langHeader = new StackPanel
            {
                Spacing = 4,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16),
                Children =
                {
                    new TextBlock
                    {
                        Text = "SHINRYO FM27 · ORIGIN",
                        FontSize = 18,
                        FontWeight = FontWeight.Black,
                        Foreground = OriginTheme.TextPrimary,
                        LetterSpacing = 0.8,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                    new TextBlock
                    {
                        Text = "Choose your language · Chọn ngôn ngữ (Desktop & FM Touch USB)",
                        FontSize = 12.5,
                        Foreground = OriginTheme.TextSecondary,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                },
            };

            var pickerPanel = new Border
            {
                Background = OriginTheme.CanvasBg,
                BorderBrush = new SolidColorBrush(OriginTheme.AccentCyan.Color, 0.45),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(24),
                MaxWidth = 540,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(24),
                BoxShadow = OriginTheme.CardShadow(),
                Child = new StackPanel { Children = { langHeader, flagGrid } },
            };

            _onboardingOverlay.Background = new SolidColorBrush(OriginTheme.IsDark ? Color.FromArgb(224, 6, 8, 12) : Color.FromArgb(190, 15, 23, 42));
            _onboardingOverlay.Child = pickerPanel;
            _onboardingOverlay.IsVisible = true;
            return;
        }

        if (!_firstTimeOnboardingActive || _onboardingPausedForLiveTools)
        {
            _onboardingOverlay.IsVisible = false;
            _onboardingOverlay.Child = null;
            return;
        }

        bool step1Done = State.World.Players.Count > 0;
        bool hasGfx = MediaAssetResolver.IndexedFaceCount > 0 || MediaAssetResolver.IndexedLogoCount > 0 || MediaAssetResolver.SearchRoots().Count > 0;
        bool step2Active = step1Done;
        bool step3Active = step1Done;

        // STEP 1
        Control step1Card;
        if (step1Done)
        {
            var club = State.TargetClub;
            string clubSummary = club is not null ? $"{club.Name} · " : "";
            var reloadSmall = new Button { Content = Loc.T("Reload", "Tải lại"), Height = 30, Padding = new Thickness(10, 2), Classes = { "ghost" } };
            reloadSmall.Click += async (_, _) => await ConnectToLiveFm27Async(quietIfMissing: false);
            step1Card = new Border
            {
                Background = OriginTheme.CardElevatedBg,
                BorderBrush = OriginTheme.AccentEmerald,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 12),
                Opacity = 0.72,
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                    ColumnSpacing = 12,
                    Children =
                    {
                        OriginTheme.Pill(Loc.T("✓ Step 1 Done", "✓ Bước 1 xong"), OriginTheme.AccentEmerald, 11),
                        SetCol(new TextBlock
                        {
                            Text = Loc.T(
                                $"Connected to {(State.IsTouchMode ? "FM Touch USB" : "FM27")} · {clubSummary}{State.World.Players.Count:N0} players · {State.World.Clubs.Count:N0} clubs",
                                $"Đã nạp {(State.IsTouchMode ? "FM Touch USB" : "FM27")} · {clubSummary}{State.World.Players.Count:N0} cầu thủ · {State.World.Clubs.Count:N0} CLB"),
                            FontSize = 13,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = OriginTheme.TextPrimary,
                            VerticalAlignment = VerticalAlignment.Center,
                        }, 1),
                        SetCol(reloadSmall, 2),
                    },
                },
            };
        }
        else
        {
            bool isTouch = State.IsTouchMode;
            var (usbBadgeText, usbBadgeBrush, touchReady) = DescribeTouchUsbReadiness();
            bool selectedTargetReady = isTouch ? touchReady : _desktopGameDetected;
            var platformCards = BuildPlatformModeCards(isTouch, usbBadgeText, usbBadgeBrush, touchReady, cardPrefix: "Onboarding");

            var connectBtn = new Button
            {
                Name = "OnboardingConnectBtn",
                Content = new TextBlock
                {
                    Text = _isConnectingLive
                        ? (isTouch ? Loc.T("Scanning USB…", "Đang quét USB…") : Loc.T("Loading FM27…", "Đang tải FM27…"))
                        : (isTouch ? Loc.T("Connect USB (FM Touch)", "Kết nối USB (FM Touch)") : Loc.T("Connect FM27", "Kết nối FM27")),
                    TextWrapping = TextWrapping.NoWrap,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                Height = 36,
                Padding = new Thickness(18, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                IsEnabled = !_isConnectingLive,
                Classes = { selectedTargetReady ? "primary-emerald" : "accent" },
            };
            connectBtn.Click += async (_, _) => await ConnectToLiveFm27Async(quietIfMissing: false);

            var toolsLink = new Button
            {
                Content = isTouch ? Loc.T("Open Guided USB Hub →", "Mở Trung tâm USB →") : Loc.T("Live Tools", "Công cụ Live"),
                Height = 36,
                Classes = { "ghost" },
            };
            toolsLink.Click += (_, _) =>
            {
                _onboardingPausedForLiveTools = true;
                SelectSection(5);
                if (isTouch) _ = _liveToolsView?.RefreshUsbDevicesAsync(quiet: false);
            };

            string hint = string.IsNullOrWhiteSpace(_lastConnectionError)
                ? (isTouch
                    ? Loc.T("Plug in your Android or iPhone/iPad via USB, open FM Touch and load your save, then click Connect USB.", "Cắm cáp USB Android hoặc iPhone/iPad, mở FM Touch và vào sẵn file save, sau đó bấm Kết nối USB.")
                    : Loc.T("Open Football Manager 27 and load your save file, then click Connect.", "Mở Football Manager 27 và vào sẵn file save của bạn, sau đó bấm Kết nối."))
                : _lastConnectionError!;

            step1Card = OriginTheme.HeroCard(
                isTouch
                    ? Loc.T("STEP 1 · CHOOSE PLATFORM & CONNECT FM TOUCH (USB)", "BƯỚC 1 · CHỌN NỀN TẢNG & KẾT NỐI FM TOUCH (USB)")
                    : Loc.T("STEP 1 · CHOOSE PLATFORM & CONNECT FM27", "BƯỚC 1 · CHỌN NỀN TẢNG & KẾT NỐI FM27"),
                new StackPanel
                {
                    Spacing = 10,
                    Children =
                    {
                        platformCards,
                        new TextBlock
                        {
                            Text = hint,
                            FontSize = 12.5,
                            Foreground = string.IsNullOrWhiteSpace(_lastConnectionError) ? OriginTheme.TextSecondary : OriginTheme.AccentAmber,
                            TextWrapping = TextWrapping.Wrap,
                        },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children = { connectBtn, toolsLink },
                        },
                    },
                },
                isTouch ? OriginTheme.AccentViolet : OriginTheme.AccentCyan);
        }

        // STEP 2
        var pickGfxBtn = new Button { Content = Loc.T("Change folder…", "Đổi thư mục…"), Height = 30, Padding = new Thickness(10, 2), Classes = { "ghost" } };
        pickGfxBtn.Click += async (_, _) => await PickGraphicsFolderAsync();
        var step2Card = new Border
        {
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 11),
            Opacity = step2Active ? 0.78 : 0.34,
            IsHitTestVisible = step2Active,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    OriginTheme.Pill(hasGfx ? Loc.T("Step 2 · Graphics ✓", "Bước 2 · Ảnh/Logo ✓") : Loc.T("Step 2 · Graphics", "Bước 2 · Ảnh/Logo"),
                        hasGfx && step2Active ? OriginTheme.AccentEmerald : OriginTheme.TextMuted, 11),
                    SetCol(new TextBlock
                    {
                        Text = MediaAssetResolver.SummaryText(Loc.IsVi),
                        FontSize = 12.5,
                        Foreground = OriginTheme.TextSecondary,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    }, 1),
                    SetCol(pickGfxBtn, 2),
                },
            },
        };

        // STEP 3: Focused primary action into Players page
        var startBtn = new Button
        {
            Content = Loc.T("Start →", "Bắt đầu →"),
            Classes = { "accent" },
            Height = 36,
            MinWidth = 128,
            FontWeight = FontWeight.Bold,
            IsEnabled = step3Active,
        };
        startBtn.Click += (_, _) => CompleteFirstTimeOnboarding(enterPlayersIfLoaded: true);

        var step3Card = new Border
        {
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = step3Active ? OriginTheme.AccentCyan : OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(step3Active ? 1.5 : 1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18, 16),
            Opacity = step3Active ? 1.0 : 0.34,
            IsHitTestVisible = step3Active,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    OriginTheme.Pill(Loc.T("Step 3", "Bước 3"), step3Active ? OriginTheme.AccentCyan : OriginTheme.TextMuted, 11),
                    SetCol(new TextBlock
                    {
                        Text = step3Active
                            ? Loc.T("Data ready — click Start to open Players.", "Dữ liệu đã sẵn sàng — bấm Bắt đầu để vào trang Cầu thủ.")
                            : Loc.T($"Unlocks after connecting your {(State.IsTouchMode ? "FM Touch" : "FM27")} save.", $"Tự mở khóa sau khi kết nối xong dữ liệu {(State.IsTouchMode ? "FM Touch" : "FM27")}."),
                        FontSize = 13,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = OriginTheme.TextPrimary,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap,
                    }, 1),
                    SetCol(startBtn, 2),
                },
            },
        };

        var skipBtn = new Button
        {
            Content = Loc.T("Skip guide", "Bỏ qua"),
            Classes = { "ghost" },
            Height = 30,
            Padding = new Thickness(10, 2),
            FontSize = 11.5,
        };
        skipBtn.Click += (_, _) => CompleteFirstTimeOnboarding(enterPlayersIfLoaded: true);

        var spotlightHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
            ColumnSpacing = 10,
            Children =
            {
                OriginTheme.Pill(Loc.T("FIRST-TIME SETUP", "HƯỚNG DẪN LẦN ĐẦU"), OriginTheme.AccentCyan, 10.5),
                SetCol(new TextBlock
                {
                    Text = Loc.T("Quick setup to start using Shinryo FM27", "Thiết lập nhanh cho lần đầu mở ứng dụng"),
                    FontSize = 14,
                    FontWeight = FontWeight.Bold,
                    Foreground = OriginTheme.TextPrimary,
                    VerticalAlignment = VerticalAlignment.Center,
                }, 1),
                SetCol(BuildInlineLanguageSwitcher("OnboardingLangViBtn", "OnboardingLangEnBtn", compact: true), 2),
                SetCol(skipBtn, 3),
            },
        };

        var spotlightPanel = new Border
        {
            Background = OriginTheme.CanvasBg,
            BorderBrush = new SolidColorBrush(OriginTheme.AccentCyan.Color, 0.45),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(22, 20),
            MaxWidth = 740,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24),
            BoxShadow = OriginTheme.CardShadow(),
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { spotlightHeader, step1Card, step2Card, step3Card },
            },
        };

        _onboardingOverlay.Background = new SolidColorBrush(OriginTheme.IsDark ? Color.FromArgb(204, 6, 8, 12) : Color.FromArgb(170, 15, 23, 42));
        _onboardingOverlay.Child = new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = spotlightPanel,
        };
        _onboardingOverlay.IsVisible = true;
    }

    DateTime _reloadConfirmArmedUntil = DateTime.MinValue;

    public async Task RequestReloadLiveFm27Async()
    {
        if (_isConnectingLive || State.IsConnectingLive) return;
        if (State.IsLedgerBusy)
        {
            State.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before reloading.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi tải lại."), isWarning: true);
            return;
        }
        if (State.Ledger.PendingCount > 0 && DateTime.UtcNow > _reloadConfirmArmedUntil)
        {
            _reloadConfirmArmedUntil = DateTime.UtcNow.AddSeconds(4.5);
            string reloadHint = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            string gameName = State.IsTouchMode ? "FM Touch" : "FM27";
            State.NotifyToast(Loc.T(
                $"{State.Ledger.PendingCount} unsaved edit(s) pending! Press Reload ({reloadHint}) again within 4s to discard and reload {gameName}.",
                $"Đang có {State.Ledger.PendingCount} thay đổi chưa lưu! Bấm Tải lại ({reloadHint}) lần nữa trong 4 giây để xác nhận bỏ & tải lại {gameName}."),
                isWarning: true);
            return;
        }
        _reloadConfirmArmedUntil = DateTime.MinValue;
        await ConnectToLiveFm27Async(quietIfMissing: false);
    }

    public async Task ConnectToLiveFm27Async(bool quietIfMissing = false)
    {
        if (_isConnectingLive || State.IsConnectingLive || State.IsLedgerBusy) return;
        _isConnectingLive = true;
        State.SetConnectingLive(true);
        _lastConnectionError = null;
        UpdateLoadLiveButtonStyle();
        if (_loadLiveBtn is not null) _loadLiveBtn.IsEnabled = false;
        RefreshOnboardingOverlay();
        if (!IsShowingWorkspaceContent && _activeSectionIdx != 5)
            SelectSection(_activeSectionIdx);

        try
        {
            if (State.IsTouchMode)
            {
                await ConnectToLiveFmTouchUsbAsync(quietIfMissing);
                return;
            }

            var (session, world) = await Task.Run(() =>
            {
                var next = Fm27LiveSession.ConnectLive(autoCalibrate: true);
                var snap = next.ReadWorldSnapshot();
                return (next, snap);
            });

            if (_isClosed || State.IsDisposed)
            {
                session.Dispose();
                return;
            }

            if (world.Players.Count == 0)
            {
                session.Dispose();
                if (State.LiveSession is not null || State.World.IsLiveProcess)
                    State.DetachDeadLiveSession();
                if (!quietIfMissing)
                {
                    _lastConnectionError = Loc.T(
                        "FM27 is running, but no active save game is loaded yet (0 players).",
                        "Đã thấy FM27 nhưng chưa nạp file save (0 cầu thủ). Hãy Load Save trong game rồi thử lại.");
                    _statusText.Text = _lastConnectionError;
                    State.NotifyToast(_lastConnectionError, isWarning: true);
                }
                return;
            }

            bool wasInWorkspace = _hasEnteredWorkspace;
            State.ApplyLiveWorld(session, world);
            _onboardingPausedForLiveTools = false;
            if (!_firstTimeOnboardingActive)
            {
                _hasEnteredWorkspace = true;
                if (!wasInWorkspace)
                    _activeSectionIdx = 0;
            }
            if (_activePlayerId is { } activePid && _playerTabs.ContainsKey(activePid))
            {
                UpdateSidebarHighlight();
            }
            else
            {
                SelectSection(_activeSectionIdx);
            }
            RefreshStatusBar();
            State.NotifyToast(Loc.T(
                $"Loaded live FM27: {world.Players.Count:N0} players · {world.Clubs.Count:N0} clubs.",
                $"Đã nạp dữ liệu FM27 thật: {world.Players.Count:N0} cầu thủ · {world.Clubs.Count:N0} CLB."));
        }
        catch (Fm27ProfileMissingException ex)
        {
            _liveToolsView?.SetDetectedModuleHint(ex.PeTimestamp, ex.ModuleSize, ex.SectionSummary);
            if (!quietIfMissing)
            {
                string gameName = State.IsTouchMode ? "FM Touch" : "FM27";
                _lastConnectionError = ex.Message;
                string msg = Loc.T(
                    $"{gameName} found, load a save first or run calibration in Live Tools.",
                    $"Đã thấy game {gameName} đang chạy — hãy mở file save trong game hoặc chạy Quét cấu trúc ở Công cụ Live.");
                _statusText.Text = msg;
                _onboardingPausedForLiveTools = true;
                RefreshOnboardingOverlay();
                SelectSection(5);
                State.NotifyToast(msg, isWarning: true);
            }
        }
        catch (Exception ex)
        {
            if (!quietIfMissing)
            {
                string gameName = State.IsTouchMode ? "FM Touch USB" : "FM27";
                _lastConnectionError = ex.Message;
                string msg = Loc.T($"Cannot attach {gameName}: {ex.Message}", $"Chưa kết nối được {gameName}: {ex.Message}");
                _statusText.Text = msg;
                State.NotifyToast(msg, isWarning: true);
            }
        }
        finally
        {
            _isConnectingLive = false;
            State.SetConnectingLive(false);
            if (_loadLiveBtn is not null) _loadLiveBtn.IsEnabled = !State.IsLedgerBusy;
            UpdateLoadLiveButtonStyle();
            if (!IsShowingWorkspaceContent && _activeSectionIdx != 5)
                SelectSection(_activeSectionIdx);
            RefreshStatusBar();
            RefreshSidebarFooter();
        }
    }

    async Task ConnectToLiveFmTouchUsbAsync(bool quietIfMissing)
    {
        // Fast path: if already attached to a live USB session, reload its fresh snapshot directly!
        if (State.LiveSession is { } existing && State.IsUsbLiveSession && existing.Memory.IsAlive)
        {
            var freshWorld = await Task.Run(() => existing.ReadWorldSnapshot());
            if (freshWorld.Players.Count > 0)
            {
                State.ApplyUsbLiveWorld(existing, freshWorld, State.ActiveUsbDevice, State.ActiveUsbTransport ?? "FM Touch USB");
                OnExternalLiveSessionConnected(freshWorld);
                State.NotifyToast(Loc.T(
                    $"Reloaded FM Touch USB: {freshWorld.Players.Count:N0} players · {freshWorld.Clubs.Count:N0} clubs.",
                    $"Đã tải lại FM Touch USB: {freshWorld.Players.Count:N0} cầu thủ · {freshWorld.Clubs.Count:N0} CLB."));
                return;
            }
            _suppressNextDisconnectToast = true;
            State.DetachDeadLiveSession();
            _lastConnectionError = Loc.T(
                "FM Touch USB is connected, but no save game is loaded on the device (0 players). Load a save and reload.",
                "Đang nối USB FM Touch nhưng thiết bị chưa nạp file save (0 cầu thủ). Hãy mở save rồi tải lại.");
            _statusText.Text = _lastConnectionError;
            if (!quietIfMissing) State.NotifyToast(_lastConnectionError, isWarning: true);
            return;
        }

        string savedHost = !string.IsNullOrWhiteSpace(State.DraftUsbHost)
            ? State.DraftUsbHost!.Trim()
            : (string.IsNullOrWhiteSpace(State.Preferences.LastUsbHost) ? "127.0.0.1" : State.Preferences.LastUsbHost);
        int savedPort = int.TryParse(State.DraftUsbPort?.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int draftPort) && draftPort is >= 1 and <= 65535
            ? draftPort
            : (State.Preferences.LastUsbPort is >= 1 and <= 65535 ? State.Preferences.LastUsbPort : 12345);
        int manualPid = int.TryParse(State.DraftUsbPid?.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int dp) && dp > 0 ? dp : 0;
        ulong manualBase = 0;
        if (!string.IsNullOrWhiteSpace(State.DraftUsbModuleBase))
        {
            string bTxt = State.DraftUsbModuleBase!.Trim();
            if (bTxt.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) bTxt = bTxt[2..];
            ulong.TryParse(bTxt, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out manualBase);
        }

        var diag = await Task.Run(() => UsbMobileDiscovery.DiagnoseEnvironment(probePort: savedPort, probeHost: savedHost));
        if (_isClosed || State.IsDisposed) return;
        State.LastUsbDiagnostics = diag;
        State.CachedUsbDevices = diag.Devices;
        var devices = diag.Devices;
        string? prefSerial = State.SelectedUsbDeviceId
            ?? (string.IsNullOrWhiteSpace(State.Preferences.LastUsbDeviceSerial) ? null : State.Preferences.LastUsbDeviceSerial);
        string lastTransport = State.Preferences.LastUsbTransportKind ?? "";

        UsbMobileDevice? PickDevice(Func<UsbMobileDevice, bool> pred) =>
            (!string.IsNullOrWhiteSpace(prefSerial)
                ? devices.FirstOrDefault(d => string.Equals(d.Id, prefSerial, StringComparison.OrdinalIgnoreCase) && pred(d))
                : null)
            ?? devices.FirstOrDefault(pred);

        var androidDev = PickDevice(d => d.Platform == UsbDevicePlatform.Android && d.IsAuthorized);
        var iosDev = PickDevice(d => d.Platform == UsbDevicePlatform.Ios && d.UsbmuxDeviceId > 0);

        // 1. Android USB Root path (when root + PID ready, unless user explicitly connected via AndroidAdbForward last time)
        int androidPid = androidDev?.DetectedGamePid is > 0 ? androidDev.DetectedGamePid.Value : manualPid;
        if (androidDev is not null && androidDev.HasRootOrDebugBridge && androidPid > 0
            && !string.Equals(lastTransport, "AndroidAdbForward", StringComparison.OrdinalIgnoreCase))
        {
            var (session, world) = await Task.Run(() =>
            {
                var next = Fm27LiveSession.ConnectAndroidUsbRoot(androidDev.Id, androidPid, autoCalibrate: true);
                var snap = next.ReadWorldSnapshot();
                return (next, snap);
            });

            if (_isClosed || State.IsDisposed)
            {
                session.Dispose();
                return;
            }

            if (world.Players.Count == 0)
            {
                session.Dispose();
                _lastConnectionError = Loc.T(
                    $"FM Touch is running on {androidDev.DisplayName}, but no save is loaded yet (0 players).",
                    $"Đã thấy FM Touch trên {androidDev.DisplayName} nhưng chưa nạp file save (0 cầu thủ).");
                _statusText.Text = _lastConnectionError;
                State.NotifyUsbDevicesChanged();
                if (!quietIfMissing) State.NotifyToast(_lastConnectionError, isWarning: true);
                return;
            }

            State.Preferences.LastUsbDeviceSerial = androidDev.Id;
            State.Preferences.LastUsbTransportKind = "AndroidRoot";
            State.Preferences.Save();
            State.ApplyUsbLiveWorld(session, world, androidDev, $"Android USB Root ({androidDev.DisplayName})");
            State.NotifyUsbDevicesChanged();
            OnExternalLiveSessionConnected(world);
            State.NotifyToast(Loc.T(
                $"Connected Android FM Touch ({androidDev.DisplayName}): {world.Players.Count:N0} players.",
                $"Đã kết nối FM Touch Android ({androidDev.DisplayName}): {world.Players.Count:N0} cầu thủ."));
            return;
        }

        // 2. Android ADB Forward + GDB-RSP path (NEVER route Android devices into iOS Mach-O probe!)
        if (androidDev is not null && (string.Equals(lastTransport, "AndroidAdbForward", StringComparison.OrdinalIgnoreCase) || (iosDev is null && diag.LocalGdbPortOpen)))
        {
            try
            {
                var (session, world) = await Task.Run(() =>
                {
                    if (!diag.LocalGdbPortOpen && !string.IsNullOrWhiteSpace(diag.AdbPath))
                        UsbMobileDiscovery.SetupAdbForward(diag.AdbPath, androidDev.Id, savedPort, savedPort);
                    var next = Fm27LiveSession.ConnectUsbGdbRsp(savedHost, savedPort, moduleBase: manualBase, moduleName: "libgame_plugin.so", autoCalibrate: true);
                    var snap = next.ReadWorldSnapshot();
                    return (next, snap);
                });
                if (_isClosed || State.IsDisposed) { session.Dispose(); return; }
                if (world.Players.Count > 0)
                {
                    State.Preferences.LastUsbHost = savedHost;
                    State.Preferences.LastUsbPort = savedPort;
                    State.Preferences.LastUsbDeviceSerial = androidDev.Id;
                    State.Preferences.LastUsbTransportKind = "AndroidAdbForward";
                    State.Preferences.Save();
                    State.ApplyUsbLiveWorld(session, world, androidDev, $"Android ADB Bridge ({androidDev.DisplayName})");
                    State.NotifyUsbDevicesChanged();
                    OnExternalLiveSessionConnected(world);
                    State.NotifyToast(Loc.T(
                        $"Connected Android FM Touch ({androidDev.DisplayName}): {world.Players.Count:N0} players.",
                        $"Đã kết nối FM Touch Android ({androidDev.DisplayName}): {world.Players.Count:N0} cầu thủ."));
                    return;
                }
                session.Dispose();
                _lastConnectionError = Loc.T(
                    $"Android USB bridge connected ({androidDev.DisplayName}), but no save is loaded yet (0 players).",
                    $"Đã nối cầu USB Android ({androidDev.DisplayName}) nhưng chưa nạp file save (0 cầu thủ).");
                _statusText.Text = _lastConnectionError;
                State.NotifyUsbDevicesChanged();
                if (!quietIfMissing) State.NotifyToast(_lastConnectionError, isWarning: true);
                return;
            }
            catch (Fm27ProfileMissingException)
            {
                throw;
            }
            catch
            {
                // Fall through to USB Hub guidance if bridge is not listening yet
            }
        }

        // 3. iOS dual-probe (usbmuxd USB OR local pymobiledevice3/iproxy tunnel) when an iOS device is connected
        if (iosDev is not null && savedPort is >= 1 and <= 65535)
        {
            try
            {
                var (session, usedTransport, world) = await Task.Run(() =>
                {
                    var (next, transport) = Fm27LiveSession.ConnectIosUsbOrLocalTunnel(
                        iosDev.UsbmuxDeviceId,
                        (ushort)savedPort,
                        savedHost,
                        moduleBase: manualBase,
                        autoCalibrate: true);
                    var snap = next.ReadWorldSnapshot();
                    return (next, transport, snap);
                });
                if (_isClosed || State.IsDisposed) { session.Dispose(); return; }
                if (world.Players.Count > 0)
                {
                    State.Preferences.LastUsbHost = savedHost;
                    State.Preferences.LastUsbPort = savedPort;
                    State.Preferences.LastUsbDeviceSerial = iosDev.Id;
                    State.Preferences.LastUsbTransportKind = "IosUsbmuxd";
                    State.Preferences.Save();
                    string label = $"{usedTransport} ({iosDev.DisplayName})";
                    State.ApplyUsbLiveWorld(session, world, iosDev, label);
                    State.NotifyUsbDevicesChanged();
                    OnExternalLiveSessionConnected(world);
                    State.NotifyToast(Loc.T(
                        $"Connected iOS FM Touch ({label}): {world.Players.Count:N0} players.",
                        $"Đã kết nối FM Touch iOS ({label}): {world.Players.Count:N0} cầu thủ."));
                    return;
                }
                session.Dispose();
                _lastConnectionError = Loc.T(
                    $"iOS FM Touch USB connected ({iosDev.DisplayName}), but no save is loaded yet (0 players).",
                    $"Đã nối USB FM Touch iOS ({iosDev.DisplayName}) nhưng chưa nạp file save (0 cầu thủ).");
                _statusText.Text = _lastConnectionError;
                State.NotifyUsbDevicesChanged();
                if (!quietIfMissing) State.NotifyToast(_lastConnectionError, isWarning: true);
                return;
            }
            catch (Fm27ProfileMissingException)
            {
                throw;
            }
            catch
            {
                // Fall through to Live Tools USB Hub where user can see readiness lights & copyable commands
            }
        }

        // 4. Generic local GDB-RSP tunnel when no specific USB device was enumerated (e.g. Wi-Fi/custom tunnel)
        if (androidDev is null && iosDev is null && diag.LocalGdbPortOpen)
        {
            try
            {
                string genericMod = string.Equals(lastTransport, "AndroidAdbForward", StringComparison.OrdinalIgnoreCase)
                    ? "libgame_plugin.so"
                    : "game_plugin";
                var (session, world) = await Task.Run(() =>
                {
                    var next = Fm27LiveSession.ConnectUsbGdbRsp(savedHost, savedPort, moduleBase: manualBase, moduleName: genericMod, autoCalibrate: true);
                    var snap = next.ReadWorldSnapshot();
                    return (next, snap);
                });
                if (world.Players.Count > 0)
                {
                    State.Preferences.LastUsbHost = savedHost;
                    State.Preferences.LastUsbPort = savedPort;
                    State.Preferences.LastUsbTransportKind = "TcpGdbRsp";
                    State.Preferences.Save();
                    State.ApplyUsbLiveWorld(session, world, null, $"USB Bridge ({savedHost}:{savedPort})");
                    State.NotifyUsbDevicesChanged();
                    OnExternalLiveSessionConnected(world);
                    State.NotifyToast(Loc.T(
                        $"Connected FM Touch ({savedHost}:{savedPort}): {world.Players.Count:N0} players.",
                        $"Đã kết nối FM Touch ({savedHost}:{savedPort}): {world.Players.Count:N0} cầu thủ."));
                    return;
                }
                session.Dispose();
                _lastConnectionError = Loc.T(
                    $"FM Touch bridge connected ({savedHost}:{savedPort}), but no save is loaded yet (0 players).",
                    $"Đã nối cầu FM Touch ({savedHost}:{savedPort}) nhưng chưa nạp file save (0 cầu thủ).");
                _statusText.Text = _lastConnectionError;
                State.NotifyUsbDevicesChanged();
                if (!quietIfMissing) State.NotifyToast(_lastConnectionError, isWarning: true);
                return;
            }
            catch (Fm27ProfileMissingException)
            {
                throw;
            }
            catch
            {
                // Fall through to USB Hub
            }
        }

        string msg = devices.Count > 0
            ? Loc.T(
                $"Found {devices.Count} USB device(s) — open USB Mobile Hub to finish setup and connect in 1 click.",
                $"Đã thấy {devices.Count} thiết bị USB — mở Trung tâm USB để xem đèn kiểm tra và kết nối 1 chạm.")
            : Loc.T(
                "No USB device ready yet. Plug in your Android or iPhone/iPad cable and use USB Mobile Hub.",
                "Chưa thấy thiết bị USB sẵn sàng. Hãy cắm cáp Android hoặc iPhone/iPad rồi mở Trung tâm USB.");
        State.NotifyUsbDevicesChanged();
        if (!quietIfMissing)
        {
            _lastConnectionError = msg;
            _statusText.Text = msg;
            if (State.World.Players.Count == 0)
            {
                _onboardingPausedForLiveTools = true;
                RefreshOnboardingOverlay();
                SelectSection(5);
            }
            State.NotifyToast(msg, isWarning: devices.Count == 0);
        }
    }

    void RefreshSidebarFooter()
    {
        var club = State.TargetClub;
        bool isLive = State.LiveSession is not null;
        bool isDisconnected = State.IsDisconnectedLiveWorld;
        if (_modeDot is not null)
            _modeDot.Fill = isLive ? OriginTheme.AccentEmerald : (isDisconnected ? OriginTheme.AccentRed : OriginTheme.AccentCyan);

        _railFooterCard.Background = OriginTheme.CardBg;
        _railFooterCard.BorderBrush = OriginTheme.BorderSubtle;
        _railFooterCard.BorderThickness = new Thickness(1);
        _railFooterCard.CornerRadius = new CornerRadius(10);
        _railFooterCard.Padding = new Thickness(12, 11);

        var clubHeader = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        if (club is not null)
            clubHeader.Children.Add(new ClubCrestControl(club, 36));
        clubHeader.Children.Add(SetCol(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 1,
            Children =
            {
                new TextBlock { Text = club?.Name ?? "-", FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = $"{State.SelectedFormationName} · {State.World.GameDate:dd/MM/yy}", FontSize = 10.5, Foreground = OriginTheme.TextSecondary },
            },
        }, 1));

        string statusLabel = isLive
            ? (State.IsUsbLiveSession ? Loc.T("FM Touch USB Live", "FM Touch USB Live") : Loc.T("Live RAM Attached", "Đã kết nối RAM"))
            : (isDisconnected
                ? (State.IsTouchMode ? Loc.T("USB Disconnected", "Mất kết nối USB") : Loc.T("FM27 Disconnected", "Mất kết nối FM27"))
                : (State.IsTouchMode ? Loc.T("Waiting for USB", "Chờ cáp USB") : Loc.T("Waiting for FM27", "Chờ kết nối FM27")));
        IBrush statusBrush = isLive ? OriginTheme.AccentEmerald : (isDisconnected ? OriginTheme.AccentRed : OriginTheme.AccentAmber);

        _railFooterCard.Child = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock { Text = Loc.T("ACTIVE CLUB", "CLB ĐANG CHỌN"), FontSize = 9.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, LetterSpacing = 0.7 },
                clubHeader,
                OriginTheme.Pill(statusLabel, statusBrush, 10.5),
            },
        };
    }

    void RebindPlayerTabsForWorld()
    {
        var byId = new Dictionary<int, PlayerEntity>(State.World.Players.Count);
        foreach (var p in State.World.Players)
            byId.TryAdd(p.Id, p);
        foreach (int pid in _playerTabs.Keys.ToArray())
        {
            if (byId.TryGetValue(pid, out var fresh))
                _playerTabs[pid] = (_playerTabs[pid].TabBtn, new PlayerProfileEditorView(State, fresh, OpenTestInXi));
            else
                _playerTabs.Remove(pid);
        }
        if (_activePlayerId is { } activePid)
        {
            if (_playerTabs.TryGetValue(activePid, out var activeEntry))
                _sectionHost.Content = activeEntry.View;
            else
            {
                _activePlayerId = null;
                SelectSection(_activeSectionIdx);
            }
        }
        RebuildPlayerTabStrip();
    }

    public void OpenPlayerProfile(PlayerEntity player)
    {
        if (!_playerTabs.TryGetValue(player.Id, out var entry))
        {
            var view = new PlayerProfileEditorView(State, player, OpenTestInXi);
            var tabBtn = new Button { Height = 28 };
            entry = (tabBtn, view);
            _playerTabs[player.Id] = entry;
        }
        else
        {
            entry.View.RefreshFromEntity();
        }
        _activePlayerId = player.Id;
        _sectionHost.Content = entry.View;
        UpdateSidebarHighlight();
        RebuildPlayerTabStrip();
    }

    public void OpenTestInXi(PlayerEntity player)
    {
        var res = State.StartSimulateInXi(player);
        EnterSection(2);
        if (res.Ok)
        {
            State.NotifyToast(Loc.T(
                $"Simulating {player.DisplayName} at {res.SlotLabel} ({res.DeltaOverall:+0.0;-0.0;0.0} pts Overall).",
                $"Đang thử lắp {player.DisplayName} vào {res.SlotLabel} ({res.DeltaOverall:+0.0;-0.0;0.0}đ tổng XI)."));
        }
    }

    void RefreshCompareTrayButton()
    {
        if (_compareTrayBtn is null) return;
        var a = State.PinnedCompareA;
        var b = State.PinnedCompareB;
        if (a is null && b is null)
        {
            _compareTrayBtn.IsVisible = false;
            return;
        }
        string labelA = a is not null ? a.DisplayName : "—";
        string labelB = b is not null ? b.DisplayName : "…";
        _compareTrayBtn.MaxWidth = 220;
        _compareTrayBtn.Content = new TextBlock
        {
            Text = Loc.T($"Compare: {labelA} vs {labelB}", $"So sánh: {labelA} vs {labelB}"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _compareTrayBtn.IsVisible = true;
    }

    async Task OpenCompareTrayDialogAsync()
    {
        var a = State.PinnedCompareA;
        var b = State.PinnedCompareB;
        string cmpKey = OperatingSystem.IsMacOS() ? "⌘D" : "Ctrl+D";
        if (a is null || b is null)
        {
            State.NotifyToast(Loc.T(
                $"Pin 2 players (Pin A/B) first, or press {cmpKey} once both slots are pinned.",
                $"Hãy ghim đủ 2 cầu thủ (Ghim A/B) trước rồi bấm So sánh hoặc {cmpKey}."),
                isWarning: true);
            return;
        }
        var topRole = RoleEvaluator.TopRoles(a, 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = RoleEvaluator.BestSlotForRole(a, topRole);
        var slot = FormationCatalog.FindOrDefault(State.SelectedFormationName).Slots.FirstOrDefault(s => s.Position == primarySlot)
                   ?? new FormationSlot(0, EnumCatalog.ShortPosCode(primarySlot), primarySlot, PitchLine.Attack, topRole, 0.5, 0.2);
        var report = TacticsEngine.BuildCandidateComparison(slot, topRole, State.SelectedPreset, a, b, Loc.IsVi);
        var dlg = new CandidateReviewDialog(report, State.World.GameDate, OpenPlayerProfile);
        await dlg.ShowDialog(this);
    }

    void UpdateSidebarHighlight()
    {
        bool hasData = State.World.Players.Count > 0;
        bool showWaitingView = !hasData && _activeSectionIdx != 5;
        bool onPlayerTab = _activePlayerId.HasValue;
        foreach (var (idx, btn, strip) in _navButtons)
        {
            btn.Classes.Clear();
            btn.Classes.Add("nav-btn");
            bool unlocked = hasData || idx == 5;
            btn.IsEnabled = unlocked;
            btn.Opacity = unlocked ? 1.0 : 0.35;
            bool isActive = !onPlayerTab && !showWaitingView && idx == _activeSectionIdx;
            if (isActive) btn.Classes.Add("nav-active");
            strip.Background = isActive ? OriginTheme.AccentCyan : Brushes.Transparent;
        }
    }

    void RebuildPlayerTabStrip()
    {
        _playerTabStrip.Children.Clear();
        _playerTabStripHost.IsVisible = _playerTabs.Count > 0;
        foreach (var kv in _playerTabs.ToArray())
        {
            int pid = kv.Key;
            var view = kv.Value.View;
            var player = State.World.Players.FirstOrDefault(p => p.Id == pid);
            string label = player?.DisplayName ?? $"#{pid}";
            Control tabContent = player is not null
                ? new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new PlayerPortraitControl(player, OriginTheme.ScoreBrush(player.Ca / 2.0), 18, showPositionBadge: false),
                        new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center },
                    },
                }
                : new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };

            var openBtn = new Button
            {
                Content = tabContent,
                Height = 28,
                Padding = new Thickness(6, 2, 10, 2),
                Classes = { _activePlayerId == pid ? "accent" : "chip" },
            };
            openBtn.Click += (_, _) =>
            {
                view.RefreshFromEntity();
                _activePlayerId = pid;
                _sectionHost.Content = view;
                UpdateSidebarHighlight();
                RebuildPlayerTabStrip();
            };
            var closeBtn = new Button { Content = "×", Width = 24, Height = 26, Padding = new Thickness(0), Classes = { "chip" } };
            closeBtn.Click += (_, _) =>
            {
                _playerTabs.Remove(pid);
                if (_activePlayerId == pid) SelectSection(_activeSectionIdx);
                RebuildPlayerTabStrip();
            };
            _playerTabStrip.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { openBtn, closeBtn } });
        }
    }

    sealed record QuickJumpEntry(bool IsClub, string Tag, string Name, string Detail, string Stat, PlayerEntity? Player, ClubEntity? Club);

    async Task OpenQuickJumpAsync()
    {
        var input = new TextBox { Watermark = Loc.T("Search players or clubs (Enter to open, Esc to close)…", "Tìm nhanh cầu thủ hoặc CLB (Enter mở, Esc đóng)…"), Height = 34 };
        var list = new ListBox { MaxHeight = 360 };
        void Refresh(string q)
        {
            var clubs = State.World.Clubs
                .Where(c => string.IsNullOrWhiteSpace(q) || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || c.CompetitionName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.Reputation)
                .Take(6)
                .Select(c => new QuickJumpEntry(true, Loc.T("CLUB", "CLB"), c.Name, c.CompetitionName, Loc.T($"Rep {c.Reputation}", $"Danh tiếng {c.Reputation}"), null, c));

            var players = State.World.Players
                .Where(p => string.IsNullOrWhiteSpace(q) || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) || p.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Ca)
                .Take(22)
                .Select(p => new QuickJumpEntry(false, p.PrimaryPositionCode(), p.DisplayName, $"{p.ClubName} · {p.AgeAt(State.World.GameDate)}{(Loc.IsVi ? "t" : "y")}", $"CA {p.Ca}/PA {p.Pa}", p, null));

            list.ItemsSource = clubs.Concat(players).ToArray();
            if (list.ItemCount > 0) list.SelectedIndex = 0;
        }
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<QuickJumpEntry>((e, _) =>
        {
            if (e is null) return new TextBlock();
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"), ColumnSpacing = 9 };
            Control mediaCtrl = e.Club is { } c
                ? new ClubCrestControl(c, 24)
                : new PlayerPortraitControl(e.Player!, OriginTheme.ScoreBrush(e.Player!.Ca / 2.0), 24, showPositionBadge: false);
            row.Children.Add(mediaCtrl);
            row.Children.Add(SetCol(OriginTheme.Pill(e.Tag, e.IsClub ? OriginTheme.AccentAmber : OriginTheme.AccentCyan, 10.5), 1));
            row.Children.Add(SetCol(new TextBlock { Text = $"{e.Name} · {e.Detail}", VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis }, 2));
            row.Children.Add(SetCol(new TextBlock { Text = e.Stat, FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center }, 3));
            return row;
        });
        OriginTheme.BindDebouncedTextChanged(input, () => Refresh(input.Text ?? ""));
        Refresh("");

        var dlg = new Window
        {
            Title = Loc.T("Quick Jump · Players & Clubs", "Tìm nhanh · Cầu thủ & CLB"),
            Width = 580,
            SizeToContent = SizeToContent.Height,
            Background = OriginTheme.CardBg,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(14),
                Spacing = 10,
                Children = { input, list },
            },
        };
        void ActivateEntry(QuickJumpEntry? entry)
        {
            if (entry is null) return;
            if (entry.Player is { } p) OpenPlayerProfile(p);
            else if (entry.Club is { } c)
            {
                State.SetTargetClub(c.Id);
                SelectSection(1);
            }
            dlg.Close();
        }
        list.DoubleTapped += (_, _) => ActivateEntry(list.SelectedItem as QuickJumpEntry);
        dlg.KeyDown += (_, ke) =>
        {
            if (ke.Key == Key.Escape) { dlg.Close(); ke.Handled = true; }
            else if (ke.Key == Key.Enter) { ActivateEntry(list.SelectedItem as QuickJumpEntry ?? (list.ItemsSource as QuickJumpEntry[])?.FirstOrDefault()); ke.Handled = true; }
        };
        await dlg.ShowDialog(this);
    }

    async Task OpenHelpShortcutsAsync()
    {
        string mod = OperatingSystem.IsMacOS() ? "⌘" : "Ctrl + ";
        string reloadKey = OperatingSystem.IsMacOS() ? "⌘R / F5" : "F5 / Ctrl+R";
        string undoRedoKey = OperatingSystem.IsMacOS() ? "⌘Z / ⌘⇧Z" : "Ctrl + Z / Y";
        string gameName = State.IsTouchMode ? "FM Touch" : "FM27";
        var shortcuts = new (string Key, string Desc)[]
        {
            (reloadKey, Loc.T($"Reload live {gameName} save & rebind frozen players", $"Tải lại dữ liệu {gameName} mới nhất & nối lại Freeze")),
            ($"{mod}K", Loc.T("Open unified Players & Clubs Command Palette", "Mở Command Palette tìm nhanh Cầu thủ & CLB")),
            ($"{mod}D", Loc.T("Compare Pinned A vs B from anywhere", "Mở so sánh 1v1 giữa 2 cầu thủ đã ghim (A vs B)")),
            ($"{mod}S", Loc.T("Commit all pending edits to memory / game", "Ghi toàn bộ thay đổi đang chờ vào game")),
            (undoRedoKey, Loc.T("Undo / Redo the last memory patch (outside text inputs)", "Hoàn tác / Làm lại patch RAM (trừ khi đang gõ chữ)")),
            ($"{mod}W / Ctrl+Tab", Loc.T("Close or cycle open Player Profile tabs", "Đóng hoặc chuyển qua lại giữa các tab cầu thủ")),
            ($"{mod}1 – 7", Loc.T("Switch between workspace sections", "Chuyển nhanh giữa 7 phân khu làm việc")),
            ("F1", Loc.T("Open this Keyboard Shortcuts & App Info guide", "Mở bảng phím tắt & thông tin ứng dụng")),
        };
        var rows = new StackPanel { Spacing = 8 };
        foreach (var (k, d) in shortcuts)
        {
            var r = new Grid { ColumnDefinitions = new ColumnDefinitions("120,*"), ColumnSpacing = 10 };
            r.Children.Add(OriginTheme.Pill(k, OriginTheme.AccentCyan, 11.5));
            r.Children.Add(SetCol(new TextBlock { Text = d, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap }, 1));
            rows.Children.Add(r);
        }

        string gfxInfo = !string.IsNullOrWhiteSpace(MediaAssetResolver.CustomDirectory)
            ? $"{MediaAssetResolver.CustomDirectory} ({MediaAssetResolver.SummaryText(Loc.IsVi)})"
            : MediaAssetResolver.SummaryText(Loc.IsVi);

        var aboutHero = OriginTheme.HeroCard("SHINRYO FM27 · ORIGIN v3.11.2", new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T(
                        $"Built completely from scratch under the MIT License with zero bundled third-party offsets.\n• Local Data Vault: {OriginPaths.DataDirectory}\n• FM Graphics Pack: {gfxInfo}",
                        $"Xây dựng mới hoàn toàn dưới giấy phép MIT, không chứa mã hay bảng offset từ bên thứ ba.\n• Thư mục dữ liệu cục bộ: {OriginPaths.DataDirectory}\n• Ảnh & Logo FM: {gfxInfo}"),
                    FontSize = 12,
                    Foreground = OriginTheme.TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        }, OriginTheme.AccentCyan);

        int screenCount = OnboardingDialog.ScreenGuides.Count;
        var openLangPickerBtn = new Button { Content = Loc.T("Language / Ngôn ngữ…", "Đổi ngôn ngữ (VI / EN)…"), Classes = { "ghost" }, Height = 30 };
        var openGuideBtn = new Button { Content = Loc.T($"Open Interactive Guide ({screenCount} Screens)", $"Mở Hướng dẫn {screenCount} Màn hình"), Classes = { "ghost" }, Height = 30 };
        var closeBtn = new Button { Content = Loc.T("Close", "Đóng"), Classes = { "accent" }, Height = 30 };
        var footerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { openLangPickerBtn, openGuideBtn, closeBtn },
        };
        var dlg = new Window
        {
            Title = Loc.T("Keyboard Shortcuts & Clean-Room Architecture", "Phím tắt & Thông tin ShinryoFM27-Origin"),
            Width = 560,
            SizeToContent = SizeToContent.Height,
            Background = OriginTheme.CanvasBg,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 12,
                Children =
                {
                    aboutHero,
                    OriginTheme.Card(Loc.T("Keyboard Shortcuts", "Phím tắt thao tác nhanh"), rows),
                    footerActions,
                },
            },
        };
        openLangPickerBtn.Click += (_, _) =>
        {
            dlg.Close();
            ReopenLanguagePicker();
        };
        openGuideBtn.Click += async (_, _) =>
        {
            dlg.Close();
            await RunSafeAsync(() => OpenOnboardingAsync(2));
        };
        closeBtn.Click += (_, _) => dlg.Close();
        dlg.KeyDown += (_, ke) => { if (ke.Key == Key.Escape) { dlg.Close(); ke.Handled = true; } };
        await dlg.ShowDialog(this);
    }

    async Task OpenOnboardingAsync(int initialStep)
    {
        var dlg = new OnboardingDialog(State, idx => SelectSection(idx), initialStep, RebuildWorkspaceTabs);
        await dlg.ShowDialog(this);
    }

    void ShowToast(string message, bool isWarning)
    {
        if (_isClosed) return;
        var accent = isWarning ? OriginTheme.AccentAmber : OriginTheme.AccentEmerald;
        _toastBanner.Background = OriginTheme.CardElevatedBg;
        _toastBanner.BorderBrush = accent;
        _toastText.Foreground = accent;
        _toastText.Text = $"{(isWarning ? "!" : "✓")} {message}";
        _toastBanner.IsVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    void RefreshStatusBar()
    {
        string source = State.World.IsLiveProcess
            ? State.World.SourceLabel
            : State.IsDisconnectedLiveWorld
                ? (State.IsTouchMode ? Loc.T("FM Touch USB Disconnected (Read-Only)", "Mất kết nối USB FM Touch (Chỉ đọc)") : Loc.T("FM27 Disconnected (Read-Only)", "Mất kết nối FM27 (Chỉ đọc)"))
                : State.IsSandboxMode
                    ? (State.IsTouchMode ? Loc.T("Sandbox Demo (Not written to FM Touch)", "Chế độ Dùng thử Sandbox (Không ghi vào FM Touch)") : Loc.T("Sandbox Demo (Not written to FM27)", "Chế độ Dùng thử Sandbox (Không ghi vào FM27)"))
                    : (State.IsTouchMode ? Loc.T("Waiting for FM Touch USB (iOS / Android)", "Chờ kết nối USB FM Touch (iOS / Android)") : Loc.T("Waiting for Live FM27", "Chờ kết nối FM27"));
        _statusText.Text = $"{source} · {State.World.GameDate:dd-MM-yyyy} · {State.World.Players.Count:N0} {Loc.T("players", "cầu thủ")} · {State.World.Clubs.Count:N0} {Loc.T("clubs", "CLB")}";
        bool hasData = State.World.Players.Count > 0;
        int pending = State.Ledger.PendingCount;
        _dirtyBadge.Text = pending > 0
            ? Loc.T($"{pending} unsaved patch(es) ▴", $"{pending} thay đổi chưa lưu ▴")
            : Loc.T("Ready", "Sẵn sàng");
        _dirtyBadge.Foreground = pending > 0 ? OriginTheme.AccentAmber : OriginTheme.TextMuted;
        _dirtyBadgeBtn.IsEnabled = pending > 0 || _diffOverlay.IsVisible;
        if (pending == 0) _diffOverlay.IsVisible = false;
        else if (_diffOverlay.IsVisible) RefreshDiffInspector();
        if (_topDivider is not null)
            _topDivider.IsVisible = hasData;
        if (_undoBtn is not null)
        {
            int steps = State.Ledger.UndoStepCount;
            bool canUndo = hasData && State.Ledger.CanUndo && !State.IsLedgerBusy;
            _undoBtn.IsVisible = hasData;
            _undoBtn.IsEnabled = canUndo;
            _undoBtn.Opacity = canUndo ? 1.0 : 0.38;
            _undoBtn.Content = steps > 0 ? Loc.T($"Undo ({steps})", $"Hoàn tác ({steps})") : Loc.T("Undo", "Hoàn tác");
            string modPre = OperatingSystem.IsMacOS() ? "⌘" : "Ctrl+";
            ToolTip.SetTip(_undoBtn, canUndo
                ? Loc.T($"Undo ({modPre}Z): {State.Ledger.PeekUndoSummary}", $"Hoàn tác ({modPre}Z): {State.Ledger.PeekUndoSummary}")
                : Loc.T("Nothing to undo", "Chưa có thay đổi để hoàn tác"));
        }
        if (_redoBtn is not null)
        {
            bool canRedo = hasData && State.Ledger.CanRedo && !State.IsLedgerBusy;
            _redoBtn.IsVisible = hasData;
            _redoBtn.IsEnabled = canRedo;
            _redoBtn.Opacity = canRedo ? 1.0 : 0.38;
            _redoBtn.Content = Loc.T("Redo", "Làm lại");
            string redoKey = OperatingSystem.IsMacOS() ? "⌘⇧Z" : "Ctrl+Y";
            ToolTip.SetTip(_redoBtn, canRedo
                ? Loc.T($"Redo ({redoKey}): {State.Ledger.PeekRedoSummary}", $"Làm lại ({redoKey}): {State.Ledger.PeekRedoSummary}")
                : Loc.T("Nothing to redo", "Không có bước để làm lại"));
        }
        if (_saveBtn is not null)
        {
            bool canSave = hasData && !State.IsDisconnectedLiveWorld && !State.IsLedgerBusy;
            _saveBtn.IsVisible = hasData;
            _saveBtn.IsEnabled = canSave;
            _saveBtn.Opacity = canSave ? 1.0 : 0.45;
            _saveBtn.Content = State.IsLedgerBusy
                ? Loc.T("Saving…", "Đang lưu…")
                : State.IsDisconnectedLiveWorld
                    ? (State.IsTouchMode ? Loc.T("USB Disconnected", "Mất kết nối USB") : Loc.T("FM27 Disconnected", "Mất kết nối FM27"))
                    : State.IsSandboxMode
                        ? (pending > 0 ? Loc.T($"Save Demo ({pending})", $"Lưu nháp Sandbox ({pending})") : Loc.T("Save Demo", "Lưu nháp Sandbox"))
                        : State.IsTouchMode
                            ? (pending > 0 ? Loc.T($"Save to FM Touch ({pending})", $"Lưu vào FM Touch ({pending})") : Loc.T("Save to FM Touch", "Lưu vào FM Touch"))
                            : (pending > 0 ? Loc.T($"Save to FM27 ({pending})", $"Lưu vào FM27 ({pending})") : Loc.T("Save to FM27", "Lưu vào FM27"));
        }
        int freezePlayers = State.Freezes.Entries.Select(e => e.PlayerId).Distinct().Count();
        _freezeBadgeBtn.IsVisible = freezePlayers > 0;
        if (freezePlayers > 0)
        {
            bool on = State.AutoFreezeEnabled;
            _freezeBadge.Text = on
                ? Loc.T($"❄ {freezePlayers} frozen · Active", $"❄ {freezePlayers} đang giữ · Đang bật")
                : Loc.T($"❄ {freezePlayers} frozen · Paused", $"❄ {freezePlayers} đang giữ · Tạm dừng");
            _freezeBadge.Foreground = on ? OriginTheme.AccentCyan : OriginTheme.AccentAmber;
        }
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
    static Control SetRow(Control c, int row) { Grid.SetRow(c, row); return c; }
}
