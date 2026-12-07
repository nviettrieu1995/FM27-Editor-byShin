using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ShinryoOrigin.Analytics.DataHub;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Tactics Rating + FM27 Deep Tactical Dossier + FM27 Data Hub League Visuals + Offline Tactic Vault.
/// </summary>
public sealed class TacticsRatingView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity>? _openPlayer;
    readonly Action<PositionSlot, RoleDefinition?, bool>? _findInScouting;
    readonly ComboBox _myClubBox = new() { MinWidth = 104, MaxWidth = 132, Height = 28 };
    readonly ComboBox _myFormationBox = new() { MinWidth = 74, Height = 28 };
    readonly ComboBox _myPresetBox = new() { MinWidth = 106, MaxWidth = 128, Height = 28 };
    readonly ComboBox _myMentalityBox = new() { MinWidth = 136, MaxWidth = 166, Height = 28 };
    readonly CheckBox _optRoleCheck = new() { VerticalAlignment = VerticalAlignment.Center };

    readonly ComboBox _oppClubBox = new() { MinWidth = 104, MaxWidth = 132, Height = 28 };
    readonly ComboBox _oppFormationBox = new() { MinWidth = 74, Height = 28 };
    readonly ComboBox _oppPresetBox = new() { MinWidth = 106, MaxWidth = 128, Height = 28 };
    readonly ContentControl _myCrestHost = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly ContentControl _oppCrestHost = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly Border _oppPill = OriginTheme.Pill("", OriginTheme.AccentAmber, 10);

    readonly TabControl _tabs = new();
    readonly Border _setupBar = new();
    readonly StackPanel _optionsStrip = new() { Orientation = Orientation.Horizontal, Spacing = 10, IsVisible = false };
    readonly Button _toggleSetupBtn = new() { Height = 30, Classes = { "ghost" } };
    readonly Button _vaultToggleBtn = new() { Height = 28, Classes = { "ghost" } };
    readonly Button _exportDossierBtn = new() { Height = 30 };
    readonly Border _vaultHost = new() { IsVisible = false };
    readonly TextBlock _simBannerText = new() { FontSize = 12.5, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    Border _simBanner = null!;

    ClubEntity? _lastClub;
    TacticalReviewSummary? _lastSum;
    DeepTacticsAnalysisReport? _lastDeep;
    DataHubLeagueReport? _lastHub;
    int _deepSubMode = 0; // 0 = FM27 Tactical & Instructions, 1 = Data Hub · League Visuals
    bool _suppress;
    Action? _ensureImpBuilt;
    IDisposable? _locSub;

    public TacticsRatingView(
        WorkspaceState state,
        Action<PlayerEntity>? openPlayer = null,
        Action<PositionSlot, RoleDefinition?, bool>? findInScouting = null)
    {
        _state = state;
        _openPlayer = openPlayer;
        _findInScouting = findInScouting;
        BuildChrome();
        _tabs.SelectionChanged += (_, e) =>
        {
            if (!_suppress && ReferenceEquals(e.Source, _tabs) && _tabs.SelectedIndex == 2)
                _ensureImpBuilt?.Invoke();
        };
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

    void BuildChrome()
    {
        _myClubBox.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ClubEntity>((c, _) => new TextBlock { Text = c?.Name ?? "" });
        _oppClubBox.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ClubEntity>((c, _) => new TextBlock { Text = c?.Name ?? "" });

        _myFormationBox.ItemsSource = FormationCatalog.All.Select(f => f.Name).ToArray();
        _oppFormationBox.ItemsSource = FormationCatalog.All.Select(f => f.Name).ToArray();

        var presetItems = TacticalPresets.OfficialTen.Select(p => p.Kind).Append(TacticalPresetKind.Balanced).ToArray();
        _myPresetBox.ItemsSource = presetItems;
        _oppPresetBox.ItemsSource = presetItems;
        var presetTpl = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock { Text = v is TacticalPresetKind k ? TacticalPresets.NameOf(k, Loc.IsVi) : "" });
        _myPresetBox.ItemTemplate = presetTpl;
        _oppPresetBox.ItemTemplate = presetTpl;

        _myMentalityBox.ItemsSource = TacticalPresets.AllMentalities;
        _myMentalityBox.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock { Text = v is TeamMentality m ? TacticalPresets.MentalityName(m, Loc.IsVi) : "" });

        _locSub?.Dispose();
        _locSub = Loc.Bind(() =>
        {
            _optRoleCheck.Content = Loc.T("Optimize role per slot", "Tối ưu vai trò từng vị trí");
            _toggleSetupBtn.Content = _optionsStrip.IsVisible ? Loc.T("Hide options", "Ẩn tùy chọn") : Loc.T("Setup", "Thiết lập");
            _vaultToggleBtn.Content = Loc.T("Offline Tactic Vault", "Thư viện chiến thuật nội bộ");
            _exportDossierBtn.Content = Loc.T("Export Dossier (.md)", "Xuất báo cáo (.md)");
            UpdateOpponentPillText();
        });

        _myClubBox.SelectionChanged += (_, _) => { if (!_suppress && _myClubBox.SelectedItem is ClubEntity c) _state.SetTargetClub(c.Id); };
        _myFormationBox.SelectionChanged += (_, _) => { if (!_suppress && _myFormationBox.SelectedItem is string f) _state.SetFormation(f); };
        _myPresetBox.SelectionChanged += (_, _) => { if (!_suppress && _myPresetBox.SelectedItem is TacticalPresetKind k) { _state.SelectedPreset = k; _state.NotifyTacticsChanged(); } };
        _myMentalityBox.SelectionChanged += (_, _) => { if (!_suppress && _myMentalityBox.SelectedItem is TeamMentality m) { _state.SelectedMentality = m; _state.NotifyTacticsChanged(); } };
        _optRoleCheck.IsCheckedChanged += (_, _) => { if (!_suppress) { _state.OptimizeRolesPerSlot = _optRoleCheck.IsChecked == true; _state.NotifyTacticsChanged(); } };

        _oppClubBox.SelectionChanged += (_, _) => { if (!_suppress && _oppClubBox.SelectedItem is ClubEntity c) { _state.OpponentClubId = c.Id; UpdateOpponentPillText(); RefreshAll(); } };
        _oppFormationBox.SelectionChanged += (_, _) => { if (!_suppress) RefreshAll(); };
        _oppPresetBox.SelectionChanged += (_, _) => { if (!_suppress) RefreshAll(); };

        var loadFmfBtn = new Button { Content = Loc.T("Load .fmf…", "Nạp .fmf…"), Height = 28, Classes = { "ghost" } };
        loadFmfBtn.Click += async (_, _) => await LoadFmfAsync();

        var myStrip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                _myCrestHost,
                OriginTheme.Pill(Loc.T("YOUR XI", "ĐỘI BẠN"), OriginTheme.AccentCyan, 10),
                _myClubBox, _myFormationBox, _myPresetBox, _myMentalityBox,
            },
        };
        var oppStrip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children =
            {
                _oppCrestHost,
                _oppPill,
                _oppClubBox, _oppFormationBox, _oppPresetBox,
            },
        };

        var matchupRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 12, MinHeight = 36 };
        matchupRow.Children.Add(myStrip);
        var vsTxt = OriginTheme.Pill("VS", OriginTheme.TextSecondary, 10.5);
        vsTxt.Margin = new Thickness(4, 0);
        Grid.SetColumn(vsTxt, 1);
        matchupRow.Children.Add(vsTxt);
        Grid.SetColumn(oppStrip, 2);
        matchupRow.Children.Add(oppStrip);

        _optionsStrip.Children.Add(_optRoleCheck);
        _optionsStrip.Children.Add(loadFmfBtn);
        _optionsStrip.Children.Add(_vaultToggleBtn);
        _optionsStrip.Margin = new Thickness(0, 6, 0, 0);

        _setupBar.Background = OriginTheme.CardBg;
        _setupBar.BorderBrush = OriginTheme.BorderSubtle;
        _setupBar.BorderThickness = new Thickness(1);
        _setupBar.CornerRadius = new CornerRadius(10);
        _setupBar.Padding = new Thickness(14, 7);
        _setupBar.BoxShadow = OriginTheme.CardShadow();
        _setupBar.Child = new StackPanel
        {
            Spacing = 2,
            Children = { matchupRow, _optionsStrip },
        };

        _toggleSetupBtn.Click += (_, _) =>
        {
            _optionsStrip.IsVisible = !_optionsStrip.IsVisible;
            _toggleSetupBtn.Content = _optionsStrip.IsVisible ? Loc.T("Hide options", "Ẩn tùy chọn") : Loc.T("Setup", "Thiết lập");
        };

        _vaultToggleBtn.Click += (_, _) =>
        {
            _vaultHost.IsVisible = !_vaultHost.IsVisible;
            if (_vaultHost.IsVisible) BuildVaultPanel();
        };

        _exportDossierBtn.Click += async (_, _) => await ExportDossierAsync();

        var headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children = { _toggleSetupBtn, _exportDossierBtn },
        };

        var header = OriginTheme.PageHeader(
            Loc.T("Tactics Rating & FM27 Data Hub", "Đánh giá chiến thuật & Data Hub FM27"),
            Loc.T("10 FM27 presets · 7 mentalities · 98 roles · 4-phase & 23 instructions · Data Hub visuals", "Đủ 10 lối đá FM27 · 7 tâm lý · 98 vai trò · Phân tích 4 giai đoạn & 23 chỉ đạo · Data Hub"),
            headerActions);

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
                    SetCol(_simBannerText, 1),
                    SetCol(exitSimBtn, 2),
                },
            },
        };

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = OriginTheme.PageMargin,
                Spacing = 14,
                Children = { header, _setupBar, _simBanner, _vaultHost, _tabs },
            },
        };
    }

    void UpdateOpponentPillText()
    {
        if (_oppPill.Child is not TextBlock tb) return;
        bool isNextMatch = _state.World.NextOpponentClubId is { } nextId && _state.OpponentClubId == nextId;
        tb.Text = isNextMatch
            ? (_state.World.NextMatchIsHome == true
                ? Loc.T("NEXT MATCH (H)", "TRẬN TỚI (SÂN NHÀ)")
                : Loc.T("NEXT MATCH (A)", "TRẬN TỚI (SÂN KHÁCH)"))
            : Loc.T("OPP", "ĐỐI THỦ");
    }

    public void RefreshAll()
    {
        bool vi = Loc.IsVi;
        var pickerClubs = _state.TopClubsForPicker();
        _suppress = true;
        try
        {
            _myClubBox.ItemsSource = pickerClubs;
            _myClubBox.SelectedItem = _state.TargetClub;
            _myFormationBox.SelectedItem = _state.SelectedFormationName;
            _myPresetBox.SelectedItem = _state.SelectedPreset;
            _myMentalityBox.SelectedItem = _state.SelectedMentality;
            _optRoleCheck.IsChecked = _state.OptimizeRolesPerSlot;

            _oppClubBox.ItemsSource = pickerClubs;
            _oppClubBox.SelectedItem = _state.OpponentClub;
            if (_oppFormationBox.SelectedItem is null) _oppFormationBox.SelectedItem = "4-2-3-1";
            if (_oppPresetBox.SelectedItem is null) _oppPresetBox.SelectedItem = TacticalPresetKind.Gegenpress;
        }
        finally
        {
            _suppress = false;
        }
        UpdateOpponentPillText();

        var myClub = _state.TargetClub;
        if (myClub is null)
        {
            _tabs.Items.Clear();
            _tabs.Items.Add(new TabItem
            {
                Header = Loc.T("Overview", "Tổng quan"),
                Content = OriginTheme.Card(Loc.T("No Club Selected", "Chưa có CLB"), new TextBlock
                {
                    Text = Loc.T("Load an active FM27 save or select a club to inspect tactics and squad depth.", "Hãy load sẵn file save FM27 hoặc chọn CLB để phân tích chiến thuật."),
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(12),
                }),
            });
            _tabs.SelectedIndex = 0;
            _myCrestHost.Content = null;
            _oppCrestHost.Content = null;
            return;
        }
        var oppClub = _oppClubBox.SelectedItem as ClubEntity ?? _state.OpponentClub;
        _myCrestHost.Content = new ClubCrestControl(myClub, 24);
        _oppCrestHost.Content = oppClub is not null ? new ClubCrestControl(oppClub, 24) : new ClubCrestControl(0, Loc.T("Benchmark", "Chuẩn giải"), "AVG", 24);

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

        var myForm = FormationCatalog.FindOrDefault(_state.SelectedFormationName);
        var oppForm = FormationCatalog.FindOrDefault(_oppFormationBox.SelectedItem as string);
        var oppPreset = _oppPresetBox.SelectedItem is TacticalPresetKind op ? op : TacticalPresetKind.Gegenpress;

        var mySum = TacticsEngine.EvaluateSquad(
            _state.EffectiveSquadOf(myClub), myForm, _state.SelectedPreset, _state.SelectedMentality,
            _state.OptimizeRolesPerSlot, _state.CustomSlotRoles, _state.PinnedStarters);

        var oppSum = oppClub is null ? mySum : TacticsEngine.EvaluateSquad(_state.SquadOf(oppClub), oppForm, oppPreset);
        var deep = TacticsEngine.AnalyzeDeep(mySum);
        var dataHub = LeagueDataHubEngine.AnalyzeLeague(
            _state.World,
            myClub,
            oppClub,
            myForm,
            _state.SelectedPreset,
            _state.SelectedMentality,
            _state.EffectiveSquadOf(myClub),
            _state.PinnedStarters,
            _state.CustomSlotRoles,
            _state.OptimizeRolesPerSlot);
        _lastClub = myClub;
        _lastSum = mySum;
        _lastDeep = deep;
        _lastHub = dataHub;

        int prevIdx = _tabs.SelectedIndex;
        var impHost = new ContentControl();
        bool impBuilt = false;
        _ensureImpBuilt = () =>
        {
            if (impBuilt) return;
            impBuilt = true;
            impHost.Content = BuildImprovementsTab(mySum, deep, vi);
        };

        _suppress = true;
        try
        {
            _tabs.Items.Clear();
            _tabs.Items.Add(new TabItem { Header = Loc.T("Overview", "Tổng quan"), Content = BuildOverviewTab(myClub, oppClub, mySum, oppSum, dataHub, vi) });
            _tabs.Items.Add(new TabItem { Header = Loc.T("Head to Head", "Đối đầu"), Content = BuildHeadToHeadTab(myClub, oppClub, mySum, oppSum, vi) });
            _tabs.Items.Add(new TabItem { Header = Loc.T("Improvements", "Gợi ý cải thiện"), Content = impHost });
            _tabs.Items.Add(new TabItem { Header = Loc.T("Full XI & Bench", "Đội hình chi tiết"), Content = BuildDetailXiTab(mySum, vi) });
            _tabs.Items.Add(new TabItem { Header = Loc.T("FM27 Deep Analysis & Data Hub", "Phân tích sâu FM27 & Data Hub"), Content = BuildDeepAndDataHubTab(myClub, mySum, deep, dataHub, vi) });
            int targetIdx = prevIdx >= 0 && prevIdx < 5 ? prevIdx : 0;
            _tabs.SelectedIndex = targetIdx;
            if (targetIdx == 2)
                _ensureImpBuilt();
        }
        finally
        {
            _suppress = false;
        }
    }

    Control BuildOverviewTab(ClubEntity myClub, ClubEntity? oppClub, TacticalReviewSummary mySum, TacticalReviewSummary oppSum, DataHubLeagueReport hub, bool vi)
    {
        // Zone A1: Unified Tactical Hero Card (Club crest + Giant overall + 3-line summary)
        var heroIdentity = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        heroIdentity.Children.Add(new ClubCrestControl(myClub, 46));
        heroIdentity.Children.Add(SetCol(new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = myClub.Name, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock
                {
                    Text = myClub.IsUserControlled && !string.IsNullOrWhiteSpace(_state.World.UserActiveTacticName)
                        ? $"{mySum.FormationName} · {TacticalPresets.NameOf(mySum.Preset, vi)} · {_state.World.UserActiveTacticName}"
                        : $"{mySum.FormationName} · {TacticalPresets.NameOf(mySum.Preset, vi)}",
                    FontSize = 12.5,
                    Foreground = OriginTheme.TextMuted,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
                new TextBlock
                {
                    Text = oppClub is null ? $"{TacticalPresets.MentalityName(mySum.Mentality, vi)}" : $"{myClub.ShortName} {mySum.OverallScore:0.0} — {oppSum.OverallScore:0.0} {oppClub.ShortName}",
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.AccentCyan,
                },
            },
        }, 1));
        heroIdentity.Children.Add(SetCol(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = $"{mySum.OverallScore:0.0}", FontSize = 34, FontWeight = FontWeight.Black, Foreground = OriginTheme.ScoreBrush(mySum.OverallScore), VerticalAlignment = VerticalAlignment.Center },
                OriginTheme.GradeBadge(mySum.Grade, 15),
            },
        }, 2));

        var lineFooter = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        Control MiniLineStat(string lbl, double val) => new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(10, 6),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new TextBlock { Text = lbl, FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                    SetCol(new TextBlock { Text = $"{val:0.0}", FontSize = 14, FontWeight = FontWeight.Bold, Foreground = OriginTheme.ScoreBrush(val), VerticalAlignment = VerticalAlignment.Center }, 1),
                },
            },
        };
        lineFooter.Children.Add(MiniLineStat(Loc.T("Attack", "Tấn công"), mySum.AttackScore));
        lineFooter.Children.Add(SetCol(MiniLineStat(Loc.T("Midfield", "Tuyến giữa"), mySum.MidfieldScore), 1));
        lineFooter.Children.Add(SetCol(MiniLineStat(Loc.T("Defence", "Phòng ngự"), mySum.DefenceScore), 2));

        var heroCard = OriginTheme.HeroCard(
            Loc.T("Overall Tactical Rating", "Tổng quan chiến thuật"),
            new StackPanel { Spacing = 8, Children = { heroIdentity, OriginTheme.SectionDivider(), lineFooter } },
            OriginTheme.AccentCyan);

        // Zone A: True-proportion interactive vertical pitch (left fixed ~456x510, never stretched wide)
        var pitch = new TacticalPitchControl(510, 456);
        pitch.RenderAssignments(mySum.Picks, -1, idx =>
        {
            if (idx >= 0 && idx < mySum.Picks.Count && mySum.Picks[idx].Starter is { } st)
                _openPlayer?.Invoke(st);
        }, true);
        var pitchCard = OriginTheme.Card($"{Loc.T("Formation & Roles", "Đội hình & Vai trò")} ({mySum.FormationName})", pitch);

        // Zone B1: Calm 6-Metric Matchup Duel Card
        var cmpStack = new StackPanel { Spacing = 12 };
        void AddCmpRow(string label, double lVal, double rVal)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("135,50,*,50"), ColumnSpacing = 10, MinHeight = 28 };
            g.Children.Add(new TextBlock { Text = label, FontSize = 13, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center });
            var lv = new TextBlock { Text = $"{lVal:0.0}", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(lv, 1); g.Children.Add(lv);
            var bar = new DuelBar(lVal, rVal, 15);
            Grid.SetColumn(bar, 2); g.Children.Add(bar);
            var rv = new TextBlock { Text = $"{rVal:0.0}", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentAmber, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(rv, 3); g.Children.Add(rv);
            cmpStack.Children.Add(g);
        }
        double xiAvgMy = (mySum.XiTechnicalAvg + mySum.XiMentalAvg + mySum.XiPhysicalAvg) / 3.0;
        double xiAvgOpp = (oppSum.XiTechnicalAvg + oppSum.XiMentalAvg + oppSum.XiPhysicalAvg) / 3.0;
        AddCmpRow(Loc.T("Attack", "Tấn công"), mySum.AttackScore, oppSum.AttackScore);
        AddCmpRow(Loc.T("Midfield", "Tuyến giữa"), mySum.MidfieldScore, oppSum.MidfieldScore);
        AddCmpRow(Loc.T("Defence", "Phòng ngự"), mySum.DefenceScore, oppSum.DefenceScore);
        AddCmpRow(Loc.T("Style Fit", "Hợp lối đá"), mySum.StyleFitScore, oppSum.StyleFitScore);
        AddCmpRow(Loc.T("Bench Depth", "Chiều sâu"), mySum.BenchDepthScore, oppSum.BenchDepthScore);
        AddCmpRow(Loc.T("XI Avg (1–20)", "TB Đội hình (1–20)"), xiAvgMy, xiAvgOpp);

        var cmpCard = OriginTheme.Card($"{myClub.Name} vs {oppClub?.Name ?? Loc.T("Benchmark", "Chuẩn giải")}", cmpStack);

        // Zone B2: Max 4 crisp Key Takeaways
        var takeaways = new StackPanel { Spacing = 10 };
        foreach (var note in (vi ? mySum.KeyTakeawaysVi : mySum.KeyTakeawaysEn).Take(4))
        {
            bool isRisk = note.Contains("Weakest", StringComparison.OrdinalIgnoreCase)
                       || note.Contains("reinforce", StringComparison.OrdinalIgnoreCase)
                       || note.Contains("Lowest-rated", StringComparison.OrdinalIgnoreCase)
                       || note.Contains("yếu", StringComparison.OrdinalIgnoreCase)
                       || note.Contains("cần gia cố", StringComparison.OrdinalIgnoreCase)
                       || note.Contains("thấp", StringComparison.OrdinalIgnoreCase);
            bool isStrength = !isRisk && (note.Contains("Strongest", StringComparison.OrdinalIgnoreCase)
                                       || note.Contains("mạnh nhất", StringComparison.OrdinalIgnoreCase)
                                       || note.Contains("Hợp", StringComparison.OrdinalIgnoreCase)
                                       || note.Contains("fit", StringComparison.OrdinalIgnoreCase));
            IBrush color = isRisk ? OriginTheme.AccentAmber : (isStrength ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan);
            string glyph = isRisk ? "▲" : "✓";
            takeaways.Children.Add(new TextBlock { Text = $"{glyph} {note}", FontSize = 13, Foreground = color, TextWrapping = TextWrapping.Wrap });
        }
        var takeawayCard = OriginTheme.Card(Loc.T("Key Takeaways", "Nhận định chính"), takeaways);

        var rightZone = new StackPanel { Spacing = OriginTheme.SectionSpacing, Children = { heroCard, cmpCard, takeawayCard } };

        var aboveFold = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = OriginTheme.GridGutter,
            Margin = new Thickness(0, 8, 0, 0),
        };
        aboveFold.Children.Add(pitchCard);
        Grid.SetColumn(rightZone, 1);
        aboveFold.Children.Add(rightZone);

        // Below the Fold: Left = Role Suitability Ranking with portraits; Right = Unified Radar + League Benchmark
        var roleFitStack = new StackPanel { Spacing = 4 };
        foreach (var pick in mySum.Picks.OrderByDescending(x => x.StarterScore))
        {
            string lbl = pick.Starter is null ? pick.Role.ShortLabel : $"{pick.Starter.LastName} · {pick.Role.ShortLabel}";
            var metricRow = MetricBar.Row(lbl, pick.StarterScore, $"{pick.StarterScore:0}", 100, labelWidth: 165);
            Control innerRow = pick.Starter is { } starterP
                ? new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new PlayerPortraitControl(starterP, OriginTheme.ScoreBrush(pick.StarterScore), 22, showPositionBadge: false),
                        SetCol(metricRow, 1),
                    },
                }
                : metricRow;

            if (pick.Starter is { } st && _openPlayer is not null)
            {
                var fitBtn = new Button
                {
                    Content = innerRow,
                    Classes = { "nav-btn" },
                    Padding = new Thickness(6, 4),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                };
                PlayerEntity targetSt = st;
                fitBtn.Click += (_, _) => _openPlayer(targetSt);
                roleFitStack.Children.Add(fitBtn);
            }
            else
            {
                roleFitStack.Children.Add(innerRow);
            }
        }
        var fitCard = OriginTheme.Card(Loc.T("Role Suitability (High to Low)", "Độ hợp vai trò (cao xuống thấp)"), roleFitStack);

        var radar5 = new HexRadarChart
        {
            Axes = [Loc.T("Attack", "Tấn công"), Loc.T("Midfield", "Tuyến giữa"), Loc.T("Depth", "Chiều sâu"), Loc.T("Style", "Hợp lối đá"), Loc.T("Defence", "Phòng ngự")],
            PrimaryValues = [mySum.AttackScore, mySum.MidfieldScore, mySum.BenchDepthScore, mySum.StyleFitScore, mySum.DefenceScore],
            SecondaryValues = oppClub is null ? null : [oppSum.AttackScore, oppSum.MidfieldScore, oppSum.BenchDepthScore, oppSum.StyleFitScore, oppSum.DefenceScore],
            PrimaryLegend = myClub.ShortName,
            SecondaryLegend = oppClub?.ShortName,
            MaxScale = 100,
            PrimaryColor = Color.Parse("#38BDF8"),
            SecondaryColor = Color.Parse("#F59E0B"),
            MinHeight = 205,
        };

        var leagueRankStack = new StackPanel { Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        int myRankIdx = hub.ScatterClubs.ToList().FindIndex(c => c.ClubId == myClub.Id);
        string rankText = myRankIdx >= 0 ? $"{myRankIdx + 1}/{hub.ClubCount}" : "—";
        leagueRankStack.Children.Add(new TextBlock { Text = $"{hub.LeagueName} · {hub.ClubCount} {Loc.T("clubs", "CLB")}", FontSize = 12.5, Foreground = OriginTheme.TextMuted });
        leagueRankStack.Children.Add(MetricBar.Row(Loc.T("Overall Rank", "Hạng tổng thể"), mySum.OverallScore, rankText, 100, OriginTheme.AccentEmerald, 145));
        leagueRankStack.Children.Add(MetricBar.Row(Loc.T("Attack vs Avg", "Tấn công vs TB"), mySum.AttackScore, $"{mySum.AttackScore:0.0} / {hub.AvgAttackScore:0.0}", 100, OriginTheme.AccentCyan, 145));
        leagueRankStack.Children.Add(MetricBar.Row(Loc.T("Defence vs Avg", "Phòng ngự vs TB"), mySum.DefenceScore, $"{mySum.DefenceScore:0.0} / {hub.AvgDefenceScore:0.0}", 100, OriginTheme.AccentEmerald, 145));
        leagueRankStack.Children.Add(MetricBar.Row(Loc.T("Style Cohesion", "Độ hợp lối đá"), mySum.StyleFitScore, $"{mySum.StyleFitScore:0.0}", 100, OriginTheme.AccentViolet, 145));

        var podiumWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        var top3Clubs = hub.ScatterClubs.OrderByDescending(c => c.OverallScore).Take(3).ToArray();
        for (int rankIdx = 0; rankIdx < top3Clubs.Length; rankIdx++)
        {
            var c = top3Clubs[rankIdx];
            IBrush rankAccent = rankIdx == 0 ? OriginTheme.AccentEmerald : rankIdx == 1 ? OriginTheme.AccentCyan : OriginTheme.AccentAmber;
            podiumWrap.Children.Add(new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = c.IsTargetClub ? OriginTheme.AccentEmerald : OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 5),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = $"#{rankIdx + 1}", FontSize = 11.5, FontWeight = FontWeight.Black, Foreground = rankAccent, VerticalAlignment = VerticalAlignment.Center },
                        new ClubCrestControl(c.ClubId, c.ClubName, c.ShortName, 18),
                        new TextBlock { Text = c.ShortName.Length > 0 ? c.ShortName : c.ClubName, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = $"{c.OverallScore:0.0}", FontSize = 12, FontWeight = FontWeight.Bold, Foreground = rankAccent, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            });
        }
        if (top3Clubs.Length > 0)
        {
            leagueRankStack.Children.Add(OriginTheme.SectionDivider());
            leagueRankStack.Children.Add(new TextBlock { Text = Loc.T("LEAGUE TOP 3 LEADERS", "TOP 3 ĐỘI MẠNH NHẤT GIẢI"), FontSize = 10, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, LetterSpacing = 0.6 });
            leagueRankStack.Children.Add(podiumWrap);
        }

        var radarInner = new Grid { ColumnDefinitions = new ColumnDefinitions("0.95*,1.15*"), ColumnSpacing = 16 };
        radarInner.Children.Add(radar5);
        Grid.SetColumn(leagueRankStack, 1);
        radarInner.Children.Add(leagueRankStack);
        var radarBenchmarkCard = OriginTheme.Card(Loc.T("5-Axis Tactical Radar & League Benchmark", "Radar năng lực & Xếp hạng toàn giải"), radarInner);

        var belowFold = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1*,1.25*"),
            ColumnSpacing = OriginTheme.GridGutter,
        };
        belowFold.Children.Add(fitCard);
        Grid.SetColumn(radarBenchmarkCard, 1);
        belowFold.Children.Add(radarBenchmarkCard);

        return new StackPanel { Spacing = OriginTheme.SectionSpacing, Children = { aboveFold, belowFold } };
    }

    Control BuildHeadToHeadTab(ClubEntity myClub, ClubEntity? oppClub, TacticalReviewSummary mySum, TacticalReviewSummary oppSum, bool vi)
    {
        double overallDelta = mySum.OverallScore - oppSum.OverallScore;
        string oppName = oppClub?.Name ?? Loc.T("League Benchmark", "Trung bình giải đấu");
        string oppShort = oppClub?.ShortName ?? "AVG";

        var banner = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 12 };
        banner.Children.Add(OriginTheme.HeroCard(Loc.T("YOUR SIDE", "ĐỘI CỦA BẠN"), new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                new ClubCrestControl(myClub, 46),
                new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = myClub.Name, FontSize = 15.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary },
                        OriginTheme.Pill($"{mySum.OverallScore:0.0} ({mySum.Grade}) · {mySum.FormationName}", OriginTheme.AccentCyan, 11.5),
                    },
                },
            },
        }, OriginTheme.AccentCyan));

        var deltaBox = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Spacing = 4,
            Children =
            {
                OriginTheme.Pill("VS", OriginTheme.TextSecondary, 11),
                OriginTheme.Pill($"{(overallDelta >= 0 ? "+" : "")}{overallDelta:0.0}", overallDelta >= 0 ? OriginTheme.AccentEmerald : OriginTheme.AccentRed, 12.5),
            },
        };
        Grid.SetColumn(deltaBox, 1);
        banner.Children.Add(deltaBox);

        var oppBanner = OriginTheme.HeroCard(Loc.T("OPPONENT", "ĐỐI THỦ"), new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                new ClubCrestControl(oppClub?.Id ?? 0, oppName, oppShort, 46),
                new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = oppName, FontSize = 15.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary },
                        OriginTheme.Pill($"{oppSum.OverallScore:0.0} ({oppSum.Grade}) · {oppSum.FormationName}", OriginTheme.AccentAmber, 11.5),
                    },
                },
            },
        }, OriginTheme.AccentAmber);
        Grid.SetColumn(oppBanner, 2);
        banner.Children.Add(oppBanner);

        var list = new StackPanel { Spacing = 8 };
        var comparisons = new (string En, string Vi, double A, double B)[]
        {
            ("Overall Strength", "Tổng thể đội hình", mySum.OverallScore, oppSum.OverallScore),
            ("Attacking Unit", "Chất lượng hàng công", mySum.AttackScore, oppSum.AttackScore),
            ("Midfield Control", "Kiểm soát tuyến giữa", mySum.MidfieldScore, oppSum.MidfieldScore),
            ("Defensive Solidity", "Độ chắc hàng thủ", mySum.DefenceScore, oppSum.DefenceScore),
            ("Tactical Style Fit", "Độ hợp lối đá", mySum.StyleFitScore, oppSum.StyleFitScore),
            ("Bench Depth", "Chiều sâu dự bị", mySum.BenchDepthScore, oppSum.BenchDepthScore),
            ("Technical XI", "Kỹ thuật trung bình XI", mySum.XiTechnicalAvg * 5, oppSum.XiTechnicalAvg * 5),
            ("Mental & Grit XI", "Tinh thần & bản lĩnh XI", mySum.XiMentalAvg * 5, oppSum.XiMentalAvg * 5),
        };
        foreach (var (en, vn, a, b) in comparisons)
        {
            string diff = (a - b) >= 0 ? $"+{a - b:0.0} {myClub.ShortName}" : $"+{b - a:0.0} {oppShort}";
            list.Children.Add(MetricBar.Row($"{(vi ? vn : en)} ({a:0.0} vs {b:0.0})", Math.Clamp(50 + (a - b) * 2.5, 5, 95), diff, 100, a >= b ? OriginTheme.AccentCyan : OriginTheme.AccentAmber, 240));
        }

        var overlayRadar = new HexRadarChart
        {
            Axes = [Loc.T("Attack", "Tấn công"), Loc.T("Midfield", "Tuyến giữa"), Loc.T("Depth", "Chiều sâu"), Loc.T("Style", "Hợp lối đá"), Loc.T("Defence", "Phòng ngự")],
            PrimaryValues = [mySum.AttackScore, mySum.MidfieldScore, mySum.BenchDepthScore, mySum.StyleFitScore, mySum.DefenceScore],
            SecondaryValues = [oppSum.AttackScore, oppSum.MidfieldScore, oppSum.BenchDepthScore, oppSum.StyleFitScore, oppSum.DefenceScore],
            PrimaryLegend = myClub.ShortName,
            SecondaryLegend = oppShort,
            MaxScale = 100,
            PrimaryColor = Color.Parse("#38BDF8"),
            SecondaryColor = Color.Parse("#F59E0B"),
            MinHeight = 225,
        };

        var edgeStack = new StackPanel { Spacing = 6 };
        foreach (var (en, vn, a, b) in comparisons.Take(6).OrderByDescending(x => Math.Abs(x.A - x.B)).Take(4))
        {
            bool myLead = a >= b;
            string edgeText = myLead
                ? Loc.T($"{myClub.ShortName} leads {en} (+{a - b:0.0})", $"{myClub.ShortName} nhỉnh hơn ở {vn} (+{a - b:0.0})")
                : Loc.T($"{oppShort} threatens in {en} (+{b - a:0.0})", $"{oppShort} mạnh hơn ở {vn} (+{b - a:0.0})");
            edgeStack.Children.Add(new TextBlock { Text = $"{(myLead ? "✓" : "▲")} {edgeText}", FontSize = 12, Foreground = myLead ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber, TextWrapping = TextWrapping.Wrap });
        }

        Control StarTile(SlotAssignment? pick, IBrush accent)
        {
            if (pick?.Starter is not { } st)
                return new TextBlock { Text = "-", Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };

            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            content.Children.Add(new PlayerPortraitControl(st, accent, 42, showPositionBadge: true));
            content.Children.Add(SetCol(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = st.DisplayName, FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 5,
                        Children =
                        {
                            new TextBlock { Text = pick.Role.ShortLabel, FontSize = 11, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                            OriginTheme.Pill($"{pick.StarterScore:0.0}", accent, 10),
                        },
                    },
                },
            }, 1));

            var btn = new Button
            {
                Content = content,
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(8, 6),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            btn.Click += (_, _) => _openPlayer?.Invoke(st);
            return btn;
        }

        var myStar = mySum.Picks.Where(x => x.Starter is not null).OrderByDescending(x => x.StarterScore).FirstOrDefault();
        var oppStar = oppSum.Picks.Where(x => x.Starter is not null).OrderByDescending(x => x.StarterScore).FirstOrDefault();
        var duelGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,*"), ColumnSpacing = 8 };
        duelGrid.Children.Add(StarTile(myStar, OriginTheme.AccentCyan));
        var duelVs = OriginTheme.Pill("VS", OriginTheme.TextMuted, 10);
        Grid.SetColumn(duelVs, 1);
        duelGrid.Children.Add(duelVs);
        var oppTile = StarTile(oppStar, OriginTheme.AccentAmber);
        Grid.SetColumn(oppTile, 2);
        duelGrid.Children.Add(oppTile);

        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,*"), ColumnSpacing = OriginTheme.GridGutter };
        split.Children.Add(OriginTheme.Card($"{myClub.Name} ({mySum.FormationName}) vs {oppName} ({oppSum.FormationName})", list));
        var rightCol = new StackPanel
        {
            Spacing = OriginTheme.GridGutter,
            Children =
            {
                OriginTheme.Card(Loc.T("5-Axis Matchup Overlay", "Biểu đồ đối chiếu 5 tuyến"), overlayRadar),
                OriginTheme.Card(Loc.T("Matchup Edge Summary", "Tóm tắt lợi thế đối đầu"), edgeStack),
                OriginTheme.Card(Loc.T("Key Star Duel (Best Starter vs Best Starter)", "Màn đối đầu ngôi sao chủ lực"), duelGrid),
            },
        };
        Grid.SetColumn(rightCol, 1);
        split.Children.Add(rightCol);

        return new StackPanel { Spacing = OriginTheme.SectionSpacing, Margin = new Thickness(0, 12, 0, 0), Children = { banner, split } };
    }

    Control BuildImprovementsTab(TacticalReviewSummary mySum, DeepTacticsAnalysisReport deep, bool vi)
    {
        var weakBox = new StackPanel { Spacing = 8 };
        foreach (var pick in mySum.Picks.OrderBy(p => p.StarterScore).Take(4))
        {
            var topExternal = TacticsEngine.RankCandidatesForSlot(
                _state.World.Players.Where(p => p.ClubId != _state.SelectedClubId),
                pick.Slot, pick.Role, pick.StarterScore, 2);

            var actionRow = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
            foreach (var t in topExternal)
            {
                var pBtn = new Button
                {
                    Content = $"{t.Player.DisplayName} ({t.Score:0.0}, {(t.DeltaVsStarter >= 0 ? "+" : "")}{t.DeltaVsStarter:0.0})",
                    Classes = { "chip" },
                    Height = 26,
                };
                PlayerEntity targetP = t.Player;
                pBtn.Click += (_, _) => _openPlayer?.Invoke(targetP);
                actionRow.Children.Add(pBtn);
            }
            if (_findInScouting is not null)
            {
                var capSlot = pick.Slot.Position;
                var capRole = pick.Role;
                var scoutSlotBtn = new Button
                {
                    Content = Loc.T("Scout this slot →", "Tuyển trạch vị trí này →"),
                    Classes = { "chip" },
                    Height = 26,
                    FontSize = 11.5,
                    BorderBrush = OriginTheme.AccentCyan,
                    Foreground = OriginTheme.AccentCyan,
                };
                scoutSlotBtn.Click += (_, _) => _findInScouting(capSlot, capRole, false);
                actionRow.Children.Add(scoutSlotBtn);
            }

            var weakHead = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
            if (pick.Starter is { } starterP)
                weakHead.Children.Add(new PlayerPortraitControl(starterP, OriginTheme.ScoreBrush(pick.StarterScore), 36, showPositionBadge: true));
            weakHead.Children.Add(SetCol(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = $"{pick.Slot.Label} · {pick.Role.ShortLabel}: {pick.Starter?.DisplayName ?? "-"} ({pick.StarterScore:0.0})", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                    new TextBlock { Text = Loc.T("Click a market target to open profile:", "Bấm ứng viên thị trường để mở hồ sơ:"), FontSize = 11.5, Foreground = OriginTheme.TextMuted },
                },
            }, 1));

            weakBox.Children.Add(new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8),
                Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        weakHead,
                        actionRow,
                    },
                },
            });
        }

        var presetBox = new StackPanel { Spacing = 8 };
        foreach (var (preset, sc) in deep.BestPresetsRanked.Take(6))
            presetBox.Children.Add(MetricBar.Row(TacticalPresets.NameOf(preset, vi), sc, $"{sc:0.0}", 100, labelWidth: 185));

        var bestPreset = deep.BestPresetsRanked.FirstOrDefault().Preset;
        var applyBestBtn = new Button { Content = Loc.T($"Apply Best Fit ({TacticalPresets.NameOf(bestPreset, vi)})", $"Áp dụng lối đá tối ưu ({TacticalPresets.NameOf(bestPreset, vi)})"), Height = 30, Classes = { "accent" } };
        applyBestBtn.Click += (_, _) =>
        {
            _state.SelectedPreset = bestPreset;
            _state.NotifyTacticsChanged();
            _state.NotifyToast(Loc.T($"Switched style to {TacticalPresets.NameOf(bestPreset, vi)}.", $"Đã áp dụng lối đá {TacticalPresets.NameOf(bestPreset, vi)}."));
        };
        presetBox.Children.Add(applyBestBtn);

        var squad = _state.TargetClub is { } tc ? _state.EffectiveSquadOf(tc) : [];
        var rankedFormations = FormationCatalog.All
            .Select(f => (Formation: f.Name, Score: squad.Count > 0
                ? TacticsEngine.EvaluateSquad(squad, f, _state.SelectedPreset, _state.SelectedMentality, _state.OptimizeRolesPerSlot).OverallScore
                : 0.0))
            .OrderByDescending(x => x.Score)
            .Take(5)
            .ToArray();

        var formBox = new StackPanel { Spacing = 8 };
        foreach (var (fname, fscore) in rankedFormations)
            formBox.Children.Add(MetricBar.Row(fname, fscore, $"{fscore:0.0}", 100, OriginTheme.ScoreBrush(fscore), 130));
        if (rankedFormations.Length > 0)
        {
            string topForm = rankedFormations[0].Formation;
            var applyFormBtn = new Button { Content = Loc.T($"Switch to Best Formation ({topForm})", $"Đổi sang sơ đồ tối ưu ({topForm})"), Height = 30 };
            applyFormBtn.Click += (_, _) =>
            {
                _state.SetFormation(topForm);
                _state.NotifyToast(Loc.T($"Switched formation to {topForm}.", $"Đã chuyển sang sơ đồ {topForm}."));
            };
            formBox.Children.Add(applyFormBtn);
        }

        var rightCol = new StackPanel
        {
            Spacing = OriginTheme.GridGutter,
            Children =
            {
                OriginTheme.Card(Loc.T("Best-Fitting FM27 Presets", "Lối đá FM27 phù hợp nhất với đội"), presetBox),
                OriginTheme.Card(Loc.T("Top 5 Best-Fitting Formations", "Top 5 Sơ đồ hợp đội hình nhất"), formBox),
            },
        };

        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("1.25*,*"), ColumnSpacing = OriginTheme.GridGutter, Margin = new Thickness(0, 12, 0, 0) };
        g.Children.Add(OriginTheme.Card(Loc.T("Lowest-Scoring Positions & Upgrades", "Vị trí điểm thấp & Phương án nâng cấp"), weakBox));
        Grid.SetColumn(rightCol, 1);
        g.Children.Add(rightCol);
        return g;
    }

    Control BuildDetailXiTab(TacticalReviewSummary mySum, bool vi)
    {
        var stack = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
        stack.Children.Add(new Border
        {
            Background = OriginTheme.RailBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(10, 6),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("48,210,96,118,*,175"),
                ColumnSpacing = 10,
                Children =
                {
                    new TextBlock { Text = Loc.T("Slot", "Vị trí"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted },
                    SetCol(new TextBlock { Text = Loc.T("Starter", "Đá chính"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 1),
                    SetCol(new TextBlock { Text = Loc.T("Role", "Vai trò"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 2),
                    SetCol(new TextBlock { Text = Loc.T("Role Fit", "Độ hợp"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 3),
                    SetCol(new TextBlock { Text = Loc.T("Traits Audit", "Rà soát Traits"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 4),
                    SetCol(new TextBlock { Text = Loc.T("Backup", "Dự bị"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted }, 5),
                },
            },
        });

        foreach (var pick in mySum.Picks)
        {
            var p = pick.Starter;
            string traitsSummary = p is null
                ? "-"
                : TraitFitEngine.EvaluateForSlot(p, pick.Slot.Position, pick.Role, mySum.Preset, mySum.Mentality).SummaryText(vi);

            Control playerBtnOrName = p is not null && _openPlayer is not null
                ? new Button
                {
                    Content = p.DisplayName,
                    Classes = { "nav-btn" },
                    Padding = new Thickness(4, 2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    FontWeight = FontWeight.SemiBold,
                }
                : new TextBlock { Text = p?.DisplayName ?? Loc.T("Unassigned", "Trống"), FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center };

            if (playerBtnOrName is Button pBtn && p is not null)
            {
                PlayerEntity target = p;
                pBtn.Click += (_, _) => _openPlayer?.Invoke(target);
            }

            Control playerCell = p is not null
                ? new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        new PlayerPortraitControl(p, OriginTheme.ScoreBrush(pick.StarterScore), 28, showPositionBadge: false),
                        playerBtnOrName,
                    },
                }
                : playerBtnOrName;

            var fitGauge = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("52,*"),
                ColumnSpacing = 6,
                Children =
                {
                    new TextBlock { Text = $"{pick.StarterScore:0.0}", FontWeight = FontWeight.Bold, Foreground = OriginTheme.ScoreBrush(pick.StarterScore), VerticalAlignment = VerticalAlignment.Center },
                    SetCol(new MetricBar(pick.StarterScore, 100, OriginTheme.ScoreBrush(pick.StarterScore)), 1),
                },
            };

            Control backupCell;
            if (pick.Backup is { } bk)
            {
                Control bkNameCtrl = _openPlayer is not null
                    ? new Button
                    {
                        Content = bk.DisplayName,
                        Classes = { "nav-btn" },
                        Padding = new Thickness(3, 1),
                        FontSize = 11.5,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    }
                    : new TextBlock { Text = bk.DisplayName, FontSize = 11.5, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
                if (bkNameCtrl is Button bkBtn)
                {
                    PlayerEntity targetBk = bk;
                    bkBtn.Click += (_, _) => _openPlayer?.Invoke(targetBk);
                }
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
                g.Children.Add(bkNameCtrl);
                g.Children.Add(SetCol(OriginTheme.Pill($"{pick.BackupScore:0.0}", OriginTheme.ScoreBrush(pick.BackupScore), 10), 1));
                backupCell = g;
            }
            else if (_findInScouting is not null)
            {
                var capPos = pick.Slot.Position;
                var capRole = pick.Role;
                var findBtn = new Button
                {
                    Content = Loc.T("+ Find backup →", "+ Tìm dự bị →"),
                    Classes = { "chip" },
                    Height = 26,
                    FontSize = 11.5,
                    BorderBrush = OriginTheme.AccentCyan,
                    Foreground = OriginTheme.AccentCyan,
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                findBtn.Click += (_, _) => _findInScouting(capPos, capRole, false);
                backupCell = findBtn;
            }
            else
            {
                backupCell = new TextBlock { Text = "-", FontSize = 11.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
            }

            var row = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 6),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("48,210,96,118,*,175"),
                    ColumnSpacing = 10,
                    Children =
                    {
                        new TextBlock { Text = pick.Slot.Label, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, VerticalAlignment = VerticalAlignment.Center },
                        SetCol(playerCell, 1),
                        SetCol(new TextBlock { Text = pick.Role.ShortLabel, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center }, 2),
                        SetCol(fitGauge, 3),
                        SetCol(new TextBlock { Text = traitsSummary, FontSize = 11.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }, 4),
                        SetCol(backupCell, 5),
                    },
                },
            };
            stack.Children.Add(row);
        }
        return OriginTheme.Card(Loc.T("Starting XI & Backup Breakdown", "Chi tiết đội hình chính & dự bị"), stack);
    }

    Control BuildDeepAndDataHubTab(ClubEntity myClub, TacticalReviewSummary mySum, DeepTacticsAnalysisReport deep, DataHubLeagueReport hub, bool vi)
    {
        var bodyHost = new ContentControl();

        var modeTacticsBtn = new Button { Content = Loc.T("FM27 Tactical & Instructions", "Phân tích chiến thuật & Chỉ đạo FM27"), Height = 30 };
        var modeDataHubBtn = new Button { Content = Loc.T("Data Hub · League Visuals", "Data Hub · Biểu đồ vs Giải đấu"), Height = 30 };
        var modePlayerBtn = new Button { Content = Loc.T("Data Hub · Player Analysis", "Data Hub · Phân tích cầu thủ"), Height = 30 };

        void ApplyMode(int mode)
        {
            _deepSubMode = mode;
            modeTacticsBtn.Classes.Clear();
            modeDataHubBtn.Classes.Clear();
            modePlayerBtn.Classes.Clear();
            if (mode == 0) modeTacticsBtn.Classes.Add("accent");
            else if (mode == 1) modeDataHubBtn.Classes.Add("accent");
            else modePlayerBtn.Classes.Add("accent");

            bodyHost.Content = mode switch
            {
                0 => BuildDeepTacticalPanel(mySum, deep, vi),
                1 => BuildDataHubVisualsPanel(myClub, hub, vi),
                _ => BuildDataHubPlayerAnalysisPanel(myClub, mySum, vi),
            };
        }

        modeTacticsBtn.Click += (_, _) => ApplyMode(0);
        modeDataHubBtn.Click += (_, _) => ApplyMode(1);
        modePlayerBtn.Click += (_, _) => ApplyMode(2);
        ApplyMode(_deepSubMode);

        return new StackPanel
        {
            Spacing = OriginTheme.SectionSpacing,
            Margin = new Thickness(0, 12, 0, 0),
            Children =
            {
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { modeTacticsBtn, modeDataHubBtn, modePlayerBtn } },
                bodyHost,
            },
        };
    }

    Control BuildDataHubPlayerAnalysisPanel(ClubEntity myClub, TacticalReviewSummary mySum, bool vi)
    {
        var squad = _state.SquadOf(myClub).OrderByDescending(p => p.Ca).ToArray();
        if (squad.Length == 0)
        {
            return OriginTheme.Card(Loc.T("Player Data Hub", "Data Hub Cầu thủ"), new TextBlock
            {
                Text = Loc.T($"No players loaded for {myClub.Name}.", $"CLB {myClub.Name} hiện chưa có cầu thủ nào được đọc."),
                Foreground = OriginTheme.TextMuted,
                Margin = new Thickness(12),
            });
        }
        var defaultPlayer = mySum.Picks.OrderByDescending(x => x.StarterScore).FirstOrDefault()?.Starter ?? squad.FirstOrDefault();

        var picker = new ComboBox { ItemsSource = squad, SelectedItem = defaultPlayer, MinWidth = 260, Height = 30 };
        picker.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
            new TextBlock { Text = p is null ? "" : $"{p.DisplayName} · {p.PrimaryPositionCode()} (CA {p.Ca})" });

        var detailHost = new ContentControl();

        void RenderSelected()
        {
            if (picker.SelectedItem is not PlayerEntity p) return;
            var bestRoleFit = RoleEvaluator.TopRoles(p, 6);
            var topRole = bestRoleFit[0].Role;
            PositionSlot primarySlot = RoleEvaluator.BestSlotForRole(p, topRole);
            var peers = _state.World.Players.Where(x => x.GetPos(primarySlot) >= 15).ToArray();
            if (peers.Length == 0) peers = squad;

            double AvgAttr(Attr a) => peers.Average(x => x.GetAttr(a));
            double AvgGrp(PlayerEntity src, AttrCategory cat) => EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == cat).Average(a => src.GetAttr(a));
            double LeagueGrpAvg(AttrCategory cat) => peers.Average(x => AvgGrp(x, cat));

            var arch = PersonalityClassifier.Classify(p);
            double caDiff = p.Ca - peers.Average(x => x.Ca);
            var heroColor = OriginTheme.ScoreBrush(bestRoleFit[0].Score);
            var heroGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
            heroGrid.Children.Add(new PlayerPortraitControl(p, heroColor, 60, showPositionBadge: true));
            var heroMid = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = p.DisplayName, FontSize = 17, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 6,
                        Children =
                        {
                            new ClubCrestControl(myClub, 16),
                            new TextBlock { Text = $"{p.PrimaryPositionCode()} · {p.ClubName} · {p.AgeAt(_state.World.GameDate)}{(vi ? "t" : "y")} · CA {p.Ca} / PA {p.Pa}", FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                        },
                    },
                },
            };
            Grid.SetColumn(heroMid, 1);
            heroGrid.Children.Add(heroMid);
            var heroRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    OriginTheme.Pill(vi ? arch.NameVi : arch.NameEn, new SolidColorBrush(Color.Parse(arch.TierColorHex)), 11.5),
                    OriginTheme.Pill(caDiff >= 0 ? Loc.T($"+{caDiff:0.0} CA vs league peers", $"Hơn TB giải +{caDiff:0.0} CA") : Loc.T($"{caDiff:0.0} CA vs league peers", $"Thấp hơn TB {caDiff:0.0} CA"),
                        caDiff >= 0 ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber, 11.5),
                },
            };
            Grid.SetColumn(heroRight, 2);
            heroGrid.Children.Add(heroRight);
            var hero = OriginTheme.HeroCard(Loc.T("PLAYER DATA HUB PROFILE", "HỒ SƠ DATA HUB CẦU THỦ"), heroGrid, heroColor);

            bool isGkPlayer = p.GetPos(PositionSlot.Goalkeeper) >= 15 || primarySlot == PositionSlot.Goalkeeper;
            var radarOverall = new HexRadarChart
            {
                Axes = isGkPlayer
                    ? [Loc.T("Reflexes", "Phản xạ"), Loc.T("Handling", "Bắt dính"), Loc.T("1v1", "Đối mặt"), Loc.T("Aerial", "Bóng bổng"), Loc.T("Command", "Chỉ huy"), Loc.T("Kicking", "Phát bóng")]
                    : [Loc.T("Pace", "Tốc độ"), Loc.T("Shooting", "Dứt điểm"), Loc.T("Passing", "Chuyền"), Loc.T("Dribbling", "Rê bóng"), Loc.T("Mental", "Tinh thần"), Loc.T("Physical", "Thể chất")],
                PrimaryValues = isGkPlayer
                    ? [p.GetAttr(Attr.Reflexes), p.GetAttr(Attr.Handling), p.GetAttr(Attr.OneOnOnes), p.GetAttr(Attr.AerialReach), p.GetAttr(Attr.Communication), p.GetAttr(Attr.Kicking)]
                    : [(p.GetAttr(Attr.Pace) + p.GetAttr(Attr.Acceleration)) / 2.0, (p.GetAttr(Attr.Finishing) + p.GetAttr(Attr.LongShots)) / 2.0, (p.GetAttr(Attr.Passing) + p.GetAttr(Attr.Vision)) / 2.0, (p.GetAttr(Attr.Dribbling) + p.GetAttr(Attr.FirstTouch)) / 2.0, AvgGrp(p, AttrCategory.Mental), AvgGrp(p, AttrCategory.Physical)],
                SecondaryValues = isGkPlayer
                    ? [AvgAttr(Attr.Reflexes), AvgAttr(Attr.Handling), AvgAttr(Attr.OneOnOnes), AvgAttr(Attr.AerialReach), AvgAttr(Attr.Communication), AvgAttr(Attr.Kicking)]
                    : [(AvgAttr(Attr.Pace) + AvgAttr(Attr.Acceleration)) / 2.0, (AvgAttr(Attr.Finishing) + AvgAttr(Attr.LongShots)) / 2.0, (AvgAttr(Attr.Passing) + AvgAttr(Attr.Vision)) / 2.0, (AvgAttr(Attr.Dribbling) + AvgAttr(Attr.FirstTouch)) / 2.0, LeagueGrpAvg(AttrCategory.Mental), LeagueGrpAvg(AttrCategory.Physical)],
                PrimaryLegend = p.LastName,
                SecondaryLegend = Loc.T("Peers Avg", "TB Giải"),
                MaxScale = 20.0,
                PrimaryColor = Color.Parse("#22C55E"),
                SecondaryColor = Color.Parse("#94A3B8"),
                MinHeight = 225,
            };

            var radarRole = new HexRadarChart
            {
                Axes = isGkPlayer
                    ? [Loc.T("Positioning", "Chọn vị trí"), Loc.T("Anticipation", "Phán đoán"), Loc.T("Decisions", "Ra QĐ"), Loc.T("Composure", "Bình tĩnh"), Loc.T("Agility", "Nhanh nhẹn"), Loc.T("Rushing Out", "Băng ra")]
                    : [Loc.T("Finishing", "Dứt điểm"), Loc.T("Vision", "Tầm nhìn"), Loc.T("First Touch", "Bước một"), Loc.T("Composure", "Bình tĩnh"), Loc.T("Decisions", "Ra QĐ"), Loc.T("Work Rate", "Chăm chỉ")],
                PrimaryValues = isGkPlayer
                    ? [p.GetAttr(Attr.Positioning), p.GetAttr(Attr.Anticipation), p.GetAttr(Attr.Decisions), p.GetAttr(Attr.Composure), p.GetAttr(Attr.Agility), p.GetAttr(Attr.RushingOut)]
                    : [p.GetAttr(Attr.Finishing), p.GetAttr(Attr.Vision), p.GetAttr(Attr.FirstTouch), p.GetAttr(Attr.Composure), p.GetAttr(Attr.Decisions), p.GetAttr(Attr.WorkRate)],
                SecondaryValues = isGkPlayer
                    ? [AvgAttr(Attr.Positioning), AvgAttr(Attr.Anticipation), AvgAttr(Attr.Decisions), AvgAttr(Attr.Composure), AvgAttr(Attr.Agility), AvgAttr(Attr.RushingOut)]
                    : [AvgAttr(Attr.Finishing), AvgAttr(Attr.Vision), AvgAttr(Attr.FirstTouch), AvgAttr(Attr.Composure), AvgAttr(Attr.Decisions), AvgAttr(Attr.WorkRate)],
                PrimaryLegend = p.LastName,
                SecondaryLegend = Loc.T("Peers Avg", "TB Giải"),
                MaxScale = 20.0,
                PrimaryColor = Color.Parse("#38BDF8"),
                SecondaryColor = Color.Parse("#94A3B8"),
                MinHeight = 225,
            };

            var radars = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
            radars.Children.Add(OriginTheme.Card(Loc.T("Overall Attribute Profile (1-20)", "Tổng quan 6 nhóm chỉ số (1-20)"), radarOverall));
            var rrCard = OriginTheme.Card(Loc.T("Role & Key Mental Radar (1-20)", "Radar chỉ số vai trò & bản lĩnh"), radarRole);
            Grid.SetColumn(rrCard, 1);
            radars.Children.Add(rrCard);

            var rolesList = new StackPanel { Spacing = 6 };
            foreach (var rf in bestRoleFit)
                rolesList.Children.Add(MetricBar.Row($"{rf.Role.DisplayName(vi)}", rf.Score, $"{rf.Score:0.0} ({rf.Grade})", 100, OriginTheme.ScoreBrush(rf.Score), 235));

            var traitsAudit = TraitFitEngine.EvaluateForSlot(p, primarySlot, topRole, mySum.Preset, mySum.Mentality);
            var traitsList = new StackPanel { Spacing = 6 };
            traitsList.Children.Add(new TextBlock { Text = $"{topRole.DisplayName(vi)} · {traitsAudit.SummaryText(vi)}", FontSize = 12, Foreground = OriginTheme.AccentCyan });
            foreach (var ev in traitsAudit.Evaluations)
            {
                IBrush col = ev.Fit == TraitFitLevel.Synergistic ? OriginTheme.AccentEmerald : ev.Fit == TraitFitLevel.Conflict ? OriginTheme.AccentRed : OriginTheme.TextMuted;
                traitsList.Children.Add(new TextBlock { Text = $"• {(vi ? ev.NameVi : ev.NameEn)} — {(vi ? ev.ReasonVi : ev.ReasonEn)}", FontSize = 12, Foreground = col, TextWrapping = TextWrapping.Wrap });
            }
            if (traitsAudit.Evaluations.Count == 0)
                traitsList.Children.Add(new TextBlock { Text = Loc.T("No special traits recorded.", "Chưa có Trait đặc biệt."), FontSize = 12, Foreground = OriginTheme.TextMuted });

            var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
            bottom.Children.Add(OriginTheme.Card(Loc.T("Top 6 FM27 Role Suitability", "Top 6 Vai trò FM27 hợp nhất"), rolesList));
            var trCard = OriginTheme.Card(Loc.T("Traits Synergy for Best Role", "Đánh giá Traits cho vai trò sở trường"), traitsList);
            Grid.SetColumn(trCard, 1);
            bottom.Children.Add(trCard);

            detailHost.Content = new StackPanel { Spacing = 10, Children = { hero, radars, bottom } };
        }

        picker.SelectionChanged += (_, _) => RenderSelected();
        RenderSelected();

        return new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = Loc.T("Select Squad Player:", "Chọn cầu thủ phân tích:"), VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextSecondary },
                        picker,
                    },
                },
                detailHost,
            },
        };
    }

    static Control BuildDeepTacticalPanel(TacticalReviewSummary mySum, DeepTacticsAnalysisReport deep, bool vi)
    {
        var phaseGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        for (int i = 0; i < deep.Phases.Count && i < 4; i++)
        {
            var ph = deep.Phases[i];
            var box = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = $"{ph.Score:0.0}/100", FontSize = 20, FontWeight = FontWeight.Bold, Foreground = OriginTheme.ScoreBrush(ph.Score) },
                    new MetricBar(ph.Score, 100, OriginTheme.ScoreBrush(ph.Score)),
                    new TextBlock { Text = vi ? ph.SummaryVi : ph.SummaryEn, FontSize = 11.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                },
            };
            var card = OriginTheme.Card(vi ? ph.PhaseVi : ph.PhaseEn, box);
            Grid.SetColumn(card, i);
            phaseGrid.Children.Add(card);
        }

        var adviceHost = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.AccentCyan,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(12, 9),
        };
        var allInstructions = deep.InPossessionInstructions.Concat(deep.OutOfPossessionInstructions).ToArray();
        var tileButtons = new List<(Button Btn, InstructionRecommendation Item)>();

        void SelectInstruction(InstructionRecommendation item)
        {
            IBrush col = item.Verdict switch
            {
                InstructionVerdict.Recommended => OriginTheme.AccentEmerald,
                InstructionVerdict.Caution => OriginTheme.AccentAmber,
                _ => OriginTheme.TextMuted,
            };
            string tag = item.Verdict switch
            {
                InstructionVerdict.Recommended => vi ? "KHUYÊN DÙNG (≥73đ)" : "RECOMMENDED (≥73)",
                InstructionVerdict.Caution => vi ? "MÀU VÀNG · CÂN NHẮC (63–72đ)" : "AMBER · CAUTION (63–72)",
                _ => vi ? "HẠN CHẾ (<63đ)" : "AVOID (<63)",
            };

            var altItem = string.IsNullOrWhiteSpace(item.SuggestedAltKeyEn)
                ? null
                : allInstructions.FirstOrDefault(x => string.Equals(x.NameEn, item.SuggestedAltKeyEn, StringComparison.OrdinalIgnoreCase));
            if (item.Verdict != InstructionVerdict.Recommended && altItem is { Verdict: not InstructionVerdict.Recommended })
            {
                altItem = allInstructions
                    .Where(x => x.IsInPossession == item.IsInPossession && x.Verdict == InstructionVerdict.Recommended)
                    .OrderByDescending(x => x.FitScore)
                    .FirstOrDefault() ?? altItem;
            }

            var briefStack = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            OriginTheme.Pill(tag, col, 10.5),
                            new TextBlock { Text = vi ? item.NameVi : item.NameEn, FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                            OriginTheme.Pill($"{item.FitScore:0}/100", col, 11),
                        },
                    },
                    new TextBlock { Text = $"{Loc.T("Evaluation:", "Đánh giá:")} {(vi ? item.ReasonVi : item.ReasonEn)}", FontSize = 12, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                },
            };

            if (item.Verdict != InstructionVerdict.Recommended && !string.IsNullOrWhiteSpace(item.ReplaceWithVi))
            {
                string altScoreSuffix = altItem is not null
                    ? (vi ? $" ({altItem.NameVi}: {altItem.FitScore:0}đ)" : $" ({altItem.NameEn}: {altItem.FitScore:0})")
                    : "";
                var recStack = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = $"{Loc.T("→ Replace with:", "→ Khuyến nghị thay thế:")} {(vi ? item.ReplaceWithVi : item.ReplaceWithEn)}{altScoreSuffix}",
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = OriginTheme.AccentEmerald,
                            TextWrapping = TextWrapping.Wrap,
                        },
                        new TextBlock
                        {
                            Text = $"{Loc.T("How to adjust in FM27:", "Cách chỉnh trong FM27:")} {(vi ? item.ActionTipVi : item.ActionTipEn)}",
                            FontSize = 11.5,
                            Foreground = OriginTheme.TextSecondary,
                            TextWrapping = TextWrapping.Wrap,
                        },
                    },
                };

                if (altItem is not null)
                {
                    var capAlt = altItem;
                    var jumpAltBtn = new Button
                    {
                        Content = Loc.T($"Inspect alternative: {capAlt.NameEn} ({capAlt.FitScore:0}) →", $"Xem thẻ thay thế: {capAlt.NameVi} ({capAlt.FitScore:0}đ) →"),
                        Height = 28,
                        Padding = new Thickness(10, 2),
                        FontSize = 11.5,
                        BorderBrush = OriginTheme.AccentEmerald,
                        Foreground = OriginTheme.AccentEmerald,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    };
                    jumpAltBtn.Click += (_, _) => SelectInstruction(capAlt);
                    recStack.Children.Add(jumpAltBtn);
                }

                briefStack.Children.Add(new Border
                {
                    Background = OriginTheme.CardBg,
                    BorderBrush = OriginTheme.AccentEmerald,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8),
                    Child = recStack,
                });
            }
            else if (item.Verdict == InstructionVerdict.Recommended)
            {
                briefStack.Children.Add(new TextBlock
                {
                    Text = Loc.T("✓ Matches your current XI cleanly — safe to keep active in FM27.", "✓ Hợp với đội hình XI hiện tại — nên giữ bật trong chiến thuật FM27."),
                    FontSize = 11.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.AccentEmerald,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            adviceHost.BorderBrush = col;
            adviceHost.Child = briefStack;
            foreach (var (b, it) in tileButtons)
                b.BorderBrush = ReferenceEquals(it, item) ? col : OriginTheme.BorderSubtle;
        }

        Control InstructionCard(string title, IReadOnlyList<InstructionRecommendation> items)
        {
            var wrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
            foreach (var it in items)
            {
                IBrush col = it.Verdict switch
                {
                    InstructionVerdict.Recommended => OriginTheme.AccentEmerald,
                    InstructionVerdict.Caution => OriginTheme.AccentAmber,
                    _ => OriginTheme.TextMuted,
                };
                string badge = it.Verdict switch
                {
                    InstructionVerdict.Recommended => "✓",
                    InstructionVerdict.Caution => "!",
                    _ => "×",
                };
                var tileContent = new Grid { ColumnDefinitions = new ColumnDefinitions("3,*"), ColumnSpacing = 7, Width = 228 };
                tileContent.Children.Add(new Border { Width = 3, Background = col, CornerRadius = new CornerRadius(2) });
                var body = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                            Children =
                            {
                                new TextBlock { Text = vi ? it.NameVi : it.NameEn, FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                                SetCol(new TextBlock { Text = $"{badge} {it.FitScore:0}", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = col }, 1),
                            },
                        },
                        new MetricBar(it.FitScore, 100, col) { Height = 5 },
                    },
                };
                Grid.SetColumn(body, 1);
                tileContent.Children.Add(body);

                var btn = new Button
                {
                    Content = tileContent,
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(7, 6),
                };
                InstructionRecommendation captured = it;
                btn.Click += (_, _) => SelectInstruction(captured);
                ToolTip.SetTip(btn, vi ? it.ReasonVi : it.ReasonEn);
                tileButtons.Add((btn, captured));
                wrap.Children.Add(btn);
            }
            return OriginTheme.Card(title, wrap);
        }

        var diagStack = new StackPanel { Spacing = 8 };
        foreach (var d in deep.Diagnostics.DefaultIfEmpty(new PlayerDiagnosticItem("-", "XI", "Ok", "No major tactical warnings across XI.", "Không phát hiện rủi ro chiến thuật lớn trong XI.")))
        {
            IBrush col = d.Severity == "Danger" ? OriginTheme.AccentRed : d.Severity == "Warn" ? OriginTheme.AccentAmber : OriginTheme.AccentEmerald;
            string sevLabel = d.Severity switch
            {
                "Danger" => vi ? "NGUY HIỂM" : "RISK",
                "Warn" => vi ? "CẢNH BÁO" : "CAUTION",
                _ => vi ? "ỔN ĐỊNH" : "OK",
            };
            diagStack.Children.Add(new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7),
                Child = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            Children =
                            {
                                OriginTheme.Pill(sevLabel, col, 10),
                                OriginTheme.Pill($"{d.PlayerName} · {d.SlotCode}", OriginTheme.AccentCyan, 10.5),
                            },
                        },
                        new TextBlock { Text = vi ? d.MessageVi : d.MessageEn, FontSize = 12, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    },
                },
            });
        }

        var briefCard = OriginTheme.HeroCard(
            Loc.T("Selected Instruction Tactical Brief (click any card)", "Chi tiết chỉ đạo chiến thuật (bấm vào thẻ bất kỳ)"),
            adviceHost,
            OriginTheme.AccentCyan);

        var outStack = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                InstructionCard(Loc.T("Out of Possession (9 Instructions)", "Khi không có bóng (9 chỉ đạo FM27)"), deep.OutOfPossessionInstructions),
                briefCard,
            },
        };

        int warnCount = allInstructions.Count(x => x.Verdict != InstructionVerdict.Recommended);
        var legendBar = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    new WrapPanel
                    {
                        ItemSpacing = 8,
                        LineSpacing = 6,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            OriginTheme.Pill(Loc.T("✓ Green (≥ 73): Recommended", "✓ Xanh (≥ 73đ): Khuyên dùng"), OriginTheme.AccentEmerald, 10.5),
                            OriginTheme.Pill(Loc.T("! Amber (63–72): Caution — click for replacement", "! Vàng (63–72đ): Cân nhắc — bấm để xem cách thay"), OriginTheme.AccentAmber, 10.5),
                            OriginTheme.Pill(Loc.T("× Gray (< 63): Avoid", "× Xám (< 63đ): Hạn chế dùng"), OriginTheme.TextMuted, 10.5),
                        },
                    },
                    SetCol(OriginTheme.Pill(
                        warnCount > 0 ? Loc.T($"{warnCount} to review", $"{warnCount} chỉ đạo màu vàng/xám") : Loc.T("All 23 Optimal", "Đạt chuẩn 23/23"),
                        warnCount > 0 ? OriginTheme.AccentAmber : OriginTheme.AccentEmerald,
                        10.5), 1),
                },
            },
        };

        var instrGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 10 };
        instrGrid.Children.Add(InstructionCard(Loc.T("In Possession (14 Instructions)", "Khi có bóng (14 chỉ đạo FM27)"), deep.InPossessionInstructions));
        Grid.SetColumn(outStack, 1);
        instrGrid.Children.Add(outStack);

        var defaultInstruction = allInstructions
            .Where(x => x.Verdict != InstructionVerdict.Recommended)
            .OrderBy(x => x.FitScore)
            .FirstOrDefault()
            ?? allInstructions.OrderByDescending(x => x.FitScore).FirstOrDefault();
        if (defaultInstruction is not null) SelectInstruction(defaultInstruction);

        return new StackPanel
        {
            Spacing = OriginTheme.SectionSpacing,
            Children =
            {
                phaseGrid,
                legendBar,
                instrGrid,
                OriginTheme.Card(Loc.T("Player-Named Diagnostics & Team Traits Audit", "Chẩn đoán đích danh cầu thủ & Rà soát Traits toàn đội"), diagStack),
            },
        };
    }

    Control BuildDataHubVisualsPanel(ClubEntity myClub, DataHubLeagueReport hub, bool vi)
    {
        var radarRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        TeamRadarBlock[] blocks = [hub.OverviewRadar, hub.AttackRadar, hub.DefenceRadar];
        for (int i = 0; i < 3; i++)
        {
            var b = blocks[i];
            var chart = new HexRadarChart
            {
                Axes = b.Axes.Select(a => vi ? a.AxisVi : a.AxisEn).ToArray(),
                PrimaryValues = b.Axes.Select(a => a.TeamValue).ToArray(),
                SecondaryValues = b.Axes.Select(a => a.LeagueAvgValue).ToArray(),
                PrimaryLegend = myClub.ShortName.Length > 0 ? myClub.ShortName : myClub.Name,
                SecondaryLegend = Loc.T("League Avg", "TB Giải"),
                MaxScale = 100,
                PrimaryColor = Color.Parse("#22C55E"),
                SecondaryColor = Color.Parse("#94A3B8"),
                MinHeight = 175,
            };
            var card = OriginTheme.Card(vi ? b.TitleVi : b.TitleEn, new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    OriginTheme.Pill(vi ? b.VerdictVi : b.VerdictEn, OriginTheme.AccentEmerald, 11),
                    chart,
                },
            });
            Grid.SetColumn(card, i);
            radarRow.Children.Add(card);
        }

        var scatter = new LeagueScatterChart
        {
            Clubs = hub.ScatterClubs,
            AvgAttack = hub.AvgAttackScore,
            AvgDefence = hub.AvgDefenceScore,
            MinHeight = 215,
        };
        var scatterCard = OriginTheme.Card($"{Loc.T("League Efficiency (Attack vs Defence)", "Hiệu suất Công vs Thủ toàn giải")} · {hub.LeagueName}", scatter);

        var standoutsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*"), ColumnSpacing = 8 };
        for (int i = 0; i < hub.PlayerStandouts.Count && i < 5; i++)
        {
            var s = hub.PlayerStandouts[i];
            var miniRadar = new HexRadarChart
            {
                Axes = s.Axes,
                PrimaryValues = s.PlayerValues,
                SecondaryValues = s.LeagueAvgValues,
                MaxScale = 100,
                PrimaryColor = Color.Parse("#38BDF8"),
                SecondaryColor = Color.Parse("#64748B"),
                MinHeight = 155,
            };
            var standoutPlayer = s.PlayerId > 0
                ? _state.World.Players.FirstOrDefault(pl => pl.Id == s.PlayerId)
                : _state.World.Players.FirstOrDefault(pl => string.Equals(pl.DisplayName, s.PlayerName, StringComparison.OrdinalIgnoreCase));
            var standoutHead = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            standoutHead.Children.Add(new PlayerPortraitControl(
                standoutPlayer?.Id ?? Math.Abs(s.PlayerName.GetHashCode()),
                s.PlayerName,
                standoutPlayer?.ClubName ?? myClub.Name,
                s.PosCode,
                OriginTheme.AccentCyan,
                42,
                showPositionBadge: true));
            Control nameCtrl = standoutPlayer is not null && _openPlayer is not null
                ? new Button
                {
                    Content = new TextBlock { Text = s.PlayerName, FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, TextTrimming = TextTrimming.CharacterEllipsis },
                    Classes = { "nav-btn" },
                    Padding = new Thickness(2, 0),
                    HorizontalAlignment = HorizontalAlignment.Left,
                }
                : new TextBlock { Text = s.PlayerName, FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, TextTrimming = TextTrimming.CharacterEllipsis };
            if (nameCtrl is Button stBtn && standoutPlayer is { } targetStandout)
                stBtn.Click += (_, _) => _openPlayer?.Invoke(targetStandout);

            var standoutMeta = new StackPanel
            {
                Spacing = 2,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    nameCtrl,
                    OriginTheme.Pill(Loc.T("Standout", "Nổi bật"), OriginTheme.AccentEmerald, 9.5),
                },
            };
            Grid.SetColumn(standoutMeta, 1);
            standoutHead.Children.Add(standoutMeta);

            var c = OriginTheme.Card(vi ? s.CategoryVi : s.CategoryEn, new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    standoutHead,
                    new TextBlock { Text = vi ? s.HeadlineVi : s.HeadlineEn, FontSize = 11, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    miniRadar,
                },
            });
            Grid.SetColumn(c, i);
            standoutsGrid.Children.Add(c);
        }

        return new StackPanel { Spacing = OriginTheme.SectionSpacing, Children = { radarRow, scatterCard, standoutsGrid } };
    }

    void BuildVaultPanel()
    {
        var list = new ListBox { MaxHeight = 200 };
        var titleBox = new TextBox { Watermark = Loc.T("Tactic title…", "Tên chiến thuật…"), Width = 220, Height = 30 };
        var descBox = new TextBox { Watermark = Loc.T("Notes…", "Ghi chú ngắn…"), Width = 240, Height = 30 };
        var msg = new TextBlock { FontSize = 12, Foreground = OriginTheme.TextMuted };

        void ReloadList() => list.ItemsSource = _state.TacticVault.List();
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<StoredTacticEntry>((t, _) =>
            t is null ? new TextBlock() : new TextBlock { Text = $"{t.Title} · {t.Formation} · {t.Preset} ({t.Notes.Count} {Loc.T("notes", "ghi chú")})", Foreground = OriginTheme.TextPrimary });

        var saveBtn = new Button { Content = Loc.T("Save Current Tactic", "Lưu chiến thuật hiện tại"), Height = 30, Classes = { "accent" } };
        saveBtn.Click += (_, _) =>
        {
            try
            {
                _state.TacticVault.SaveTactic(
                    "Shinryo",
                    titleBox.Text ?? "",
                    _state.SelectedFormationName,
                    _state.SelectedPreset.ToString(),
                    descBox.Text ?? "",
                    null,
                    null,
                    _state.SelectedMentality.ToString(),
                    _state.OptimizeRolesPerSlot,
                    _state.CustomSlotRoles.ToDictionary(kv => kv.Key, kv => kv.Value.UniqueKey));
                titleBox.Text = "";
                descBox.Text = "";
                ReloadList();
                msg.Text = Loc.T("Saved to local vault.", "Đã lưu vào thư viện nội bộ.");
            }
            catch (Exception ex) { msg.Text = ex.Message; }
        };

        var applyBtn = new Button { Content = Loc.T("Apply Selected", "Áp dụng chiến thuật đã chọn"), Height = 30 };
        applyBtn.Click += (_, _) =>
        {
            if (list.SelectedItem is not StoredTacticEntry entry) return;
            _state.SelectedFormationName = entry.Formation;
            _state.PinnedStarters.Clear();
            _state.ClearLiveInGameLineupFlag();
            _state.ExitSimulateInXi(silent: true, restorePreviousPins: false);
            if (Enum.TryParse<TacticalPresetKind>(entry.Preset, out var pk)) _state.SelectedPreset = pk;
            if (!string.IsNullOrWhiteSpace(entry.Mentality) && Enum.TryParse<TeamMentality>(entry.Mentality, out var ment))
                _state.SelectedMentality = ment;
            _state.OptimizeRolesPerSlot = entry.OptimizeRolesPerSlot;
            _state.CustomSlotRoles.Clear();
            if (entry.CustomSlotRoleKeys is { Count: > 0 })
            {
                foreach (var kv in entry.CustomSlotRoleKeys)
                {
                    if (RoleCatalog.All.FirstOrDefault(r => string.Equals(r.UniqueKey, kv.Value, StringComparison.OrdinalIgnoreCase)) is { } rd)
                        _state.CustomSlotRoles[kv.Key] = rd;
                }
            }
            _state.NotifyTacticsChanged();
        };

        var delBtn = new Button { Content = Loc.T("Delete", "Xóa"), Height = 30 };
        delBtn.Click += (_, _) =>
        {
            if (list.SelectedItem is not StoredTacticEntry entry) return;
            _state.TacticVault.DeleteTactic(entry.Id);
            ReloadList();
        };

        ReloadList();
        _vaultHost.Child = OriginTheme.Card(Loc.T($"Offline Local Tactic Vault (saved under {OriginPaths.DataDirectory})", $"Thư viện chiến thuật nội bộ (lưu cục bộ tại {OriginPaths.DataDirectory})"), new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { titleBox, descBox, saveBtn, applyBtn, delBtn } },
                msg,
                list,
            },
        });
    }

    async Task ExportDossierAsync()
    {
        if (_lastClub is null || _lastSum is null || _lastDeep is null) return;
        try
        {
            var top = TopLevel.GetTopLevel(this);
            if (top?.StorageProvider is null) return;
            var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = $"{_lastClub.ShortName}-{_lastSum.FormationName}-tactical-dossier.md".Replace(' ', '-'),
                DefaultExtension = "md",
                FileTypeChoices = [new FilePickerFileType("Markdown Dossier") { Patterns = ["*.md"] }],
            });
            if (file is null) return;
            string md = TacticsDossierExporter.ExportMarkdown(_lastClub, _lastSum, _lastDeep, _lastHub, Loc.IsVi);
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            await writer.WriteAsync(md);
            _state.NotifyToast(Loc.T($"Exported {file.Name}.", $"Đã xuất hồ sơ {file.Name}."));
        }
        catch (Exception ex)
        {
            _state.NotifyToast(Loc.T($"Export failed: {ex.Message}", $"Xuất hồ sơ thất bại: {ex.Message}"), isWarning: true);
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
            _state.ApplyLoadedFmf(probe);
            if (probe.HasDetectedHint)
            {
                string formLabel = probe.FormationName ?? _state.SelectedFormationName;
                string presetLabel = TacticalPresets.NameOf(probe.Preset ?? _state.SelectedPreset, Loc.IsVi);
                _state.NotifyToast(Loc.T(
                    $"Applied '{probe.FileName}' ({formLabel} · {presetLabel}).",
                    $"Đã áp dụng '{probe.FileName}' ({formLabel} · {presetLabel})."));
            }
            else
            {
                _state.NotifyToast(Loc.T(
                    $"Loaded '{probe.FileName}' — pick your Formation & Preset in the top bar if it wasn't auto-detected.",
                    $"Đã đọc '{probe.FileName}' — chọn Sơ đồ & Phong cách ở thanh trên nếu chưa tự nhận diện đúng sơ đồ."),
                    isWarning: true);
            }
        }
        catch (Exception ex)
        {
            _state.NotifyToast(Loc.T($"Could not read tactic file: {ex.Message}", $"Không đọc được file tactic: {ex.Message}"), isWarning: true);
        }
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
}
