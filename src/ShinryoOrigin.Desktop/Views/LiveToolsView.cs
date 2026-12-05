using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Clean-room Live FM27 Calibration Wizard (PE32+ / MSVC RTTI / Static Root Discovery), Freeze Manager, and Transaction Ledger.</summary>
public sealed class LiveToolsView : UserControl
{
    readonly WorkspaceState _state;
    readonly DispatcherTimer _freezeTimer;
    readonly TextBox _dateAnchorBox = new() { Watermark = "2026-09-12", Width = 140, Height = 30 };
    readonly TextBox _scanLogBox = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 140, MaxHeight = 200, FontSize = 12 };
    readonly ListBox _freezeList = new() { MinHeight = 140, MaxHeight = 200 };
    readonly ListBox _ledgerList = new() { MinHeight = 150, MaxHeight = 210 };
    readonly CheckBox _autoFreezeCheck = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _profileStatus = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
    readonly TextBlock _freezeStatus = new() { FontSize = 12, Foreground = OriginTheme.AccentEmerald };
    readonly TextBlock _freezeEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly TextBlock _ledgerEmptyHint = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4) };
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };

    CalibrationReport? _lastReport;

    public LiveToolsView(WorkspaceState state)
    {
        _state = state;
        _freezeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _freezeTimer.Tick += (_, _) => EnforceFreezes();

        BuildUi();
        RefreshAll();
        _state.Ledger.Changed += RefreshAll;
        _state.WorldReloaded += RefreshAll;
        AttachedToVisualTree += (_, _) =>
        {
            MediaAssetResolver.AssetsIndexed += RefreshAll;
            RefreshAll();
        };
        DetachedFromVisualTree += (_, _) => MediaAssetResolver.AssetsIndexed -= RefreshAll;
    }

    public void SetDetectedModuleHint(uint peTimestamp, uint moduleSize, string sectionSummary)
    {
        _scanLogBox.Text = Loc.T(
            $"Detected live FM27 module:\n• PE Timestamp: 0x{peTimestamp:X8}\n• Image Size: 0x{moduleSize:X}\n• Sections: {sectionSummary}\n\nNext step: Enter your current in-game date (YYYY-MM-DD) above and click 'Run Runtime PE/RTTI Scan' to generate a local profile.",
            $"Đã phát hiện FM27 đang chạy trong RAM:\n• PE Timestamp: 0x{peTimestamp:X8}\n• Kích thước module: 0x{moduleSize:X}\n• Các vùng bộ nhớ: {sectionSummary}\n\nBước tiếp theo: Nhập ngày hiện tại trong save game (VD: 2026-09-12) vào ô phía trên rồi bấm 'Quét PE32+ / MSVC RTTI trực tiếp' để tự động lập hồ sơ cục bộ.");
    }

    void BuildUi()
    {
        Loc.Bind(() =>
        {
            _autoFreezeCheck.Content = Loc.T("Auto-Freeze Loop (every 2s)", "Tự động đóng băng mỗi 2 giây");
        });

        var connectNowBtn = new Button { Content = Loc.T("Attach & Load FM27 Now", "Kết nối & Nạp FM27 ngay"), Height = 30, Classes = { "accent" } };
        connectNowBtn.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is MainShellWindow shell)
                await shell.ConnectToLiveFm27Async(quietIfMissing: false);
            else
            {
                try
                {
                    _state.LoadLiveWindows();
                    _state.NotifyToast(Loc.T("Attached to live FM27 memory.", "Đã kết nối RAM FM27 đang chạy."));
                }
                catch (Exception ex)
                {
                    _state.NotifyToast(Loc.T($"Cannot attach FM27: {ex.Message}", $"Chưa kết nối được FM27: {ex.Message}"), isWarning: true);
                }
            }
        };

        var runScanBtn = new Button { Content = Loc.T("Run Runtime PE/RTTI Scan", "Quét PE32+ / MSVC RTTI trực tiếp"), Height = 30, Classes = { "ghost" } };
        runScanBtn.Click += (_, _) => RunCalibrationScan();

        var exportTemplateBtn = new Button { Content = Loc.T("Export Empty Schema…", "Xuất mẫu JSON trống…"), Height = 30 };
        exportTemplateBtn.Click += (_, _) =>
        {
            Fm27RuntimeScanner.ExportUserProfileTemplate();
            _profileStatus.Text = Loc.T($"Exported template to {Fm27RuntimeScanner.UserProfilePath}", $"Đã xuất mẫu cấu hình ra: {Fm27RuntimeScanner.UserProfilePath}");
            _state.NotifyToast(Loc.T("Exported clean-room schema template.", "Đã xuất file mẫu JSON sạch bản quyền."));
        };

        var saveCalibratedBtn = new Button { Content = Loc.T("Save Calibrated Profile", "Lưu hồ sơ vừa quét"), Height = 30, IsEnabled = false };
        saveCalibratedBtn.Click += (_, _) =>
        {
            if (_lastReport is null) return;
            string path = Fm27RuntimeScanner.UserProfilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, _lastReport.GeneratedProfileJson);
            _profileStatus.Text = Loc.T($"Saved calibrated build profile -> {path}", $"Đã lưu hồ sơ build -> {path}");
            _state.NotifyToast(Loc.T("Saved calibrated memory profile.", "Đã lưu hồ sơ bộ nhớ vừa hiệu chuẩn."));
        };

        runScanBtn.Click += (_, _) => saveCalibratedBtn.IsEnabled = _lastReport is not null;

        var stepPipeline = new WrapPanel
        {
            ItemSpacing = 8,
            LineSpacing = 6,
            Children =
            {
                OriginTheme.Pill(Loc.T("1. Scan PE32+ & MSVC RTTI", "1. Quét PE32+ / RTTI"), OriginTheme.AccentCyan, 11),
                new TextBlock { Text = "→", Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                OriginTheme.Pill(Loc.T("2. Resolve Vtables & Vector Roots", "2. Giải Vtable & Vector Roots"), OriginTheme.AccentViolet, 11),
                new TextBlock { Text = "→", Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                OriginTheme.Pill(Loc.T("3. Save Local Build Profile", "3. Lưu hồ sơ cục bộ"), OriginTheme.AccentEmerald, 11),
            },
        };

        var calCard = OriginTheme.HeroCard(
            Loc.T("Clean-Room Runtime Auto-Calibrator (PE32+ -> MSVC RTTI -> Vtable -> Vector Roots)", "Bộ tự động hiệu chuẩn bộ nhớ (PE32+ -> MSVC RTTI -> Vtable -> Vector Roots)"),
            new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    stepPipeline,
                    new WrapPanel
                    {
                        ItemSpacing = 8,
                        LineSpacing = 8,
                        Children =
                        {
                            new TextBlock { Text = Loc.T("Known Game Date:", "Ngày trong game:"), VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextSecondary },
                            _dateAnchorBox,
                            connectNowBtn,
                            runScanBtn,
                            saveCalibratedBtn,
                            exportTemplateBtn,
                        },
                    },
                    _profileStatus,
                    _scanLogBox,
                },
            },
            OriginTheme.AccentCyan);

        _autoFreezeCheck.IsCheckedChanged += (_, _) =>
        {
            if (_autoFreezeCheck.IsChecked == true) _freezeTimer.Start();
            else _freezeTimer.Stop();
        };

        var freezeTeamBtn = new Button { Content = Loc.T("Freeze Target Club XI at 100% Fit", "Đóng băng đội hình CLB ở mức 100% thể lực"), Height = 30, Classes = { "accent" } };
        freezeTeamBtn.Click += (_, _) => FreezeTargetClubFitness();

        var enforceNowBtn = new Button { Content = Loc.T("Enforce Now", "Áp dụng ngay"), Height = 30 };
        enforceNowBtn.Click += (_, _) => EnforceFreezes();

        var removeFreezeBtn = new Button { Content = Loc.T("Remove Selected", "Gỡ mục chọn"), Height = 30 };
        removeFreezeBtn.Click += (_, _) =>
        {
            if (_freezeList.SelectedItem is FreezeEntry fe)
            {
                _state.Freezes.Remove(fe.PlayerId);
                RefreshAll();
            }
        };

        _freezeList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<FreezeEntry>((fe, _) =>
            fe is null ? new TextBlock() : new TextBlock { Text = $"{fe.PlayerName} · {fe.FieldLabel} @ 0x{fe.Address:X}", Foreground = OriginTheme.TextPrimary });

        _freezeEmptyHint.Text = Loc.T(
            "No attributes frozen yet. Click 'Freeze Target Club XI at 100% Fit' above or 'Freeze 100% Fit' inside any player profile.",
            "Chưa có chỉ số nào đang đóng băng. Bấm 'Đóng băng đội hình CLB' ở trên hoặc nút 'Đóng băng 100%' trong hồ sơ cầu thủ.");
        _ledgerEmptyHint.Text = Loc.T(
            "No pending memory patches. Edit any player CA/PA, attributes, traits or use Mass Edit to inspect live diffs and Undo/Redo here.",
            "Chưa có thay đổi nào đang chờ ghi. Khi sửa CA/PA, chỉ số hoặc chỉnh sửa hàng loạt, nhật ký Undo/Redo sẽ hiện tại đây.");

        var freezeCard = OriginTheme.Card(Loc.T("Attribute Freeze Registry", "Quản lý Đóng băng chỉ số (Freezer)"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { freezeTeamBtn, enforceNowBtn, removeFreezeBtn, _autoFreezeCheck, _freezeStatus } },
                _freezeEmptyHint,
                _freezeList,
            },
        });

        _ledgerList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<MemoryPatch>((p, _) =>
            p is null ? new TextBlock() : new TextBlock { Text = $"[{p.Timestamp.LocalDateTime:HH:mm:ss}] 0x{p.Address:X} · {p.Summary}", Foreground = OriginTheme.TextSecondary });

        var undoBtn = new Button { Content = Loc.T("Undo", "Hoàn tác"), Height = 30 };
        undoBtn.Click += (_, _) => _state.Ledger.Undo(_state.LiveSession?.Memory);

        var redoBtn = new Button { Content = Loc.T("Redo", "Làm lại"), Height = 30 };
        redoBtn.Click += (_, _) => _state.Ledger.Redo(_state.LiveSession?.Memory);

        var commitBtn = new Button { Content = Loc.T("Commit All Pending", "Ghi toàn bộ"), Height = 30, Classes = { "accent" } };
        commitBtn.Click += (_, _) =>
        {
            _state.SaveAllEdits();
            _state.NotifyToast(Loc.T("Committed pending edits.", "Đã ghi toàn bộ thay đổi."));
        };

        var clearBtn = new Button { Content = Loc.T("Clear History", "Xóa lịch sử"), Height = 30 };
        clearBtn.Click += (_, _) => _state.Ledger.Clear();

        var ledgerCard = OriginTheme.Card(Loc.T("Transaction Ledger & Undo History", "Nhật ký thay đổi & Hoàn tác"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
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
                    OriginTheme.PageHeader(Loc.T("Live Tools, Calibration & Memory Ledger", "Công cụ Live, Tự động hiệu chuẩn & Lịch sử sửa")),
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
            ? Loc.T($"External user profile active: {Fm27RuntimeScanner.UserProfilePath}", $"Đang nạp hồ sơ người dùng tại: {Fm27RuntimeScanner.UserProfilePath}")
            : Loc.T($"Clean-room mode (zero external offsets bundled). Profile path: {Fm27RuntimeScanner.UserProfilePath}", $"Chế độ sạch bản quyền (chưa nạp hồ sơ ngoài). Đường dẫn lưu: {Fm27RuntimeScanner.UserProfilePath}");

        if (_lastReport is null && string.IsNullOrWhiteSpace(_scanLogBox.Text))
        {
            _scanLogBox.Text = Loc.T(
                "Ready for clean-room runtime calibration.\n• Step 1: Enter the in-game date (e.g. 2026-09-12) and click 'Run Runtime PE/RTTI Scan'.\n• Step 2: The scanner inspects PE sections (.rdata / .data), MSVC TypeDescriptors, CompleteObjectLocators, and static heap vector roots directly in memory.\n• Step 3: Save your discovered build profile to AppData without relying on third-party offset tables.",
                "Sẵn sàng quét và tự hiệu chuẩn trực tiếp trên Windows (100% clean-room).\n• Bước 1: Nhập ngày hiện tại trong save game (ví dụ 2026-09-12) rồi bấm 'Quét PE32+ / MSVC RTTI trực tiếp'.\n• Bước 2: Bộ quét tự phân tích header PE32+, bảng RTTI MSVC x64, con trỏ Vtable[-1] và Vector Root.\n• Bước 3: Lưu hồ sơ build ra AppData để tái sử dụng cho các lần gắn RAM sau.");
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
            Loc.T("Connection Mode", "Trạng thái kết nối"),
            isLive ? Loc.T("Live RAM", "RAM Trực tiếp") : Loc.T("Waiting for FM27", "Chờ FM27"),
            isLive ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber,
            Loc.T("Target: game_plugin.dll", "Mục tiêu: game_plugin.dll")));
        var kProf = OriginTheme.KpiTile(
            Loc.T("Memory Profile", "Hồ sơ bộ nhớ"),
            exists ? Loc.T("Custom Loaded", "Đã nạp hồ sơ") : Loc.T("Clean-Room", "Sạch bản quyền"),
            exists ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan,
            exists ? Loc.T("User-calibrated offsets", "Đã hiệu chuẩn cục bộ") : Loc.T("Zero bundled offsets", "Không chứa offset ngoài"));
        Grid.SetColumn(kProf, 1);
        _kpiStrip.Children.Add(kProf);
        var kFrz = OriginTheme.KpiTile(
            Loc.T("Active Freezes", "Đóng băng chỉ số"),
            _state.Freezes.Entries.Count.ToString(),
            _state.Freezes.Entries.Count > 0 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan,
            Loc.T("2s enforce loop", "Chu kỳ khóa 2 giây"));
        Grid.SetColumn(kFrz, 2);
        _kpiStrip.Children.Add(kFrz);
        var kGfx = OriginTheme.KpiTile(
            Loc.T("FM Graphics Pack", "Gói ảnh & Logo FM"),
            hasGfx ? Loc.T("FM27 Linked", "Đã nhận Graphics") : Loc.T("Vector Mode", "Chế độ Vector"),
            hasGfx ? OriginTheme.AccentEmerald : OriginTheme.AccentViolet,
            MediaAssetResolver.SummaryText(Loc.IsVi));
        Grid.SetColumn(kGfx, 3);
        _kpiStrip.Children.Add(kGfx);
    }

    void RunCalibrationScan()
    {
        DateOnly? anchorDate = DateOnly.TryParse(_dateAnchorBox.Text?.Trim(), out var parsed) ? parsed : null;
        var anchors = new CalibrationAnchors(KnownGameDate: anchorDate);

        if (_state.LiveSession is { } live)
        {
            _lastReport = Fm27AutoCalibrator.CalibrateFromChannel(live.Memory, anchors);
            _scanLogBox.Text = FormatReport(_lastReport);
            return;
        }

        try
        {
            using var chan = Win32MemoryChannel.Attach("game_plugin.dll");
            _lastReport = Fm27AutoCalibrator.CalibrateFromChannel(chan, anchors);
            _scanLogBox.Text = FormatReport(_lastReport);
        }
        catch (Exception ex)
        {
            _scanLogBox.Text = $"{Loc.T("Live process not attached", "Chưa kết nối được tiến trình FM27")}: {ex.Message}\n" +
                               Loc.T("Start Football Manager 27 on Windows and click 'Run Runtime PE/RTTI Scan' to discover PE sections, MSVC TypeDescriptors, vtables and vector roots automatically.",
                                     "Hãy mở Football Manager 27 trên Windows rồi bấm Quét PE32+/RTTI để tự động dò section, TypeDescriptor, vtable và static vector root.");
        }
    }

    static string FormatReport(CalibrationReport r) =>
        $"Module: {r.ModuleName} | PE Timestamp: 0x{r.PeTimestamp:X8} | ImageSize: 0x{r.ImageSize:X}\n" +
        $"PE Sections ({r.Sections.Count}): {string.Join(", ", r.Sections.Select(s => $"{s.Name}@0x{s.VirtualAddress:X}"))}\n" +
        $"MSVC RTTI Descriptors Found: {r.TypeDescriptors.Count}\n" +
        $"Resolved Vtables: {r.Vtables.Count}\n" +
        $"Static Vector Roots Discovered: {r.StaticVectors.Count}\n" +
        $"GameDate Anchor Matches: {r.DateCandidateRvas.Count}\n\n" +
        r.GeneratedProfileJson;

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
            ulong addr = p.Address >= 0x10000 && abi is not null ? p.Address + abi.PlayerCondition : (ulong)(0x100000 + p.Id);
            _state.Freezes.AddOrReplace(new FreezeEntry(p.Id, p.DisplayName, addr, TransactionLedger.Int16Bytes(10000), Loc.T("Condition 100%", "Thể lực 100%")));
        }
        _freezeStatus.Text = Loc.T($"Frozen {squad.Length} players.", $"Đã thêm {squad.Length} cầu thủ vào Freezer.");
        _state.NotifyToast(Loc.T($"Frozen {squad.Length} squad players at 100% fit.", $"Đã đóng băng {squad.Length} cầu thủ CLB ở mức 100% thể lực."));
        RefreshAll();
    }

    void EnforceFreezes()
    {
        int n = _state.Freezes.Enforce(_state.LiveSession?.Memory);
        _freezeStatus.Text = Loc.T($"Enforced {n} frozen entries ({DateTime.Now:HH:mm:ss}).", $"Đã ghi giữ {n} mục lúc {DateTime.Now:HH:mm:ss}.");
        _state.NotifyToast(Loc.T($"Applied {n} frozen attributes.", $"Đã giữ nguyên {n} mục chỉ số đóng băng."));
    }
}
