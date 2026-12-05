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
    readonly DispatcherTimer _freezeTimer;
    readonly Action _assetsIndexedHandler;
    IDisposable? _locSub;
    readonly TextBox _dateAnchorBox = new() { Watermark = "2026-09-12", Width = 140, Height = 30 };
    readonly TextBox _scanLogBox = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 90, MaxHeight = 140, FontSize = 12 };
    readonly ListBox _freezeList = new() { MinHeight = 140, MaxHeight = 200 };
    readonly ListBox _ledgerList = new() { MinHeight = 150, MaxHeight = 210 };
    readonly CheckBox _autoFreezeCheck = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _profileStatus = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _freezeStatus = new() { FontSize = 12, Foreground = OriginTheme.AccentEmerald };
    readonly TextBlock _freezeEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly TextBlock _ledgerEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };
    readonly Expander _advancedExpander = new() { IsExpanded = false, HorizontalAlignment = HorizontalAlignment.Stretch };

    CalibrationReport? _lastReport;

    public LiveToolsView(WorkspaceState state, Action? onLedgerMutated = null)
    {
        _state = state;
        _onLedgerMutated = onLedgerMutated;
        _freezeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _freezeTimer.Tick += (_, _) => EnforceFreezes(showToast: false);

        _assetsIndexedHandler = RefreshAll;
        BuildUi();
        RefreshAll();
        _state.Ledger.Changed += RefreshAll;
        _state.WorldReloaded += RefreshAll;
        AttachedToVisualTree += (_, _) =>
        {
            MediaAssetResolver.AssetsIndexed += _assetsIndexedHandler;
            RefreshAll();
        };
        DetachedFromVisualTree += (_, _) => MediaAssetResolver.AssetsIndexed -= _assetsIndexedHandler;
    }

    public void Detach()
    {
        _freezeTimer.Stop();
        _state.Ledger.Changed -= RefreshAll;
        _state.WorldReloaded -= RefreshAll;
        MediaAssetResolver.AssetsIndexed -= _assetsIndexedHandler;
        _locSub?.Dispose();
        _locSub = null;
    }

    public void SetDetectedModuleHint(uint peTimestamp, uint moduleSize, string sectionSummary)
    {
        _advancedExpander.IsExpanded = true;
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
            _advancedExpander.Header = Loc.T(
                "Advanced options (only use when FM27 releases a new update)",
                "Tùy chọn nâng cao (chỉ dùng khi FM27 vừa ra bản cập nhật mới)");
        });

        var connectNowBtn = new Button { Content = Loc.T("Connect & Reload FM27", "Kết nối & Tải lại FM27"), Height = 34, Classes = { "accent" } };
        connectNowBtn.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is MainShellWindow shell)
                await shell.ConnectToLiveFm27Async(quietIfMissing: false);
            else
            {
                try
                {
                    _state.LoadLiveWindows();
                    _state.NotifyToast(Loc.T("Connected to running FM27 save.", "Đã kết nối với game FM27 đang chạy."));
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
            Fm27RuntimeScanner.ExportUserProfileTemplate();
            _profileStatus.Text = Loc.T($"Exported sample file to: {Fm27RuntimeScanner.UserProfilePath}", $"Đã xuất file mẫu ra: {Fm27RuntimeScanner.UserProfilePath}");
            _state.NotifyToast(Loc.T("Exported sample file.", "Đã xuất file mẫu."));
        };

        saveCalibratedBtn.Click += (_, _) =>
        {
            if (_lastReport is null) return;
            string path = Fm27RuntimeScanner.UserProfilePath;
            OriginPaths.WriteTextAtomic(path, _lastReport.GeneratedProfileJson);
            _profileStatus.Text = Loc.T("Saved configuration for the current FM27 version.", "Đã lưu cấu hình nhận diện bản FM27 hiện tại.");
            _state.NotifyToast(Loc.T("Saved FM27 version configuration.", "Đã lưu cấu hình bản FM27 mới."));
        };

        _advancedExpander.Content = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 0),
            Children =
            {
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
                    _advancedExpander,
                },
            },
            OriginTheme.AccentCyan);

        _autoFreezeCheck.IsCheckedChanged += (_, _) =>
        {
            if (_autoFreezeCheck.IsChecked == true) _freezeTimer.Start();
            else _freezeTimer.Stop();
        };

        var freezeTeamBtn = new Button { Content = Loc.T("Keep Squad at 100% Fitness", "Giữ 100% thể lực cả đội"), Height = 30, Classes = { "accent" } };
        freezeTeamBtn.Click += (_, _) => FreezeTargetClubFitness();

        var enforceNowBtn = new Button { Content = Loc.T("Apply Now", "Áp dụng ngay"), Height = 30 };
        enforceNowBtn.Click += (_, _) => EnforceFreezes(showToast: true);

        var removeFreezeBtn = new Button { Content = Loc.T("Remove Selected", "Bỏ chọn"), Height = 30 };
        removeFreezeBtn.Click += (_, _) =>
        {
            if (_freezeList.SelectedItem is FreezeEntry fe)
            {
                _state.Freezes.Remove(fe.PlayerId);
                RefreshAll();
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
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { freezeTeamBtn, enforceNowBtn, removeFreezeBtn, _autoFreezeCheck, _freezeStatus } },
                _freezeEmptyHint,
                _freezeList,
            },
        });

        _ledgerList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<MemoryPatch>((p, _) =>
            p is null ? new TextBlock() : new TextBlock { Text = $"[{p.Timestamp.LocalDateTime:HH:mm:ss}] {p.Summary}", Foreground = OriginTheme.TextSecondary });

        var undoBtn = new Button { Content = Loc.T("Undo", "Hoàn tác"), Height = 30 };
        undoBtn.Click += (_, _) =>
        {
            _state.Ledger.Undo(_state.LiveSession?.Memory);
            _onLedgerMutated?.Invoke();
        };

        var redoBtn = new Button { Content = Loc.T("Redo", "Làm lại"), Height = 30 };
        redoBtn.Click += (_, _) =>
        {
            _state.Ledger.Redo(_state.LiveSession?.Memory);
            _onLedgerMutated?.Invoke();
        };

        var commitBtn = new Button { Content = Loc.T("Save All to FM27", "Lưu tất cả vào FM27"), Height = 30, Classes = { "accent" } };
        commitBtn.Click += (_, _) =>
        {
            _state.SaveAllEdits();
            _onLedgerMutated?.Invoke();
            _state.NotifyToast(Loc.T("Saved all changes to FM27.", "Đã lưu toàn bộ thay đổi vào FM27."));
        };

        var clearBtn = new Button { Content = Loc.T("Discard Pending", "Hủy thay đổi chờ"), Height = 30 };
        clearBtn.Click += (_, _) =>
        {
            int dropped = _state.Ledger.DiscardAllPending();
            _onLedgerMutated?.Invoke();
            _state.NotifyToast(Loc.T($"Discarded {dropped} pending edit(s).", $"Đã hủy {dropped} thay đổi đang chờ."));
        };

        var ledgerCard = OriginTheme.Card(Loc.T("Edit History & Save to Game", "Lịch sử chỉnh sửa & Lưu vào game"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("All edits (attributes, club funds, contracts...) are grouped here before saving into the game.", "Mọi chỉnh sửa (chỉ số, tiền CLB, hợp đồng...) được gom tại đây trước khi lưu vào game."),
                    FontSize = 12,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                },
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { undoBtn, redoBtn, commitBtn, clearBtn } },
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

        bool isLive = _state.LiveSession is not null;
        var gfxRoots = MediaAssetResolver.SearchRoots();
        bool hasGfx = gfxRoots.Count > 0 || MediaAssetResolver.IndexedFaceCount > 0 || MediaAssetResolver.IndexedLogoCount > 0;
        _kpiStrip.Children.Clear();
        _kpiStrip.Children.Add(OriginTheme.KpiTile(
            Loc.T("FM27 Connection", "Kết nối FM27"),
            isLive ? Loc.T("Connected", "Đã kết nối") : Loc.T("Waiting for FM27", "Chờ FM27"),
            isLive ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber,
            isLive ? Loc.T("Reading live save", "Đang đọc save trực tiếp") : Loc.T("Open FM27 to connect", "Mở game FM27 để kết nối")));

        var kProf = OriginTheme.KpiTile(
            Loc.T("Game Version", "Phiên bản game"),
            exists ? Loc.T("Recognized", "Đã nhận diện") : Loc.T("Auto-Detect", "Tự nhận diện"),
            exists ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan,
            exists ? Loc.T("Matches current FM27", "Khớp bản FM27 hiện tại") : Loc.T("Automatic on connect", "Tự động khi bấm Kết nối"));
        Grid.SetColumn(kProf, 1);
        _kpiStrip.Children.Add(kProf);

        var kFrz = OriginTheme.KpiTile(
            Loc.T("Fitness Lock", "Giữ thể lực"),
            $"{_state.Freezes.Entries.Count} {Loc.T("players", "cầu thủ")}",
            _state.Freezes.Entries.Count > 0 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan,
            Loc.T("Auto-kept every 2s", "Tự giữ 100% mỗi 2 giây"));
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
        DateOnly? anchorDate = DateOnly.TryParse(_dateAnchorBox.Text?.Trim(), out var parsed) ? parsed : null;
        var anchors = new CalibrationAnchors(KnownGameDate: anchorDate);
        _scanLogBox.Text = Loc.T("Scanning running FM27 memory…", "Đang quét cấu trúc bộ nhớ FM27…");

        if (_state.LiveSession is { } live)
        {
            _lastReport = await Task.Run(() => Fm27AutoCalibrator.CalibrateFromChannel(live.Memory, anchors));
            _scanLogBox.Text = FormatReport(_lastReport);
            return;
        }

        try
        {
            _lastReport = await Task.Run(() =>
            {
                using var chan = Win32MemoryChannel.Attach("game_plugin.dll");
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

    void FreezeTargetClubFitness()
    {
        var club = _state.TargetClub;
        if (club is null) return;
        var squad = _state.SquadOf(club).Take(18).ToArray();
        var abi = _state.LiveSession?.Abi;
        foreach (var p in squad)
        {
            p.Condition = 10000;
            p.MatchSharpness = 10000;
            p.Jadedness = 0;
            ulong condAddr = p.Address >= 0x10000 && abi is not null ? p.Address + abi.PlayerCondition : (ulong)(0x100000 + p.Id);
            _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, condAddr, TransactionLedger.Int16Bytes(10000), Loc.T("100% Fitness", "Thể lực 100%")));
            if (p.Address >= 0x10000 && abi is not null)
            {
                if (abi.PlayerSharpness > 0)
                    _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, p.Address + abi.PlayerSharpness, TransactionLedger.Int16Bytes(10000), Loc.T("100% Sharpness", "Cảm giác bóng 100%")));
                if (abi.PlayerJadedness > 0)
                    _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, p.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(0), Loc.T("0 Jadedness", "Không mệt mỏi")));
            }
        }
        _freezeStatus.Text = Loc.T($"Locked {squad.Length} players.", $"Đã giữ thể lực {squad.Length} cầu thủ.");
        _state.NotifyToast(Loc.T($"Locked {squad.Length} squad players at 100% fitness.", $"Đã giữ {squad.Length} cầu thủ CLB ở mức 100% thể lực."));
        RefreshAll();
    }

    void EnforceFreezes(bool showToast = false)
    {
        int n = _state.Freezes.Enforce(_state.LiveSession?.Memory);
        _freezeStatus.Text = Loc.T($"Applied to {n} entries ({DateTime.Now:HH:mm:ss}).", $"Đã giữ {n} mục lúc {DateTime.Now:HH:mm:ss}.");
        if (showToast)
            _state.NotifyToast(Loc.T($"Kept {n} fitness locks active.", $"Đã giữ nguyên {n} mục thể lực 100%."));
    }
}
