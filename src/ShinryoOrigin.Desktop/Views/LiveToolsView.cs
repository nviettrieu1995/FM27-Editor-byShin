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

/// <summary>Live FM27 connection, squad fitness freezer, and pending edits manager in plain language.</summary>
public sealed class LiveToolsView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action? _onLedgerMutated;
    readonly Action _assetsIndexedHandler;
    IDisposable? _locSub;
    bool _syncingAutoCheck;
    readonly TextBox _dateAnchorBox = new() { Watermark = "2026-09-12", Width = 140, Height = 30 };
    readonly TextBox _scanLogBox = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxHeight = 140, FontSize = 12 };
    readonly ListBox _freezeList = new() { MinHeight = 140, MaxHeight = 200 };
    readonly ListBox _ledgerList = new() { MinHeight = 150, MaxHeight = 210 };
    readonly CheckBox _autoFreezeCheck = new() { VerticalAlignment = VerticalAlignment.Center };
    Button? _undoBtn;
    Button? _redoBtn;
    Button? _commitBtn;
    readonly TextBlock _profileStatus = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _freezeStatus = new() { FontSize = 12, Foreground = OriginTheme.AccentEmerald };
    readonly TextBlock _freezeEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly TextBlock _ledgerEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };
    readonly TextBlock _advancedTitle = new() { FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextSecondary };
    readonly TextBlock _advancedArrow = new() { Text = "▸", FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _advancedBody = new() { IsVisible = false, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };

    CalibrationReport? _lastReport;

    public LiveToolsView(WorkspaceState state, Action? onLedgerMutated = null)
    {
        _state = state;
        _onLedgerMutated = onLedgerMutated;

        _assetsIndexedHandler = RefreshAll;
        BuildUi();
        RefreshAll();
        _state.Ledger.Changed += RefreshAll;
        _state.WorldReloaded += RefreshAll;
        _state.FreezeStateChanged += RefreshAll;
        _state.LiveSessionDisconnected += RefreshAll;
        AttachedToVisualTree += (_, _) =>
        {
            MediaAssetResolver.AssetsIndexed += _assetsIndexedHandler;
            RefreshAll();
        };
        DetachedFromVisualTree += (_, _) => MediaAssetResolver.AssetsIndexed -= _assetsIndexedHandler;
    }

    public void Detach()
    {
        _state.Ledger.Changed -= RefreshAll;
        _state.WorldReloaded -= RefreshAll;
        _state.FreezeStateChanged -= RefreshAll;
        _state.LiveSessionDisconnected -= RefreshAll;
        MediaAssetResolver.AssetsIndexed -= _assetsIndexedHandler;
        _locSub?.Dispose();
        _locSub = null;
    }

    public void SetDetectedModuleHint(uint peTimestamp, uint moduleSize, string sectionSummary)
    {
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
        runScanBtn.Click += async (_, _) =>
        {
            runScanBtn.IsEnabled = false;
            try
            {
                await RunCalibrationScanAsync();
                saveCalibratedBtn.IsEnabled = _lastReport is not null;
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

        var calCard = OriginTheme.HeroCard(
            Loc.T("Connect to FM27", "Kết nối game FM27"),
            new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Text = Loc.T(
                            "Open FM27 and load your save first, then click the button below to load all clubs and players.",
                            "Mở game FM27 và vào sẵn file save của bạn, sau đó bấm nút bên dưới để đọc toàn bộ dữ liệu đội bóng."),
                        FontSize = 12.5,
                        Foreground = OriginTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new WrapPanel
                    {
                        ItemSpacing = 8,
                        LineSpacing = 8,
                        Children = { connectNowBtn, pickGfxBtn },
                    },
                    advancedPanel,
                },
            },
            OriginTheme.AccentCyan);

        _autoFreezeCheck.IsCheckedChanged += (_, _) =>
        {
            if (_syncingAutoCheck) return;
            _state.SetAutoFreeze(_autoFreezeCheck.IsChecked == true);
        };

        var freezeTeamBtn = new Button { Content = Loc.T("Keep Squad at 100% Fitness", "Giữ 100% thể lực cả đội"), Height = 30, Classes = { "accent" } };
        freezeTeamBtn.Click += (_, _) => FreezeTargetClubFitness();

        var matchdayFreezeBtn = new Button { Content = Loc.T("Matchday Top 18 + Freeze", "Top 18 Ra sân + Giữ thể lực"), Height = 30 };
        matchdayFreezeBtn.Click += (_, _) =>
        {
            if (_state.IsDisconnectedLiveWorld)
            {
                string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
                _state.NotifyToast(Loc.T($"FM27 disconnected — press {reloadKey} to reconnect before locking fitness.", $"Đã mất kết nối FM27 — hãy bấm {reloadKey} để kết nối lại trước."), isWarning: true);
                return;
            }
            var (mod, frz) = _state.ApplyMatchdayReadyTop18(alsoFreeze: true);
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
        };

        var enforceNowBtn = new Button { Content = Loc.T("Apply Now", "Áp dụng ngay"), Height = 30 };
        enforceNowBtn.Click += (_, _) => EnforceFreezes(showToast: true);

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
        _undoBtn.Click += (_, _) =>
        {
            bool hadUndo = _state.Ledger.CanUndo;
            var undone = _state.Ledger.Undo(_state.LiveSession?.Memory);
            _onLedgerMutated?.Invoke();
            if (undone is not null)
                _state.NotifyToast(Loc.T($"Undid: {undone.Summary}", $"Đã hoàn tác: {undone.Summary}"));
            else if (hadUndo)
                _state.NotifyToast(Loc.T("Cannot undo committed RAM edit while FM27 is disconnected or pointer changed.", "Không thể hoàn tác thay đổi đã ghi RAM khi FM27 đã ngắt kết nối hoặc đổi vùng nhớ."), isWarning: true);
        };

        _redoBtn = new Button { Content = Loc.T("Redo", "Làm lại"), Height = 30 };
        _redoBtn.Click += (_, _) =>
        {
            bool hadRedo = _state.Ledger.CanRedo;
            var redone = _state.Ledger.Redo(_state.LiveSession?.Memory);
            _onLedgerMutated?.Invoke();
            if (redone is not null)
                _state.NotifyToast(Loc.T($"Redid: {redone.Summary}", $"Đã làm lại: {redone.Summary}"));
            else if (hadRedo)
                _state.NotifyToast(Loc.T("Cannot redo committed RAM edit while FM27 is disconnected or pointer changed.", "Không thể làm lại thay đổi RAM khi FM27 đã ngắt kết nối hoặc đổi vùng nhớ."), isWarning: true);
        };

        _commitBtn = new Button { Height = 30, Classes = { "accent" } };
        _commitBtn.Click += (_, _) =>
        {
            var res = _state.CommitPendingEditsWithMessage(Loc.IsVi);
            _onLedgerMutated?.Invoke();
            _state.NotifyToast(res.Message, isWarning: res.IsWarning);
        };

        var clearBtn = new Button { Content = Loc.T("Discard Pending", "Hủy thay đổi chờ"), Height = 30 };
        clearBtn.Click += (_, _) =>
        {
            int dropped = _state.Ledger.DiscardAllPending();
            _onLedgerMutated?.Invoke();
            _state.NotifyToast(Loc.T($"Discarded {dropped} pending edit(s).", $"Đã hủy {dropped} thay đổi đang chờ."));
        };

        var ledgerCard = OriginTheme.Card(Loc.T("Edit History & Save to FM27", "Lịch sử chỉnh sửa & Lưu vào FM27"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("All edits (attributes, club funds, contracts...) are grouped here before saving into FM27.", "Mọi chỉnh sửa (chỉ số, tiền CLB, hợp đồng...) được gom tại đây trước khi lưu vào FM27."),
                    FontSize = 12,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                },
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { _undoBtn, _redoBtn, _commitBtn!, clearBtn } },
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
                        Loc.T("Live Tools & Edit History", "Công cụ Live & Lịch sử sửa"),
                        Loc.T("Connect to FM27, keep player fitness at 100%, and manage changes before saving to the game.", "Kết nối game FM27, giữ thể lực cầu thủ và quản lý các thay đổi trước khi lưu vào game.")),
                    _kpiStrip,
                    calCard,
                    bottomRow,
                },
            },
        };
    }

    public void RefreshAll()
    {
        bool exists = File.Exists(Fm27RuntimeScanner.UserProfilePath);
        _profileStatus.Text = exists
            ? Loc.T("Saved configuration for the current FM27 version.", "Đã lưu cấu hình nhận diện bản FM27 hiện tại.")
            : Loc.T("No custom configuration saved — the app detects FM27 automatically when connecting.", "Chưa có cấu hình riêng — ứng dụng sẽ tự nhận diện khi kết nối.");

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
        if (_undoBtn is not null) _undoBtn.IsEnabled = _state.Ledger.CanUndo;
        if (_redoBtn is not null) _redoBtn.IsEnabled = _state.Ledger.CanRedo;
        if (_commitBtn is not null)
        {
            _commitBtn.Content = _state.IsDisconnectedLiveWorld
                ? Loc.T("FM27 Disconnected", "Mất kết nối FM27")
                : _state.IsSandboxMode
                    ? Loc.T("Save Demo Edits", "Lưu nháp Sandbox")
                    : Loc.T("Save All to FM27", "Lưu tất cả vào FM27");
            _commitBtn.IsEnabled = !_state.IsDisconnectedLiveWorld && _state.Ledger.PendingCount > 0;
        }

        _syncingAutoCheck = true;
        try { _autoFreezeCheck.IsChecked = _state.AutoFreezeEnabled; }
        finally { _syncingAutoCheck = false; }

        bool isLive = _state.LiveSession is not null;
        var gfxRoots = MediaAssetResolver.SearchRoots();
        bool hasGfx = gfxRoots.Count > 0 || MediaAssetResolver.IndexedFaceCount > 0 || MediaAssetResolver.IndexedLogoCount > 0;
        _kpiStrip.Children.Clear();
        _kpiStrip.Children.Add(OriginTheme.KpiTile(
            Loc.T("FM27 Connection", "Kết nối FM27"),
            isLive ? Loc.T("Connected", "Đã kết nối") : (_state.IsDisconnectedLiveWorld ? Loc.T("Disconnected", "Mất kết nối") : Loc.T("Waiting for FM27", "Chờ FM27")),
            isLive ? OriginTheme.AccentEmerald : (_state.IsDisconnectedLiveWorld ? OriginTheme.AccentRed : OriginTheme.AccentAmber),
            isLive ? Loc.T("Reading live save", "Đang đọc save trực tiếp") : Loc.T("Open FM27 to connect", "Mở game FM27 để kết nối")));

        var kProf = OriginTheme.KpiTile(
            Loc.T("Game Version", "Phiên bản game"),
            isLive ? Loc.T("Verified Live", "Đã khớp Live") : (exists ? Loc.T("Profile Ready", "Sẵn sàng hồ sơ") : Loc.T("Auto-Detect", "Tự nhận diện")),
            isLive ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan,
            isLive ? Loc.T("Matches current FM27", "Khớp bản FM27 đang chạy") : (exists ? Loc.T("Ready when connected", "Tự khớp khi kết nối FM27") : Loc.T("Automatic on connect", "Tự động khi bấm Kết nối")));
        Grid.SetColumn(kProf, 1);
        _kpiStrip.Children.Add(kProf);

        var kFrz = OriginTheme.KpiTile(
            Loc.T("Fitness Lock", "Giữ thể lực"),
            $"{_state.Freezes.Entries.Count} {Loc.T("entries", "mục")}",
            _state.AutoFreezeEnabled && _state.Freezes.Entries.Count > 0 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan,
            _state.Freezes.Entries.Count == 0
                ? Loc.T("No active locks", "Chưa giữ cầu thủ nào")
                : (_state.AutoFreezeEnabled ? Loc.T("Auto-kept every 2s", "Đang giữ 100% mỗi 2 giây") : Loc.T("Paused — click Auto-keep or Apply", "Đang tạm dừng — bấm Tự giữ")));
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
        DateOnly? anchorDate = DateOnly.TryParse(_dateAnchorBox.Text?.Trim(), out var parsed) ? parsed : null;
        var anchors = new CalibrationAnchors(KnownGameDate: anchorDate);
        _scanLogBox.Text = Loc.T("Scanning running FM27 memory…", "Đang quét cấu trúc bộ nhớ FM27…");

        if (_state.LiveSession is { } live)
        {
            try
            {
                _lastReport = await Task.Run(() => Fm27AutoCalibrator.CalibrateFromChannel(live.Memory, anchors));
                _scanLogBox.Text = FormatReport(_lastReport);
            }
            catch (Exception ex)
            {
                _scanLogBox.Text = $"{Loc.T("Live calibration failed", "Quét cấu trúc bộ nhớ thất bại")}: {ex.Message}";
                _state.NotifyToast(_scanLogBox.Text, isWarning: true);
            }
            return;
        }

        try
        {
            _lastReport = await Task.Run(() =>
            {
                using var chan = Fm27LiveSession.AttachPlatformChannel();
                return Fm27AutoCalibrator.CalibrateFromChannel(chan, anchors);
            });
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

    void FreezeTargetClubFitness()
    {
        if (_state.IsDisconnectedLiveWorld)
        {
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            _state.NotifyToast(Loc.T($"FM27 disconnected — press {reloadKey} to reconnect before locking fitness.", $"Đã mất kết nối FM27 — hãy bấm {reloadKey} để kết nối lại trước."), isWarning: true);
            return;
        }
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
            if (_state.LiveSession is { } live)
            {
                _state.Ledger.CommitBatch(live.Memory, freezeBatchId);
                _state.Freezes.Enforce(live.Memory);
            }
            _state.SetAutoFreeze(true);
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

    void EnforceFreezes(bool showToast = false)
    {
        int beforeCount = _state.Freezes.Entries.Count;
        int n = _state.Freezes.Enforce(_state.LiveSession?.Memory);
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
