using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Clean-room 2-step interactive Onboarding &amp; Tools Handbook:
/// Step 1 explains quick start, Live RAM vs Sandbox Demo, FM27 graphics auto-loading, and safe transaction ledger/shortcuts;
/// Step 2 summarizes all 6 workspace tools and what each does, with one-click jump actions.
/// </summary>
public sealed class OnboardingDialog : Window
{
    readonly WorkspaceState _state;
    readonly Action<int> _onJumpSection;
    readonly CheckBox _dontShowCheck;
    readonly Button _step1TabBtn = new() { Height = 34 };
    readonly Button _step2TabBtn = new() { Height = 34 };
    readonly ContentControl _stepBodyHost = new();
    readonly Button _backBtn = new() { Height = 34, Classes = { "ghost" } };
    readonly Button _nextBtn = new() { Height = 34, Classes = { "accent" } };
    readonly Button _finishBtn = new() { Height = 34 };

    int _currentStep;

    public OnboardingDialog(WorkspaceState state, Action<int> onJumpSection, int initialStep = 0)
    {
        _state = state;
        _onJumpSection = onJumpSection;

        Title = Loc.T("Quick Start & Tools Guide · ShinryoFM27-Origin", "Hướng dẫn khởi động & Công cụ · ShinryoFM27-Origin");
        Width = 940;
        Height = 720;
        MinWidth = 760;
        MinHeight = 560;
        Background = OriginTheme.CanvasBg;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _dontShowCheck = new CheckBox
        {
            Content = Loc.T("Don't show automatically next time", "Không tự mở lại lần sau"),
            IsChecked = state.Preferences.OnboardingCompleted,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = OriginTheme.TextSecondary,
        };

        _step1TabBtn.Content = Loc.T("Step 1 · Quick Start & Connection", "Bước 1 · Khởi động & Kết nối");
        _step2TabBtn.Content = Loc.T("Step 2 · 6 Core Tools & Purpose", "Bước 2 · Bộ 6 Công cụ & Tác dụng");
        _backBtn.Content = Loc.T("← Back", "← Quay lại");
        _nextBtn.Content = Loc.T("Next: Explore 6 Tools →", "Tiếp theo: Xem 6 công cụ →");
        _finishBtn.Content = Loc.T("Start Using App", "Bắt đầu sử dụng");

        _step1TabBtn.Click += (_, _) => SelectStep(0);
        _step2TabBtn.Click += (_, _) => SelectStep(1);
        _backBtn.Click += (_, _) => SelectStep(0);
        _nextBtn.Click += (_, _) => SelectStep(1);
        _finishBtn.Click += (_, _) => CompleteAndClose(markCompleted: true);

        var switcher = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { _step1TabBtn, _step2TabBtn },
        };

