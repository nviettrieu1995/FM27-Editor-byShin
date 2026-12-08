using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Live FM27 connection (Desktop + FM Touch USB for Android/iOS), squad fitness freezer, and pending edits manager.</summary>
public sealed class LiveToolsView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action? _onLedgerMutated;
    readonly Action<WorldSnapshot>? _onExternalConnected;
    readonly Action _assetsIndexedHandler;
    IDisposable? _locSub;
    bool _syncingAutoCheck;
    bool _detached;
    bool _isScanningUsb;
    bool _isConnectingUsb;
    bool _hasAutoScannedUsb;
    bool _suppressSelfUsbNotify;
    readonly TextBox _dateAnchorBox = new() { Watermark = "2026-09-12", Width = 140, Height = 30 };
    readonly TextBox _scanLogBox = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxHeight = 140, FontSize = 12 };
    readonly ListBox _freezeList = new() { MinHeight = 140, MaxHeight = 200 };
    readonly ListBox _ledgerList = new() { MinHeight = 150, MaxHeight = 210 };
    readonly CheckBox _autoFreezeCheck = new() { VerticalAlignment = VerticalAlignment.Center };
    Button? _undoBtn;
    Button? _redoBtn;
    Button? _commitBtn;
    Button? _clearPendingBtn;
    TextBlock? _ledgerSubText;
    readonly TextBlock _profileStatus = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _freezeStatus = new() { FontSize = 12, Foreground = OriginTheme.AccentEmerald };
    readonly TextBlock _freezeEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly TextBlock _ledgerEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };
    readonly TextBlock _advancedTitle = new() { FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextSecondary };
    readonly TextBlock _advancedArrow = new() { Text = "▸", FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _advancedBody = new() { IsVisible = false, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };

    // FM-Touch USB Live Hub controls (Android & iOS)
    readonly ListBox _usbDeviceList = new() { MinHeight = 90, MaxHeight = 165, IsVisible = false };
    readonly TextBlock _usbEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly TextBlock _usbStatusText = new() { FontSize = 12, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap };
    readonly WrapPanel _usbReadinessStrip = new() { ItemSpacing = 6, LineSpacing = 6 };
    readonly Border _usbDeviceCallout = new() { IsVisible = false, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(10, 7) };
    readonly TextBlock _usbDeviceCalloutText = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap };
    readonly TextBox _usbHostBox = new() { Width = 128, Height = 30, Watermark = "127.0.0.1" };
    readonly TextBox _usbPortBox = new() { Width = 84, Height = 30, Watermark = "12345" };
    readonly TextBox _usbPidBox = new() { Width = 92, Height = 30, Watermark = "PID auto" };
    readonly TextBox _usbModBaseBox = new() { Width = 148, Height = 30, Watermark = "0x... (auto)" };
    readonly TextBox _touchDateAnchorBox = new() { Width = 132, Height = 30, Watermark = "2026-09-12" };
    readonly StackPanel _usbSetupBody = new() { IsVisible = true, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
    readonly TextBlock _usbSetupArrow = new() { Text = "▾", FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _usbGuideTabHost = new() { Spacing = 6 };
    readonly StackPanel _usbAdvancedBody = new() { IsVisible = false, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
    readonly TextBlock _usbAdvancedArrow = new() { Text = "▸", FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _touchUsbContent = new() { Spacing = 10 };
    readonly DispatcherTimer _usbWatchTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    Border? _touchUsbCard;
    Border? _desktopCalCard;
    Button? _usbSmartConnectBtn;
    Button? _usbScanBtn;
    Button? _usbGuideAndroidTabBtn;
    Button? _usbGuideIosTabBtn;
    Button? _usbConnectAndroidRootBtn;
    Button? _usbConnectAndroidFwdBtn;
    Button? _usbConnectIosBtn;
    Button? _usbConnectTcpBtn;
    Button? _editionQuickSwitchBtn;
    Button? _desktopSaveCalBtn;
    Button? _touchSaveCalBtn;
    bool _usbGuideShowIos;
    bool _userManuallyCollapsedGuide;
    bool _syncingUsbList;
    string? _lastSelectedUsbId;
    string _lastUsbFingerprint = "";
    IReadOnlyList<UsbMobileDevice> _usbDevices = [];
    UsbEnvironmentDiagnostics? _usbDiag;

    CalibrationReport? _lastReport;
    FmEditionMode? _lastReportEdition;

    public LiveToolsView(WorkspaceState state, Action? onLedgerMutated = null, Action<WorldSnapshot>? onExternalConnected = null)
    {
        _state = state;
        _onLedgerMutated = onLedgerMutated;
        _onExternalConnected = onExternalConnected;

        _usbHostBox.Text = _state.DraftUsbHost ?? (string.IsNullOrWhiteSpace(_state.Preferences.LastUsbHost) ? "127.0.0.1" : _state.Preferences.LastUsbHost);
        _usbPortBox.Text = _state.DraftUsbPort ?? (_state.Preferences.LastUsbPort is >= 1 and <= 65535 ? _state.Preferences.LastUsbPort.ToString(CultureInfo.InvariantCulture) : "12345");
        if (!string.IsNullOrEmpty(_state.DraftUsbPid)) _usbPidBox.Text = _state.DraftUsbPid;
        if (!string.IsNullOrEmpty(_state.DraftUsbModuleBase)) _usbModBaseBox.Text = _state.DraftUsbModuleBase;
        if (!string.IsNullOrEmpty(_state.DraftDateAnchor))
        {
            _dateAnchorBox.Text = _state.DraftDateAnchor;
            _touchDateAnchorBox.Text = _state.DraftDateAnchor;
        }
        _usbDevices = _state.CachedUsbDevices;
        _usbDiag = _state.LastUsbDiagnostics;
        _lastSelectedUsbId = _state.SelectedUsbDeviceId;

        _usbHostBox.TextChanged += (_, _) => _state.DraftUsbHost = _usbHostBox.Text;
        _usbPortBox.TextChanged += (_, _) =>
        {
            _state.DraftUsbPort = _usbPortBox.Text;
            RebuildUsbSetupGuideTab();
            UpdateUsbButtonsEnabled();
        };
        _usbPidBox.TextChanged += (_, _) =>
        {
            _state.DraftUsbPid = _usbPidBox.Text;
            RebuildUsbSetupGuideTab();
            UpdateUsbButtonsEnabled();
        };
        _usbModBaseBox.TextChanged += (_, _) => _state.DraftUsbModuleBase = _usbModBaseBox.Text;
        _dateAnchorBox.TextChanged += (_, _) =>
        {
            _state.DraftDateAnchor = _dateAnchorBox.Text;
            if (!string.Equals(_touchDateAnchorBox.Text, _dateAnchorBox.Text, StringComparison.Ordinal))
                _touchDateAnchorBox.Text = _dateAnchorBox.Text;
        };
        _touchDateAnchorBox.TextChanged += (_, _) =>
        {
            _state.DraftDateAnchor = _touchDateAnchorBox.Text;
            if (!string.Equals(_dateAnchorBox.Text, _touchDateAnchorBox.Text, StringComparison.Ordinal))
                _dateAnchorBox.Text = _touchDateAnchorBox.Text;
        };

        _usbWatchTimer.Tick += (_, _) =>
        {
            if (_detached || !_state.IsTouchMode || _state.LiveSession is not null || _isScanningUsb || _isConnectingUsb || _state.IsConnectingLive || TopLevel.GetTopLevel(this) is null)
                return;
            _ = RefreshUsbDevicesAsync(quiet: true, fromWatcher: true);
        };

        _assetsIndexedHandler = RefreshAll;
        BuildUi();
        if (_usbDevices.Count > 0)
        {
            ApplyDeviceListNoFlicker(_usbDevices, notify: false);
            int androidCount = _usbDevices.Count(d => d.Platform == UsbDevicePlatform.Android);
            int iosCount = _usbDevices.Count(d => d.Platform == UsbDevicePlatform.Ios);
            _usbStatusText.Text = Loc.T(
                $"Found {_usbDevices.Count} USB device(s) ({androidCount} Android, {iosCount} iOS) · Auto-detect active.",
                $"Đã thấy {_usbDevices.Count} thiết bị USB ({androidCount} Android, {iosCount} iOS) · Đang tự dò cắm cáp.");
        }
        RebuildUsbReadinessStrip();
        RebuildUsbSetupGuideTab();
        RefreshAll();
        _state.Ledger.Changed += RefreshAll;
        _state.LedgerBusyChanged += RefreshAll;
        _state.WorldReloaded += RefreshAll;
        _state.FreezeStateChanged += RefreshAll;
        _state.LiveSessionDisconnected += OnLiveSessionDisconnected;
        _state.EditionModeChanged += OnEditionModeChanged;
        _state.ConnectionBusyChanged += UpdateUsbButtonsEnabled;
        _state.UsbDevicesChanged += OnUsbDevicesChangedFromState;
        AttachedToVisualTree += (_, _) =>
        {
            MediaAssetResolver.AssetsIndexed += _assetsIndexedHandler;
            SyncFromCachedUsbState();
            RefreshAll();
            SyncUsbWatcherTimer();
            TriggerOneShotUsbAutoScanIfNeeded();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            _usbWatchTimer.Stop();
            MediaAssetResolver.AssetsIndexed -= _assetsIndexedHandler;
        };
    }

    async Task RunSafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            if (!_detached)
                _state.NotifyToast(Loc.T($"Action failed: {ex.Message}", $"Thao tác gặp lỗi: {ex.Message}"), isWarning: true);
        }
    }

    void OnUsbDevicesChangedFromState()
    {
        if (_detached || _suppressSelfUsbNotify) return;
        SyncFromCachedUsbState();
    }

    void SyncFromCachedUsbState()
    {
        if (_detached) return;
        bool diagChanged = !ReferenceEquals(_usbDiag, _state.LastUsbDiagnostics);
        bool listChanged = !ReferenceEquals(_usbDevices, _state.CachedUsbDevices);
        if (!diagChanged && !listChanged) return;
        _usbDiag = _state.LastUsbDiagnostics;
        ApplyDeviceListNoFlicker(_state.CachedUsbDevices, notify: false);
        if (_usbDevices.Count > 0)
        {
            int androidCount = _usbDevices.Count(d => d.Platform == UsbDevicePlatform.Android);
            int iosCount = _usbDevices.Count(d => d.Platform == UsbDevicePlatform.Ios);
            _usbStatusText.Text = Loc.T(
                $"Found {_usbDevices.Count} USB device(s) ({androidCount} Android, {iosCount} iOS) · Auto-detect active.",
                $"Đã thấy {_usbDevices.Count} thiết bị USB ({androidCount} Android, {iosCount} iOS) · Đang tự dò cắm cáp.");
        }
        RebuildUsbReadinessStrip();
        RebuildUsbSetupGuideTab();
        UpdateUsbButtonsEnabled();
    }

    void OnLiveSessionDisconnected()
    {
        _lastReport = null;
        _lastReportEdition = null;
        RefreshAll();
    }

    void OnEditionModeChanged()
    {
        _lastReport = null;
        _lastReportEdition = null;
        RefreshAll();
        SyncUsbWatcherTimer();
        TriggerOneShotUsbAutoScanIfNeeded();
    }

    void SyncUsbWatcherTimer()
    {
        if (!_detached && _state.IsTouchMode && _state.LiveSession is null && TopLevel.GetTopLevel(this) is not null)
        {
            if (!_usbWatchTimer.IsEnabled) _usbWatchTimer.Start();
        }
        else
        {
            _usbWatchTimer.Stop();
        }
    }

    void TriggerOneShotUsbAutoScanIfNeeded()
    {
        if (_detached || _hasAutoScannedUsb || !_state.IsTouchMode || _usbDevices.Count > 0 || _isScanningUsb || TopLevel.GetTopLevel(this) is null)
            return;
        _hasAutoScannedUsb = true;
        _ = RefreshUsbDevicesAsync(quiet: true);
    }

    public void Detach()
    {
        _detached = true;
        _usbWatchTimer.Stop();
        _state.Ledger.Changed -= RefreshAll;
        _state.LedgerBusyChanged -= RefreshAll;
        _state.WorldReloaded -= RefreshAll;
        _state.FreezeStateChanged -= RefreshAll;
        _state.LiveSessionDisconnected -= OnLiveSessionDisconnected;
        _state.EditionModeChanged -= OnEditionModeChanged;
        _state.ConnectionBusyChanged -= UpdateUsbButtonsEnabled;
        _state.UsbDevicesChanged -= OnUsbDevicesChangedFromState;
        MediaAssetResolver.AssetsIndexed -= _assetsIndexedHandler;
        _locSub?.Dispose();
        _locSub = null;
    }

    public void SetDetectedModuleHint(uint peTimestamp, uint moduleSize, string sectionSummary)
    {
        if (_state.IsTouchMode)
        {
            _usbAdvancedBody.IsVisible = true;
            _usbAdvancedArrow.Text = "▾";
            _usbStatusText.Text = Loc.T(
                $"Detected FM Touch binary (0x{peTimestamp:X8}, size 0x{moduleSize:X}) — load a save on the device, or enter today's in-game date in Advanced below to re-calibrate.",
                $"Đã nhận diện module FM Touch (0x{peTimestamp:X8}, cỡ 0x{moduleSize:X}) — hãy mở sẵn file save trên máy, hoặc nhập ngày trong save ở mục Nâng cao bên dưới để quét lại.");
            return;
        }
        _advancedBody.IsVisible = true;
        _advancedArrow.Text = "▾";
        _scanLogBox.Text = Loc.T(
            "FM27 is running, and it looks like a newer patch. Enter today's in-game save date above (e.g. 2026-09-12), then click 'Scan New FM27 Patch' and 'Save Result'.",
            "Đã thấy game FM27 đang chạy nhưng đây là phiên bản mới. Hãy nhập ngày hiện tại trong save ở ô trên (VD: 2026-09-12) rồi bấm 'Quét lại bản FM27 mới' và 'Lưu kết quả'.");
    }

    void BuildUi()
    {
        _locSub?.Dispose();
        _locSub = Loc.Bind(() =>
        {
            _autoFreezeCheck.Content = Loc.T("Auto-keep every 2s", "Tự động giữ mỗi 2 giây");
            _advancedTitle.Text = Loc.T(
                "Advanced options (only use when FM27 releases a new update)",
                "Tùy chọn nâng cao (chỉ dùng khi FM27 vừa ra bản cập nhật mới)");
            if (_usbScanBtn is not null) _usbScanBtn.Content = Loc.T("Rescan USB", "Quét lại USB");
            if (_usbConnectAndroidRootBtn is not null) _usbConnectAndroidRootBtn.Content = Loc.T("Connect Android USB (Root)", "Kết nối Android USB (Root)");
            if (_usbConnectAndroidFwdBtn is not null) _usbConnectAndroidFwdBtn.Content = Loc.T("ADB Forward + GDB-RSP", "ADB Forward + GDB-RSP");
            if (_usbConnectIosBtn is not null) _usbConnectIosBtn.Content = Loc.T("Connect iOS USB (usbmuxd / Tunnel)", "Kết nối iOS USB (usbmuxd / Tunnel)");
            if (_usbConnectTcpBtn is not null) _usbConnectTcpBtn.Content = Loc.T("Connect TCP / GDB-RSP", "Kết nối Tunnel TCP / GDB-RSP");
            _usbEmptyHint.Text = Loc.T(
                "Plug in your iPhone, iPad, or Android device via USB cable — ShinryoFM27 auto-detects it every 2.5 seconds.",
                "Cắm cáp USB iPhone, iPad hoặc điện thoại Android — ShinryoFM27 tự động nhận thiết bị mỗi 2.5 giây.");
            RebuildUsbReadinessStrip();
            RebuildUsbSetupGuideTab();
            UpdateUsbButtonsEnabled();
        });

        var connectNowBtn = new Button { Content = Loc.T("Connect & Reload FM27", "Kết nối & Tải lại FM27"), Height = 34, Classes = { "accent" } };
        connectNowBtn.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is MainShellWindow shell)
                await shell.RequestReloadLiveFm27Async();
            else
            {
                try
                {
                    _state.LoadLiveWindows();
                    _state.NotifyToast(_state.World.Players.Count > 0
                        ? Loc.T("Connected to running FM27 save.", "Đã kết nối với game FM27 đang chạy.")
                        : Loc.T("FM27 is running, but no save game is loaded yet.", "Đã thấy FM27 nhưng chưa nạp file save."),
                        isWarning: _state.World.Players.Count == 0);
                }
                catch (Exception ex)
                {
                    _state.NotifyToast(Loc.T($"Could not connect to FM27: {ex.Message}", $"Chưa kết nối được FM27: {ex.Message}"), isWarning: true);
                }
            }
        };

        var pickGfxBtn = new Button { Content = Loc.T("Choose Faces & Logos Folder…", "Chọn thư mục Ảnh & Logo…"), Height = 34, Classes = { "ghost" } };
        pickGfxBtn.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is MainShellWindow shell)
                await shell.PickGraphicsFolderAsync();
        };

        var runScanBtn = new Button { Content = Loc.T("Scan New FM27 Patch", "Quét lại bản FM27 mới"), Height = 30, Classes = { "ghost" } };
        var saveCalibratedBtn = new Button { Content = Loc.T("Save Result", "Lưu kết quả"), Height = 30, IsEnabled = false };
        _desktopSaveCalBtn = saveCalibratedBtn;
        runScanBtn.Click += async (_, _) =>
        {
            runScanBtn.IsEnabled = false;
            try
            {
                await RunCalibrationScanAsync();
                saveCalibratedBtn.IsEnabled = _lastReport is not null && _lastReportEdition == FmEditionMode.Desktop;
            }
            finally
            {
                runScanBtn.IsEnabled = true;
            }
        };

        var exportTemplateBtn = new Button { Content = Loc.T("Export Sample File…", "Xuất file mẫu…"), Height = 30 };
        exportTemplateBtn.Click += (_, _) =>
        {
            try
            {
                Fm27RuntimeScanner.ExportUserProfileTemplate();
                _profileStatus.Text = Loc.T($"Exported sample file to: {Fm27RuntimeScanner.UserProfilePath}", $"Đã xuất file mẫu ra: {Fm27RuntimeScanner.UserProfilePath}");
                _state.NotifyToast(Loc.T("Exported sample file.", "Đã xuất file mẫu."));
            }
            catch (Exception ex)
            {
                _state.NotifyToast(Loc.T($"Could not export sample file: {ex.Message}", $"Không xuất được file mẫu: {ex.Message}"), isWarning: true);
            }
        };

        saveCalibratedBtn.Click += (_, _) =>
        {
            if (_lastReport is null) return;
            try
            {
                var parsed = Fm27BuildCatalog.Parse(_lastReport.GeneratedProfileJson);
                var matched = parsed.Match(_lastReport.PeTimestamp, _lastReport.ImageSize) ?? parsed.LatestSteamOrDefault();
                if (matched is null || (matched.PersonTableRva == 0 && matched.PlayerListRva == 0))
                {
                    _state.NotifyToast(Loc.T("Calibration scan found no valid player table — make sure a save is loaded before saving.", "Chưa quét được bảng cầu thủ hợp lệ — hãy load sẵn file save trong FM27 trước khi lưu."), isWarning: true);
                    return;
                }
                string path = Fm27RuntimeScanner.UserProfilePath;
                string merged = Fm27AutoCalibrator.MergeProfileJsonIfPresent(path, _lastReport.GeneratedProfileJson, _lastReport.PeTimestamp, _lastReport.ImageSize);
                OriginPaths.WriteTextAtomic(path, merged);
                _profileStatus.Text = Loc.T("Saved & merged configuration for the current FM27 version.", "Đã lưu & gộp cấu hình nhận diện bản FM27 hiện tại.");
                _state.NotifyToast(Loc.T("Saved FM27 version configuration.", "Đã lưu cấu hình bản FM27 mới."));
                RefreshAll();
            }
            catch (Exception ex)
            {
                _state.NotifyToast(Loc.T($"Could not save configuration: {ex.Message}", $"Không lưu được cấu hình: {ex.Message}"), isWarning: true);
            }
        };

        _advancedBody.Children.AddRange(
        [
            new TextBlock
            {
                Text = Loc.T(
                    "Only use this if FM27 just updated and Connect shows an error: enter your exact in-game date, click 'Scan New FM27 Patch', then click 'Save Result'.",
                    "Chỉ cần dùng mục này nếu FM27 vừa update bản mới mà nút Kết nối báo lỗi: nhập đúng ngày trong save, bấm 'Quét lại bản FM27 mới' rồi bấm 'Lưu kết quả'."),
                FontSize = 12,
                Foreground = OriginTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
            },
            new WrapPanel
            {
                ItemSpacing = 8,
                LineSpacing = 8,
                Children =
                {
                    new TextBlock { Text = Loc.T("In-game save date:", "Ngày trong save:"), VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextSecondary },
                    _dateAnchorBox,
                    runScanBtn,
                    saveCalibratedBtn,
                    exportTemplateBtn,
                },
            },
            _profileStatus,
            _scanLogBox,
        ]);

        var advHeaderBtn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Classes = { "ghost" },
            Padding = new Thickness(8, 6),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    _advancedTitle,
                    SetColLocal(_advancedArrow, 1),
                },
            },
        };
        advHeaderBtn.Click += (_, _) =>
        {
            _advancedBody.IsVisible = !_advancedBody.IsVisible;
            _advancedArrow.Text = _advancedBody.IsVisible ? "▾" : "▸";
        };
        var advancedPanel = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6),
            Child = new StackPanel
            {
                Children = { advHeaderBtn, _advancedBody },
            },
        };

        var desktopToTouchBtn = new Button { Name = "DesktopCardSwitchTouchBtn", Content = Loc.T("Switch to FM Touch (USB iOS/Android)", "Chuyển sang FM Touch (USB iOS/Android)"), Height = 34, Classes = { "ghost" } };
        desktopToTouchBtn.Click += (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is MainShellWindow shell)
                shell.RequestSwitchEditionMode(FmEditionMode.Touch);
            else
                _state.SetEditionMode(FmEditionMode.Touch);
        };

        _desktopCalCard = OriginTheme.HeroCard(
            Loc.T("Connect to FM27 Desktop (PC / Mac)", "Kết nối FM27 Desktop (PC / Mac)"),
            new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Text = Loc.T(
                            "Open FM27 on this PC/Mac and load your save first, then click the button below to load all clubs and players.",
                            "Mở game FM27 trên máy tính này và vào sẵn file save của bạn, sau đó bấm nút bên dưới để đọc toàn bộ dữ liệu đội bóng."),
                        FontSize = 12.5,
                        Foreground = OriginTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new WrapPanel
                    {
                        ItemSpacing = 8,
                        LineSpacing = 8,
                        Children = { connectNowBtn, pickGfxBtn, desktopToTouchBtn },
                    },
                    advancedPanel,
                },
            },
            OriginTheme.AccentCyan);

        _touchUsbCard = BuildTouchUsbHubCard();

        _autoFreezeCheck.IsCheckedChanged += (_, _) =>
        {
            if (_syncingAutoCheck) return;
            _state.SetAutoFreeze(_autoFreezeCheck.IsChecked == true);
        };

        var freezeTeamBtn = new Button { Content = Loc.T("Keep Squad at 100% Fitness", "Giữ 100% thể lực cả đội"), Height = 30, Classes = { "accent" } };
        freezeTeamBtn.Click += async (_, _) => await RunSafeAsync(FreezeTargetClubFitnessAsync);

        var matchdayFreezeBtn = new Button { Content = Loc.T("Matchday Top 18 + Freeze", "Top 18 Ra sân + Giữ thể lực"), Height = 30 };
        matchdayFreezeBtn.Click += async (_, _) => await RunSafeAsync(async () =>
        {
            if (_state.IsDisconnectedLiveWorld)
            {
                string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T($"{gameName} disconnected — press {reloadKey} to reconnect before locking fitness.", $"Đã mất kết nối {gameName} — hãy bấm {reloadKey} để kết nối lại trước."), isWarning: true);
                return;
            }
            if (_state.IsLedgerBusy) return;
            var (mod, frz) = await _state.ApplyMatchdayReadyTop18Async(alsoFreeze: true);
            if (_detached) return;
            RefreshAll();
            _onLedgerMutated?.Invoke();
            if (mod == 0 && frz == 0)
            {
                _state.NotifyToast(Loc.T("No eligible squad players found to prepare/lock.", "Không tìm thấy cầu thủ đội hình nào để hồi & giữ thể lực."), isWarning: true);
                return;
            }
            _state.NotifyToast(Loc.T(
                $"Prepared & locked Top {mod} matchday players ({frz} frozen at 100% fitness).",
                $"Đã hồi & giữ thể lực 100% cho Top {mod} cầu thủ ra sân."));
        });

        var enforceNowBtn = new Button { Content = Loc.T("Apply Now", "Áp dụng ngay"), Height = 30 };
        enforceNowBtn.Click += async (_, _) => await RunSafeAsync(() => EnforceFreezesAsync(showToast: true));

        var removeFreezeBtn = new Button { Content = Loc.T("Remove Selected", "Bỏ chọn"), Height = 30 };
        removeFreezeBtn.Click += (_, _) =>
        {
            if (_freezeList.SelectedItem is FreezeEntry fe)
            {
                _state.Freezes.Remove(fe.PlayerId);
                if (_state.Freezes.Entries.Count == 0)
                    _state.SetAutoFreeze(false);
                RefreshAll();
                _state.NotifyFreezeChanged();
            }
        };

        _freezeList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<FreezeEntry>((fe, _) =>
            fe is null ? new TextBlock() : new TextBlock { Text = $"{fe.PlayerName} · {fe.FieldLabel}", Foreground = OriginTheme.TextPrimary });

        _freezeEmptyHint.Text = Loc.T(
            "No players locked yet. Click the button above or 'Freeze 100% Fit' inside any player profile.",
            "Chưa có cầu thủ nào đang được giữ thể lực. Bấm nút ở trên hoặc bấm 'Đóng băng 100%' trong hồ sơ từng cầu thủ.");
        _ledgerEmptyHint.Text = Loc.T(
            "No unsaved changes. Whenever you edit player stats or club finances, your changes appear here so you can check or undo them.",
            "Chưa có thay đổi nào chờ lưu. Khi bạn sửa cầu thủ hoặc CLB, danh sách thay đổi sẽ hiện tại đây để kiểm tra hoặc hoàn tác.");

        var freezeCard = OriginTheme.Card(Loc.T("Keep 100% Fitness (Freeze)", "Giữ 100% thể lực (Đóng băng)"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("Keep players at full fitness and match sharpness all season.", "Giữ cầu thủ luôn đầy thể lực và phong độ trong suốt mùa giải."),
                    FontSize = 12,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                },
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { freezeTeamBtn, matchdayFreezeBtn, enforceNowBtn, removeFreezeBtn, _autoFreezeCheck, _freezeStatus } },
                _freezeEmptyHint,
                _freezeList,
            },
        });

        _ledgerList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<MemoryPatch>((p, _) =>
            p is null ? new TextBlock() : new TextBlock { Text = $"[{p.Timestamp.LocalDateTime:HH:mm:ss}] {p.Summary}", Foreground = OriginTheme.TextSecondary });

        _undoBtn = new Button { Content = Loc.T("Undo", "Hoàn tác"), Height = 30 };
        _undoBtn.Click += async (_, _) => await RunSafeAsync(async () =>
        {
            if (_state.IsLedgerBusy) return;
            bool hadUndo = _state.Ledger.CanUndo;
            var undone = await _state.UndoAsync();
            if (_detached) return;
            _onLedgerMutated?.Invoke();
            if (undone is not null)
                _state.NotifyToast(Loc.T($"Undid: {undone.Summary}", $"Đã hoàn tác: {undone.Summary}"));
            else if (hadUndo)
                _state.NotifyToast(Loc.T("Cannot undo committed RAM edit while game is disconnected or pointer changed.", "Không thể hoàn tác thay đổi đã ghi RAM khi game đã ngắt kết nối hoặc đổi vùng nhớ."), isWarning: true);
        });

        _redoBtn = new Button { Content = Loc.T("Redo", "Làm lại"), Height = 30 };
        _redoBtn.Click += async (_, _) => await RunSafeAsync(async () =>
        {
            if (_state.IsLedgerBusy) return;
            bool hadRedo = _state.Ledger.CanRedo;
            var redone = await _state.RedoAsync();
            if (_detached) return;
            _onLedgerMutated?.Invoke();
            if (redone is not null)
                _state.NotifyToast(Loc.T($"Redid: {redone.Summary}", $"Đã làm lại: {redone.Summary}"));
            else if (hadRedo)
                _state.NotifyToast(Loc.T("Cannot redo committed RAM edit while game is disconnected or pointer changed.", "Không thể làm lại thay đổi RAM khi game đã ngắt kết nối hoặc đổi vùng nhớ."), isWarning: true);
        });

        _commitBtn = new Button { Height = 30, Classes = { "accent" } };
        _commitBtn.Click += async (_, _) => await RunSafeAsync(async () =>
        {
            if (_state.IsLedgerBusy) return;
            var res = await _state.CommitPendingEditsWithMessageAsync(Loc.IsVi);
            if (_detached) return;
            _onLedgerMutated?.Invoke();
            _state.NotifyToast(res.Message, isWarning: res.IsWarning);
        });

        _clearPendingBtn = new Button { Content = Loc.T("Discard Pending", "Hủy thay đổi chờ"), Height = 30 };
        _clearPendingBtn.Click += (_, _) =>
        {
            if (_state.IsLedgerBusy) return;
            int dropped = _state.Ledger.DiscardAllPending();
            _onLedgerMutated?.Invoke();
            _state.NotifyToast(Loc.T($"Discarded {dropped} pending edit(s).", $"Đã hủy {dropped} thay đổi đang chờ."));
        };

        _ledgerSubText = new TextBlock
        {
            FontSize = 12,
            Foreground = OriginTheme.TextMuted,
            TextWrapping = TextWrapping.Wrap,
        };

        var ledgerCard = OriginTheme.Card(Loc.T("Edit History & Save", "Lịch sử chỉnh sửa & Lưu"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
                _ledgerSubText,
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { _undoBtn, _redoBtn, _commitBtn!, _clearPendingBtn } },
                _ledgerEmptyHint,
                _ledgerList,
            },
        });

        freezeCard.MinHeight = 240;
        ledgerCard.MinHeight = 240;

        var bottomRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = OriginTheme.GridGutter };
        bottomRow.Children.Add(freezeCard);
        Grid.SetColumn(ledgerCard, 1);
        bottomRow.Children.Add(ledgerCard);

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = OriginTheme.PageMargin,
                Spacing = OriginTheme.SectionSpacing,
                Children =
                {
                    OriginTheme.PageHeader(
                        Loc.T("Live Tools & USB Mobile Hub", "Công cụ Live & Kết nối USB Mobile"),
                        Loc.T("Connect to FM27 Desktop or FM Touch via USB (Android & iOS), keep fitness at 100%, and manage pending edits.", "Kết nối FM27 Desktop hoặc FM Touch qua cáp USB (Android & iOS), giữ thể lực 100% và quản lý thay đổi trước khi lưu.")),
                    _kpiStrip,
                    _touchUsbCard!,
                    _desktopCalCard!,
                    bottomRow,
                },
            },
        };
    }

    Border BuildTouchUsbHubCard()
    {
        _usbSmartConnectBtn = new Button { Name = "UsbSmartConnectBtn", Height = 36, Padding = new Thickness(16, 0), FontWeight = FontWeight.Bold, Classes = { "accent" } };
        _usbSmartConnectBtn.Click += async (_, _) => await RunSafeAsync(RunSmartUsbPrimaryActionAsync);

        _usbScanBtn = new Button { Name = "UsbScanBtn", Content = Loc.T("Rescan USB", "Quét lại USB"), Height = 34, Classes = { "ghost" } };
        _usbScanBtn.Click += async (_, _) => await RunSafeAsync(() => RefreshUsbDevicesAsync(quiet: false));

        _editionQuickSwitchBtn = new Button { Name = "LiveToolsEditionSwitchBtn", Height = 34, Classes = { "ghost" } };
        _editionQuickSwitchBtn.Click += (_, _) =>
        {
            var next = _state.IsTouchMode ? FmEditionMode.Desktop : FmEditionMode.Touch;
            if (TopLevel.GetTopLevel(this) is MainShellWindow shell)
                shell.RequestSwitchEditionMode(next);
            else
                _state.SetEditionMode(next);
        };

        // Low-level explicit connect actions (inside collapsible Advanced panel)
        _usbConnectAndroidRootBtn = new Button { Name = "UsbConnectAndroidRootBtn", Content = Loc.T("Connect Android USB (Root)", "Kết nối Android USB (Root)"), Height = 30, Classes = { "primary-emerald" } };
        _usbConnectAndroidRootBtn.Click += async (_, _) => await RunSafeAsync(ConnectSelectedAndroidRootAsync);

        _usbConnectAndroidFwdBtn = new Button { Name = "UsbConnectAndroidFwdBtn", Content = Loc.T("ADB Forward + GDB-RSP", "ADB Forward + GDB-RSP"), Height = 30, Classes = { "ghost" } };
        _usbConnectAndroidFwdBtn.Click += async (_, _) => await RunSafeAsync(ConnectSelectedAndroidForwardAsync);

        _usbConnectIosBtn = new Button { Name = "UsbConnectIosBtn", Content = Loc.T("Connect iOS USB (usbmuxd / Tunnel)", "Kết nối iOS USB (usbmuxd / Tunnel)"), Height = 30, Classes = { "accent" } };
        _usbConnectIosBtn.Click += async (_, _) => await RunSafeAsync(ConnectSelectedIosUsbmuxAsync);

        _usbConnectTcpBtn = new Button { Name = "UsbConnectTcpBtn", Content = Loc.T("Connect TCP / GDB-RSP", "Kết nối Tunnel TCP / GDB-RSP"), Height = 30, Classes = { "ghost" } };
        _usbConnectTcpBtn.Click += async (_, _) => await RunSafeAsync(ConnectCustomTcpGdbRspAsync);

        _usbDeviceCallout.Child = _usbDeviceCalloutText;

        _usbDeviceList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<UsbMobileDevice>((dev, _) =>
        {
            if (dev is null) return new TextBlock();
            bool isAndroid = dev.Platform == UsbDevicePlatform.Android;
            var platPill = OriginTheme.Pill(isAndroid ? "ANDROID" : "iOS", isAndroid ? OriginTheme.AccentEmerald : OriginTheme.AccentViolet, 10);
            string pidInfo = dev.DetectedGamePid is { } pid
                ? $" · {dev.DetectedGamePackage ?? "FM Touch"} (PID {pid})"
                : (!string.IsNullOrWhiteSpace(dev.DetectedGamePackage) ? $" · {dev.DetectedGamePackage}" : "");
            var title = new TextBlock
            {
                Text = $"{dev.DisplayName} ({dev.OsVersion}){pidInfo}",
                FontSize = 12.5,
                FontWeight = FontWeight.SemiBold,
                Foreground = OriginTheme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var sub = new TextBlock
            {
                Text = $"{dev.Id} · {dev.TransportHint}",
                FontSize = 11.5,
                Foreground = dev.IsAuthorized ? OriginTheme.TextSecondary : OriginTheme.AccentAmber,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10, Margin = new Thickness(2) };
            row.Children.Add(platPill);
            row.Children.Add(SetColLocal(new StackPanel { Spacing = 2, Children = { title, sub } }, 1));
            return row;
        });

        _usbDeviceList.SelectionChanged += (_, _) =>
        {
            if (_syncingUsbList) return;
            var dev = _usbDeviceList.SelectedItem as UsbMobileDevice;
            // Only overwrite _usbPidBox when user switches to a different device, preserving manually typed PIDs across auto-rescans
            if (!string.Equals(dev?.Id, _lastSelectedUsbId, StringComparison.Ordinal))
            {
                _lastSelectedUsbId = dev?.Id;
                _state.SelectedUsbDeviceId = dev?.Id;
                _usbPidBox.Text = dev?.DetectedGamePid is { } pid ? pid.ToString(CultureInfo.InvariantCulture) : "";
            }
            else if (dev?.DetectedGamePid is { } freshPid && string.IsNullOrWhiteSpace(_usbPidBox.Text))
            {
                _usbPidBox.Text = freshPid.ToString(CultureInfo.InvariantCulture);
            }

            if (dev is not null)
                _usbGuideShowIos = dev.Platform == UsbDevicePlatform.Ios;
            RebuildUsbSetupGuideTab();
            UpdateUsbButtonsEnabled();
        };

        _usbEmptyHint.Text = Loc.T(
            "Plug in your iPhone, iPad, or Android device via USB cable — ShinryoFM27 auto-detects it every 2.5 seconds.",
            "Cắm cáp USB iPhone, iPad hoặc điện thoại Android — ShinryoFM27 tự động nhận thiết bị mỗi 2.5 giây.");

        // Tabbed Android | iOS Setup Guide with 1-click Copyable Helper Commands
        _usbGuideAndroidTabBtn = new Button { Name = "UsbGuideAndroidTabBtn", Content = "Android (USB)", Height = 28, Padding = new Thickness(12, 2), FontSize = 11.5 };
        _usbGuideIosTabBtn = new Button { Name = "UsbGuideIosTabBtn", Content = "iOS / iPadOS (USB)", Height = 28, Padding = new Thickness(12, 2), FontSize = 11.5 };
        _usbGuideAndroidTabBtn.Click += (_, _) => { _usbGuideShowIos = false; RebuildUsbSetupGuideTab(); };
        _usbGuideIosTabBtn.Click += (_, _) => { _usbGuideShowIos = true; RebuildUsbSetupGuideTab(); };

        _usbSetupBody.Children.Clear();
        _usbSetupBody.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { _usbGuideAndroidTabBtn, _usbGuideIosTabBtn },
        });
        _usbSetupBody.Children.Add(_usbGuideTabHost);

        var setupToggleBtn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Classes = { "ghost" },
            Padding = new Thickness(8, 5),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new TextBlock
                    {
                        Text = Loc.T("Quick USB Setup & Copyable Commands (Android · iOS)", "Hướng dẫn cắm cáp USB & Lệnh Copy nhanh (Android · iOS)"),
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = OriginTheme.TextSecondary,
                    },
                    SetColLocal(_usbSetupArrow, 1),
                },
            },
        };
        setupToggleBtn.Click += (_, _) =>
        {
            _usbSetupBody.IsVisible = !_usbSetupBody.IsVisible;
            _userManuallyCollapsedGuide = !_usbSetupBody.IsVisible;
            _usbSetupArrow.Text = _usbSetupBody.IsVisible ? "▾" : "▸";
        };
        var setupGuideBox = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6),
            Child = new StackPanel { Children = { setupToggleBtn, _usbSetupBody } },
        };

        // Collapsible Advanced Tunnel & Touch Re-Calibration panel (hides developer jargon from casual gamers)
        var paramsPanel = new WrapPanel
        {
            ItemSpacing = 8,
            LineSpacing = 8,
            Children =
            {
                new TextBlock { Text = Loc.T("Host:", "Host:"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = OriginTheme.TextSecondary },
                _usbHostBox,
                new TextBlock { Text = Loc.T("Port:", "Cổng:"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = OriginTheme.TextSecondary },
                _usbPortBox,
                new TextBlock { Text = "PID:", VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = OriginTheme.TextSecondary },
                _usbPidBox,
                new TextBlock { Text = Loc.T("Module Base:", "Địa chỉ Base:"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = OriginTheme.TextSecondary },
                _usbModBaseBox,
            },
        };

        var touchCalBtn = new Button { Content = Loc.T("Re-Calibrate Touch Save", "Quét lại cấu trúc FM Touch"), Height = 30, Classes = { "ghost" } };
        var touchSaveCalBtn = new Button { Content = Loc.T("Save Touch Profile", "Lưu hồ sơ Touch"), Height = 30, IsEnabled = false };
        _touchSaveCalBtn = touchSaveCalBtn;
        touchCalBtn.Click += async (_, _) =>
        {
            touchCalBtn.IsEnabled = false;
            try
            {
                await RunCalibrationScanAsync();
                touchSaveCalBtn.IsEnabled = _lastReport is not null && _lastReportEdition == FmEditionMode.Touch;
            }
            finally { touchCalBtn.IsEnabled = true; }
        };
        touchSaveCalBtn.Click += (_, _) =>
        {
            if (_lastReport is null) return;
            try
            {
                var parsed = Fm27BuildCatalog.Parse(_lastReport.GeneratedProfileJson);
                var matched = parsed.Match(_lastReport.PeTimestamp, _lastReport.ImageSize) ?? parsed.LatestSteamOrDefault();
                if (matched is null || (matched.PersonTableRva == 0 && matched.PlayerListRva == 0))
                {
                    _state.NotifyToast(Loc.T("No valid player table found — make sure a Touch save is loaded.", "Chưa quét được bảng cầu thủ — hãy load sẵn save trên FM Touch."), isWarning: true);
                    return;
                }
                string path = _state.LiveSession?.Memory is { } mem
                    ? Fm27RuntimeScanner.ResolveProfilePath(mem)
                    : (_lastReport.ModuleName.EndsWith(".so", StringComparison.OrdinalIgnoreCase) || _lastReport.ModuleName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)
                        ? Fm27RuntimeScanner.TouchAndroidUserProfilePath
                        : Fm27RuntimeScanner.TouchIosUserProfilePath);
                string merged = Fm27AutoCalibrator.MergeProfileJsonIfPresent(path, _lastReport.GeneratedProfileJson, _lastReport.PeTimestamp, _lastReport.ImageSize);
                OriginPaths.WriteTextAtomic(path, merged);
                _state.NotifyToast(Loc.T("Saved isolated FM Touch profile (Desktop profile untouched).", "Đã lưu riêng hồ sơ FM Touch (không ảnh hưởng bản Desktop)."));
                RefreshAll();
            }
            catch (Exception ex)
            {
                _state.NotifyToast(Loc.T($"Could not save Touch profile: {ex.Message}", $"Không lưu được hồ sơ Touch: {ex.Message}"), isWarning: true);
            }
        };

        _usbAdvancedBody.Children.Clear();
        _usbAdvancedBody.Children.AddRange(
        [
            paramsPanel,
            new WrapPanel
            {
                ItemSpacing = 8,
                LineSpacing = 8,
                Children = { _usbConnectAndroidRootBtn, _usbConnectAndroidFwdBtn, _usbConnectIosBtn, _usbConnectTcpBtn },
            },
            new WrapPanel
            {
                ItemSpacing = 8,
                LineSpacing = 8,
                Children =
                {
                    new TextBlock { Text = Loc.T("Save date:", "Ngày trong save:"), VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Foreground = OriginTheme.TextSecondary },
                    _touchDateAnchorBox,
                    touchCalBtn,
                    touchSaveCalBtn,
                },
            },
        ]);

        var advToggleBtn = new Button
        {
            Name = "UsbAdvancedToggleBtn",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Classes = { "ghost" },
            Padding = new Thickness(8, 5),
            Content = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new TextBlock
                    {
                        Text = Loc.T("Advanced Options (Custom TCP Tunnel · Port · PID · Touch Profile)", "Tùy chọn nâng cao (Tunnel TCP · Cổng · PID · Hồ sơ Touch)"),
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = OriginTheme.TextSecondary,
                    },
                    SetColLocal(_usbAdvancedArrow, 1),
                },
            },
        };
        advToggleBtn.Click += (_, _) =>
        {
            _usbAdvancedBody.IsVisible = !_usbAdvancedBody.IsVisible;
            _usbAdvancedArrow.Text = _usbAdvancedBody.IsVisible ? "▾" : "▸";
        };
        var advancedUsbBox = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 6),
            Child = new StackPanel { Children = { advToggleBtn, _usbAdvancedBody } },
        };

        _touchUsbContent.Children.Clear();
        _touchUsbContent.Children.AddRange(
        [
            new TextBlock
            {
                Text = Loc.T(
                    "Plug in your iPhone, iPad, or Android via USB cable, open FM Touch with your save loaded, and click Connect.",
                    "Cắm cáp USB iPhone, iPad hoặc Android, mở FM Touch vào sẵn file save rồi bấm Kết nối ngay."),
                FontSize = 12.5,
                Foreground = OriginTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
            },
            _usbReadinessStrip,
            _usbStatusText,
            _usbEmptyHint,
            _usbDeviceList,
            _usbDeviceCallout,
            new WrapPanel
            {
                ItemSpacing = 8,
                LineSpacing = 8,
                Children = { _usbSmartConnectBtn, _usbScanBtn, _editionQuickSwitchBtn },
            },
            setupGuideBox,
            advancedUsbBox,
        ]);

        return OriginTheme.HeroCard(
            Loc.T("FM TOUCH · USB LIVE HUB (iOS & ANDROID)", "CHẾ ĐỘ FM TOUCH · KẾT NỐI USB LIVE (iOS & ANDROID)"),
            _touchUsbContent,
            OriginTheme.AccentViolet);
    }

    void RebuildUsbReadinessStrip()
    {
        _usbReadinessStrip.Children.Clear();
        var d = _usbDiag;
        bool hasAdb = d?.AdbAvailable ?? false;
        bool hasMux = d?.UsbmuxdReachable ?? false;
        int devCount = _usbDevices.Count;
        bool hasPort = d?.LocalGdbPortOpen ?? false;
        int port = d?.ProbedPort is >= 1 and <= 65535 ? d.ProbedPort : (_state.Preferences.LastUsbPort is >= 1 and <= 65535 ? _state.Preferences.LastUsbPort : 12345);
        bool hasReadyGame = _usbDevices.Any(x => (x.Platform == UsbDevicePlatform.Android && x.IsAuthorized && x.DetectedGamePid is > 0) || (x.Platform == UsbDevicePlatform.Ios && hasPort));

        _usbReadinessStrip.Children.Add(OriginTheme.Pill(
            hasAdb ? Loc.T("Android ADB ✓", "Android ADB ✓") : Loc.T("Android ADB missing", "Thiếu ADB"),
            hasAdb ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber, 10.5));
        _usbReadinessStrip.Children.Add(OriginTheme.Pill(
            hasMux ? Loc.T("Apple usbmuxd ✓", "Apple usbmuxd ✓") : Loc.T("Apple usbmuxd off", "Chưa bật Apple usbmuxd"),
            hasMux ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber, 10.5));
        _usbReadinessStrip.Children.Add(OriginTheme.Pill(
            devCount > 0 ? Loc.T($"USB Cable: {devCount} device", $"Cáp USB: {devCount} máy") : Loc.T("USB Cable: waiting…", "Cáp USB: đang chờ…"),
            devCount > 0 ? OriginTheme.AccentCyan : OriginTheme.TextMuted, 10.5));
        _usbReadinessStrip.Children.Add(OriginTheme.Pill(
            hasReadyGame || hasPort
                ? Loc.T($"Live Bridge Ready (:{port})", $"Cổng Live sẵn sàng (:{port})")
                : Loc.T($"Live Bridge :{port} idle", $"Cổng Live :{port} chờ"),
            (hasReadyGame || hasPort) ? OriginTheme.AccentEmerald : OriginTheme.TextMuted, 10.5));
    }

    void RebuildUsbSetupGuideTab()
    {
        if (_usbGuideAndroidTabBtn is not null)
        {
            _usbGuideAndroidTabBtn.Classes.Clear();
            _usbGuideAndroidTabBtn.Classes.Add(!_usbGuideShowIos ? "accent" : "ghost");
        }
        if (_usbGuideIosTabBtn is not null)
        {
            _usbGuideIosTabBtn.Classes.Clear();
            _usbGuideIosTabBtn.Classes.Add(_usbGuideShowIos ? "accent" : "ghost");
        }

        _usbGuideTabHost.Children.Clear();
        var sel = _usbDeviceList.SelectedItem as UsbMobileDevice ?? _usbDevices.FirstOrDefault(x => x.Platform == (_usbGuideShowIos ? UsbDevicePlatform.Ios : UsbDevicePlatform.Android));
        int port = int.TryParse(_usbPortBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) && p is >= 1 and <= 65535 ? p : 12345;
        if (sel is not null && int.TryParse(_usbPidBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int manualPid) && manualPid > 0)
            sel = sel with { DetectedGamePid = manualPid };

        Control MakeCopyCmdRow(string label, string command)
        {
            var copyBtn = new Button { Content = Loc.T("Copy", "Sao chép"), Height = 26, Padding = new Thickness(10, 1), FontSize = 11, Classes = { "ghost" } };
            copyBtn.Click += async (_, _) =>
            {
                try
                {
                    if (TopLevel.GetTopLevel(this)?.Clipboard is { } cb)
                    {
                        await cb.SetTextAsync(command);
                        _state.NotifyToast(Loc.T("Copied command to clipboard.", "Đã sao chép lệnh vào bộ nhớ tạm."));
                    }
                }
                catch { }
            };
            return new Border
            {
                Background = OriginTheme.CardBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 5),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 2,
                            Children =
                            {
                                new TextBlock { Text = label, FontSize = 10.5, Foreground = OriginTheme.TextMuted },
                                new TextBlock { Text = command, FontSize = 11.5, FontFamily = FontFamily.Parse("Consolas, Menlo, monospace"), Foreground = OriginTheme.TextPrimary, TextWrapping = TextWrapping.Wrap },
                            },
                        },
                        SetColLocal(copyBtn, 1),
                    },
                },
            };
        }

        if (!_usbGuideShowIos)
        {
            _usbGuideTabHost.Children.Add(new TextBlock
            {
                Text = Loc.T(
                    "1) On Android: Settings → Developer Options → enable USB Debugging, plug in USB, and tap Allow.\n2) Open FM Touch and load your save.\n3) If your device has ADB Root (su), just click Connect above! Otherwise run gdbserver + adb forward below:",
                    "1) Trên Android: Cài đặt → Tùy chọn nhà phát triển → bật Gỡ lỗi USB, cắm cáp và bấm Cho phép.\n2) Mở FM Touch và vào sẵn file save.\n3) Nếu máy đã có quyền Root (su), chỉ cần bấm nút Kết nối ở trên! Nếu dùng GDB Bridge, chạy 2 lệnh sẵn bên dưới:"),
                FontSize = 12,
                Foreground = OriginTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
            });
            _usbGuideTabHost.Children.Add(MakeCopyCmdRow(Loc.T("Step A · Forward USB port", "Bước A · Mở cổng USB Forward"), UsbMobileDiscovery.BuildAndroidForwardCommand(sel, port)));
            _usbGuideTabHost.Children.Add(MakeCopyCmdRow(Loc.T("Step B · Attach gdbserver to FM Touch", "Bước B · Gắn gdbserver vào FM Touch"), UsbMobileDiscovery.BuildAndroidGdbServerCommand(sel, port)));
        }
        else
        {
            _usbGuideTabHost.Children.Add(new TextBlock
            {
                Text = Loc.T(
                    "1) Plug in iPhone/iPad via USB and tap 'Trust This Computer'. On Windows, install Apple Devices / iTunes so usbmuxd runs (macOS includes it).\n2) Enable Developer Mode on iOS, open FM Touch with your save loaded.\n3) Start an authorized debugserver tunnel (copy below), then click Connect above (auto-checks both usbmuxd & localhost):",
                    "1) Cắm cáp iPhone/iPad và bấm 'Tin cậy máy tính này'. Trên Windows cần cài Apple Devices / iTunes để usbmuxd chạy (macOS có sẵn).\n2) Bật Chế độ nhà phát triển trên iOS, mở FM Touch và vào sẵn file save.\n3) Mở phiên debugserver / pymobiledevice3 hợp lệ (bấm Sao chép lệnh bên dưới), rồi bấm Kết nối ở trên (tự dò cả usbmuxd lẫn localhost):"),
                FontSize = 12,
                Foreground = OriginTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
            });
            _usbGuideTabHost.Children.Add(MakeCopyCmdRow(Loc.T("iOS 17+ (pymobiledevice3)", "iOS 17+ (pymobiledevice3)"), UsbMobileDiscovery.BuildIosPymobileCommand(sel, port)));
            _usbGuideTabHost.Children.Add(MakeCopyCmdRow(Loc.T("Classic USB Tunnel (iproxy)", "Tunnel USB (iproxy)"), UsbMobileDiscovery.BuildIosIproxyCommand(sel, port)));
        }

        string saveKey = OperatingSystem.IsMacOS() ? "⌘S" : "Ctrl+S";
        string reloadKey = OperatingSystem.IsMacOS() ? "⌘R / F5" : "F5";
        _usbGuideTabHost.Children.Add(new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = OriginTheme.AccentAmber,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 7),
            Child = new TextBlock
            {
                Text = Loc.T(
                    $"Save & Load Workflow (RAM Live — not disk .fm/.fmt): 1) Load your save in FM Touch → 2) Connect USB & edit on PC/Mac → 3) Click Save to FM Touch ({saveKey}) → 4) Switch tabs inside FM Touch to see changes, then Save Game inside FM Touch (DO NOT reload an old save!). Press {reloadKey} after advancing days.",
                    $"Quy trình Sửa & Lưu Save (Chỉnh RAM Live — không mở file .fm/.fmt trên đĩa): 1) Vào sẵn save trong FM Touch → 2) Nối USB & sửa trên máy tính → 3) Bấm Lưu vào FM Touch ({saveKey}) → 4) Chuyển tab trong FM Touch để thấy số mới rồi bấm Save Game ngay trong game (KHÔNG load lại save cũ!). Sang ngày mới bấm {reloadKey} để tải lại."),
                FontSize = 11.5,
                Foreground = OriginTheme.TextPrimary,
                TextWrapping = TextWrapping.Wrap,
            },
        });
    }

    async Task RunSmartUsbPrimaryActionAsync()
    {
        if (_isScanningUsb || _isConnectingUsb || _state.IsConnectingLive) return;
        var sel = _usbDeviceList.SelectedItem as UsbMobileDevice;
        if (sel is null)
        {
            if (_usbDiag?.LocalGdbPortOpen == true)
            {
                await ConnectCustomTcpGdbRspAsync();
                return;
            }
            await RefreshUsbDevicesAsync(quiet: false);
            return;
        }

        if (sel.Platform == UsbDevicePlatform.Android)
        {
            if (!sel.IsAuthorized)
            {
                await RefreshUsbDevicesAsync(quiet: false);
                return;
            }
            bool hasManualPid = int.TryParse(_usbPidBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mPid) && mPid > 0;
            if (sel.HasRootOrDebugBridge)
            {
                if ((sel.DetectedGamePid ?? 0) > 0 || hasManualPid)
                    await ConnectSelectedAndroidRootAsync();
                else
                    await RefreshUsbDevicesAsync(quiet: false);
            }
            else
            {
                await ConnectSelectedAndroidForwardAsync();
            }
            return;
        }

        await ConnectSelectedIosUsbmuxAsync();
    }

    public void ApplyDiscoveredUsbDevices(IReadOnlyList<UsbMobileDevice> devices, UsbEnvironmentDiagnostics? diag = null)
    {
        if (_detached) return;
        _hasAutoScannedUsb = true;
        if (diag is not null)
        {
            _usbDiag = diag;
            _state.LastUsbDiagnostics = diag;
        }
        ApplyDeviceListNoFlicker(devices);
        RebuildUsbReadinessStrip();
        RebuildUsbSetupGuideTab();
        int androidCount = devices.Count(d => d.Platform == UsbDevicePlatform.Android);
        int iosCount = devices.Count(d => d.Platform == UsbDevicePlatform.Ios);
        _usbStatusText.Text = devices.Count > 0
            ? Loc.T($"Found {devices.Count} USB device(s) ({androidCount} Android, {iosCount} iOS) · Auto-detect active.", $"Đã thấy {devices.Count} thiết bị USB ({androidCount} Android, {iosCount} iOS) · Đang tự dò cắm cáp.")
            : Loc.T("Waiting for USB cable (Android / iPhone / iPad) · Auto-detect every 2.5s.", "Đang chờ cắm cáp USB (Android / iPhone / iPad) · Tự dò mỗi 2.5 giây.");
        UpdateUsbButtonsEnabled();
    }

    static string ComputeDevicesFingerprint(IReadOnlyList<UsbMobileDevice> devices, UsbEnvironmentDiagnostics? diag)
    {
        var sb = new StringBuilder(128);
        if (diag is not null)
            sb.Append(diag.AdbAvailable ? '1' : '0').Append(diag.UsbmuxdReachable ? '1' : '0').Append(diag.LocalGdbPortOpen ? '1' : '0').Append('|');
        foreach (var d in devices)
            sb.Append(d.Id).Append(':').Append(d.State).Append(':').Append(d.IsAuthorized ? '1' : '0').Append(':').Append(d.HasRootOrDebugBridge ? '1' : '0').Append(':').Append(d.DetectedGamePid ?? 0).Append(';');
        return sb.ToString();
    }

    void ApplyDeviceListNoFlicker(IReadOnlyList<UsbMobileDevice> devices, bool notify = true)
    {
        string? prevSelectedId = (_usbDeviceList.SelectedItem as UsbMobileDevice)?.Id
            ?? _lastSelectedUsbId
            ?? _state.SelectedUsbDeviceId
            ?? (string.IsNullOrWhiteSpace(_state.Preferences.LastUsbDeviceSerial) ? null : _state.Preferences.LastUsbDeviceSerial);
        _usbDevices = devices;
        _state.CachedUsbDevices = devices;

        _syncingUsbList = true;
        try
        {
            _usbDeviceList.ItemsSource = devices;
            _usbEmptyHint.IsVisible = devices.Count == 0;
            _usbDeviceList.IsVisible = devices.Count > 0;

            if (devices.Count > 0)
            {
                var preferred = (!string.IsNullOrWhiteSpace(prevSelectedId)
                                    ? devices.FirstOrDefault(d => string.Equals(d.Id, prevSelectedId, StringComparison.OrdinalIgnoreCase))
                                    : null)
                                ?? devices[0];
                _usbDeviceList.SelectedItem = preferred;

                bool sameDevice = !string.IsNullOrWhiteSpace(_lastSelectedUsbId)
                    && string.Equals(preferred.Id, _lastSelectedUsbId, StringComparison.OrdinalIgnoreCase);
                _lastSelectedUsbId = preferred.Id;
                _state.SelectedUsbDeviceId = preferred.Id;

                if (!sameDevice)
                {
                    _usbPidBox.Text = preferred.DetectedGamePid is { } detPid
                        ? detPid.ToString(CultureInfo.InvariantCulture)
                        : "";
                }
                else if (preferred.DetectedGamePid is { } freshPid && string.IsNullOrWhiteSpace(_usbPidBox.Text))
                {
                    _usbPidBox.Text = freshPid.ToString(CultureInfo.InvariantCulture);
                }

                _usbGuideShowIos = preferred.Platform == UsbDevicePlatform.Ios;
                if (!_userManuallyCollapsedGuide && preferred.IsAuthorized && (preferred.HasRootOrDebugBridge && preferred.DetectedGamePid is > 0 || (_usbDiag?.LocalGdbPortOpen == true)))
                {
                    _usbSetupBody.IsVisible = false;
                    _usbSetupArrow.Text = "▸";
                }
            }
            else
            {
                _lastSelectedUsbId = null;
                _state.SelectedUsbDeviceId = null;
                _usbPidBox.Text = "";
                if (!_userManuallyCollapsedGuide)
                {
                    _usbSetupBody.IsVisible = true;
                    _usbSetupArrow.Text = "▾";
                }
            }
        }
        finally
        {
            _syncingUsbList = false;
        }
        if (notify)
        {
            _suppressSelfUsbNotify = true;
            try { _state.NotifyUsbDevicesChanged(); }
            finally { _suppressSelfUsbNotify = false; }
        }
    }

    public async Task RefreshUsbDevicesAsync(bool quiet = false, bool fromWatcher = false)
    {
        if (_isScanningUsb || _detached) return;
        _isScanningUsb = true;
        if (!fromWatcher)
        {
            UpdateUsbButtonsEnabled();
            _usbStatusText.Text = Loc.T("Scanning USB cables (ADB + Apple usbmuxd)…", "Đang quét thiết bị cắm cáp USB (ADB + Apple usbmuxd)…");
        }
        try
        {
            string probeHost = string.IsNullOrWhiteSpace(_usbHostBox.Text) ? "127.0.0.1" : _usbHostBox.Text.Trim();
            int probePort = int.TryParse(_usbPortBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) && p is >= 1 and <= 65535 ? p : 12345;
            var diag = await Task.Run(() => UsbMobileDiscovery.DiagnoseEnvironment(probePort: probePort, probeHost: probeHost, allowCachedRoot: fromWatcher));
            if (_detached) return;

            string fp = ComputeDevicesFingerprint(diag.Devices, diag);
            bool changed = !string.Equals(fp, _lastUsbFingerprint, StringComparison.Ordinal);
            _lastUsbFingerprint = fp;
            _usbDiag = diag;
            _state.LastUsbDiagnostics = diag;

            if (changed || !fromWatcher)
            {
                ApplyDeviceListNoFlicker(diag.Devices);
                RebuildUsbReadinessStrip();
                RebuildUsbSetupGuideTab();
            }

            if (!fromWatcher || changed)
            {
                int androidCount = diag.Devices.Count(d => d.Platform == UsbDevicePlatform.Android);
                int iosCount = diag.Devices.Count(d => d.Platform == UsbDevicePlatform.Ios);
                _usbStatusText.Text = diag.Devices.Count > 0
                    ? Loc.T($"Found {diag.Devices.Count} USB device(s) ({androidCount} Android, {iosCount} iOS) · Auto-detect active.", $"Đã thấy {diag.Devices.Count} thiết bị USB ({androidCount} Android, {iosCount} iOS) · Đang tự dò cắm cáp.")
                    : (!diag.AdbAvailable && !diag.UsbmuxdReachable
                        ? Loc.T("No USB driver active yet — install Android ADB or Apple Devices/iTunes (usbmuxd), then plug in cable.", "Chưa thấy ADB hoặc Apple usbmuxd — hãy cài Android Platform-Tools hoặc Apple Devices/iTunes rồi cắm cáp.")
                        : Loc.T("Waiting for USB cable (Android / iPhone / iPad) · Auto-detect every 2.5s.", "Đang chờ cắm cáp USB (Android / iPhone / iPad) · Tự dò mỗi 2.5 giây."));
            }
            if (!quiet && !string.IsNullOrEmpty(_usbStatusText.Text))
                _state.NotifyToast(_usbStatusText.Text, isWarning: diag.Devices.Count == 0);
        }
        catch (Exception ex)
        {
            if (_detached) return;
            if (!fromWatcher)
            {
                _usbStatusText.Text = Loc.T($"USB scan error: {ex.Message}", $"Lỗi quét USB: {ex.Message}");
                if (!quiet) _state.NotifyToast(_usbStatusText.Text, isWarning: true);
            }
        }
        finally
        {
            _isScanningUsb = false;
            if (!_detached) UpdateUsbButtonsEnabled();
        }
    }

    void UpdateUsbButtonsEnabled()
    {
        if (_detached) return;
        bool busy = _isScanningUsb || _isConnectingUsb || _state.IsConnectingLive || _state.IsLedgerBusy;
        var sel = _usbDeviceList.SelectedItem as UsbMobileDevice;
        if (_usbScanBtn is not null) _usbScanBtn.IsEnabled = !busy;
        if (_editionQuickSwitchBtn is not null) _editionQuickSwitchBtn.IsEnabled = !busy;
        if (_usbConnectAndroidRootBtn is not null) _usbConnectAndroidRootBtn.IsEnabled = !busy && sel is { Platform: UsbDevicePlatform.Android, IsAuthorized: true };
        if (_usbConnectAndroidFwdBtn is not null) _usbConnectAndroidFwdBtn.IsEnabled = !busy && sel is { Platform: UsbDevicePlatform.Android, IsAuthorized: true };
        if (_usbConnectIosBtn is not null) _usbConnectIosBtn.IsEnabled = !busy && sel is { Platform: UsbDevicePlatform.Ios, UsbmuxDeviceId: > 0 };
        if (_usbConnectTcpBtn is not null) _usbConnectTcpBtn.IsEnabled = !busy;

        // Smart Device-Adaptive Primary CTA + Inline Callout
        if (_usbSmartConnectBtn is not null)
        {
            _usbSmartConnectBtn.IsEnabled = !busy;
            _usbSmartConnectBtn.Classes.Clear();
            _usbDeviceCallout.IsVisible = false;

            if (sel is null)
            {
                if (_usbDiag?.LocalGdbPortOpen == true)
                {
                    _usbSmartConnectBtn.Classes.Add("primary-emerald");
                    _usbSmartConnectBtn.Content = Loc.T($"Connect Local Tunnel (:{_usbDiag.ProbedPort})", $"Kết nối Tunnel (:{_usbDiag.ProbedPort})");
                }
                else
                {
                    _usbSmartConnectBtn.Classes.Add("accent");
                    _usbSmartConnectBtn.Content = Loc.T("Scan USB Devices", "Quét thiết bị USB");
                }
            }
            else if (sel.Platform == UsbDevicePlatform.Android)
            {
                if (!sel.IsAuthorized)
                {
                    _usbSmartConnectBtn.Classes.Add("accent");
                    _usbSmartConnectBtn.Content = Loc.T("Recheck Authorization", "Kiểm tra lại quyền USB");
                    ShowUsbCallout(
                        Loc.T($"Tap 'Allow USB Debugging' on {sel.DisplayName}, then click Recheck Authorization (or wait 2.5s).",
                              $"Hãy bấm 'Cho phép gỡ lỗi USB' trên màn hình {sel.DisplayName}, rồi chờ 2.5 giây hoặc bấm Kiểm tra lại."),
                        OriginTheme.AccentAmber);
                }
                else if (sel.HasRootOrDebugBridge)
                {
                    bool hasPid = (sel.DetectedGamePid ?? 0) > 0 || (int.TryParse(_usbPidBox.Text?.Trim(), out int mp) && mp > 0);
                    if (hasPid)
                    {
                        _usbSmartConnectBtn.Classes.Add("primary-emerald");
                        _usbSmartConnectBtn.Content = Loc.T($"Connect Now — {sel.DisplayName}", $"Kết nối ngay — {sel.DisplayName}");
                    }
                    else
                    {
                        _usbSmartConnectBtn.Classes.Add("accent");
                        _usbSmartConnectBtn.Content = Loc.T($"Recheck FM Touch — {sel.DisplayName}", $"Kiểm tra game FM Touch — {sel.DisplayName}");
                        ShowUsbCallout(
                            Loc.T($"{sel.DisplayName} is ready! Open FM Touch and load your save on the phone, and ShinryoFM27 will detect it automatically.",
                                  $"{sel.DisplayName} đã sẵn sàng! Hãy mở game FM Touch và vào file save trên điện thoại, ứng dụng sẽ tự nhận ngay."),
                            OriginTheme.AccentCyan);
                    }
                }
                else
                {
                    _usbSmartConnectBtn.Classes.Add("accent");
                    _usbSmartConnectBtn.Content = Loc.T($"Connect via ADB Bridge — {sel.DisplayName}", $"Kết nối ADB Bridge — {sel.DisplayName}");
                    ShowUsbCallout(
                        Loc.T($"{sel.DisplayName} has no ADB root (su). Start gdbserver via the guide below, then click Connect via ADB Bridge.",
                              $"{sel.DisplayName} chưa bật Root ADB. Chạy lệnh gdbserver ở hướng dẫn bên dưới rồi bấm Kết nối ADB Bridge."),
                        OriginTheme.AccentAmber);
                }
            }
            else
            {
                _usbSmartConnectBtn.Classes.Add(_usbDiag?.LocalGdbPortOpen == true ? "primary-emerald" : "accent");
                _usbSmartConnectBtn.Content = Loc.T($"Connect Now — {sel.DisplayName}", $"Kết nối ngay — {sel.DisplayName}");
                if (_usbDiag?.LocalGdbPortOpen != true)
                {
                    ShowUsbCallout(
                        Loc.T($"USB cable detected ({sel.DisplayName}). Make sure FM Touch is open and your debugserver / pymobiledevice3 tunnel is running on port {_usbPortBox.Text?.Trim()}.",
                              $"Đã nhận cáp USB ({sel.DisplayName}). Đảm bảo FM Touch đang mở và tunnel debugserver / pymobiledevice3 đang chạy trên cổng {_usbPortBox.Text?.Trim()}."),
                        OriginTheme.AccentViolet);
                }
            }
        }
    }

    void ShowUsbCallout(string message, ISolidColorBrush accent)
    {
        _usbDeviceCallout.Background = OriginTheme.CardElevatedBg;
        _usbDeviceCallout.BorderBrush = accent;
        _usbDeviceCalloutText.Foreground = accent;
        _usbDeviceCalloutText.Text = message;
        _usbDeviceCallout.IsVisible = true;
    }

    bool TryParseUsbInputs(out string host, out int port, out ulong moduleBase)
    {
        host = string.IsNullOrWhiteSpace(_usbHostBox.Text) ? "127.0.0.1" : _usbHostBox.Text.Trim();
        moduleBase = 0;
        if (!int.TryParse(_usbPortBox.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out port) || port is < 1 or > 65535)
        {
            _state.NotifyToast(Loc.T("Enter a valid TCP/USB port (1–65535).", "Hãy nhập cổng TCP/USB hợp lệ (1–65535)."), isWarning: true);
            return false;
        }
        string rawBase = (_usbModBaseBox.Text ?? "").Trim();
        if (!string.IsNullOrEmpty(rawBase))
        {
            if (rawBase.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) rawBase = rawBase[2..];
            if (!ulong.TryParse(rawBase, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out moduleBase) || (moduleBase != 0 && moduleBase < 0x10000UL))
            {
                _state.NotifyToast(Loc.T("Module Base must be a valid hex address >= 0x10000 (or leave blank for auto).", "Địa chỉ Base phải là số Hex hợp lệ >= 0x10000 (hoặc để trống để tự tìm)."), isWarning: true);
                return false;
            }
        }
        return true;
    }

    async Task ConnectSelectedAndroidRootAsync()
    {
        if (_isConnectingUsb || _state.IsConnectingLive) return;
        if (_usbDeviceList.SelectedItem is not UsbMobileDevice dev || dev.Platform != UsbDevicePlatform.Android)
        {
            _state.NotifyToast(Loc.T("Select an authorized Android USB device first.", "Hãy chọn một thiết bị Android USB đã cho phép trước."), isWarning: true);
            return;
        }
        int pid = dev.DetectedGamePid ?? 0;
        string rawPid = (_usbPidBox.Text ?? "").Trim();
        if (!string.IsNullOrEmpty(rawPid))
        {
            if (!int.TryParse(rawPid, NumberStyles.Integer, CultureInfo.InvariantCulture, out int manualPid) || manualPid <= 0)
            {
                _state.NotifyToast(Loc.T("PID must be a positive integer (or leave blank to auto-detect).", "PID phải là số nguyên dương (hoặc để trống để tự nhận diện)."), isWarning: true);
                return;
            }
            pid = manualPid;
        }
        if (pid <= 0)
        {
            _state.NotifyToast(Loc.T("FM Touch process not detected yet — open FM Touch on Android, click Scan USB Devices, or enter its PID.", "Chưa thấy tiến trình FM Touch — hãy mở game trên Android rồi bấm Quét lại hoặc nhập PID."), isWarning: true);
            return;
        }

        await ConnectUsbSessionAsync(
            dev,
            $"Android USB Root ({dev.DisplayName})",
            "AndroidRoot",
            () => Fm27LiveSession.ConnectAndroidUsbRoot(dev.Id, pid, autoCalibrate: true));
    }

    async Task ConnectSelectedAndroidForwardAsync()
    {
        if (_isConnectingUsb || _state.IsConnectingLive || _state.IsLedgerBusy) return;
        if (_usbDeviceList.SelectedItem is not UsbMobileDevice dev || dev.Platform != UsbDevicePlatform.Android)
        {
            _state.NotifyToast(Loc.T("Select an authorized Android USB device first.", "Hãy chọn một thiết bị Android USB đã cho phép trước."), isWarning: true);
            return;
        }
        if (!TryParseUsbInputs(out _, out int port, out ulong modBase)) return;

        string? adb = UsbMobileDiscovery.ResolveAdbPath();
        if (adb is null)
        {
            _state.NotifyToast(Loc.T("Android Platform-Tools (adb) not found in PATH or ANDROID_HOME.", "Không tìm thấy công cụ adb trong PATH hoặc ANDROID_HOME."), isWarning: true);
            return;
        }

        await ConnectUsbSessionAsync(
            dev,
            $"Android ADB Forward :{port} ({dev.DisplayName})",
            "AndroidAdbForward",
            () =>
            {
                if (!UsbMobileDiscovery.SetupAdbForward(adb, dev.Id, port, port))
                    throw new IOException($"adb forward tcp:{port} failed on {dev.Id}.");
                return Fm27LiveSession.ConnectUsbGdbRsp("127.0.0.1", port, modBase, "libgame_plugin.so", autoCalibrate: true);
            });
    }

    async Task ConnectSelectedIosUsbmuxAsync()
    {
        if (_isConnectingUsb || _state.IsConnectingLive || _state.IsLedgerBusy) return;
        if (_usbDeviceList.SelectedItem is not UsbMobileDevice dev || dev.Platform != UsbDevicePlatform.Ios || dev.UsbmuxDeviceId <= 0)
        {
            _state.NotifyToast(Loc.T("Select a connected iOS/iPadOS USB device first.", "Hãy chọn thiết bị iOS/iPadOS đã cắm cáp USB trước."), isWarning: true);
            return;
        }
        if (!TryParseUsbInputs(out string host, out int port, out ulong modBase)) return;

        await ConnectUsbSessionAsync(
            dev,
            $"iOS USB :{port} ({dev.DisplayName})",
            "IosUsbmuxd",
            () => Fm27LiveSession.ConnectIosUsbOrLocalTunnel(dev.UsbmuxDeviceId, (ushort)port, host, modBase, autoCalibrate: true).Session);
    }

    async Task ConnectCustomTcpGdbRspAsync()
    {
        if (_isConnectingUsb || _state.IsConnectingLive || _state.IsLedgerBusy) return;
        if (!TryParseUsbInputs(out string host, out int port, out ulong modBase)) return;
        var sel = _usbDeviceList.SelectedItem as UsbMobileDevice;
        string modName = sel?.Platform == UsbDevicePlatform.Android ? "libgame_plugin.so" : "game_plugin";
        string transportKind = sel?.Platform == UsbDevicePlatform.Android ? "AndroidAdbForward" : "TcpGdbRsp";

        await ConnectUsbSessionAsync(
            sel,
            $"USB GDB-RSP {host}:{port}",
            transportKind,
            () => Fm27LiveSession.ConnectUsbGdbRsp(host, port, modBase, modName, autoCalibrate: true));
    }

    async Task ConnectUsbSessionAsync(UsbMobileDevice? device, string transportLabel, string transportKind, Func<Fm27LiveSession> factory)
    {
        if (_isConnectingUsb || _state.IsConnectingLive || _state.IsLedgerBusy) return;
        _isConnectingUsb = true;
        _state.SetConnectingLive(true);
        UpdateUsbButtonsEnabled();
        string capturedHost = string.IsNullOrWhiteSpace(_usbHostBox.Text) ? "127.0.0.1" : _usbHostBox.Text.Trim();
        string capturedPortText = (_usbPortBox.Text ?? "").Trim();
        _usbStatusText.Text = Loc.T($"Connecting via {transportLabel}…", $"Đang kết nối qua {transportLabel}…");
        try
        {
            var (session, world) = await Task.Run(() =>
            {
                var next = factory();
                var snap = next.ReadWorldSnapshot();
                return (next, snap);
            });

            if (_state.IsDisposed)
            {
                session.Dispose();
                return;
            }

            if (world.Players.Count == 0)
            {
                session.Dispose();
                if (_state.LiveSession is not null || _state.World.IsLiveProcess)
                    _state.DetachDeadLiveSession();
                string msg = Loc.T(
                    "Connected to FM Touch over USB, but no save game is loaded yet (0 players). Load your save on the device and retry.",
                    "Đã kết nối FM Touch qua USB nhưng thiết bị chưa vào file save (0 cầu thủ). Hãy mở save trên máy rồi thử lại.");
                if (!_detached) _usbStatusText.Text = msg;
                _state.NotifyToast(msg, isWarning: true);
                return;
            }

            // Persist last working USB settings even if view was rebuilt by theme/language toggle mid-connect
            _state.Preferences.LastUsbHost = capturedHost;
            if (int.TryParse(capturedPortText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int savedPort) && savedPort is >= 1 and <= 65535)
                _state.Preferences.LastUsbPort = savedPort;
            if (device is not null)
                _state.Preferences.LastUsbDeviceSerial = device.Id;
            _state.Preferences.LastUsbTransportKind = transportKind;
            _state.Preferences.Save();

            if (!_state.ApplyUsbLiveWorld(session, world, device, transportLabel))
                return;

            if (_onExternalConnected is not null)
                _onExternalConnected(world);
            else if (!_detached && TopLevel.GetTopLevel(this) is MainShellWindow shell)
                shell.OnExternalLiveSessionConnected(world);

            string okMsg = Loc.T(
                $"Live USB Connected ({transportLabel}): {world.Players.Count:N0} players · {world.Clubs.Count:N0} clubs.",
                $"Đã kết nối USB Live ({transportLabel}): {world.Players.Count:N0} cầu thủ · {world.Clubs.Count:N0} CLB.");
            if (!_detached) _usbStatusText.Text = okMsg;
            _state.NotifyToast(okMsg);
        }
        catch (Fm27ProfileMissingException ex)
        {
            if (!_detached)
                SetDetectedModuleHint(ex.PeTimestamp, ex.ModuleSize, ex.SectionSummary);
            string calMsg = Loc.T(
                "FM Touch binary detected — load a save on your device, or enter today's in-game date in Advanced to calibrate.",
                "Đã thấy game FM Touch — hãy vào sẵn file save trên máy, hoặc nhập ngày trong save ở mục Nâng cao để quét lại.");
            _state.NotifyToast(calMsg, isWarning: true);
        }
        catch (Exception ex)
        {
            string errMsg = Loc.T($"USB Live connection failed: {ex.Message}", $"Kết nối USB Live chưa thành công: {ex.Message}");
            if (!_detached) _usbStatusText.Text = errMsg;
            _state.NotifyToast(errMsg, isWarning: true);
        }
        finally
        {
            _isConnectingUsb = false;
            _state.SetConnectingLive(false);
            if (!_detached)
            {
                UpdateUsbButtonsEnabled();
                RefreshAll();
            }
        }
    }

    public void RefreshAll()
    {
        if (_detached) return;
        bool isTouch = _state.IsTouchMode;
        if (_touchUsbCard is not null) _touchUsbCard.IsVisible = isTouch;
        if (_desktopCalCard is not null) _desktopCalCard.IsVisible = !isTouch;
        _usbEmptyHint.IsVisible = _usbDevices.Count == 0;
        _usbDeviceList.IsVisible = _usbDevices.Count > 0;
        SyncUsbWatcherTimer();
        RebuildUsbReadinessStrip();
        if (_editionQuickSwitchBtn is not null)
        {
            _editionQuickSwitchBtn.Content = isTouch
                ? Loc.T("Switch to Desktop (PC / Mac)", "Chuyển sang Desktop (PC / Mac)")
                : Loc.T("Switch to FM Touch (USB)", "Chuyển sang FM Touch (USB)");
        }
        UpdateUsbButtonsEnabled();
        if (_desktopSaveCalBtn is not null)
            _desktopSaveCalBtn.IsEnabled = _lastReport is not null && _lastReportEdition == FmEditionMode.Desktop;
        if (_touchSaveCalBtn is not null)
            _touchSaveCalBtn.IsEnabled = _lastReport is not null && _lastReportEdition == FmEditionMode.Touch;

        string gameName = isTouch ? "FM Touch" : "FM27";
        int freezeSec = isTouch || _state.IsUsbLiveSession ? 4 : 2;
        _autoFreezeCheck.Content = Loc.T($"Auto-keep every {freezeSec}s", $"Tự động giữ mỗi {freezeSec} giây");
        if (_ledgerSubText is not null)
        {
            _ledgerSubText.Text = Loc.T(
                $"All edits (attributes, club funds, contracts...) are grouped here before saving into {gameName}.",
                $"Mọi chỉnh sửa (chỉ số, tiền CLB, hợp đồng...) được gom tại đây trước khi lưu vào {gameName}.");
        }
        if (_clearPendingBtn is not null)
            _clearPendingBtn.IsEnabled = !_state.IsLedgerBusy && _state.Ledger.PendingCount > 0;

        bool exists = isTouch
            ? (File.Exists(Fm27RuntimeScanner.TouchAndroidUserProfilePath)
               || File.Exists(Fm27RuntimeScanner.TouchIosUserProfilePath)
               || File.Exists(Fm27RuntimeScanner.TouchUserProfilePath))
            : File.Exists(Fm27RuntimeScanner.UserProfilePath);
        _profileStatus.Text = exists
            ? Loc.T($"Saved configuration for the current {gameName} version.", $"Đã lưu cấu hình nhận diện bản {gameName} hiện tại.")
            : Loc.T($"No custom configuration saved — the app detects {gameName} automatically when connecting.", $"Chưa có cấu hình riêng — ứng dụng sẽ tự nhận diện {gameName} khi kết nối.");

        if (_lastReport is null && string.IsNullOrWhiteSpace(_scanLogBox.Text))
        {
            _scanLogBox.Text = Loc.T(
                "Ready. Only click 'Scan New FM27 Patch' if FM27 recently updated and connecting does not work.",
                "Sẵn sàng. Chỉ bấm 'Quét lại bản FM27 mới' khi game vừa cập nhật bản mới và chưa kết nối được.");
        }

        _freezeList.ItemsSource = _state.Freezes.Entries;
        _freezeEmptyHint.IsVisible = _state.Freezes.Entries.Count == 0;
        _freezeList.IsVisible = _state.Freezes.Entries.Count > 0;

        _ledgerList.ItemsSource = _state.Ledger.PendingPatches.Reverse().ToArray();
        _ledgerEmptyHint.IsVisible = _state.Ledger.PendingCount == 0;
        _ledgerList.IsVisible = _state.Ledger.PendingCount > 0;
        if (_undoBtn is not null) _undoBtn.IsEnabled = _state.Ledger.CanUndo && !_state.IsLedgerBusy;
        if (_redoBtn is not null) _redoBtn.IsEnabled = _state.Ledger.CanRedo && !_state.IsLedgerBusy;
        if (_commitBtn is not null)
        {
            _commitBtn.Content = _state.IsLedgerBusy
                ? Loc.T("Saving…", "Đang lưu…")
                : _state.IsDisconnectedLiveWorld
                    ? (isTouch ? Loc.T("USB Disconnected", "Mất kết nối USB") : Loc.T("FM27 Disconnected", "Mất kết nối FM27"))
                    : _state.IsSandboxMode
                        ? Loc.T("Save Demo Edits", "Lưu nháp Sandbox")
                        : (isTouch ? Loc.T("Save All to FM Touch", "Lưu tất cả vào FM Touch") : Loc.T("Save All to FM27", "Lưu tất cả vào FM27"));
            _commitBtn.IsEnabled = !_state.IsDisconnectedLiveWorld && !_state.IsLedgerBusy && _state.Ledger.PendingCount > 0;
        }

        _syncingAutoCheck = true;
        try { _autoFreezeCheck.IsChecked = _state.AutoFreezeEnabled; }
        finally { _syncingAutoCheck = false; }

        bool isLive = _state.LiveSession is not null;
        var gfxRoots = MediaAssetResolver.SearchRoots();
        bool hasGfx = gfxRoots.Count > 0 || MediaAssetResolver.IndexedFaceCount > 0 || MediaAssetResolver.IndexedLogoCount > 0;
        _kpiStrip.Children.Clear();
        _kpiStrip.Children.Add(OriginTheme.KpiTile(
            _state.IsTouchMode ? Loc.T("FM Touch USB", "Kết nối FM Touch USB") : Loc.T("FM27 Connection", "Kết nối FM27"),
            isLive ? Loc.T("Connected", "Đã kết nối") : (_state.IsDisconnectedLiveWorld ? Loc.T("Disconnected", "Mất kết nối") : (_state.IsTouchMode ? Loc.T("Waiting for USB", "Chờ cáp USB") : Loc.T("Waiting for FM27", "Chờ FM27"))),
            isLive ? OriginTheme.AccentEmerald : (_state.IsDisconnectedLiveWorld ? OriginTheme.AccentRed : OriginTheme.AccentAmber),
            isLive
                ? (_state.ActiveUsbTransport ?? Loc.T("Reading live save", "Đang đọc save trực tiếp"))
                : (_state.IsTouchMode ? Loc.T("Plug in Android/iOS USB cable", "Cắm cáp USB Android/iOS") : Loc.T("Open FM27 to connect", "Mở game FM27 để kết nối"))));

        var kProf = OriginTheme.KpiTile(
            Loc.T("Game Version", "Phiên bản game"),
            isLive ? Loc.T("Verified Live", "Đã khớp Live") : (exists ? Loc.T("Profile Ready", "Sẵn sàng hồ sơ") : Loc.T("Auto-Detect", "Tự nhận diện")),
            isLive ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan,
            isLive ? Loc.T($"Matches current {gameName}", $"Khớp bản {gameName} đang chạy") : (exists ? Loc.T($"Ready when connected to {gameName}", $"Tự khớp khi kết nối {gameName}") : Loc.T("Automatic on connect", "Tự động khi bấm Kết nối")));
        Grid.SetColumn(kProf, 1);
        _kpiStrip.Children.Add(kProf);

        var kFrz = OriginTheme.KpiTile(
            Loc.T("Fitness Lock", "Giữ thể lực"),
            $"{_state.Freezes.Entries.Count} {Loc.T("entries", "mục")}",
            _state.AutoFreezeEnabled && _state.Freezes.Entries.Count > 0 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan,
            _state.Freezes.Entries.Count == 0
                ? Loc.T("No active locks", "Chưa giữ cầu thủ nào")
                : (_state.AutoFreezeEnabled ? Loc.T($"Auto-kept every {freezeSec}s", $"Đang giữ 100% mỗi {freezeSec} giây") : Loc.T("Paused — click Auto-keep or Apply", "Đang tạm dừng — bấm Tự giữ")));
        Grid.SetColumn(kFrz, 2);
        _kpiStrip.Children.Add(kFrz);

        var kGfx = OriginTheme.KpiTile(
            Loc.T("Faces & Logos", "Ảnh mặt & Logo"),
            hasGfx ? Loc.T("Ready", "Đã nạp sẵn") : Loc.T("Default Icons", "Ảnh mặc định"),
            hasGfx ? OriginTheme.AccentEmerald : OriginTheme.AccentViolet,
            hasGfx
                ? $"{MediaAssetResolver.IndexedFaceCount:N0} {Loc.T("faces", "ảnh mặt")} · {MediaAssetResolver.IndexedLogoCount:N0} {Loc.T("logos", "logo")}"
                : Loc.T("No graphics folder set", "Chưa chọn thư mục ảnh"));
        Grid.SetColumn(kGfx, 3);
        _kpiStrip.Children.Add(kGfx);
    }

    async Task RunCalibrationScanAsync()
    {
        _lastReport = null;
        _lastReportEdition = null;
        DateOnly? anchorDate = DateOnly.TryParse(_dateAnchorBox.Text?.Trim(), out var parsed) ? parsed : null;
        var anchors = new CalibrationAnchors(KnownGameDate: anchorDate);
        _scanLogBox.Text = Loc.T("Scanning running FM27 memory…", "Đang quét cấu trúc bộ nhớ FM27…");

        if (_state.LiveSession is { } live)
        {
            try
            {
                _lastReport = await Task.Run(() => Fm27AutoCalibrator.CalibrateFromChannel(live.Memory, anchors));
                _lastReportEdition = _state.EditionMode;
                if (_state.IsTouchMode)
                {
                    string touchMsg = Loc.T(
                        $"Scanned FM Touch structure ({_lastReport.Vtables.Count} blocks). Click 'Save Touch Profile' in Advanced.",
                        $"Đã quét xong cấu trúc FM Touch ({_lastReport.Vtables.Count} khối dữ liệu). Bấm 'Lưu hồ sơ Touch' trong mục Nâng cao.");
                    _usbStatusText.Text = touchMsg;
                    _state.NotifyToast(touchMsg);
                }
                else
                {
                    _scanLogBox.Text = FormatReport(_lastReport);
                }
            }
            catch (Exception ex)
            {
                string failMsg = $"{Loc.T("Live calibration failed", "Quét cấu trúc bộ nhớ thất bại")}: {ex.Message}";
                _scanLogBox.Text = failMsg;
                if (_state.IsTouchMode) _usbStatusText.Text = failMsg;
                _state.NotifyToast(failMsg, isWarning: true);
            }
            return;
        }

        if (_state.IsTouchMode)
        {
            _usbStatusText.Text = Loc.T(
                "FM Touch mode is active — connect to your Android or iOS device in the USB Mobile Hub first.",
                "Đang ở chế độ FM Touch — hãy kết nối thiết bị Android hoặc iOS trong Trung tâm USB trước.");
            _state.NotifyToast(_usbStatusText.Text, isWarning: true);
            return;
        }

        try
        {
            _lastReport = await Task.Run(() =>
            {
                using var chan = Fm27LiveSession.AttachPlatformChannel();
                return Fm27AutoCalibrator.CalibrateFromChannel(chan, anchors);
            });
            _lastReportEdition = FmEditionMode.Desktop;
            _scanLogBox.Text = FormatReport(_lastReport);
        }
        catch (Exception ex)
        {
            _scanLogBox.Text = $"{Loc.T("Could not find running FM27", "Chưa thấy game FM27 đang chạy")}: {ex.Message}\n" +
                               Loc.T("Please open FM27 and load a save first, then try again.",
                                     "Hãy mở FM27 và vào sẵn file save rồi thử lại.");
        }
    }

    static string FormatReport(CalibrationReport r) =>
        Loc.T(
            $"Found FM27 and scanned its structure ({r.Vtables.Count} data blocks). Click 'Save Result', then click 'Connect & Reload FM27'.\n\n{r.GeneratedProfileJson}",
            $"Đã tìm thấy bản FM27 và đọc xong cấu trúc dữ liệu ({r.Vtables.Count} khối dữ liệu). Bấm 'Lưu kết quả' rồi bấm 'Kết nối & Tải lại FM27'.\n\n{r.GeneratedProfileJson}");

    static Control SetColLocal(Control c, int col)
    {
        Grid.SetColumn(c, col);
        return c;
    }

    async Task FreezeTargetClubFitnessAsync()
    {
        if (_state.IsDisconnectedLiveWorld)
        {
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
            _state.NotifyToast(Loc.T($"{gameName} disconnected — press {reloadKey} to reconnect before locking fitness.", $"Đã mất kết nối {gameName} — hãy bấm {reloadKey} để kết nối lại trước."), isWarning: true);
            return;
        }
        if (_state.IsLedgerBusy) return;
        var club = _state.TargetClub;
        if (club is null)
        {
            _state.NotifyToast(Loc.T("Select a club first.", "Chưa chọn CLB mục tiêu."), isWarning: true);
            return;
        }
        var squad = _state.SquadOf(club).Take(18).ToArray();
        if (squad.Length == 0)
        {
            _state.NotifyToast(Loc.T($"No players found in {club.Name}.", $"Không tìm thấy cầu thủ nào thuộc {club.Name}."), isWarning: true);
            return;
        }

        _state.Ledger.BeginBatch();
        int freezeBatchId = _state.Ledger.ActiveBatchId;
        try
        {
            MassEditEngine.ApplyBatch(squad, MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
        }
        finally
        {
            _state.Ledger.EndBatch();
        }

        var abi = _state.LiveSession?.Abi;
        uint relId = _state.LiveSession is { } sess
            ? FreezeRegistry.ResolvePersonIdOffset(sess.Abi, sess.Build.PlayerSubobjectOffsets?.Values.Where(v => v > 0).DefaultIfEmpty(0x288u).Min() ?? 0x288u)
            : 0x0Cu;
        int frozenCount = 0;
        foreach (var p in squad)
        {
            bool canCondRam = _state.World.IsLiveProcess && p.Address >= 0x10000 && abi is not null && abi.PlayerCondition > 0;
            if (!canCondRam && !_state.CanEditSandbox) continue;

            var guard = abi is not null
                ? (p.PersonSubobjectAddress >= 0x10000
                    ? new MemoryTargetGuard(p.PersonSubobjectAddress, relId, p.Id)
                    : (p.Address >= 0x10000 && abi.PlayerId > 0 ? new MemoryTargetGuard(p.Address, abi.PlayerId, p.Id) : null))
                : null;
            ulong condAddr = canCondRam ? p.Address + abi!.PlayerCondition : (ulong)(0x100000L + p.Id);
            _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, condAddr, TransactionLedger.Int16Bytes(10000), Loc.T("100% Fitness", "Thể lực 100%"), "Condition", canCondRam, guard));
            if (_state.World.IsLiveProcess && p.Address >= 0x10000 && abi is not null)
            {
                if (abi.PlayerSharpness > 0)
                    _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, p.Address + abi.PlayerSharpness, TransactionLedger.Int16Bytes(10000), Loc.T("100% Sharpness", "Cảm giác bóng 100%"), "Sharpness", true, guard));
                if (abi.PlayerJadedness > 0)
                    _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(0), Loc.T("0 Jadedness", "Không mệt mỏi"), "Jadedness", true, guard));
            }
            frozenCount++;
        }

        if (frozenCount > 0)
        {
            await _state.CommitBatchAndEnforceAsync(freezeBatchId);
            _state.SetAutoFreeze(true);
            if (_detached) return;
        }

        _onLedgerMutated?.Invoke();
        _state.NotifyFreezeChanged();
        RefreshAll();
        if (frozenCount == 0)
        {
            _freezeStatus.Text = Loc.T("No live-writable fitness pointers in current squad.", "Không tìm thấy con trỏ thể lực RAM hợp lệ cho đội này.");
            _state.NotifyToast(_freezeStatus.Text, isWarning: true);
            return;
        }
        _freezeStatus.Text = Loc.T($"Locked {frozenCount} players.", $"Đã giữ thể lực {frozenCount} cầu thủ.");
        _state.NotifyToast(Loc.T($"Locked {frozenCount} squad players at 100% fitness.", $"Đã giữ {frozenCount} cầu thủ CLB ở mức 100% thể lực."));
    }

    async Task EnforceFreezesAsync(bool showToast = false)
    {
        int beforeCount = _state.Freezes.Entries.Count;
        int n = await _state.EnforceFreezesAsync();
        if (_detached) return;
        if (_state.Freezes.Entries.Count != beforeCount)
        {
            if (_state.Freezes.Entries.Count == 0)
                _state.SetAutoFreeze(false);
            _state.NotifyFreezeChanged();
            RefreshAll();
        }
        _freezeStatus.Text = Loc.T($"Applied to {n} entries ({DateTime.Now:HH:mm:ss}).", $"Đã giữ {n} mục lúc {DateTime.Now:HH:mm:ss}.");
        if (showToast)
            _state.NotifyToast(Loc.T($"Kept {n} fitness locks active.", $"Đã giữ nguyên {n} mục thể lực 100%."));
    }
}
