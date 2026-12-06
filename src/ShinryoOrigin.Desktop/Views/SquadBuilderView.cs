using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Squad Builder screen: 12 FM27 formations, 98 distinct roles, .fmf loader, live pitch tokens, and candidate comparison.</summary>
public sealed class SquadBuilderView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;
    readonly Action _navigateToTactics;

    int _selectedSlotIndex = 10; // default striker
    bool _poolOnlyClub = true;
    string _searchNeedle = "";
    TacticalReviewSummary _currentSummary = null!;

    readonly ComboBox _formationCombo = new() { MinWidth = 140, Height = 30 };
    readonly ComboBox _presetCombo = new() { MinWidth = 170, Height = 30 };
    readonly ComboBox _clubCombo = new() { MinWidth = 160, Height = 30 };
    readonly ComboBox _slotRoleCombo = new() { MinWidth = 240, Height = 30 };
    readonly CheckBox _poolMyClubCheck = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly CheckBox _optRoleCheck = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly TextBox _candidateSearch = new() { Height = 30, MinWidth = 190 };
    readonly NumericUpDown _maxAgeBox = new() { Minimum = 16, Maximum = 45, Value = 45, Increment = 1, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Stretch, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, Height = 30 };
    readonly NumericUpDown _minCaBox = new() { Minimum = 0, Maximum = 200, Value = 0, Increment = 5, FormatString = "0", HorizontalAlignment = HorizontalAlignment.Stretch, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, Height = 30 };
    readonly Button _clearPinsBtn = new() { Height = 30, HorizontalAlignment = HorizontalAlignment.Stretch };
    readonly ContentControl _leftClubBriefHost = new();
    readonly TextBlock _pinCountHint = new() { FontSize = 11, Foreground = OriginTheme.TextMuted };
    readonly TacticalPitchControl _pitch = new(475, 420);
    readonly ListBox _candidatesList = new() { MinHeight = 320, MaxHeight = 460 };
    readonly TextBlock _summaryHeader = new() { FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.AccentEmerald };
    readonly TextBlock _slotRoleHeader = new() { FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary };
    readonly TextBlock _slotSubHeader = new() { FontSize = 11.5, Foreground = OriginTheme.TextMuted };
    readonly ContentControl _slotPortraitHost = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly WrapPanel _slotTraitsPreview = new() { ItemSpacing = 6, LineSpacing = 6 };
    readonly TextBlock _fmfStatus = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
    readonly Grid _lineTelemetryGrid = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 6 };
    readonly List<(string Name, Button Btn)> _quickFormationBtns = [];
    readonly ContentControl _depthMatrixHost = new() { IsVisible = false };
    readonly TextBlock _simBannerText = new() { FontSize = 12.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    Border _simBanner = null!;
    Grid _mainGrid = null!;
    Button _modePitchBtn = null!;
    Button _modeDepthBtn = null!;
    int _builderMode = 0;

    bool _suppress;
    IDisposable? _locSub;

    public SquadBuilderView(WorkspaceState state, Action<PlayerEntity> openPlayer, Action navigateToTactics)
    {
        _state = state;
        _openPlayer = openPlayer;
        _navigateToTactics = navigateToTactics;

        BuildUi();
        RefreshAll();
        _state.WorldReloaded += RefreshAll;
        _state.TacticsStateChanged += RefreshAll;
    }

    public void Detach()
    {
        _state.WorldReloaded -= RefreshAll;
        _state.TacticsStateChanged -= RefreshAll;
        _locSub?.Dispose();
        _locSub = null;
    }

    void BuildUi()
    {
        _formationCombo.ItemsSource = FormationCatalog.All.Select(f => f.Name).ToArray();
        _presetCombo.ItemsSource = TacticalPresets.OfficialTen
            .Select(p => p.Kind)
            .Append(TacticalPresetKind.Balanced)
            .ToArray();
        _presetCombo.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock { Text = v is TacticalPresetKind k ? TacticalPresets.NameOf(k, Loc.IsVi) : "" });

        _clubCombo.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ClubEntity>((c, _) =>
            new TextBlock { Text = c?.Name ?? Loc.T("All Players", "Mọi cầu thủ") });

        _slotRoleCombo.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RoleDefinition>((r, _) =>
            new TextBlock { Text = r?.DisplayName(Loc.IsVi) ?? "" });

        _locSub?.Dispose();
        _locSub = Loc.Bind(() =>
        {
            _poolMyClubCheck.Content = Loc.T("My club only", "Chỉ CLB đang chọn");
            _optRoleCheck.Content = Loc.T("Auto best role per slot", "Tối ưu role từng vị trí");
            _candidateSearch.Watermark = Loc.T("Search candidate or club…", "Tìm tên cầu thủ hoặc CLB…");
            _clearPinsBtn.Content = Loc.T("Clear pinned XI", "Xóa chốt vị trí");
        });

        _formationCombo.SelectionChanged += (_, _) =>
        {
            if (_suppress || _formationCombo.SelectedItem is not string fName) return;
            _state.SelectedFormationName = fName;
            _state.CustomSlotRoles.Clear();
            _state.PinnedStarters.Clear();
            _state.ExitSimulateInXi(silent: true);
            _selectedSlotIndex = 10;
            _state.NotifyTacticsChanged();
        };
        _presetCombo.SelectionChanged += (_, _) =>
        {
            if (_suppress || _presetCombo.SelectedItem is not TacticalPresetKind k) return;
            _state.SelectedPreset = k;
            _state.NotifyTacticsChanged();
        };
        _clubCombo.SelectionChanged += (_, _) =>
        {
            if (_suppress || _clubCombo.SelectedItem is not ClubEntity c) return;
            _state.SelectedClubId = c.Id;
            _state.PinnedStarters.Clear();
            _state.ExitSimulateInXi(silent: true);
            _state.NotifyTacticsChanged();
        };
        _optRoleCheck.IsCheckedChanged += (_, _) =>
        {
            if (_suppress) return;
            _state.OptimizeRolesPerSlot = _optRoleCheck.IsChecked == true;
            _state.NotifyTacticsChanged();
        };
        _poolMyClubCheck.IsCheckedChanged += (_, _) =>
        {
            _poolOnlyClub = _poolMyClubCheck.IsChecked == true;
            RefreshCandidates();
        };
        OriginTheme.BindDebouncedTextChanged(_candidateSearch, () =>
        {
            _searchNeedle = _candidateSearch.Text?.Trim() ?? "";
            RefreshCandidates();
        });
        _maxAgeBox.ValueChanged += (_, _) => RefreshCandidates();
        _minCaBox.ValueChanged += (_, _) => RefreshCandidates();
        _clearPinsBtn.Click += (_, _) =>
        {
            _state.PinnedStarters.Clear();
            _state.NotifyTacticsChanged();
        };
        _slotRoleCombo.SelectionChanged += (_, _) =>
        {
            if (_suppress || _slotRoleCombo.SelectedItem is not RoleDefinition role) return;
            _state.CustomSlotRoles[_selectedSlotIndex] = role;
            _state.NotifyTacticsChanged();
        };

        var loadFmfBtn = new Button { Content = Loc.T("Load .fmf tactic…", "Nạp file .fmf…"), Height = 30, HorizontalAlignment = HorizontalAlignment.Stretch };
        loadFmfBtn.Click += async (_, _) => await LoadFmfAsync();

        var autoXiBtn = new Button { Content = Loc.T("Auto Best XI", "Tự xếp đội hình mạnh nhất"), Height = 30, Classes = { "accent" } };
        autoXiBtn.Click += (_, _) =>
        {
            _state.ExitSimulateInXi(silent: true);
            _state.PinnedStarters.Clear();
            _state.NotifyTacticsChanged();
        };

        var matchdayReadyBtn = new Button { Content = Loc.T("Matchday Top 18", "Sẵn sàng Top 18"), Height = 30 };
        matchdayReadyBtn.Click += (_, _) =>
        {
            var (mod, _) = _state.ApplyMatchdayReadyTop18(alsoFreeze: false);
            _state.NotifyToast(Loc.T(
                $"Healed & peaked morale/sharpness for top {mod} matchday players (100% Fit · Morale 20).",
                $"Đã hồi 100% thể lực, cảm giác bóng & tinh thần cho Top {mod} cầu thủ ra sân."));
        };

        var syncTacticsBtn = new Button { Content = Loc.T("Analyze in Tactics & Data Hub ->", "Sang Đánh giá chiến thuật ->"), Height = 30 };
        syncTacticsBtn.Click += (_, _) => _navigateToTactics();

        var filterGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 8,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children = { new TextBlock { Text = Loc.T("Max Age", "Tuổi tối đa"), FontSize = 11.5, Foreground = OriginTheme.TextMuted }, _maxAgeBox },
                },
                SetColSimple(new StackPanel
                {
                    Spacing = 4,
                    Children = { new TextBlock { Text = Loc.T("Min CA", "CA tối thiểu"), FontSize = 11.5, Foreground = OriginTheme.TextMuted }, _minCaBox },
                }, 1),
            },
        };

        var leftConfig = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                _leftClubBriefHost,
                new TextBlock { Text = Loc.T("TACTICAL SETUP", "CẤU HÌNH CHIẾN THUẬT"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentCyan },
                new TextBlock { Text = Loc.T("Formation", "Sơ đồ chiến thuật"), FontSize = 11.5, Foreground = OriginTheme.TextMuted },
                _formationCombo,
                new TextBlock { Text = Loc.T("FM27 Preset", "Phong cách FM27"), FontSize = 11.5, Foreground = OriginTheme.TextMuted },
                _presetCombo,
                new TextBlock { Text = Loc.T("Target Club", "CLB mục tiêu"), FontSize = 11.5, Foreground = OriginTheme.TextMuted },
                _clubCombo,
                _optRoleCheck,
                OriginTheme.SectionDivider(),
                new TextBlock { Text = Loc.T("CANDIDATE FILTERS & TOOLS", "BỘ LỌC & CÔNG CỤ"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentEmerald, Margin = new Thickness(0, 2, 0, 0) },
                _poolMyClubCheck,
                filterGrid,
                _clearPinsBtn,
                _pinCountHint,
                loadFmfBtn,
                _fmfStatus,
            },
        };

        _poolMyClubCheck.IsChecked = _poolOnlyClub;
        _candidatesList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<CandidateRankItem>((item, _) =>
        {
            if (item is null) return new TextBlock();
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("30,*,46,42,34,28"), ColumnSpacing = 5 };
            row.Children.Add(new PlayerPortraitControl(item.Player, OriginTheme.ScoreBrush(item.Score), 28, showPositionBadge: false));
            var infoStack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = item.Player.DisplayName, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = $"{item.Player.ClubName} · {item.Player.PrimaryPositionCode()} · {item.Player.AgeAt(_state.World.GameDate)}{(Loc.IsVi ? "t" : "y")}", FontSize = 10.5, Foreground = OriginTheme.TextMuted, TextTrimming = TextTrimming.CharacterEllipsis },
                },
            };
            Grid.SetColumn(infoStack, 1);
            row.Children.Add(infoStack);

            var fitTxt = new TextBlock { Text = $"{item.Score:0.0}", FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.ScoreBrush(item.Score), VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(fitTxt, 2);
            row.Children.Add(fitTxt);

            var deltaTxt = new TextBlock { Text = $"{(item.DeltaVsStarter >= 0 ? "+" : "")}{item.DeltaVsStarter:0.0}", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = item.DeltaVsStarter >= 0 ? OriginTheme.AccentEmerald : OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right };
            Grid.SetColumn(deltaTxt, 3);
            row.Children.Add(deltaTxt);

            var caTxt = new TextBlock { Text = $"{item.Player.Ca}", FontSize = 11, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center };
            Grid.SetColumn(caTxt, 4);
            row.Children.Add(caTxt);

            var gr = OriginTheme.GradeBadge(item.Grade, 10.5);
            Grid.SetColumn(gr, 5);
            row.Children.Add(gr);
            return row;
        });

        _candidatesList.DoubleTapped += async (_, _) =>
        {
            if (_candidatesList.SelectedItem is CandidateRankItem item)
                await OpenCandidateReviewAsync(item.Player);
        };

        var compareBtn = new Button { Content = Loc.T("Review Selected Candidate…", "So sánh & Xếp ứng viên…"), Height = 30, Classes = { "accent" } };
        compareBtn.Click += async (_, _) =>
        {
            if (_candidatesList.SelectedItem is CandidateRankItem item)
                await OpenCandidateReviewAsync(item.Player);
        };

        _mainGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("240,Auto,*"),
            ColumnSpacing = OriginTheme.GridGutter,
        };

        _mainGrid.Children.Add(OriginTheme.Card(Loc.T("Squad Setup", "Thiết lập đội hình"), leftConfig));

        var quickFormStrip = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        _quickFormationBtns.Clear();
        foreach (string fname in new[] { "4-2-3-1", "4-3-3", "3-4-3", "4-4-2", "3-5-2" })
        {
            var fb = new Button { Content = fname, Classes = { "chip" }, Height = 26 };
            string capturedForm = fname;
            fb.Click += (_, _) =>
            {
                _state.SelectedFormationName = capturedForm;
                _state.CustomSlotRoles.Clear();
                _state.PinnedStarters.Clear();
                _state.ExitSimulateInXi(silent: true);
                _selectedSlotIndex = 10;
                _state.NotifyTacticsChanged();
            };
            _quickFormationBtns.Add((capturedForm, fb));
            quickFormStrip.Children.Add(fb);
        }

        var centerStack = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                quickFormStrip,
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { autoXiBtn, matchdayReadyBtn, syncTacticsBtn, _summaryHeader } },
                _lineTelemetryGrid,
                _pitch,
            },
        };
        var centerCard = OriginTheme.Card(Loc.T("Formation & Roles on Pitch", "Sơ đồ & Vai trò trên sân"), centerStack);
        Grid.SetColumn(centerCard, 1);
        _mainGrid.Children.Add(centerCard);

        var candHeader = new Border
        {
            Background = OriginTheme.RailBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1, 1, 1, 0),
            CornerRadius = new CornerRadius(6, 6, 0, 0),
            Padding = new Thickness(12, 5, 16, 5),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("30,*,46,42,34,28"),
                ColumnSpacing = 5,
                Children =
                {
                    new Border(),
                    SetColSimple(new TextBlock { Text = Loc.T("Candidate", "Ứng viên"), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 1),
                    SetColSimple(new TextBlock { Text = Loc.T("Fit", "Điểm"), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, TextAlignment = TextAlignment.Right }, 2),
                    SetColSimple(new TextBlock { Text = "+/-", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, TextAlignment = TextAlignment.Right }, 3),
                    SetColSimple(new TextBlock { Text = "CA", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, TextAlignment = TextAlignment.Center }, 4),
                    SetColSimple(new TextBlock { Text = Loc.T("Grd", "Hạng"), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, TextAlignment = TextAlignment.Center }, 5),
                },
            },
        };

        var slotHeroHead = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        slotHeroHead.Children.Add(_slotPortraitHost);
        slotHeroHead.Children.Add(SetColSimple(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 2,
            Children = { _slotRoleHeader, _slotSubHeader },
        }, 1));

        var rightStack = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                OriginTheme.Card(Loc.T("Selected Slot & Role (98 FM27 Roles)", "Vị trí đang chọn & Vai trò FM27"), new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        slotHeroHead,
                        new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { _slotRoleCombo } },
                        _slotTraitsPreview,
                    },
                }),
                OriginTheme.Card(Loc.T("Best Candidates (double-click to compare)", "Ứng viên phù hợp (nhấp đúp để so sánh)"), new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { _candidateSearch, compareBtn } },
                        new StackPanel { Spacing = 0, Children = { candHeader, _candidatesList } },
                    },
                }),
            },
        };
        Grid.SetColumn(rightStack, 2);
        _mainGrid.Children.Add(rightStack);

        _modePitchBtn = new Button { Content = Loc.T("Pitch & Candidates", "Sân & Ứng viên"), Height = 30, Classes = { "accent" } };
        _modeDepthBtn = new Button { Content = Loc.T("Squad Depth Matrix (11 Slots)", "Chiều sâu đội hình (11 vị trí)"), Height = 30 };
        void SwitchBuilderMode(int mode)
        {
            _builderMode = mode;
            _modePitchBtn.Classes.Clear();
            _modeDepthBtn.Classes.Clear();
            if (mode == 0) _modePitchBtn.Classes.Add("accent");
            else _modeDepthBtn.Classes.Add("accent");
            _mainGrid.IsVisible = mode == 0;
            _depthMatrixHost.IsVisible = mode == 1;
        }
        _modePitchBtn.Click += (_, _) => SwitchBuilderMode(0);
        _modeDepthBtn.Click += (_, _) => SwitchBuilderMode(1);

        var exitSimBtn = new Button { Content = Loc.T("Exit Simulation", "Thoát mô phỏng"), Height = 26, Classes = { "ghost" } };
        exitSimBtn.Click += (_, _) => _state.ExitSimulateInXi();
        _simBanner = new Border
        {
            IsVisible = false,
            Background = new SolidColorBrush(OriginTheme.AccentCyan.Color, 0.12),
            BorderBrush = new SolidColorBrush(OriginTheme.AccentCyan.Color, 0.45),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 7),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 10,
                Children =
                {
                    OriginTheme.Pill(Loc.T("WHAT-IF XI SIM", "MÔ PHỎNG XI"), OriginTheme.AccentCyan, 10.5),
                    SetColSimple(_simBannerText, 1),
                    SetColSimple(exitSimBtn, 2),
                },
            },
        };

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = OriginTheme.PageMargin,
                Spacing = OriginTheme.SectionSpacing,
                Children =
                {
                    OriginTheme.PageHeader(
                        Loc.T("Squad Builder · 98 FM27 Roles & Candidate Evaluation", "Xếp đội hình · 98 Vai trò FM27 & So sánh ứng viên"),
                        null,
                        new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _modePitchBtn, _modeDepthBtn } }),
                    _simBanner,
                    _mainGrid,
                    _depthMatrixHost,
                },
            },
        };
    }

    public void RefreshAll()
    {
        _suppress = true;
        try
        {
            var pickerClubs = _state.TopClubsForPicker();
            _formationCombo.SelectedItem = _state.SelectedFormationName;
            _presetCombo.SelectedItem = _state.SelectedPreset;
            _clubCombo.ItemsSource = pickerClubs;
            _clubCombo.SelectedItem = _state.TargetClub;
            _optRoleCheck.IsChecked = _state.OptimizeRolesPerSlot;

            var formation = FormationCatalog.FindOrDefault(_state.SelectedFormationName);
            var squad = _state.EffectiveSquadOf(_state.TargetClub);
            if (_state.SimulatedPlayer is { } simPl)
            {
                double d = _state.SimulatedDeltaOverall ?? 0;
                string vs = _state.SimulatedReplacedPlayer is { } rep ? rep.DisplayName : "—";
                _simBannerText.Text = Loc.T(
                    $"Simulating {simPl.DisplayName} in place of {vs} ({d:+0.0;-0.0;0.0} pts Overall)",
                    $"Đang thử lắp {simPl.DisplayName} thay {vs} ({d:+0.0;-0.0;0.0}đ tổng XI)");
                _simBanner.IsVisible = true;
            }
            else
            {
                _simBanner.IsVisible = false;
            }
            double avgCa = squad.Count > 0 ? squad.Average(p => p.Ca) : 0;
            if (_state.TargetClub is { } activeClub)
            {
                var clubBrief = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
                clubBrief.Children.Add(new ClubCrestControl(activeClub, 26));
                clubBrief.Children.Add(SetColSimple(new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = activeClub.Name, FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                        new TextBlock { Text = Loc.T($"{squad.Count} players · Avg CA {avgCa:0.0}", $"{squad.Count} cầu thủ · TB CA {avgCa:0.0}"), FontSize = 10.5, Foreground = OriginTheme.TextMuted },
                    },
                }, 1));
                _leftClubBriefHost.Content = new Border
                {
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(8, 6),
                    Child = clubBrief,
                };
            }
            else
            {
                _leftClubBriefHost.Content = null;
            }
            _pinCountHint.Text = Loc.T($"{_state.PinnedStarters.Count}/11 slot(s) pinned", $"Đã chốt {_state.PinnedStarters.Count}/11 vị trí");
            _currentSummary = TacticsEngine.EvaluateSquad(
                squad,
                formation,
                _state.SelectedPreset,
                _state.SelectedMentality,
                _state.OptimizeRolesPerSlot,
                _state.CustomSlotRoles,
                _state.PinnedStarters);

            _summaryHeader.Text = $"{Loc.T("XI", "Đội hình")}: {_currentSummary.OverallScore:0.0} ({_currentSummary.Grade}) · {formation.Name}";
            foreach (var (fname, fb) in _quickFormationBtns)
            {
                fb.Classes.Clear();
                fb.Classes.Add("chip");
                if (string.Equals(fname, formation.Name, StringComparison.OrdinalIgnoreCase))
                    fb.Classes.Add("chip-active");
            }

            _lineTelemetryGrid.Children.Clear();
            void AddMiniStat(int col, string lbl, double val)
            {
                var box = new Border
                {
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 4),
                    Child = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = lbl, FontSize = 10, Foreground = OriginTheme.TextMuted },
                            new TextBlock { Text = $"{val:0.0}", FontSize = 14, FontWeight = FontWeight.Bold, Foreground = OriginTheme.ScoreBrush(val) },
                        },
                    },
                };
                Grid.SetColumn(box, col);
                _lineTelemetryGrid.Children.Add(box);
            }
            AddMiniStat(0, Loc.T("Overall", "Tổng XI"), _currentSummary.OverallScore);
            AddMiniStat(1, Loc.T("Attack", "Tấn công"), _currentSummary.AttackScore);
            AddMiniStat(2, Loc.T("Midfield", "Tuyến giữa"), _currentSummary.MidfieldScore);
            AddMiniStat(3, Loc.T("Defence", "Phòng ngự"), _currentSummary.DefenceScore);

            _pitch.RenderAssignments(_currentSummary.Picks, _selectedSlotIndex, idx =>
            {
                _selectedSlotIndex = idx;
                RefreshAll();
            });

            if (_selectedSlotIndex < 0 || _selectedSlotIndex >= _currentSummary.Picks.Count)
                _selectedSlotIndex = 0;

            var activePick = _currentSummary.Picks[_selectedSlotIndex];
            var validRoles = RoleCatalog.ForSlot(activePick.Slot.Position);
            _slotRoleCombo.ItemsSource = validRoles;
            _slotRoleCombo.SelectedItem = validRoles.FirstOrDefault(r => r.UniqueKey == activePick.Role.UniqueKey) ?? validRoles.FirstOrDefault();

            _slotRoleHeader.Text = activePick.Starter is null
                ? $"{activePick.Slot.Label} · {activePick.Role.DisplayName(Loc.IsVi)}"
                : $"{activePick.Slot.Label}: {activePick.Starter.DisplayName} ({activePick.StarterScore:0.0} {activePick.Grade})";

            if (activePick.Starter is { } starter)
            {
                _slotPortraitHost.Content = new PlayerPortraitControl(starter, OriginTheme.ScoreBrush(activePick.StarterScore), 46, showPositionBadge: true);
                _slotSubHeader.Text = $"{starter.ClubName} · {starter.AgeAt(_state.World.GameDate)}{(Loc.IsVi ? "t" : "y")} · CA {starter.Ca} / PA {starter.Pa}";
            }
            else
            {
                _slotPortraitHost.Content = OriginTheme.Pill(activePick.Slot.Label, OriginTheme.AccentAmber, 12);
                _slotSubHeader.Text = Loc.T("Unassigned slot — select a candidate below.", "Chưa có cầu thủ — chọn ứng viên bên dưới.");
            }

            _slotTraitsPreview.Children.Clear();
            if (activePick.Starter is not null)
            {
                var audit = ShinryoOrigin.Analytics.Traits.TraitFitEngine.EvaluateForSlot(
                    activePick.Starter, activePick.Slot.Position, activePick.Role, _state.SelectedPreset, _state.SelectedMentality);
                foreach (var ev in audit.Evaluations.Take(5))
                {
                    var color = ev.Fit switch
                    {
                        ShinryoOrigin.Analytics.Traits.TraitFitLevel.Synergistic => OriginTheme.AccentEmerald,
                        ShinryoOrigin.Analytics.Traits.TraitFitLevel.Conflict => OriginTheme.AccentRed,
                        _ => OriginTheme.TextMuted,
                    };
                    _slotTraitsPreview.Children.Add(OriginTheme.Pill(Loc.IsVi ? ev.NameVi : ev.NameEn, color, 11));
                }
            }
            RebuildDepthMatrix(squad);
        }
        finally
        {
            _suppress = false;
        }
        RefreshCandidates();
    }

    void RebuildDepthMatrix(IReadOnlyList<PlayerEntity> squad)
    {
        if (_currentSummary is null) return;
        bool vi = Loc.IsVi;
        var rowsStack = new StackPanel { Spacing = 6 };
        rowsStack.Children.Add(new Border
        {
            Background = OriginTheme.RailBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 6),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("155,*,*,*,115"),
                ColumnSpacing = 10,
                Children =
                {
                    new TextBlock { Text = Loc.T("Slot & Role", "Vị trí & Vai trò"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted },
                    SetColSimple(new TextBlock { Text = Loc.T("Starter (1st Choice)", "Đá chính (Hạng 1)"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 1),
                    SetColSimple(new TextBlock { Text = Loc.T("2nd Choice (Backup)", "Dự bị (Hạng 2)"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 2),
                    SetColSimple(new TextBlock { Text = Loc.T("3rd / Youth Cover", "Phương án 3 / Trẻ"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 3),
                    SetColSimple(new TextBlock { Text = Loc.T("Depth", "Mức độ"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 4),
                },
            },
        });

        int strongCount = 0;
        int thinOrCrit = 0;
        int u21Cover = 0;
        var usedStarterIds = _currentSummary.Picks.Where(p => p.Starter is not null).Select(p => p.Starter!.Id).ToHashSet();

        Control PlayerSlotChip(PlayerEntity? p, double score, bool isStarter = false)
        {
            if (p is null || (!isStarter && score < 48))
                return OriginTheme.Pill(Loc.T("Missing cover", "Thiếu dự bị"), OriginTheme.AccentRed, 11);

            int age = p.AgeAt(_state.World.GameDate);
            var btn = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new PlayerPortraitControl(p, OriginTheme.ScoreBrush(score), 20, showPositionBadge: false),
                        new TextBlock
                        {
                            Text = $"{p.DisplayName} ({score:0.0} · {age}{(Loc.IsVi ? "t" : "y")})",
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                    },
                },
                Classes = { "chip" },
                Height = 28,
                Padding = new Thickness(6, 2, 10, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            if (score < 50) btn.BorderBrush = OriginTheme.AccentRed;
            PlayerEntity captured = p;
            btn.Click += (_, _) => _openPlayer(captured);
            return btn;
        }

        foreach (var pick in _currentSummary.Picks)
        {
            int minPos = pick.Slot.Position == PositionSlot.Goalkeeper ? 14 : 12;
            var alternatives = TacticsEngine.RankCandidatesForSlot(
                    squad.Where(p => !usedStarterIds.Contains(p.Id) && p.GetPos(pick.Slot.Position) >= minPos),
                    pick.Slot, pick.Role, pick.StarterScore, 2)
                .ToArray();

            var second = alternatives.ElementAtOrDefault(0);
            var third = alternatives.ElementAtOrDefault(1);
            if (second is not null && second.Player.AgeAt(_state.World.GameDate) <= 21) u21Cover++;
            if (third is not null && third.Player.AgeAt(_state.World.GameDate) <= 21) u21Cover++;

            bool isStrong = pick.Starter is not null && second is { Score: >= 62 };
            bool isCritical = pick.Starter is null || second is null || second.Score < 52;
            if (isStrong) strongCount++; else thinOrCrit++;

            IBrush sevBrush = isStrong ? OriginTheme.AccentEmerald : isCritical ? OriginTheme.AccentRed : OriginTheme.AccentAmber;
            string sevText = isStrong ? Loc.T("Strong", "Đủ dày") : isCritical ? Loc.T("Critical", "Báo động") : Loc.T("Thin", "Hơi mỏng");

            rowsStack.Children.Add(new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("155,*,*,*,115"),
                    ColumnSpacing = 10,
                    Children =
                    {
                        new TextBlock { Text = $"{pick.Slot.Label} · {pick.Role.ShortLabel}", FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, VerticalAlignment = VerticalAlignment.Center },
                        SetColSimple(PlayerSlotChip(pick.Starter, pick.StarterScore, isStarter: true), 1),
                        SetColSimple(PlayerSlotChip(second?.Player, second?.Score ?? 0), 2),
                        SetColSimple(PlayerSlotChip(third?.Player, third?.Score ?? 0), 3),
                        SetColSimple(OriginTheme.Pill(sevText, sevBrush, 11), 4),
                    },
                },
            });
        }

        var starters = _currentSummary.Picks.Where(p => p.Starter is not null).ToArray();
        double avgXiAge = starters.Length > 0 ? starters.Average(p => p.Starter!.AgeAt(_state.World.GameDate)) : 0.0;
        var kpiRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        kpiRow.Children.Add(OriginTheme.KpiTile(Loc.T("Well-Covered Slots", "Vị trí đủ dày"), $"{strongCount}/11", OriginTheme.AccentEmerald));
        kpiRow.Children.Add(SetColSimple(OriginTheme.KpiTile(Loc.T("Thin / Critical", "Mỏng / Thiếu"), $"{thinOrCrit}/11", thinOrCrit > 3 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan), 1));
        kpiRow.Children.Add(SetColSimple(OriginTheme.KpiTile(Loc.T("Avg XI Age", "Tuổi TB XI"), starters.Length > 0 ? $"{avgXiAge:0.0}" : "—", OriginTheme.AccentCyan), 2));
        kpiRow.Children.Add(SetColSimple(OriginTheme.KpiTile(Loc.T("U21 Cover Slots", "Dự bị trẻ U21"), u21Cover.ToString(), OriginTheme.AccentViolet), 3));

        _depthMatrixHost.Content = OriginTheme.Card(
            Loc.T("11-Slot Squad Depth & Succession Matrix", "Ma trận chiều sâu & kế cận 11 vị trí"),
            new StackPanel { Spacing = 10, Children = { kpiRow, rowsStack } });
    }

    void RefreshCandidates()
    {
        if (_currentSummary is null || _selectedSlotIndex >= _currentSummary.Picks.Count) return;
        var activePick = _currentSummary.Picks[_selectedSlotIndex];
        IEnumerable<PlayerEntity> pool = _poolOnlyClub ? _state.SquadOf(_state.TargetClub) : _state.World.Players;
        if (!string.IsNullOrWhiteSpace(_searchNeedle))
        {
            pool = pool.Where(p =>
                p.DisplayName.Contains(_searchNeedle, StringComparison.OrdinalIgnoreCase)
                || p.ClubName.Contains(_searchNeedle, StringComparison.OrdinalIgnoreCase));
        }
        int maxAge = (int)(_maxAgeBox.Value ?? 45m);
        int minCa = (int)(_minCaBox.Value ?? 0m);
        if (maxAge < 45)
            pool = pool.Where(p => p.AgeAt(_state.World.GameDate) <= maxAge);
        if (minCa > 0)
            pool = pool.Where(p => p.Ca >= minCa);
        _candidatesList.ItemsSource = TacticsEngine.RankCandidatesForSlot(pool, activePick.Slot, activePick.Role, activePick.StarterScore, 100);
    }

    async Task OpenCandidateReviewAsync(PlayerEntity candidate)
    {
        var activePick = _currentSummary.Picks[_selectedSlotIndex];
        var report = TacticsEngine.BuildCandidateComparison(
            activePick.Slot, activePick.Role, _state.SelectedPreset, activePick.Starter, candidate, Loc.IsVi);
        var dlg = new CandidateReviewDialog(report, _state.World.GameDate, _openPlayer);
        if (TopLevel.GetTopLevel(this) is Window owner)
            await dlg.ShowDialog(owner);
        if (dlg.Accepted)
        {
            foreach (var dupSlot in _state.PinnedStarters.Where(kv => kv.Value.Id == candidate.Id).Select(kv => kv.Key).ToArray())
                _state.PinnedStarters.Remove(dupSlot);
            _state.PinnedStarters[_selectedSlotIndex] = candidate;
            _state.NotifyTacticsChanged();
        }
    }

    async Task LoadFmfAsync()
    {
        try
        {
            var top = TopLevel.GetTopLevel(this);
            if (top?.StorageProvider is null) return;
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("FM Tactic") { Patterns = ["*.fmf"] }],
            });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            var probe = FormationCatalog.ProbeFmf(files[0].Name, ms.ToArray());
            if (probe.Preset is not null) _state.SelectedPreset = probe.Preset.Value;
            if (probe.FormationName is not null) _state.SetFormation(probe.FormationName);
            _fmfStatus.Text = $"{probe.FileName} -> {probe.FormationName ?? _state.SelectedFormationName} · {TacticalPresets.NameOf(_state.SelectedPreset, Loc.IsVi)}";
            _state.NotifyTacticsChanged();
        }
        catch (Exception ex)
        {
            _state.NotifyToast(Loc.T($"Could not read tactic file: {ex.Message}", $"Không đọc được file tactic: {ex.Message}"), isWarning: true);
        }
    }

    static Control SetColSimple(Control c, int col) { Grid.SetColumn(c, col); return c; }
}