        var header = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                OriginTheme.PageHeader(
                    Loc.T("Welcome to ShinryoFM27 · Origin", "Chào mừng đến với ShinryoFM27 · Origin"),
                    Loc.T("Learn how to attach Football Manager 27, load real facepacks/logos, and master all 6 analytical tools.", "Làm quen cách kết nối FM27 đang chạy, tự động nạp ảnh/logo thật và tác dụng từng công cụ.")),
                switcher,
            },
        };

        var footer = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 12),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    _dontShowCheck,
                    SetCol(new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children = { _backBtn, _nextBtn, _finishBtn },
                    }, 1),
                },
            },
        };

        _stepBodyHost.MaxWidth = 880;
        _stepBodyHost.HorizontalAlignment = HorizontalAlignment.Center;
        _stepBodyHost.Margin = new Thickness(24, 16, 24, 18);

        var bodyWrap = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _stepBodyHost,
        };

        var headerWrap = new Border
        {
            Padding = new Thickness(24, 18, 24, 12),
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = OriginTheme.SurfaceBg,
            Child = header,
        };

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        root.Children.Add(headerWrap);
        Grid.SetRow(bodyWrap, 1);
        root.Children.Add(bodyWrap);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;

        KeyDown += (_, ke) =>
        {
            if (ke.Key == Key.Escape)
            {
                CompleteAndClose(markCompleted: _dontShowCheck.IsChecked == true);
                ke.Handled = true;
            }
        };

        SelectStep(initialStep);
    }

    public void SelectStep(int step)
    {
        _currentStep = step == 1 ? 1 : 0;

        _step1TabBtn.Classes.Clear();
        _step2TabBtn.Classes.Clear();
        if (_currentStep == 0)
        {
            _step1TabBtn.Classes.Add("accent");
            _step2TabBtn.Classes.Add("ghost");
        }
        else
        {
            _step1TabBtn.Classes.Add("ghost");
            _step2TabBtn.Classes.Add("accent");
        }

        _backBtn.IsVisible = _currentStep == 1;
        _nextBtn.IsVisible = _currentStep == 0;
        _finishBtn.Classes.Clear();
        if (_currentStep == 1) _finishBtn.Classes.Add("accent");
        else _finishBtn.Classes.Add("ghost");

        _stepBodyHost.Content = _currentStep == 0 ? BuildStep1() : BuildStep2();
    }

    Control BuildStep1()
    {
        bool vi = Loc.IsVi;

        var openLiveBtn = new Button { Content = Loc.T("Open Live Tools →", "Mở Công cụ Live →"), Height = 30, Classes = { "ghost" } };
        openLiveBtn.Click += (_, _) => JumpAndClose(5);

        var openDemoBtn = new Button { Content = Loc.T("Start with Demo Tactics →", "Xem ngay Đánh giá chiến thuật →"), Height = 30, Classes = { "ghost" } };
        openDemoBtn.Click += (_, _) => JumpAndClose(3);

        var card1 = StepCard(
            "01",
            Loc.T("Choose Mode: Sandbox Demo or Attach Live FM27", "Chọn chế độ: Dữ liệu Demo hoặc Kết nối FM27 đang chạy"),
            Loc.T(
                "• Sandbox Demo loads immediately with 20 Serie A & European clubs (460 players) so you can test every chart, tactic, and editor safely.\n• When Football Manager 27 is running, click 'Attach Live FM27' on the top bar. If this is your first run without a local offset profile, the app routes you cleanly to Live Tools to auto-scan PE32+ & MSVC RTTI in RAM.",
                "• Dữ liệu Demo (mặc định) nạp sẵn 20 CLB Serie A & Châu Âu (460 cầu thủ) để thử mọi tính năng chiến thuật, tuyển trạch và chỉnh sửa ngay lập tức.\n• Khi mở game Football Manager 27 trên Windows, bấm 'Kết nối FM27 đang chạy' ở góc trên trái. Nếu chưa có hồ sơ offset cục bộ, app sẽ mở thẳng mục Công cụ Live để quét PE32+ / RTTI tự động."),
            OriginTheme.AccentCyan,
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { openDemoBtn, openLiveBtn } });

        var openGfxUsersPill = OriginTheme.Pill(MediaAssetResolver.SummaryText(vi), OriginTheme.AccentEmerald, 11);
        var card2 = StepCard(
            "02",
            Loc.T("Automatic FM27 Player Faces & Club Logos", "Tự động nạp ảnh cầu thủ & Logo CLB thật từ FM27"),
            Loc.T(
                "ShinryoFM27-Origin automatically scans Documents\\Sports Interactive\\Football Manager 27\\graphics (including OneDrive, DF11 faces, TCM27 logos, and config.xml mappings) in the background without lag. Use 'Faces/Logos…' on the top bar if your graphics pack is stored on another drive.",
                "Ứng dụng tự tìm thư mục Football Manager 27\\graphics (hỗ trợ cả OneDrive\\Documents, junction C:\\Sports Interactive, DF11 Faces, Megapack TCM27 và toàn bộ file config.xml) chạy nền không giật lag. Có thể bấm nút 'Ảnh/Logo…' trên thanh công cụ để trỏ thư mục riêng bất kỳ lúc nào."),
            OriginTheme.AccentEmerald,
            openGfxUsersPill);

        var shortcutPills = new WrapPanel
        {
            ItemSpacing = 8,
            LineSpacing = 6,
            Children =
            {
                OriginTheme.Pill("Ctrl+K · " + Loc.T("Quick Search", "Tìm nhanh"), OriginTheme.AccentCyan, 11),
                OriginTheme.Pill("Ctrl+S · " + Loc.T("Save Edits", "Lưu vào Game"), OriginTheme.AccentEmerald, 11),
                OriginTheme.Pill("Ctrl+Z / Y · " + Loc.T("Undo / Redo", "Hoàn / Làm lại"), OriginTheme.AccentViolet, 11),
                OriginTheme.Pill("Ctrl+1–6 · " + Loc.T("Switch Tools", "Đổi công cụ"), OriginTheme.TextSecondary, 11),
                OriginTheme.Pill("F1 · " + Loc.T("Shortcuts & Info", "Phím tắt & Thông tin"), OriginTheme.TextSecondary, 11),
            },
        };

        var card3 = StepCard(
            "03",
            Loc.T("Safe Editing Ledger & Fast Keyboard Flow", "Chỉnh sửa an toàn qua Nhật ký & Phím tắt thao tác nhanh"),
            Loc.T(
                "Every attribute, CA/PA, contract, or trait edit is staged in a non-destructive Transaction Ledger first. Review changes, Undo/Redo step by step, or commit all edits at once with Save Edits (Ctrl+S).",
                "Mọi thay đổi chỉ số, CA/PA, hợp đồng hay tuyệt kỹ đều đi qua Nhật ký giao dịch tạm thời: bạn có thể Hoàn tác / Làm lại từng bước trước khi bấm 'Lưu vào Game' (Ctrl+S) để ghi thẳng xuống RAM."),
            OriginTheme.AccentViolet,
            shortcutPills);

        return new StackPanel
        {
            Width = 880,
            Spacing = 14,
            Children = { card1, card2, card3 },
        };
    }

    Control BuildStep2()
    {
        var tools = new (int SectionIdx, string Shortcut, string TitleEn, string TitleVi, string PurposeEn, string PurposeVi, IBrush Accent)[]
        {
            (0, "Ctrl+1", "Players & Batch Edit", "1. Cầu thủ",
                "Smart query parser (e.g. 'st u21 ca>140'), Spotlight DNA radar, 1-vs-1 player comparison, CSV export, Mass Edit (100% Fit, CA=PA, +2 Attrs), and full 54-attribute / 48-Trait profile editor.",
                "Lọc cầu thủ theo cú pháp thông minh ('st u21 ca>140'), xem Spotlight DNA, so sánh 1-vs-1, xuất CSV, chỉnh hàng loạt (100% thể lực, CA=PA, +2 chỉ số) và mở Hồ sơ sửa 54 chỉ số, 14 vị trí, 8 tính cách ẩn, 48 Traits.",
                OriginTheme.AccentCyan),
            (1, "Ctrl+2", "Clubs, Staff & World", "2. CLB & Thế giới",
                "Edit club bank balance, transfer budget, and maximize Training/Youth facilities (20/20). Audit squad risk areas and browse Staff Spotlight, Competitions, Nations Youth Ratings, and Stadiums.",
                "Chỉnh số dư quỹ, ngân sách chuyển nhượng, nâng tối đa sân tập/đào tạo trẻ 20/20, kiểm toán rủi ro đội hình; tra cứu Ban huấn luyện (Staff Spotlight), Giải đấu, Chỉ số đào tạo trẻ Quốc gia và Sân vận động.",
                OriginTheme.AccentEmerald),
            (2, "Ctrl+3", "Squad Builder", "3. Xếp đội hình",
                "Interactive 12-formation pitch across 98 FM27 roles, .fmf tactic import, side-by-side Candidate Review (radar + trait conflicts), and 11-slot Squad Depth Matrix.",
                "Xếp đội hình trực quan trên sân 12 sơ đồ & 98 vai trò FM27, nạp file chiến thuật .fmf, so sánh ứng viên đá chính (biểu đồ + xung đột Traits) và soi Ma trận chiều sâu 11 vị trí chính/dự bị.",
                OriginTheme.AccentViolet),
            (3, "Ctrl+4", "Tactics & Data Hub", "4. Đánh giá chiến thuật",
                "Score XI lines across 10 FM27 presets and 7 mentalities, inspect Head-to-Head + Key Star Duel, get positional upgrade ideas, 4-phase / 23-instruction fit, and League Data Hub scatter/radars.",
                "Chấm điểm đội hình 3 tuyến theo 10 lối đá & 7 tâm lý, Đối đầu trực tiếp & Màn đối đầu ngôi sao, Gợi ý vị trí cần nâng cấp, Phân tích sâu 4 giai đoạn / 23 chỉ đạo và biểu đồ Data Hub toàn giải.",
                OriginTheme.AccentAmber),
            (4, "Ctrl+5", "Scouting & Moneyball", "5. Tuyển trạch",
                "Discover U21 Wonderkids (PA >= 155), track U18 Youth Intake determination & personality, hunt role-specific Moneyball bargains under a price cap, and organize JSON-exportable Shortlists.",
                "Săn Thần đồng U21 (PA >= 155), quét Lứa trẻ U18 theo Quyết tâm & Tính cách, lọc Radar Moneyball săn cầu thủ giá hời đúng từng vai trò với trần giá nhanh (≤ €15M–80M) và quản lý Shortlist.",
                OriginTheme.AccentCyan),
            (5, "Ctrl+6", "Live Tools & Calibrator", "6. Công cụ Live",
                "Clean-room PE32+ / MSVC RTTI scanner to build a local memory profile without external offsets, 2-second Attribute Freezer lock loop, and live Transaction Ledger diff history.",
                "Bộ tự hiệu chuẩn PE32+ / MSVC RTTI tạo hồ sơ bộ nhớ cục bộ sạch bản quyền, trình đóng băng chỉ số (Freezer giữ 100% thể lực mỗi 2s) và Nhật ký các thay đổi RAM chờ ghi.",
                OriginTheme.AccentEmerald),
        };

        var grid = new Grid
        {
            Width = 880,
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 14,
            RowSpacing = 14,
        };

        for (int i = 0; i < tools.Length; i++)
        {
            var t = tools[i];
            int col = i % 2;
            int row = i / 2;

            var jumpBtn = new Button { Content = Loc.T("Open Tool →", "Mở công cụ →"), Height = 28, Classes = { "ghost" } };
            int targetIdx = t.SectionIdx;
            jumpBtn.Click += (_, _) => JumpAndClose(targetIdx);

            var card = new Border
            {
                Background = OriginTheme.CardBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 14),
                BoxShadow = OriginTheme.CardShadow(),
                Child = new Grid
                {
                    RowDefinitions = new RowDefinitions("Auto,*,Auto"),
                    RowSpacing = 8,
                    Children =
                    {
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                            ColumnSpacing = 8,
                            Children =
                            {
                                new TextBlock { Text = Loc.T(t.TitleEn, t.TitleVi), FontSize = 14.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                                SetCol(OriginTheme.Pill(t.Shortcut, t.Accent, 10.5), 1),
                            },
                        },
                        SetRow(new TextBlock { Text = Loc.T(t.PurposeEn, t.PurposeVi), FontSize = 12.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap }, 1),
                        SetRow(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { jumpBtn } }, 2),
                    },
                },
            };

            Grid.SetColumn(card, col);
            Grid.SetRow(card, row);
            grid.Children.Add(card);
        }

        return grid;
    }

    Border StepCard(string num, string title, string body, IBrush accent, Control extra) => new()
    {
        Background = OriginTheme.CardBg,
        BorderBrush = OriginTheme.BorderSubtle,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(18, 16),
        BoxShadow = OriginTheme.CardShadow(),
        Child = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 14,
            Children =
            {
                OriginTheme.Pill(num, accent, 13),
                SetCol(new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary },
                        new TextBlock { Text = body, FontSize = 12.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                        extra,
                    },
                }, 1),
            },
        },
    };

    void JumpAndClose(int sectionIdx)
    {
        _state.Preferences.OnboardingCompleted = true;
        _state.Preferences.Save();
        _onJumpSection(sectionIdx);
        Close();
    }

    void CompleteAndClose(bool markCompleted)
    {
        if (markCompleted || _dontShowCheck.IsChecked == true)
        {
            _state.Preferences.OnboardingCompleted = _dontShowCheck.IsChecked == true || markCompleted;
            _state.Preferences.Save();
        }
        Close();
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
    static Control SetRow(Control c, int row) { Grid.SetRow(c, row); return c; }
}
