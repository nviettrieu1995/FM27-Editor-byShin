using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Full FM27 Recruitment & Analytics Studio featuring 4 dedicated workflows:
/// (0) Multi-Condition Scout Filter & Focus Presets, (1) Squad Succession Planner,
/// (2) Interactive Data Hub Scatter Plot & Dual-Radar 1v1 Player Comparison,
/// (3) Recruitment Shortlists & Saved Focus Campaigns, paired with live FM27 Scout Report Card.
/// </summary>
public sealed class ScoutingHubView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;
    readonly Action<PlayerEntity>? _onTestInXi;
    readonly TabControl _tabs = new();
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };
    readonly ScoutReportCard _reportCard = new();

    EventHandler<SelectionChangedEventArgs>? _tabChangedHandler;
    int _savedTabIndex;
    bool _advancedExpanded;

    ScoutFilterSpec _spec = new() { MaxAge = 28, MinCa = 115, Limit = 150 };
    string _activePresetKey = "";
    IReadOnlyList<ScoutReport> _currentReports = [];
    ScoutReport? _selectedReport;
    IReadOnlyList<SquadPlannerSlot> _plannerSlots = [];
    ScoutScatterPreset _scatterPreset = ScoutScatterPreset.AgeVsPa;
    bool _compareMode;
    PlayerEntity? _compareA;
    PlayerEntity? _compareB;
    Action? _syncTabActions;
    Action<PositionSlot, RoleDefinition?, bool>? _applyFilterFromPlanner;
    Action<ScoutFilterSpec>? _applyCustomSpec;
    Action<PlayerEntity, PlayerEntity?>? _jumpToCompare;
    DispatcherTimer? _numDebounce;

    public ScoutingHubView(WorkspaceState state, Action<PlayerEntity> openPlayer, Action<PlayerEntity>? onTestInXi = null)
    {
        _state = state;
        _openPlayer = openPlayer;
        _onTestInXi = onTestInXi;
        BuildShell();
        RefreshAll();
        _state.WorldReloaded += RefreshAll;
        _state.TacticsStateChanged += RefreshAll;
    }

    public void Detach()
    {
        _numDebounce?.Stop();
        _numDebounce = null;
        _state.WorldReloaded -= RefreshAll;
        _state.TacticsStateChanged -= RefreshAll;
    }

    public void OpenSearchForSlot(PositionSlot slot, RoleDefinition? role = null, bool prioritizeYouth = false) =>
        _applyFilterFromPlanner?.Invoke(slot, role, prioritizeYouth);

    public void OpenSearchForNationWonderkids(string nationName) =>
        _applyCustomSpec?.Invoke(new ScoutFilterSpec
        {
            NationalityExact = nationName,
            MaxAge = 21,
            MinPa = 140,
            ExcludeUserClub = false,
            SortBy = ScoutSortBy.Pa,
            Limit = 150,
        });

    void BuildShell()
    {
        var masterDetail = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,356"),
            ColumnSpacing = OriginTheme.GridGutter,
            Children = { _tabs, SetCol(_reportCard, 1) },
        };
        Grid.SetRow(_kpiStrip, 1);
        Grid.SetRow(masterDetail, 2);

        Content = new Grid
        {
            Margin = OriginTheme.PageMargin,
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 12,
            Children =
            {
                OriginTheme.PageHeader(Loc.T("FM27 Recruitment & Analytics Studio", "Trung tâm Tuyển trạch & Phân tích FM27")),
                _kpiStrip,
                masterDetail,
            },
        };
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }

    void SelectReport(ScoutReport? report)
    {
        _selectedReport = report;
        var buckets = _state.ShortlistVault.LoadBuckets()
            .Select(b => (b.Id, b.Name))
            .ToArray();
        _reportCard.SetReport(
            report,
            _state.World.GameDate,
            onCompareVs: target =>
            {
                var club = _state.TargetClub;
                var squad = _state.SquadOf(club);
                var form = FormationCatalog.FindOrDefault(_state.SelectedFormationName);
                var sum = TacticsEngine.EvaluateSquad(squad, form, _state.SelectedPreset, _state.SelectedMentality, optimizeRolePerSlot: false);
                PositionSlot bestSlot = report?.BestSlot ?? Enum.GetValues<PositionSlot>().OrderByDescending(sl => target.GetPos(sl)).FirstOrDefault();
                PlayerEntity? starter = sum.Picks
                    .Where(pk => pk.Slot.Position == bestSlot && pk.Starter is not null && pk.Starter.Id != target.Id)
                    .OrderBy(pk => pk.StarterScore)
                    .Select(pk => pk.Starter)
                    .FirstOrDefault()
                    ?? squad.Where(p => p.Id != target.Id).OrderByDescending(p => p.Ca).FirstOrDefault()
                    ?? _state.World.Players.Where(p => p.Id != target.Id).OrderByDescending(p => p.Ca).FirstOrDefault();

                if (starter is not null)
                    _jumpToCompare?.Invoke(starter, target);
            },
            onAddShortlist: pl =>
            {
                _state.ShortlistVault.AddPlayer("primary", pl.Id);
                _state.NotifyToast(Loc.T($"Added {pl.DisplayName} to Primary Shortlist.", $"Đã thêm {pl.DisplayName} vào Shortlist chính."));
                RefreshKpiStripOnly();
                RebuildShortlistsViewOnly?.Invoke();
            },
            onOpenEditor: _openPlayer,
            onTestInXi: _onTestInXi,
            onPinCompare: (pl, slotB) =>
            {
                _state.PinForCompare(pl, slotB);
                _state.NotifyToast(Loc.T($"Pinned {pl.DisplayName} to Compare Tray.", $"Đã ghim {pl.DisplayName} vào khay so sánh A/B."));
            },
            shortlistBuckets: buckets,
            onAddToBucket: (pl, bucketId) =>
            {
                _state.ShortlistVault.AddPlayer(bucketId, pl.Id);
                string bName = buckets.FirstOrDefault(b => b.Id == bucketId).Name ?? bucketId;
                _state.NotifyToast(Loc.T($"Added {pl.DisplayName} to '{bName}'.", $"Đã thêm {pl.DisplayName} vào thư mục '{bName}'."));
                RefreshKpiStripOnly();
                RebuildShortlistsViewOnly?.Invoke();
            });
    }

    void InspectPlayer(PlayerEntity player, PositionSlot? focusSlot = null, RoleDefinition? focusRole = null)
    {
        var club = _state.TargetClub;
        var squad = _state.SquadOf(club);
        var form = FormationCatalog.FindOrDefault(_state.SelectedFormationName);
        var rep = ScoutingWorkbenchEngine.GenerateScoutReport(player, club, squad, form, _state.World.GameDate, focusSlot, focusRole);
        SelectReport(rep);
    }

    Action? RebuildShortlistsViewOnly;

    void RefreshKpiStripOnly()
    {
        var refDate = _state.World.GameDate;
        var club = _state.TargetClub;
        var squad = _state.SquadOf(club);
        var weakest = _plannerSlots.OrderBy(s => s.StarterScore).FirstOrDefault();
        long freeWage = club is not null ? Math.Max(0, club.WageBudgetWeeklyEur - Math.Max(club.WageUsedWeeklyEur, squad.Sum(p => (long)p.WageWeeklyEur))) : 0;
        int gradeACount = _currentReports.Count(r => r.Grade is "A+" or "A");
        int trackedIds = _state.ShortlistVault.LoadBuckets().SelectMany(b => b.PlayerIds).Distinct().Count();
        int focusCount = _state.ScoutFocusVault.LoadAll().Count;

        _kpiStrip.Children.Clear();
        _kpiStrip.Children.Add(OriginTheme.KpiTile(
            Loc.T("Top Priority Need", "Vị trí cần vá gấp"),
            weakest is null ? "—" : $"{weakest.Slot.Label} · {weakest.Role.ShortLabel}",
            weakest is not null && weakest.StarterScore < 75 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan,
            weakest?.Starter is { } ws ? $"{ws.DisplayName} ({weakest.StarterScore:0.0}{Loc.T(" pts", "đ")} · {weakest.StarterAge}{Loc.T("y", "t")})" : Loc.T("Vacant slot", "Đang thiếu người")));

        var kBud = OriginTheme.KpiTile(
            Loc.T("Club Budget & Wage", "Ngân sách & Quỹ lương"),
            club is not null ? $"€{club.TransferBudgetEur / 1_000_000.0:0.0}M" : "€0.0M",
            OriginTheme.AccentEmerald,
            club is not null ? Loc.T($"Wage headroom: +€{freeWage / 1000.0:N0}k/w", $"Lương còn dư: +€{freeWage / 1000.0:N0}k/w") : "");
        Grid.SetColumn(kBud, 1);
        _kpiStrip.Children.Add(kBud);

        var kGrade = OriginTheme.KpiTile(
            Loc.T("Grade A / A+ Targets", "Mục tiêu Grade A / A+"),
            gradeACount.ToString("N0"),
            OriginTheme.AccentViolet,
            Loc.T($"Out of {_currentReports.Count} scouted", $"Trên tổng {_currentReports.Count} mục tiêu lọc"));
        Grid.SetColumn(kGrade, 2);
        _kpiStrip.Children.Add(kGrade);

        var kTrack = OriginTheme.KpiTile(
            Loc.T("Shortlist & Focuses", "Shortlist & Chiến dịch"),
            $"{trackedIds} · {focusCount}",
            OriginTheme.AccentAmber,
            Loc.T("Tracked targets · Saved focuses", "Cầu thủ theo dõi · Chiến dịch lưu"));
        Grid.SetColumn(kTrack, 3);
        _kpiStrip.Children.Add(kTrack);
    }

    public void RefreshAll()
    {
        bool vi = Loc.IsVi;
        var refDate = _state.World.GameDate;
        var club = _state.TargetClub;
        var squad = _state.SquadOf(club);
        var formation = FormationCatalog.FindOrDefault(_state.SelectedFormationName);

        _plannerSlots = ScoutingWorkbenchEngine.BuildSquadPlanner(squad, formation, refDate);
        _currentReports = ScoutingWorkbenchEngine.Search(_state.World.Players, _spec, club, squad, formation, refDate);
        _compareA = _compareA is null ? null : _state.World.Players.FirstOrDefault(p => p.Id == _compareA.Id);
        _compareB = _compareB is null ? null : _state.World.Players.FirstOrDefault(p => p.Id == _compareB.Id);

        // ============================================================
        // TAB 0: MULTI-CONDITION SCOUT FILTER & RECRUITMENT FOCUS
        // ============================================================
        bool updatingUi = false;
        var presetsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var focusSaveBox = new TextBox { Watermark = Loc.T("Campaign name…", "Tên chiến dịch…"), Width = 140, Height = 28 };
        var saveFocusBtn = new Button { Content = Loc.T("Save Focus", "Lưu chiến dịch"), Classes = { "accent" }, Height = 28, FontSize = 11.5 };
        var resetFocusBtn = new Button { Content = Loc.T("Reset", "Đặt lại"), Classes = { "ghost" }, Height = 28, FontSize = 11.5 };

        var queryBox = new TextBox { Watermark = Loc.T("Name, club or nation…", "Tên cầu thủ, CLB, QT…"), Width = 152, Height = 30 };
        var posItems = new object[] { Loc.T("All Pos", "Mọi vị trí") }.Concat(Enum.GetValues<PositionSlot>().Cast<object>()).ToArray();
        var posCombo = new ComboBox
        {
            ItemsSource = posItems, SelectedIndex = 0, Width = 112, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
                new TextBlock { Text = v is PositionSlot ps ? EnumCatalog.ShortPosCode(ps) : v?.ToString() ?? "", FontSize = 12 }),
        };
        var roleCombo = new ComboBox
        {
            ItemsSource = new object[] { Loc.T("Auto Role", "Vai trò Tự động") }, SelectedIndex = 0, Width = 152, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
                new TextBlock { Text = v is RoleDefinition r ? r.DisplayName(vi) : v?.ToString() ?? "", FontSize = 11.5 }),
        };

        NumericUpDown SmallNum(int min, int max, int val, double w = 52) => new()
        {
            Minimum = min, Maximum = max, Value = val, FormatString = "0",
            Width = w, Height = 30, ShowButtonSpinner = false,
            HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(2),
        };

        var minAgeBox = SmallNum(15, 45, _spec.MinAge, 46);
        var maxAgeBox = SmallNum(15, 45, _spec.MaxAge, 46);
        var minCaBox = SmallNum(1, 200, _spec.MinCa, 52);
        var minPaBox = SmallNum(1, 200, _spec.MinPa, 52);
        var maxPriceBox = SmallNum(0, 400, 0, 56);

        var contractItems = new (ContractFilterMode Mode, string Label)[]
        {
            (ContractFilterMode.Any, Loc.T("Any Contract", "Mọi HĐ")),
            (ContractFilterMode.Bosman6Months, Loc.T("Bosman ≤6m", "Bosman ≤6th")),
            (ContractFilterMode.Expiring12Months, Loc.T("Expiring ≤12m", "Sắp hết ≤12th")),
            (ContractFilterMode.FreeAgentOnly, Loc.T("Free Agent €0", "Tự do 0€")),
        };
        var contractCombo = new ComboBox
        {
            ItemsSource = contractItems, SelectedIndex = 0, Width = 120, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(ContractFilterMode Mode, string Label)>((x, _) =>
                new TextBlock { Text = x.Label, FontSize = 11.5 }),
        };

        var footItems = new (FootPreferenceMode Mode, string Label)[]
        {
            (FootPreferenceMode.Any, Loc.T("Any Foot", "Mọi chân")),
            (FootPreferenceMode.LeftPreferred, Loc.T("Left ≥15", "Chân trái ≥15")),
            (FootPreferenceMode.RightPreferred, Loc.T("Right ≥15", "Chân phải ≥15")),
            (FootPreferenceMode.BothFeet, Loc.T("Both Feet", "Hai chân ≥15")),
        };
        var footCombo = new ComboBox
        {
            ItemsSource = footItems, SelectedIndex = 0, Width = 104, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(FootPreferenceMode Mode, string Label)>((x, _) =>
                new TextBlock { Text = x.Label, FontSize = 11.5 }),
        };
        var excludeClubCheck = new CheckBox { Content = Loc.T("External Only", "Ngoài CLB"), IsChecked = _spec.ExcludeUserClub, VerticalAlignment = VerticalAlignment.Center };

        // Hidden attributes + Multi-Attribute + 63 Trait row
        var minConsBox = SmallNum(0, 20, _spec.MinConsistency, 46);
        var minImpBox = SmallNum(0, 20, _spec.MinImportantMatches, 46);
        var maxInjBox = SmallNum(1, 20, _spec.MaxInjuryProneness, 46);
        var minProBox = SmallNum(0, 20, _spec.MinProfessionalism, 46);

        var attrPicker = new ComboBox
        {
            ItemsSource = Enum.GetValues<Attr>(), SelectedItem = Attr.Pace, Width = 132, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<Attr>((a, _) =>
                new TextBlock { Text = vi ? EnumCatalog.AttrName(a).Vi : EnumCatalog.AttrName(a).En, FontSize = 11.5 }),
        };
        var attrValBox = SmallNum(1, 20, 15, 46);
        var addAttrRuleBtn = new Button { Content = Loc.T("+ Attr", "+ ĐK chỉ số"), Height = 30, FontSize = 11.5 };

        var traitPickerItems = new object[] { Loc.T("All 63 Traits", "Mọi Trait (63)") }.Concat(EnumCatalog.AllTraits.Cast<object>()).ToArray();
        var traitPicker = new ComboBox
        {
            ItemsSource = traitPickerItems, SelectedIndex = 0, Width = 165, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
                new TextBlock { Text = v is TraitFlag tf ? (vi ? EnumCatalog.TraitName(tf).Vi : EnumCatalog.TraitName(tf).En) : v?.ToString() ?? "", FontSize = 11.5 }),
        };
        var addTraitBtn = new Button { Content = Loc.T("+ Trait", "+ Trait"), Height = 30, FontSize = 11.5 };

        var sortItems = new (ScoutSortBy Sort, string Label)[]
        {
            (ScoutSortBy.GradeScore, Loc.T("Sort: Grade A+", "Xếp: Grade A+")),
            (ScoutSortBy.Pa, Loc.T("Sort: PA", "Xếp: PA cao")),
            (ScoutSortBy.Ca, Loc.T("Sort: CA", "Xếp: CA cao")),
            (ScoutSortBy.Headroom, Loc.T("Sort: Potential +", "Xếp: Tiềm năng +")),
            (ScoutSortBy.CurrentRating, Loc.T("Sort: Role Fit", "Xếp: Hợp vai trò")),
            (ScoutSortBy.PriceAsc, Loc.T("Sort: Cheapest", "Xếp: Giá rẻ nhất")),
            (ScoutSortBy.AgeAsc, Loc.T("Sort: Youngest", "Xếp: Trẻ nhất")),
        };
        var sortCombo = new ComboBox
        {
            ItemsSource = sortItems, SelectedIndex = 0, Width = 136, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(ScoutSortBy Sort, string Label)>((x, _) =>
                new TextBlock { Text = x.Label, FontSize = 11.5 }),
        };
        var scoutCountPill = OriginTheme.Pill("0", OriginTheme.AccentEmerald, 11);

        var activeConditionsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var scoutGrid = new DataGrid
        {
            IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, CanUserResizeColumns = true,
            RowHeight = 36, MinHeight = 290, BorderThickness = new Thickness(0),
        };
        scoutGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Grade", "Hạng"), Binding = new Binding(nameof(ScoutRowVm.GradeText)), SortMemberPath = nameof(ScoutRowVm.GradeSort), Width = new DataGridLength(72) });
        scoutGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding(nameof(ScoutRowVm.PlayerText)), Width = new DataGridLength(1.2, DataGridLengthUnitType.Star), MinWidth = 145 });
        scoutGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Age", "Tuổi"), nameof(ScoutRowVm.Age), 68));
        scoutGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding(nameof(ScoutRowVm.Club)), Width = new DataGridLength(106) });
        scoutGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Stars · CA/PA", "Sao · CA/PA"), Binding = new Binding(nameof(ScoutRowVm.StarsText)), SortMemberPath = nameof(ScoutRowVm.CaSort), Width = new DataGridLength(128) });
        scoutGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Rating %", "TT/TN"), nameof(ScoutRowVm.RatingText), 88, nameof(ScoutRowVm.RatingSort)));
        scoutGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Est. € / Exp", "Giá / HĐ"), nameof(ScoutRowVm.MarketText), 132, nameof(ScoutRowVm.PriceSort)));
        scoutGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Hidden (3)", "Ẩn (3)"), nameof(ScoutRowVm.HiddenText), 84, nameof(ScoutRowVm.HiddenSort)));

        var scatterChart = new PlayerScoutScatterChart();
        Action? refreshScatterView = null;

        void RebuildRoleDropdownForSlot(PositionSlot? slot)
        {
            updatingUi = true;
            if (slot is PositionSlot ps)
            {
                var roles = RoleCatalog.ForSlot(ps).Cast<object>().Prepend(Loc.T("Auto Best Role", "Vai trò Tự động")).ToArray();
                roleCombo.ItemsSource = roles;
                int matchIdx = 0;
                if (!string.IsNullOrWhiteSpace(_spec.RoleKey))
                {
                    for (int i = 1; i < roles.Length; i++)
                        if (roles[i] is RoleDefinition rd && rd.UniqueKey == _spec.RoleKey) { matchIdx = i; break; }
                }
                roleCombo.SelectedIndex = matchIdx;
            }
            else
            {
                roleCombo.ItemsSource = new object[] { Loc.T("Auto Best Role", "Vai trò Tự động") };
                roleCombo.SelectedIndex = 0;
            }
            updatingUi = false;
        }

        void SyncControlsFromSpec()
        {
            updatingUi = true;
            queryBox.Text = _spec.NameOrClubQuery;
            posCombo.SelectedIndex = _spec.Position is PositionSlot ps ? Array.IndexOf(Enum.GetValues<PositionSlot>(), ps) + 1 : 0;
            updatingUi = false;
            RebuildRoleDropdownForSlot(_spec.Position);
            updatingUi = true;
            minAgeBox.Value = _spec.MinAge;
            maxAgeBox.Value = _spec.MaxAge;
            minCaBox.Value = _spec.MinCa;
            minPaBox.Value = _spec.MinPa;
            maxPriceBox.Value = _spec.MaxPriceEur.HasValue ? (int)(_spec.MaxPriceEur.Value / 1_000_000L) : 0;
            contractCombo.SelectedIndex = Array.FindIndex(contractItems, x => x.Mode == _spec.ContractMode) is var ci && ci >= 0 ? ci : 0;
            footCombo.SelectedIndex = Array.FindIndex(footItems, x => x.Mode == _spec.FootMode) is var fi && fi >= 0 ? fi : 0;
            excludeClubCheck.IsChecked = _spec.ExcludeUserClub;
            minConsBox.Value = _spec.MinConsistency;
            minImpBox.Value = _spec.MinImportantMatches;
            maxInjBox.Value = _spec.MaxInjuryProneness;
            minProBox.Value = _spec.MinProfessionalism;
            sortCombo.SelectedIndex = Array.FindIndex(sortItems, x => x.Sort == _spec.SortBy) is var si && si >= 0 ? si : 0;
            updatingUi = false;
        }

        Action<bool>? syncAdvVisibility = null;

        void RebuildPresetChips()
        {
            presetsWrap.Children.Clear();
            foreach (var preset in ScoutingWorkbenchEngine.BuiltInFocusPresets)
            {
                bool active = _activePresetKey == preset.Key;
                var btn = new Button
                {
                    Content = vi ? preset.NameVi : preset.NameEn,
                    Classes = { active ? "chip-active" : "chip" },
                    Height = 26,
                };
                ToolTip.SetTip(btn, vi ? preset.SummaryVi : preset.SummaryEn);
                ScoutFocusPreset cap = preset;
                btn.Click += (_, _) =>
                {
                    _activePresetKey = cap.Key;
                    _spec = cap.Spec.Clone();
                    SyncControlsFromSpec();
                    syncAdvVisibility?.Invoke(true);
                    RebuildPresetChips();
                    _tabs.SelectedIndex = 0;
                    RunScoutSearch();
                };
                presetsWrap.Children.Add(btn);
            }
            presetsWrap.Children.Add(focusSaveBox);
            presetsWrap.Children.Add(saveFocusBtn);
            presetsWrap.Children.Add(resetFocusBtn);
        }

        void RebuildActiveConditionChips()
        {
            activeConditionsWrap.Children.Clear();
            if (!string.IsNullOrWhiteSpace(_spec.NationalityExact))
            {
                var natChip = new Button
                {
                    Content = $"{Loc.T("Nation", "Quốc tịch")}: {_spec.NationalityExact} ✕",
                    Classes = { "chip" },
                    Height = 24,
                    FontSize = 11,
                    BorderBrush = OriginTheme.AccentEmerald,
                    Foreground = OriginTheme.AccentEmerald,
                };
                natChip.Click += (_, _) => { _spec.NationalityExact = ""; _activePresetKey = ""; RunScoutSearch(); };
                activeConditionsWrap.Children.Add(natChip);
            }
            foreach (var rule in _spec.AttrRules.ToArray())
            {
                string label = $"{(vi ? EnumCatalog.AttrName(rule.Attribute).Vi : EnumCatalog.AttrName(rule.Attribute).En)} ≥ {rule.MinValue} ✕";
                var chip = new Button { Content = label, Classes = { "chip-active" }, Height = 24, FontSize = 11 };
                AttrFilterRule capRule = rule;
                chip.Click += (_, _) => { _spec.AttrRules.Remove(capRule); _activePresetKey = ""; RunScoutSearch(); };
                activeConditionsWrap.Children.Add(chip);
            }
            foreach (var tf in EnumCatalog.AllTraits)
            {
                if ((_spec.RequiredTraits & tf) != tf) continue;
                string label = $"Trait: {(vi ? EnumCatalog.TraitName(tf).Vi : EnumCatalog.TraitName(tf).En)} ✕";
                var chip = new Button
                {
                    Content = label, Classes = { "chip" }, Height = 24, FontSize = 11,
                    BorderBrush = OriginTheme.AccentViolet, Foreground = OriginTheme.AccentViolet,
                };
                TraitFlag capTf = tf;
                chip.Click += (_, _) => { _spec.RequiredTraits &= ~capTf; _activePresetKey = ""; RunScoutSearch(); };
                activeConditionsWrap.Children.Add(chip);
            }
            activeConditionsWrap.IsVisible = activeConditionsWrap.Children.Count > 0;
        }

        void BindScoutGridFromCurrentReports()
        {
            var rows = _currentReports.Select(r => new ScoutRowVm(
                r,
                r.GradeScore,
                r.Player.Ca,
                r.CurrentRatingPct,
                r.IndicativePriceEur,
                r.Player.GetAttr(Attr.Consistency) + r.Player.GetAttr(Attr.ImportantMatches) - r.Player.GetAttr(Attr.InjuryProneness),
                $"{r.Grade} ({r.GradeScore})",
                $"{r.Player.DisplayName} · {EnumCatalog.ShortPosCode(r.BestSlot)}",
                r.Player.AgeAt(refDate),
                r.Player.ClubName,
                $"{r.CurrentStars:0.0}★ · {r.Player.Ca}/{r.Player.Pa}",
                $"{r.CurrentRatingPct:0}% / {r.PotentialRatingPct:0}%",
                r.Player.ClubId == 0 ? Loc.T("Free 0€", "Tự do 0€") : $"{(vi ? r.PriceLabel : ScoutingAnalytics.FormatPriceLabel(r.Player, refDate, false))} · {r.Player.ContractExpiry:MM/yy}",
                $"{r.Player.GetAttr(Attr.Consistency)}/{r.Player.GetAttr(Attr.ImportantMatches)}/{r.Player.GetAttr(Attr.InjuryProneness)}")).ToArray();

            scoutGrid.ItemsSource = rows;
            if (scoutCountPill.Child is TextBlock tb)
                tb.Text = $"{rows.Length} {Loc.T("targets", "mục tiêu")}";
            RebuildActiveConditionChips();
            RefreshKpiStripOnly();
            refreshScatterView?.Invoke();

            if (rows.Length > 0)
            {
                int keepIdx = _selectedReport is { } prevSel
                    ? Array.FindIndex(rows, r => r.Report.Player.Id == prevSel.Player.Id)
                    : -1;
                int targetIdx = keepIdx >= 0 ? keepIdx : 0;
                scoutGrid.SelectedIndex = targetIdx;
                if (_tabs.SelectedIndex == 0)
                    SelectReport(rows[targetIdx].Report);
            }
            else if (_tabs.SelectedIndex == 0)
            {
                SelectReport(null);
            }
        }

        void RunScoutSearch()
        {
            if (updatingUi) return;
            _currentReports = ScoutingWorkbenchEngine.Search(_state.World.Players, _spec, _state.TargetClub, _state.SquadOf(_state.TargetClub), FormationCatalog.FindOrDefault(_state.SelectedFormationName), _state.World.GameDate);
            BindScoutGridFromCurrentReports();
        }

        _numDebounce?.Stop();
        _numDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        var timerRef = _numDebounce;
        timerRef.Tick += (_, _) =>
        {
            timerRef.Stop();
            PullSpecFromUiAndRun();
        };
        void SchedulePullSpecFromUi()
        {
            if (updatingUi) return;
            timerRef.Stop();
            timerRef.Start();
        }

        void PullSpecFromUiAndRun()
        {
            if (updatingUi) return;
            _activePresetKey = "";
            _spec.NameOrClubQuery = queryBox.Text ?? "";
            _spec.Position = posCombo.SelectedItem is PositionSlot ps ? ps : null;
            _spec.RoleKey = roleCombo.SelectedItem is RoleDefinition rd ? rd.UniqueKey : null;
            _spec.MinAge = (int)(minAgeBox.Value ?? 15);
            _spec.MaxAge = (int)(maxAgeBox.Value ?? 40);
            _spec.MinCa = (int)(minCaBox.Value ?? 1);
            _spec.MinPa = (int)(minPaBox.Value ?? 1);
            decimal priceM = maxPriceBox.Value ?? 0;
            _spec.MaxPriceEur = priceM > 0 ? (long)priceM * 1_000_000L : null;
            _spec.ContractMode = contractCombo.SelectedItem is ValueTuple<ContractFilterMode, string> ct ? ct.Item1 : ContractFilterMode.Any;
            _spec.FootMode = footCombo.SelectedItem is ValueTuple<FootPreferenceMode, string> ft ? ft.Item1 : FootPreferenceMode.Any;
            _spec.ExcludeUserClub = excludeClubCheck.IsChecked == true;
            _spec.MinConsistency = (int)(minConsBox.Value ?? 0);
            _spec.MinImportantMatches = (int)(minImpBox.Value ?? 0);
            _spec.MaxInjuryProneness = (int)(maxInjBox.Value ?? 20);
            _spec.MinProfessionalism = (int)(minProBox.Value ?? 0);
            _spec.SortBy = sortCombo.SelectedItem is ValueTuple<ScoutSortBy, string> sb ? sb.Item1 : ScoutSortBy.GradeScore;
            RebuildPresetChips();
            RunScoutSearch();
        }

        OriginTheme.BindDebouncedTextChanged(queryBox, PullSpecFromUiAndRun);
        posCombo.SelectionChanged += (_, _) =>
        {
            if (updatingUi) return;
            _spec.Position = posCombo.SelectedItem is PositionSlot ps ? ps : null;
            _spec.RoleKey = null;
            RebuildRoleDropdownForSlot(_spec.Position);
            PullSpecFromUiAndRun();
        };
        roleCombo.SelectionChanged += (_, _) => PullSpecFromUiAndRun();
        minAgeBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        maxAgeBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        minCaBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        minPaBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        maxPriceBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        contractCombo.SelectionChanged += (_, _) => PullSpecFromUiAndRun();
        footCombo.SelectionChanged += (_, _) => PullSpecFromUiAndRun();
        excludeClubCheck.IsCheckedChanged += (_, _) => PullSpecFromUiAndRun();
        minConsBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        minImpBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        maxInjBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        minProBox.ValueChanged += (_, _) => SchedulePullSpecFromUi();
        sortCombo.SelectionChanged += (_, _) => PullSpecFromUiAndRun();

        addAttrRuleBtn.Click += (_, _) =>
        {
            if (attrPicker.SelectedItem is not Attr a) return;
            int minVal = (int)(attrValBox.Value ?? 14);
            _spec.AttrRules.RemoveAll(r => r.Attribute == a);
            _spec.AttrRules.Add(new AttrFilterRule(a, minVal));
            _activePresetKey = "";
            RebuildPresetChips();
            RunScoutSearch();
        };
        addTraitBtn.Click += (_, _) =>
        {
            if (traitPicker.SelectedItem is not TraitFlag tf) return;
            _spec.RequiredTraits |= tf;
            _activePresetKey = "";
            RebuildPresetChips();
            RunScoutSearch();
        };
        resetFocusBtn.Click += (_, _) =>
        {
            _activePresetKey = "";
            _spec = new ScoutFilterSpec { MaxAge = 28, MinCa = 115, Limit = 150 };
            SyncControlsFromSpec();
            RebuildPresetChips();
            RunScoutSearch();
        };

        scoutGrid.SelectionChanged += (_, _) => { if (scoutGrid.SelectedItem is ScoutRowVm vm) SelectReport(vm.Report); };
        scoutGrid.DoubleTapped += (_, _) => { if (scoutGrid.SelectedItem is ScoutRowVm vm) _openPlayer(vm.Report.Player); };

        var row1Controls = new WrapPanel
        {
            ItemSpacing = 6, LineSpacing = 6,
            Children =
            {
                queryBox, posCombo, roleCombo,
                LabeledInline(Loc.T("Age", "Tuổi"), minAgeBox, maxAgeBox),
                LabeledOne("CA ≥", minCaBox),
                LabeledOne("PA ≥", minPaBox),
                sortCombo,
                scoutCountPill,
            },
        };
        bool HasAdvancedFilters() =>
            _spec.MaxPriceEur.HasValue || _spec.ContractMode != ContractFilterMode.Any || _spec.FootMode != FootPreferenceMode.Any
            || _spec.MinConsistency > 0 || _spec.MinImportantMatches > 0 || _spec.MaxInjuryProneness < 20
            || _spec.MinProfessionalism > 0 || _spec.AttrRules.Count > 0 || _spec.RequiredTraits != TraitFlag.None;

        var row2Controls = new WrapPanel
        {
            ItemSpacing = 6, LineSpacing = 6,
            IsVisible = _advancedExpanded || HasAdvancedFilters(),
            Children =
            {
                contractCombo,
                LabeledOne(Loc.T("€M ≤", "Giá≤M"), maxPriceBox),
                footCombo,
                excludeClubCheck,
                LabeledOne(Loc.T("Con ≥", "ỔĐ ≥"), minConsBox),
                LabeledOne(Loc.T("Big ≥", "TrL ≥"), minImpBox),
                LabeledOne(Loc.T("Inj ≤", "CT ≤"), maxInjBox),
                LabeledOne(Loc.T("Pro ≥", "CN ≥"), minProBox),
                attrPicker, attrValBox, addAttrRuleBtn,
                traitPicker, addTraitBtn,
            },
        };
        var toggleAdvBtn = new Button
        {
            Content = row2Controls.IsVisible
                ? Loc.T("▾ Hide Advanced Filters (Hidden / Traits / Price)", "▾ Ẩn lọc nâng cao (Chỉ số ẩn / 63 Traits / Giá)")
                : Loc.T("▸ Advanced Filters (Hidden / 63 Traits / Contract / Price)", "▸ Bộ lọc nâng cao (Chỉ số ẩn / 63 Traits / HĐ / Giá)"),
            Classes = { "chip" },
            Height = 26,
            FontSize = 11,
            Foreground = OriginTheme.AccentCyan,
        };
        syncAdvVisibility = expandIfFiltered =>
        {
            bool nextVis = expandIfFiltered ? (_advancedExpanded || HasAdvancedFilters()) : _advancedExpanded;
            row2Controls.IsVisible = nextVis;
            _advancedExpanded = nextVis;
            toggleAdvBtn.Content = nextVis
                ? Loc.T("▾ Hide Advanced Filters (Hidden / Traits / Price)", "▾ Ẩn lọc nâng cao (Chỉ số ẩn / 63 Traits / Giá)")
                : Loc.T("▸ Advanced Filters (Hidden / 63 Traits / Contract / Price)", "▸ Bộ lọc nâng cao (Chỉ số ẩn / 63 Traits / HĐ / Giá)");
        };
        toggleAdvBtn.Click += (_, _) =>
        {
            _advancedExpanded = !row2Controls.IsVisible;
            syncAdvVisibility(false);
        };
        row1Controls.Children.Add(toggleAdvBtn);

        var filterCard = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
            Child = new StackPanel
            {
                Spacing = 6,
                Children = { row1Controls, row2Controls, activeConditionsWrap },
            },
        };

        Grid.SetRow(filterCard, 1);
        Grid.SetRow(scoutGrid, 2);
        var tab0Grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 8,
            Children = { presetsWrap, filterCard, scoutGrid },
        };

        // ============================================================
        // TAB 1: FM27 SQUAD PLANNER (3-LAYER SUCCESSION MATRIX)
        // ============================================================
        int agingCount = _plannerSlots.Count(s => s.StarterAge >= 30);
        int expCount = _plannerSlots.Count(s => s.StarterMonthsLeft <= 12 && s.Starter is not null);
        int critCount = _plannerSlots.Count(s => s.HealthStatus is "Critical" or "Aging");

        var plannerSummaryStrip = new WrapPanel
        {
            ItemSpacing = 8, LineSpacing = 6,
            Children =
            {
                OriginTheme.Pill($"{formation.Name} · 11 {Loc.T("slots", "vị trí")}", OriginTheme.AccentCyan, 11.5),
                OriginTheme.Pill(Loc.T($"Healthy: {_plannerSlots.Count(s => s.HealthStatus == "Healthy")}/11", $"Ổn định: {_plannerSlots.Count(s => s.HealthStatus == "Healthy")}/11"), OriginTheme.AccentEmerald, 11.5),
                OriginTheme.Pill(Loc.T($"Aging ≥30y: {agingCount}", $"Già ≥30t: {agingCount}"), agingCount > 0 ? OriginTheme.AccentAmber : OriginTheme.TextMuted, 11.5),
                OriginTheme.Pill(Loc.T($"Expiring ≤12m: {expCount}", $"HĐ ≤12th: {expCount}"), expCount > 0 ? OriginTheme.AccentRed : OriginTheme.TextMuted, 11.5),
                OriginTheme.Pill(Loc.T($"Needs cover: {critCount}", $"Cần bổ sung: {critCount}"), critCount > 0 ? OriginTheme.AccentAmber : OriginTheme.TextMuted, 11.5),
            },
        };

        var plannerList = new StackPanel { Spacing = 6 };
        foreach (var item in _plannerSlots)
        {
            IBrush statusBrush = item.HealthStatus switch
            {
                "Healthy" => OriginTheme.AccentEmerald,
                "Critical" => OriginTheme.AccentRed,
                _ => OriginTheme.AccentAmber,
            };

            Control PersonCell(PlayerEntity? pl, string tag, string emptyMsg)
            {
                if (pl is null)
                    return new TextBlock { Text = emptyMsg, FontSize = 11.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };

                var btn = new Button
                {
                    Classes = { "ghost" },
                    Padding = new Thickness(6, 3),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Content = new StackPanel
                    {
                        Spacing = 1,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = pl.DisplayName,
                                FontSize = 12,
                                FontWeight = FontWeight.SemiBold,
                                Foreground = OriginTheme.TextPrimary,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                            },
                            new TextBlock
                            {
                                Text = $"{tag} · {pl.AgeAt(refDate)}{(vi ? "t" : "y")} · {pl.Ca}/{pl.Pa}",
                                FontSize = 10.5,
                                Foreground = OriginTheme.TextSecondary,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                            },
                        },
                    },
                };
                PlayerEntity cap = pl;
                PositionSlot capSlot = item.Slot.Position;
                RoleDefinition capRole = item.Role;
                btn.Click += (_, _) => InspectPlayer(cap, capSlot, capRole);
                return btn;
            }

            var scanBtn = new Button
            {
                Content = Loc.T("Scout Replacements →", "Quét thay thế →"),
                Classes = { "accent" },
                Height = 28,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
            };
            SquadPlannerSlot capItem = item;
            scanBtn.Click += (_, _) => _applyFilterFromPlanner?.Invoke(capItem.Slot.Position, capItem.Role, true);

            var rowGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("116,144,*,*,*,Auto"),
                ColumnSpacing = 8,
                Children =
                {
                    new StackPanel
                    {
                        Spacing = 2, VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = $"{item.Slot.Label} · {item.Role.ShortLabel}", FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan },
                            new TextBlock { Text = $"{item.StarterScore:0.0}{Loc.T(" pts", "đ")}", FontSize = 11, Foreground = OriginTheme.TextSecondary },
                        },
                    },
                    SetCol(OriginTheme.Pill(vi ? item.StatusVi : item.StatusEn, statusBrush, 10.5), 1),
                    SetCol(PersonCell(item.Starter, Loc.T("Starter", "Chính"), Loc.T("— Vacant —", "— Trống —")), 2),
                    SetCol(PersonCell(item.Backup, Loc.T("Backup", "Dự bị"), Loc.T("No backup", "Chưa có dự bị")), 3),
                    SetCol(PersonCell(item.YouthSuccessor, Loc.T("U21", "U21"), Loc.T("No U21", "Chưa có U21")), 4),
                    SetCol(scanBtn, 5),
                },
            };

            plannerList.Children.Add(new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 7),
                Child = rowGrid,
            });
        }

        var plannerHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("116,144,*,*,*,130"),
            ColumnSpacing = 8,
            Margin = new Thickness(10, 0, 10, 0),
            Children =
            {
                HeaderText(Loc.T("SLOT / ROLE", "VỊ TRÍ · VAI TRÒ")),
                SetCol(HeaderText(Loc.T("HEALTH", "TRẠNG THÁI")), 1),
                SetCol(HeaderText(Loc.T("YEAR 1 · STARTER", "MÙA 1 · ĐÁ CHÍNH")), 2),
                SetCol(HeaderText(Loc.T("YEAR 2 · BACKUP", "MÙA 2 · DỰ BỊ 1")), 3),
                SetCol(HeaderText(Loc.T("YEAR 3 · U21", "MÙA 3 · U21 KẾ CẬN")), 4),
                SetCol(HeaderText(Loc.T("ACTION", "THAO TÁC")), 5),
            },
        };

        var tab1Body = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 8,
            Children =
            {
                plannerSummaryStrip,
                SetRow(plannerHeader, 1),
                SetRow(new ScrollViewer { Content = plannerList }, 2),
            },
        };

        // ============================================================
        // TAB 2: DATA HUB SCATTER PLOT & 1v1 DUAL-RADAR COMPARE
        // ============================================================
        var tab2ModeWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        var scatterHost = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 8 };
        var compareHost = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), RowSpacing = 10 };
        var tab2ContentHost = new ContentControl();

        // 2A. Scatter Sub-view
        var scatterPresetWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var scatterPresetDefs = new (ScoutScatterPreset Preset, string Vi, string En)[]
        {
            (ScoutScatterPreset.AgeVsPa, "Tuổi vs Tiềm năng (PA)", "Age vs PA"),
            (ScoutScatterPreset.PriceVsRoleScore, "Giá €M vs Điểm Vai trò", "Price vs Role Fit"),
            (ScoutScatterPreset.CaVsPa, "CA Hiện tại vs PA", "Current CA vs PA"),
            (ScoutScatterPreset.ConsistencyVsBigMatches, "Ổn định vs Trận cầu lớn", "Consistency vs Big Matches"),
        };

        void RebuildScatterPresetChips()
        {
            scatterPresetWrap.Children.Clear();
            foreach (var (pr, lblVi, lblEn) in scatterPresetDefs)
            {
                bool active = _scatterPreset == pr;
                var b = new Button
                {
                    Content = vi ? lblVi : lblEn,
                    Classes = { active ? "chip-active" : "chip" },
                    Height = 26,
                };
                ScoutScatterPreset capPr = pr;
                b.Click += (_, _) => { _scatterPreset = capPr; RebuildScatterPresetChips(); refreshScatterView?.Invoke(); };
                scatterPresetWrap.Children.Add(b);
            }
            scatterPresetWrap.Children.Add(OriginTheme.Pill(Loc.T("Click dot to inspect", "Bấm vào điểm để xem báo cáo"), OriginTheme.AccentCyan, 10.5));
        }

        scatterChart.PlayerSelected += pl =>
        {
            var matched = _currentReports.FirstOrDefault(r => r.Player.Id == pl.Id);
            if (matched is not null) SelectReport(matched);
            else InspectPlayer(pl);
        };

        refreshScatterView = () =>
        {
            var summary = ScoutingWorkbenchEngine.BuildScatterPoints(_currentReports, _scatterPreset, _state.World.GameDate);
            scatterChart.UpdateFromSummary(summary, _selectedReport?.Player.Id);
        };

        RebuildScatterPresetChips();
        scatterHost.Children.Add(scatterPresetWrap);
        scatterHost.Children.Add(SetRow(scatterChart, 1));

        // 2B. 1v1 Compare Sub-view
        PlayerEntity[] BuildComparePool(IEnumerable<PlayerEntity> preferred)
        {
            var seen = new HashSet<int>();
            var list = new List<PlayerEntity>(120);
            void AddMany(IEnumerable<PlayerEntity> src, int take)
            {
                foreach (var x in src)
                {
                    if (list.Count >= 120) break;
                    if (seen.Add(x.Id)) { list.Add(x); if (--take <= 0) break; }
                }
            }
            AddMany(preferred, 60);
            AddMany(_currentReports.Select(r => r.Player), 50);
            AddMany(_state.World.Players.OrderByDescending(p => p.Ca), 40);
            return [.. list];
        }

        var poolA = BuildComparePool(squad.OrderByDescending(p => p.Ca));
        var poolB = BuildComparePool(_currentReports.Select(r => r.Player));
        _compareA ??= poolA.FirstOrDefault();
        _compareB ??= poolB.FirstOrDefault(p => _compareA is null || p.Id != _compareA.Id) ?? poolB.FirstOrDefault();

        var cmpPickerA = new ComboBox
        {
            ItemsSource = poolA, SelectedItem = _compareA, Width = 200, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
                p is null ? new TextBlock() : new TextBlock { Text = $"{p.DisplayName} · {p.PrimaryPositionCode()} ({p.Ca})", FontSize = 11.5 }),
        };
        var cmpPickerB = new ComboBox
        {
            ItemsSource = poolB, SelectedItem = _compareB, Width = 200, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
                p is null ? new TextBlock() : new TextBlock { Text = $"{p.DisplayName} · {p.PrimaryPositionCode()} ({p.Ca})", FontSize = 11.5 }),
        };
        var cmpSlotCombo = new ComboBox
        {
            ItemsSource = Enum.GetValues<PositionSlot>(),
            SelectedItem = _compareA is not null ? Enum.GetValues<PositionSlot>().OrderByDescending(sl => _compareA.GetPos(sl)).FirstOrDefault() : PositionSlot.Striker,
            Width = 96, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PositionSlot>((ps, _) =>
                new TextBlock { Text = EnumCatalog.ShortPosCode(ps), FontSize = 11.5 }),
        };
        var cmpRoleCombo = new ComboBox
        {
            Width = 175, Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RoleDefinition>((r, _) =>
                new TextBlock { Text = r?.DisplayName(vi) ?? "", FontSize = 11.5 }),
        };

        void SyncCompareRoles()
        {
            var sl = cmpSlotCombo.SelectedItem is PositionSlot ps ? ps : PositionSlot.Striker;
            var roles = RoleCatalog.ForSlot(sl);
            cmpRoleCombo.ItemsSource = roles;
            cmpRoleCombo.SelectedIndex = roles.Count > 0 ? 0 : -1;
        }
        SyncCompareRoles();

        var compareResultsScroll = new ScrollViewer();

        void RenderCompareReport()
        {
            if (_compareA is null || _compareB is null)
            {
                compareResultsScroll.Content = new TextBlock { Text = Loc.T("Select two players to compare.", "Chọn đủ 2 cầu thủ để so sánh."), Foreground = OriginTheme.TextMuted };
                return;
            }

            var sl = cmpSlotCombo.SelectedItem is PositionSlot ps ? ps : PositionSlot.Striker;
            var role = cmpRoleCombo.SelectedItem as RoleDefinition ?? RoleCatalog.DefaultForSlot(sl);
            var cmp = ScoutingWorkbenchEngine.CompareTwoPlayers(_compareA, _compareB, sl, role, refDate);

            var radar = new HexRadarChart
            {
                Axes = vi ? cmp.RadarAxesVi : cmp.RadarAxesEn,
                PrimaryValues = cmp.RadarValuesA,
                SecondaryValues = cmp.RadarValuesB,
                PrimaryLegend = cmp.PlayerA.DisplayName,
                SecondaryLegend = cmp.PlayerB.DisplayName,
                MaxScale = 20.0,
                PrimaryColor = ((SolidColorBrush)OriginTheme.AccentCyan).Color,
                SecondaryColor = ((SolidColorBrush)OriginTheme.AccentAmber).Color,
                MinHeight = 230,
            };

            string pAStr = ScoutingAnalytics.FormatPriceLabel(cmp.PlayerA, refDate, vi);
            string pBStr = ScoutingAnalytics.FormatPriceLabel(cmp.PlayerB, refDate, vi);
            double diffRole = Math.Round(cmp.RoleScoreB - cmp.RoleScoreA, 1);

            var verdictCard = OriginTheme.Card(Loc.T("HEAD-TO-HEAD SUMMARY", "TỔNG QUAN SO SÁNH 1V1"), new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    ComparePairBar(cmp.PlayerA.DisplayName, $"{cmp.RoleScoreA:0.0}{Loc.T(" pts", "đ")} · CA {cmp.PlayerA.Ca}/PA {cmp.PlayerA.Pa} · {pAStr}", OriginTheme.AccentCyan),
                    ComparePairBar(cmp.PlayerB.DisplayName, $"{cmp.RoleScoreB:0.0}{Loc.T(" pts", "đ")} · CA {cmp.PlayerB.Ca}/PA {cmp.PlayerB.Pa} · {pBStr}", OriginTheme.AccentAmber),
                    OriginTheme.Pill(
                        diffRole > 0.2
                            ? Loc.T($"{cmp.PlayerB.LastName} leads role fit by +{diffRole:0.0} pts", $"{cmp.PlayerB.LastName} nhỉnh hơn +{diffRole:0.0}đ vai trò {cmp.Role.ShortLabel}")
                            : diffRole < -0.2
                                ? Loc.T($"{cmp.PlayerA.LastName} leads role fit by +{Math.Abs(diffRole):0.0} pts", $"{cmp.PlayerA.LastName} nhỉnh hơn +{Math.Abs(diffRole):0.0}đ vai trò {cmp.Role.ShortLabel}")
                                : Loc.T("Virtually equal role suitability", "Cân tài cân sức ở vai trò này"),
                        diffRole >= 0 ? OriginTheme.AccentAmber : OriginTheme.AccentCyan, 11.5),
                },
            });

            var topSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 10 };
            topSplit.Children.Add(OriginTheme.Card("RADAR DNA (0–20)", radar));
            topSplit.Children.Add(SetCol(verdictCard, 1));

            var attrTableCard = OriginTheme.Card(Loc.T($"KEY ROLE ATTRIBUTES ({cmp.Role.ShortLabel})", $"CHỈ SỐ VAI TRÒ ({cmp.Role.ShortLabel})"), BuildCompareMetricTable(cmp.PlayerA.LastName, cmp.PlayerB.LastName, cmp.RoleAttributes, vi));
            var hiddenTableCard = OriginTheme.Card(Loc.T("HIDDEN & MENTAL RELIABILITY", "CHỈ SỐ ẨN & TÂM LÝ THI ĐẤU"), BuildCompareMetricTable(cmp.PlayerA.LastName, cmp.PlayerB.LastName, cmp.HiddenAttributes, vi));

            var midSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 10 };
            midSplit.Children.Add(attrTableCard);
            midSplit.Children.Add(SetCol(hiddenTableCard, 1));

            var traitsCard = OriginTheme.Card(Loc.T($"PLAYER TRAITS DIFF ({EnumCatalog.AllTraits.Count})", $"SO SÁNH TUYỆT KỸ / TRAITS ({EnumCatalog.AllTraits.Count})"), new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    TraitDiffLine($"{cmp.PlayerA.LastName}:", cmp.OnlyATraits, OriginTheme.AccentCyan, vi),
                    TraitDiffLine(Loc.T("Both share:", "Cả hai có:"), cmp.SharedTraits, OriginTheme.AccentEmerald, vi),
                    TraitDiffLine($"{cmp.PlayerB.LastName}:", cmp.OnlyBTraits, OriginTheme.AccentAmber, vi),
                },
            });

            compareResultsScroll.Content = new StackPanel
            {
                Spacing = 10,
                Children = { topSplit, midSplit, traitsCard },
            };
        }

        bool cmpUpdating = false;
        cmpPickerA.SelectionChanged += (_, _) => { if (!cmpUpdating && cmpPickerA.SelectedItem is PlayerEntity p) { _compareA = p; RenderCompareReport(); } };
        cmpPickerB.SelectionChanged += (_, _) => { if (!cmpUpdating && cmpPickerB.SelectedItem is PlayerEntity p) { _compareB = p; RenderCompareReport(); } };
        cmpSlotCombo.SelectionChanged += (_, _) => { if (!cmpUpdating) { SyncCompareRoles(); RenderCompareReport(); } };
        cmpRoleCombo.SelectionChanged += (_, _) => { if (!cmpUpdating) RenderCompareReport(); };

        var cmpControls = new WrapPanel
        {
            ItemSpacing = 8, LineSpacing = 6,
            Children =
            {
                new TextBlock { Text = "A:", FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, VerticalAlignment = VerticalAlignment.Center },
                cmpPickerA,
                new TextBlock { Text = "VS", FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "B:", FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentAmber, VerticalAlignment = VerticalAlignment.Center },
                cmpPickerB,
                cmpSlotCombo,
                cmpRoleCombo,
            },
        };
        compareHost.Children.Add(cmpControls);
        compareHost.Children.Add(SetRow(compareResultsScroll, 1));
        RenderCompareReport();

        void SwitchTab2Mode(bool isCompare)
        {
            _compareMode = isCompare;
            tab2ContentHost.Content = isCompare ? compareHost : scatterHost;
            tab2ModeWrap.Children.Clear();

            var sBtn = new Button
            {
                Content = Loc.T("Data Hub Scatter Plot", "Biểu đồ Data Hub (Scatter)"),
                Classes = { !_compareMode ? "chip-active" : "chip" },
                Height = 28,
            };
            sBtn.Click += (_, _) => SwitchTab2Mode(false);
            var cBtn = new Button
            {
                Content = Loc.T("1v1 Player Comparison (Dual Radar)", "So sánh 1v1 (Radar & Chỉ số ẩn)"),
                Classes = { _compareMode ? "chip-active" : "chip" },
                Height = 28,
            };
            cBtn.Click += (_, _) => SwitchTab2Mode(true);
            tab2ModeWrap.Children.Add(sBtn);
            tab2ModeWrap.Children.Add(cBtn);
            if (_compareMode) RenderCompareReport();
            else refreshScatterView();
        }
        SwitchTab2Mode(_compareMode);

        var tab2Body = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 8,
            Children = { tab2ModeWrap, SetRow(tab2ContentHost, 1) },
        };

        // ============================================================
        // TAB 3: SHORTLISTS & SAVED RECRUITMENT FOCUSES
        // ============================================================
        var focusesHost = new StackPanel { Spacing = 6 };
        var shortlistsHost = new StackPanel { Spacing = 8 };
        var newBucketBox = new TextBox { Watermark = Loc.T("New shortlist name…", "Tên Shortlist mới…"), Width = 180, Height = 30 };
        var createBucketBtn = new Button { Content = Loc.T("Create Shortlist", "Tạo Shortlist"), Classes = { "accent" }, Height = 30 };
        var exportJsonBtn = new Button { Content = Loc.T("Export JSON", "Xuất JSON"), Height = 30 };
        var exportCsvBtn = new Button { Content = Loc.T("Export CSV", "Xuất CSV"), Height = 30 };
        var slStatus = new TextBlock { FontSize = 11.5, Foreground = OriginTheme.AccentEmerald, VerticalAlignment = VerticalAlignment.Center };

        void RebuildFocusesList()
        {
            focusesHost.Children.Clear();
            var saved = _state.ScoutFocusVault.LoadAll();
            if (saved.Count == 0)
            {
                focusesHost.Children.Add(new TextBlock
                {
                    Text = Loc.T("No custom focuses saved yet. Build filters in Tab 1 and click 'Save Focus'.", "Chưa có chiến dịch tuyển trạch nào được lưu. Thiết lập bộ lọc ở tab 1 rồi bấm 'Lưu chiến dịch'."),
                    Foreground = OriginTheme.TextMuted,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                });
                return;
            }

            foreach (var f in saved)
            {
                var runBtn = new Button { Content = Loc.T("Run Filter →", "Chạy lại →"), Classes = { "accent" }, Height = 26, FontSize = 11 };
                var delBtn = new Button { Content = Loc.T("Delete", "Xóa"), Classes = { "ghost" }, Height = 26, FontSize = 11 };
                SavedScoutFocus capF = f;
                runBtn.Click += (_, _) =>
                {
                    _activePresetKey = "";
                    _spec = ScoutFilterSpec.FromJson(capF.SpecJson);
                    SyncControlsFromSpec();
                    syncAdvVisibility?.Invoke(true);
                    RebuildPresetChips();
                    _tabs.SelectedIndex = 0;
                    RunScoutSearch();
                };
                delBtn.Click += (_, _) =>
                {
                    _state.ScoutFocusVault.Delete(capF.Id);
                    RebuildFocusesList();
                    RefreshKpiStripOnly();
                };

                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 1, VerticalAlignment = VerticalAlignment.Center,
                            Children =
                            {
                                new TextBlock { Text = f.Name, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                                new TextBlock { Text = f.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), FontSize = 10.5, Foreground = OriginTheme.TextMuted },
                            },
                        },
                        SetCol(runBtn, 1),
                        SetCol(delBtn, 2),
                    },
                };
                focusesHost.Children.Add(new Border
                {
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(10, 6),
                    Child = row,
                });
            }
        }

        void RebuildShortlists()
        {
            shortlistsHost.Children.Clear();
            foreach (var bucket in _state.ShortlistVault.LoadBuckets())
            {
                var playersInBucket = _state.World.Players.Where(p => bucket.PlayerIds.Contains(p.Id)).ToArray();
                var delBtn = new Button { Content = Loc.T("Delete", "Xóa"), Height = 26, IsVisible = bucket.Id != "primary" };
                string bId = bucket.Id;
                delBtn.Click += (_, _) => { _state.ShortlistVault.DeleteBucket(bId); RebuildShortlists(); RefreshKpiStripOnly(); };

                Control body;
                if (playersInBucket.Length == 0)
                {
                    body = new TextBlock
                    {
                        Text = Loc.T("Empty shortlist. Click '+ Shortlist' in the right-hand FM27 Scout Report Card.", "Danh sách trống. Bấm '+ Shortlist' ở Phiếu Báo Cáo Tuyển Trạch bên phải để lưu mục tiêu."),
                        Foreground = OriginTheme.TextMuted,
                        FontSize = 12,
                        TextWrapping = TextWrapping.Wrap,
                    };
                }
                else
                {
                    var chips = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
                    foreach (var p in playersInBucket)
                    {
                        var removeBtn = new Button { Content = "×", Classes = { "ghost" }, Padding = new Thickness(4, 0), Height = 22, FontSize = 12 };
                        PlayerEntity capP = p;
                        removeBtn.Click += (_, _) => { _state.ShortlistVault.RemovePlayer(bId, capP.Id); RebuildShortlists(); RefreshKpiStripOnly(); };

                        var inspectBtn = new Button
                        {
                            Classes = { "chip" },
                            Height = 30,
                            Padding = new Thickness(6, 2, 8, 2),
                            Content = new StackPanel
                            {
                                Orientation = Orientation.Horizontal,
                                Spacing = 6,
                                Children =
                                {
                                    new PlayerPortraitControl(p, OriginTheme.ScoreBrush(p.Ca / 2.0), 22, showPositionBadge: false),
                                    new TextBlock { Text = $"{p.DisplayName} · {p.PrimaryPositionCode()} ({p.Ca}/{p.Pa})", VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 },
                                },
                            },
                        };
                        inspectBtn.Click += (_, _) => InspectPlayer(capP);

                        chips.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { inspectBtn, removeBtn } });
                    }
                    body = chips;
                }

                shortlistsHost.Children.Add(OriginTheme.Card($"{bucket.Name} ({playersInBucket.Length})", body, headerRight: delBtn));
            }
        }
        RebuildShortlistsViewOnly = RebuildShortlists;

        saveFocusBtn.Click += (_, _) =>
        {
            string name = string.IsNullOrWhiteSpace(focusSaveBox.Text)
                ? (_spec.Position is PositionSlot ps ? $"{EnumCatalog.ShortPosCode(ps)} Scout ({refDate:MM/yyyy})" : $"Scout {refDate:dd/MM/yyyy}")
                : focusSaveBox.Text.Trim();
            _state.ScoutFocusVault.Save(name, _spec.ToJson());
            focusSaveBox.Text = "";
            RebuildFocusesList();
            RefreshKpiStripOnly();
            _state.NotifyToast(Loc.T($"Saved focus '{name}'.", $"Đã lưu chiến dịch '{name}'."));
        };

        createBucketBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(newBucketBox.Text)) return;
            string name = newBucketBox.Text.Trim();
            _state.ShortlistVault.CreateBucket(name);
            newBucketBox.Text = "";
            RebuildShortlists();
            RefreshKpiStripOnly();
            _state.NotifyToast(Loc.T($"Created shortlist '{name}'.", $"Đã tạo shortlist '{name}'."));
        };

        async Task ExportAllBucketsAsync(bool asJson)
        {
            try
            {
                var buckets = _state.ShortlistVault.LoadBuckets();
                var orderedIds = new List<int>();
                var seenIds = new HashSet<int>();
                foreach (var bucket in buckets)
                {
                    foreach (int pid in bucket.PlayerIds)
                    {
                        if (seenIds.Add(pid))
                            orderedIds.Add(pid);
                    }
                }
                var byId = _state.World.Players.ToDictionary(p => p.Id);
                var playersInBuckets = orderedIds
                    .Select(id => byId.TryGetValue(id, out var p) ? p : null)
                    .OfType<PlayerEntity>()
                    .ToArray();

                string payload = asJson
                    ? ShortlistVault.ExportPlayersJson(playersInBuckets, refDate)
                    : ShortlistVault.ExportPlayersCsv(playersInBuckets, refDate);
                string ext = asJson ? "json" : "csv";
                string defaultName = $"shortlist-export.{ext}";

                if (TopLevel.GetTopLevel(this)?.StorageProvider is { } sp)
                {
                    var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
                    {
                        SuggestedFileName = defaultName,
                        DefaultExtension = ext,
                    });
                    if (file is null) return;
                    await using var stream = await file.OpenWriteAsync();
                    if (stream.CanSeek) stream.SetLength(0);
                    await using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
                    await writer.WriteAsync(payload);
                    slStatus.Text = $"{ext.ToUpperInvariant()} -> {file.Name} ({playersInBuckets.Length})";
                    _state.NotifyToast(Loc.T($"Exported Shortlist {ext.ToUpperInvariant()} ({file.Name}).", $"Đã xuất file Shortlist {ext.ToUpperInvariant()} ({file.Name})."));
                    return;
                }

                string path = OriginPaths.File(defaultName);
                OriginPaths.WriteTextAtomic(path, payload);
                slStatus.Text = $"{ext.ToUpperInvariant()} -> {path} ({playersInBuckets.Length})";
                _state.NotifyToast(Loc.T($"Exported Shortlist {ext.ToUpperInvariant()}.", $"Đã xuất file Shortlist {ext.ToUpperInvariant()}."));
            }
            catch (Exception ex)
            {
                _state.NotifyToast(Loc.T($"Shortlist export failed: {ex.Message}", $"Xuất Shortlist thất bại: {ex.Message}"), isWarning: true);
            }
        }

        exportJsonBtn.Click += async (_, _) => await ExportAllBucketsAsync(asJson: true);
        exportCsvBtn.Click += async (_, _) => await ExportAllBucketsAsync(asJson: false);

        RebuildFocusesList();
        RebuildShortlists();

        var tab3Body = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    OriginTheme.Card(Loc.T("Saved Recruitment Focus Campaigns", "Chiến dịch Tuyển trạch đã lưu (Recruitment Focus)"), focusesHost),
                    OriginTheme.Card(Loc.T("Scouting Shortlists & Export", "Danh sách theo dõi (Shortlists) & Xuất dữ liệu"), new StackPanel
                    {
                        Spacing = 10,
                        Children =
                        {
                            new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { newBucketBox, createBucketBtn, exportJsonBtn, exportCsvBtn, slStatus } },
                            shortlistsHost,
                        },
                    }),
                },
            },
        };

        // Cross-tab actions (from Squad Planner, Tactics & Nations Hub)
        _applyFilterFromPlanner = (slotPos, role, u26Only) =>
        {
            _activePresetKey = "";
            _spec = new ScoutFilterSpec
            {
                Position = slotPos,
                RoleKey = role?.UniqueKey,
                MaxAge = u26Only ? 26 : 34,
                MinCa = 120,
                ExcludeUserClub = true,
                SortBy = ScoutSortBy.GradeScore,
            };
            SyncControlsFromSpec();
            RebuildPresetChips();
            _tabs.SelectedIndex = 0;
            RunScoutSearch();
        };

        _applyCustomSpec = spec =>
        {
            _activePresetKey = "";
            _spec = spec;
            SyncControlsFromSpec();
            syncAdvVisibility?.Invoke(true);
            RebuildPresetChips();
            _tabs.SelectedIndex = 0;
            RunScoutSearch();
        };

        _jumpToCompare = (playerA, playerB) =>
        {
            cmpUpdating = true;
            _compareA = playerA;
            if (playerB is not null) _compareB = playerB;
            cmpPickerA.ItemsSource = BuildComparePool([playerA, .. squad.OrderByDescending(p => p.Ca)]);
            cmpPickerB.ItemsSource = BuildComparePool(playerB is not null ? [playerB, .. _currentReports.Select(r => r.Player)] : _currentReports.Select(r => r.Player));
            cmpPickerA.SelectedItem = _compareA;
            cmpPickerB.SelectedItem = _compareB;
            PositionSlot bestSlot = Enum.GetValues<PositionSlot>().OrderByDescending(sl => (_compareB ?? _compareA).GetPos(sl)).FirstOrDefault();
            cmpSlotCombo.SelectedItem = bestSlot;
            SyncCompareRoles();
            cmpUpdating = false;
            SwitchTab2Mode(true);
            _tabs.SelectedIndex = 2;
        };

        // Assemble Tabs (detach _tabChangedHandler first so clearing/adding Tab 0 never overwrites _savedTabIndex)
        if (_tabChangedHandler is not null)
            _tabs.SelectionChanged -= _tabChangedHandler;

        _tabs.Items.Clear();
        _tabs.Items.Add(new TabItem { Header = Loc.T("Scout Search", "Bộ lọc Tuyển trạch"), Content = OriginTheme.Card(Loc.T("Multi-Condition FM27 Scout Filter & Focuses", "Bộ lọc Đa điều kiện (Chỉ số thật · Chỉ số ẩn · 63 Traits)"), tab0Grid) });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Squad Planner", "Kế hoạch Đội hình"), Content = OriginTheme.Card(Loc.T("3-Year Depth & Succession Matrix", "Kế hoạch nhân sự & Kế cận theo 11 vị trí"), tab1Body) });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Analytics & 1v1", "Phân tích & So sánh"), Content = OriginTheme.Card(Loc.T("Data Hub Scatter Plot & Dual-Radar Comparison", "Biểu đồ Data Hub & So sánh 1v1 (Radar + Chỉ số ẩn)"), tab2Body) });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Shortlists & Focus", "Shortlist & Chiến dịch"), Content = tab3Body });
        _tabs.SelectedIndex = Math.Clamp(_savedTabIndex, 0, 3);

        SyncControlsFromSpec();
        RebuildPresetChips();
        BindScoutGridFromCurrentReports();

        _syncTabActions = () =>
        {
            switch (_tabs.SelectedIndex)
            {
                case 0:
                    var preserved = (scoutGrid.SelectedItem as ScoutRowVm)?.Report ?? _selectedReport ?? _currentReports.FirstOrDefault();
                    SelectReport(preserved);
                    break;
                case 1:
                    var wk = _plannerSlots.OrderBy(s => s.StarterScore).FirstOrDefault(s => s.Starter is not null);
                    if (wk?.Starter is not null) InspectPlayer(wk.Starter, wk.Slot.Position, wk.Role);
                    break;
                case 2:
                    if (_compareMode) RenderCompareReport();
                    else refreshScatterView();
                    break;
            }
        };

        _tabChangedHandler = (_, e) =>
        {
            if (!ReferenceEquals(e.Source, _tabs) || _tabs.SelectedIndex < 0) return;
            _savedTabIndex = _tabs.SelectedIndex;
            _syncTabActions?.Invoke();
        };
        _tabs.SelectionChanged += _tabChangedHandler;
        _syncTabActions();
    }

    static Control SetRow(Control c, int row) { Grid.SetRow(c, row); return c; }

    static TextBlock HeaderText(string text) => new()
    {
        Text = text, FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.6,
        Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center,
    };

    static Control LabeledOne(string label, Control c) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
        Children = { new TextBlock { Text = label, FontSize = 11.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center }, c },
    };

    static Control LabeledInline(string label, Control a, Control b) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 3, VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new TextBlock { Text = label, FontSize = 11.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
            a,
            new TextBlock { Text = "–", FontSize = 11.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
            b,
        },
    };

    static Control ComparePairBar(string name, string meta, IBrush accent) => new StackPanel
    {
        Spacing = 2,
        Children =
        {
            new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = accent },
            new TextBlock { Text = meta, FontSize = 11.5, Foreground = OriginTheme.TextSecondary },
        },
    };

    static Control BuildCompareMetricTable(string nameA, string nameB, IReadOnlyList<PlayerCompareMetric> rows, bool vi)
    {
        var panel = new StackPanel { Spacing = 4 };
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,46,46"), ColumnSpacing = 8 };
        head.Children.Add(new TextBlock { Text = vi ? "Chỉ số" : "Attribute", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted });
        var hA = new TextBlock { Text = nameA, FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(hA, 1); head.Children.Add(hA);
        var hB = new TextBlock { Text = nameB, FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentAmber, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(hB, 2); head.Children.Add(hB);
        panel.Children.Add(head);

        foreach (var r in rows)
        {
            bool aWins = r.LowerIsBetter ? r.ValueA < r.ValueB : r.ValueA > r.ValueB;
            bool bWins = r.LowerIsBetter ? r.ValueB < r.ValueA : r.ValueB > r.ValueA;
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,46,46"), ColumnSpacing = 8 };
            g.Children.Add(new TextBlock { Text = vi ? r.LabelVi : r.LabelEn, FontSize = 11.5, Foreground = OriginTheme.TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis });
            var vA = new TextBlock { Text = r.ValueA.ToString(), FontSize = 12, FontWeight = aWins ? FontWeight.Bold : FontWeight.Normal, Foreground = aWins ? OriginTheme.AccentCyan : OriginTheme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(vA, 1); g.Children.Add(vA);
            var vB = new TextBlock { Text = r.ValueB.ToString(), FontSize = 12, FontWeight = bWins ? FontWeight.Bold : FontWeight.Normal, Foreground = bWins ? OriginTheme.AccentAmber : OriginTheme.TextPrimary, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetColumn(vB, 2); g.Children.Add(vB);
            panel.Children.Add(g);
        }
        return panel;
    }

    static Control TraitDiffLine(string prefix, IReadOnlyList<TraitFlag> traits, IBrush accent, bool vi)
    {
        string body = traits.Count == 0
            ? Loc.T("None", "Không có")
            : string.Join(" · ", traits.Select(t => vi ? EnumCatalog.TraitName(t).Vi : EnumCatalog.TraitName(t).En));
        return new WrapPanel
        {
            ItemSpacing = 6, LineSpacing = 4,
            Children =
            {
                new TextBlock { Text = prefix, FontSize = 11.5, FontWeight = FontWeight.Bold, Foreground = accent },
                new TextBlock { Text = body, FontSize = 11.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
            },
        };
    }

    sealed record ScoutRowVm(
        ScoutReport Report,
        int GradeSort,
        short CaSort,
        double RatingSort,
        long PriceSort,
        int HiddenSort,
        string GradeText,
        string PlayerText,
        int Age,
        string Club,
        string StarsText,
        string RatingText,
        string MarketText,
        string HiddenText);
}
