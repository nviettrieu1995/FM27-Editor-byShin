using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Clean, progressive 2-step guide opened from the bottom-footer Guide button:
/// Step 1 shows live FM27 save + graphics status (dimming Step 2 until FM27 is loaded);
/// Step 2 clearly separates the 3 primary workflow tools from the 3 supporting utilities.
/// </summary>
public sealed class OnboardingDialog : Window
{
    readonly WorkspaceState _state;
    readonly Action<int> _onJumpSection;
    readonly CheckBox _dontShowCheck;
    readonly Button _step1TabBtn = new() { Height = 32 };
    readonly Button _step2TabBtn = new() { Height = 32 };
    readonly ContentControl _stepBodyHost = new();
    readonly Button _backBtn = new() { Height = 32, Classes = { "ghost" } };
    readonly Button _nextBtn = new() { Height = 32, Classes = { "accent" } };
    readonly Button _finishBtn = new() { Height = 32 };

    int _currentStep;

    public OnboardingDialog(WorkspaceState state, Action<int> onJumpSection, int initialStep = 0)
    {
        _state = state;
        _onJumpSection = onJumpSection;

        Title = Loc.T("Quick Guide · ShinryoFM27-Origin", "Hướng dẫn sử dụng · ShinryoFM27-Origin");
        Width = 780;
        Height = 580;
        CanResize = false;
        Background = OriginTheme.CanvasBg;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _dontShowCheck = new CheckBox
        {
            Content = Loc.T("Enter workspace automatically next time", "Lần sau tự vào thẳng bảng làm việc"),
            IsChecked = state.Preferences.OnboardingCompleted,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 12,
            Foreground = OriginTheme.TextMuted,
        };

        _step1TabBtn.Content = Loc.T("1. Connect & Graphics", "1. Kết nối & Ảnh FM27");
        _step2TabBtn.Content = Loc.T("2. Workspace Tools", "2. Các công cụ chính");
        _backBtn.Content = Loc.T("← Back", "← Quay lại");
        _nextBtn.Content = Loc.T("Next: Tools →", "Tiếp: Xem công cụ →");
        _finishBtn.Content = Loc.T("Done", "Đóng");

        _step1TabBtn.Click += (_, _) => SelectStep(0);
        _step2TabBtn.Click += (_, _) => SelectStep(1);
        _backBtn.Click += (_, _) => SelectStep(0);
        _nextBtn.Click += (_, _) => SelectStep(1);
        _finishBtn.Click += (_, _) => CompleteAndClose(markCompleted: true);

        var header = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                OriginTheme.PageHeader(
                    Loc.T("ShinryoFM27 · Quick Guide", "Hướng dẫn nhanh · ShinryoFM27"),
                    Loc.T("Connect your running FM27 save, then pick a tool.", "Kết nối vào save FM27 đang chạy rồi chọn tác vụ cần dùng.")),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _step1TabBtn, _step2TabBtn } },
            },
        };

        var footer = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 11),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    _dontShowCheck,
                    SetCol(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _backBtn, _nextBtn, _finishBtn } }, 1),
                },
            },
        };

        _stepBodyHost.Margin = new Thickness(22, 16, 22, 16);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        root.Children.Add(new Border
        {
            Padding = new Thickness(22, 16, 22, 12),
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = OriginTheme.SurfaceBg,
            Child = header,
        });
        var bodyWrap = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _stepBodyHost,
        };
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
        _step1TabBtn.Classes.Add(_currentStep == 0 ? "accent" : "ghost");
        _step2TabBtn.Classes.Add(_currentStep == 1 ? "accent" : "ghost");

        _backBtn.IsVisible = _currentStep == 1;
        _nextBtn.IsVisible = _currentStep == 0;
        _finishBtn.Classes.Clear();
        _finishBtn.Classes.Add(_currentStep == 1 ? "accent" : "ghost");

        _stepBodyHost.Content = _currentStep == 0 ? BuildStep1() : BuildStep2();
    }

    Control BuildStep1()
    {
        bool connected = _state.World.Players.Count > 0;
        bool hasGfx = MediaAssetResolver.IndexedFaceCount > 0 || MediaAssetResolver.IndexedLogoCount > 0 || MediaAssetResolver.SearchRoots().Count > 0;

        var step1Btn = new Button { Content = Loc.T("Open Live Tools →", "Mở Công cụ Live →"), Height = 30, Classes = { connected ? "ghost" : "accent" } };
        step1Btn.Click += (_, _) => JumpAndClose(5);

        var card1 = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = connected ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    OriginTheme.Pill(connected ? Loc.T("✓ Connected", "✓ Đã kết nối") : Loc.T("Step 1", "Bước 1"),
                        connected ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan, 11.5),
                    SetCol(new StackPanel
                    {
                        Spacing = 4,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = Loc.T("Load Live Save From Football Manager 27", "Kết nối trực tiếp save Football Manager 27"), FontSize = 14.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary },
                            new TextBlock
                            {
                                Text = connected
                                    ? Loc.T($"{_state.TargetClub?.Name ?? "Live"} · {_state.World.Players.Count:N0} players loaded.", $"Đã nạp save: {_state.TargetClub?.Name ?? "Live"} · {_state.World.Players.Count:N0} cầu thủ.")
                                    : Loc.T("Open Football Manager 27 and load your save, then click Attach FM27 at the top-right.", "Mở Football Manager 27 và vào file save, rồi bấm Kết nối FM27 ở góc trên bên phải."),
                                FontSize = 12.5,
                                Foreground = OriginTheme.TextSecondary,
                                TextWrapping = TextWrapping.Wrap,
                            },
                        },
                    }, 1),
                    SetCol(step1Btn, 2),
                },
            },
        };

        var card2 = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 12),
            Opacity = connected ? 1.0 : 0.45,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 12,
                Children =
                {
                    OriginTheme.Pill(Loc.T("Step 2", "Bước 2"), hasGfx ? OriginTheme.AccentEmerald : OriginTheme.TextMuted, 11.5),
                    SetCol(new StackPanel
                    {
                        Spacing = 3,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = Loc.T("FM27 Player Faces & Club Logos", "Ảnh cầu thủ & Logo CLB thật từ FM27"), FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                            new TextBlock { Text = MediaAssetResolver.SummaryText(Loc.IsVi), FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap },
                        },
                    }, 1),
                },
            },
        };

        var footerNote = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            Opacity = connected ? 0.9 : 0.45,
            Child = new TextBlock
            {
                Text = Loc.T(
                    "Utility actions (Faces/Logos, VI/EN, Dark/Light, Shortcuts) live quietly in the bottom-right footer.",
                    "Các thiết lập phụ (Ảnh/Logo, VI/EN, Tối/Sáng, Phím tắt) nằm gọn ở góc dưới bên phải thanh trạng thái."),
                FontSize = 12,
                Foreground = OriginTheme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
            },
        };

        return new StackPanel { Spacing = 12, Children = { card1, card2, footerNote } };
    }

    Control BuildStep2()
    {
        bool unlocked = _state.World.Players.Count > 0;
        var primaryGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        var primaryTools = new (int Idx, string En, string Vi, string DescEn, string DescVi, IBrush Accent)[]
        {
            (3, "Tactics & XI", "Đánh giá chiến thuật", "Rate 11 starters, weak spots & league rank.", "Chấm điểm đội hình 11 người & xếp hạng giải.", OriginTheme.AccentCyan),
            (0, "Players & Edit", "Cầu thủ & Sửa chỉ số", "Search players, edit CA/PA/attributes & save.", "Tìm nhanh, sửa CA/PA/chỉ số & lưu vào game.", OriginTheme.AccentEmerald),
            (4, "Scouting Hub", "Tuyển trạch", "Find U21 wonderkids & high-ROI bargains.", "Lọc thần đồng U21 & mục tiêu giá hời.", OriginTheme.AccentAmber),
        };

        for (int i = 0; i < primaryTools.Length; i++)
        {
            var t = primaryTools[i];
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(12, 12),
                CornerRadius = new CornerRadius(10),
                Background = OriginTheme.CardBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                IsEnabled = unlocked,
                Content = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock { Text = Loc.T(t.En, t.Vi), FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = t.Accent },
                        new TextBlock { Text = Loc.T(t.DescEn, t.DescVi), FontSize = 12, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    },
                },
            };
            int targetIdx = t.Idx;
            btn.Click += (_, _) => JumpAndClose(targetIdx);
            Grid.SetColumn(btn, i);
            primaryGrid.Children.Add(btn);
        }

        var secondaryGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        var secondaryTools = new (int Idx, string En, string Vi, string DescEn, string DescVi, bool AlwaysOpen)[]
        {
            (2, "Squad Builder", "Xếp đội hình", "12 formations & depth matrix.", "Xếp 12 sơ đồ & chiều sâu.", false),
            (1, "Clubs & World", "CLB & Thế giới", "Budgets, facilities & staff.", "Quỹ CLB, sân tập & HLV.", false),
            (5, "Live Tools", "Công cụ Live", "Freezer 100% & memory scan.", "Khóa 100% thể lực & quét RAM.", true),
        };
        for (int i = 0; i < secondaryTools.Length; i++)
        {
            var t = secondaryTools[i];
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(10, 8),
                CornerRadius = new CornerRadius(8),
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                IsEnabled = unlocked || t.AlwaysOpen,
                Opacity = (unlocked || t.AlwaysOpen) ? 0.85 : 0.40,
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = Loc.T(t.En, t.Vi), FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                        new TextBlock { Text = Loc.T(t.DescEn, t.DescVi), FontSize = 11.5, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap },
                    },
                },
            };
            int targetIdx = t.Idx;
            btn.Click += (_, _) => JumpAndClose(targetIdx);
            Grid.SetColumn(btn, i);
            secondaryGrid.Children.Add(btn);
        }

        return new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = Loc.T("CORE TOOLS (80% USAGE)", "3 CÔNG CỤ CHÍNH"), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, LetterSpacing = 0.7 },
                new StackPanel { Opacity = unlocked ? 1.0 : 0.40, Children = { primaryGrid } },
                new TextBlock { Text = Loc.T("SECONDARY TOOLS", "CÔNG CỤ BỔ TRỢ"), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, LetterSpacing = 0.7, Margin = new Thickness(0, 4, 0, 0) },
                secondaryGrid,
            },
        };
    }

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
}
