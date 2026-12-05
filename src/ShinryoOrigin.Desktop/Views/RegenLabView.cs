using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ShinryoOrigin.Analytics.Regen;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Section 6: Regen Lab &amp; Academy Studio — Random Golden Generation (Club / Domestic),
/// Wonderkid Forge (Tier C-SS &amp; 64 Legends + exact Traits), and Newgen Database (~30% Legend Descendants).
/// </summary>
public sealed class RegenLabView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };

    TabControl _tabs = new();
    int _savedTabIndex;
    EventHandler<SelectionChangedEventArgs>? _tabChangedHandler;

    GoldenGenBatchResult? _lastGoldenGen;
    List<NewgenEntry> _newgenEntries = [];

    public RegenLabView(WorkspaceState state, Action<PlayerEntity> openPlayer)
    {
        _state = state;
        _openPlayer = openPlayer;
        _newgenEntries = _state.NewgenVault.LoadAll().ToList();
        bool hasLegacyStaleBatch = _newgenEntries.Count == 0
            || _newgenEntries.Any(e => e.FirstName.Contains("Jr.", StringComparison.OrdinalIgnoreCase))
            || _newgenEntries.Select(e => e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() < _newgenEntries.Count;
        if (hasLegacyStaleBatch && _state.World.Players.Count > 0)
        {
            _newgenEntries = NewgenDatabaseGenerator.GenerateBatch(
                new NewgenBatchOptions(Count: 40, LegendDescendantPct: 30, Seed: 2027),
                _state.World.GameDate).ToList();
            _state.NewgenVault.ReplaceAll(_newgenEntries);
        }

        BuildUi();
        _state.WorldReloaded += () =>
        {
            _savedTabIndex = _tabs.SelectedIndex;
            BuildUi();
        };
    }

    public void SelectTab(int index)
    {
        if (index >= 0 && index < _tabs.Items.Count)
            _tabs.SelectedIndex = index;
    }

    void BuildUi()
    {
        bool vi = Loc.IsVi;
        if (_tabChangedHandler is not null)
            _tabs.SelectionChanged -= _tabChangedHandler;

        RefreshKpis();

        // ============================================================
        // TAB 0: GOLDEN GENERATION (CLUB OR DOMESTIC NATION)
        // ============================================================
        GoldenGenScope ggScope = GoldenGenScope.Club;
        var clubs = _state.TopClubsForPicker(250);
        var nations = _state.World.Players
            .Select(p => p.NationalityName)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n)
            .ToArray();
        if (nations.Length == 0)
            nations = ["Italy", "England", "Spain", "France", "Germany", "Brazil", "Argentina", "Holland", "Portugal"];

        var ggScopeWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
        var ggClubCombo = new ComboBox
        {
            ItemsSource = clubs,
            SelectedItem = _state.TargetClub ?? clubs.FirstOrDefault(),
            MinWidth = 210,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ClubEntity>((c, _) =>
                new TextBlock { Text = c is null ? "" : $"{c.Name} ({c.NationName})" }),
        };
        var ggNationCombo = new ComboBox
        {
            ItemsSource = nations,
            SelectedItem = _state.TargetClub is { NationName.Length: > 0 } tc && nations.Contains(tc.NationName) ? tc.NationName : nations.FirstOrDefault(),
            MinWidth = 175,
            Height = 32,
            IsVisible = false,
        };
        var ggCountBox = new NumericUpDown { Minimum = 2, Maximum = 15, Value = 5, FormatString = "0", Width = 66, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ggAgeBox = new NumericUpDown { Minimum = 17, Maximum = 23, Value = 21, FormatString = "0", Width = 66, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ggLegendPctBox = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 10, Value = 60, FormatString = "0", Width = 68, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };

        var tierChoices = new object[]
        {
            Loc.T("Random C → SS", "Ngẫu nhiên C → SS"),
            WonderkidTier.SS,
            WonderkidTier.S,
            WonderkidTier.A,
            WonderkidTier.B,
            WonderkidTier.C,
        };
        var ggTierCombo = new ComboBox
        {
            ItemsSource = tierChoices,
            SelectedIndex = 0,
            MinWidth = 160,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
                new TextBlock { Text = v is WonderkidTier wt ? WonderkidTierCatalog.Get(wt).LabelVi : v?.ToString() ?? "" }),
        };
        var ggOptPers = new CheckBox { Content = Loc.T("Pro Personality & Hidden", "Tối ưu Tính cách ẩn"), IsChecked = true };
        var ggOptTraits = new CheckBox { Content = Loc.T("Apply Legend Traits", "Gán Traits chuẩn"), IsChecked = true };
        var ggStarterCa = new CheckBox { Content = Loc.T("Instant 1st-Team CA", "Đá chính được ngay"), IsChecked = false };
        var ggBannerText = new TextBlock
        {
            Text = Loc.T(
                "Pick Club or Domestic Nation, choose how many youth prospects to bless with Golden Generation potential, and forge them in 1 click.",
                "Chọn CLB hoặc Quốc gia nội địa để biến lứa cầu thủ trẻ hiện có thành Thế hệ Vàng mới (hạng C–SS & DNA Huyền thoại)."),
            FontSize = OriginTheme.TypeSm,
            Foreground = OriginTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
        };

        var ggGrid = MakeGrid();
        ggGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding(nameof(GoldenRowVm.Name)), Width = new DataGridLength(0.95, DataGridLengthUnitType.Star), MinWidth = 140 });
        ggGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Age", "Tuổi"), nameof(GoldenRowVm.Age), 64));
        ggGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding(nameof(GoldenRowVm.Club)), Width = new DataGridLength(90) });
        ggGrid.Columns.Add(OriginTheme.NumericColumn("CA", nameof(GoldenRowVm.CaDiff), 84));
        ggGrid.Columns.Add(OriginTheme.NumericColumn("PA", nameof(GoldenRowVm.PaDiff), 84));
        ggGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Tier / DNA", "Cấp / DNA"), Binding = new Binding(nameof(GoldenRowVm.Dna)), Width = new DataGridLength(225) });
        ggGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Role & Traits", "Vai trò · Traits"), Binding = new Binding(nameof(GoldenRowVm.RoleTraits)), Width = new DataGridLength(0.95, DataGridLengthUnitType.Star), MinWidth = 125 });

        void RefreshScopeChips()
        {
            ggScopeWrap.Children.Clear();
            foreach (var (sc, lbl) in new[]
            {
                (GoldenGenScope.Club, Loc.T("Target Club Youth", "Theo CLB mục tiêu")),
                (GoldenGenScope.DomesticNation, Loc.T("Domestic Nation Only", "Chỉ cầu thủ Trong nước")),
            })
            {
                bool active = ggScope == sc;
                var b = new Button
                {
                    Content = lbl,
                    Classes = { "chip" },
                    Height = 30,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    BorderBrush = active ? OriginTheme.AccentEmerald : OriginTheme.BorderSubtle,
                    Foreground = active ? OriginTheme.AccentEmerald : OriginTheme.TextSecondary,
                };
                var captured = sc;
                b.Click += (_, _) =>
                {
                    ggScope = captured;
                    ggClubCombo.IsVisible = ggScope == GoldenGenScope.Club;
                    ggNationCombo.IsVisible = ggScope == GoldenGenScope.DomesticNation;
                    RefreshScopeChips();
                };
                ggScopeWrap.Children.Add(b);
            }
        }
        RefreshScopeChips();

        void BindGoldenGenRows()
        {
            if (_lastGoldenGen is null)
            {
                ggGrid.ItemsSource = Array.Empty<GoldenRowVm>();
                return;
            }
            ggBannerText.Text = vi ? _lastGoldenGen.ScopeSummaryVi : _lastGoldenGen.ScopeSummaryEn;
            ggGrid.ItemsSource = _lastGoldenGen.Results.Select(r => new GoldenRowVm(
                r.Player,
                r.Player.DisplayName,
                r.Player.AgeAt(_state.World.GameDate),
                r.Player.ClubName,
                $"{r.CaBefore} → {r.CaAfter}",
                $"{r.PaBefore} → {r.PaAfter}",
                r.LegendName is not null ? $"Hạng {r.Tier} · {r.LegendName}" : $"Hạng {r.Tier}",
                $"{r.TopRoleLabel} · {r.AppliedTraitCount} Traits")).ToArray();
        }

        var runGgBtn = new Button { Content = Loc.T("Forge Golden Generation", "Tạo Thế hệ Vàng ngay"), Classes = { "accent" }, Height = 34 };
        runGgBtn.Click += (_, _) =>
        {
            var selClub = ggClubCombo.SelectedItem as ClubEntity ?? _state.TargetClub;
            string? selNat = ggNationCombo.SelectedItem as string;
            WonderkidTier? fixedTier = ggTierCombo.SelectedItem is WonderkidTier wt ? wt : null;
            _lastGoldenGen = WonderkidForge.GenerateGoldenGeneration(
                _state.World,
                new GoldenGenOptions(
                    Scope: ggScope,
                    TargetClubId: selClub?.Id ?? 0,
                    TargetNationName: selNat,
                    Count: (int)(ggCountBox.Value ?? 5),
                    MaxAge: (int)(ggAgeBox.Value ?? 21),
                    FixedTier: fixedTier,
                    LegendDnaPct: (int)(ggLegendPctBox.Value ?? 60),
                    OptimizePersonality: ggOptPers.IsChecked == true,
                    ApplyTraits: ggOptTraits.IsChecked == true,
                    ImmediateStarterCa: ggStarterCa.IsChecked == true),
                _state.LiveSession,
                _state.Ledger);
            BindGoldenGenRows();
            RefreshKpis();
            _state.NotifyToast(vi ? _lastGoldenGen.ScopeSummaryVi : _lastGoldenGen.ScopeSummaryEn);
        };
        ggGrid.DoubleTapped += (_, _) => { if (ggGrid.SelectedItem is GoldenRowVm row) _openPlayer(row.Player); };
        BindGoldenGenRows();

        var goldenGenBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new WrapPanel
                {
                    ItemSpacing = 10, LineSpacing = 8,
                    Children =
                    {
                        ggScopeWrap,
                        ggClubCombo,
                        ggNationCombo,
                        InlineLabeledBox(Loc.T("Count:", "Số lượng:"), ggCountBox),
                        InlineLabeledBox(Loc.T("Age ≤:", "Tuổi ≤:"), ggAgeBox),
                        ggTierCombo,
                        InlineLabeledBox(Loc.T("Legend DNA %:", "% DNA Huyền thoại:"), ggLegendPctBox),
                        runGgBtn,
                    },
                },
                new WrapPanel { ItemSpacing = 14, LineSpacing = 6, Children = { ggOptPers, ggOptTraits, ggStarterCa } },
                new Border
                {
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12, 8),
                    Child = ggBannerText,
                },
                ggGrid,
            },
        };

        // ============================================================
        // TAB 1: MAKE WONDERKID (TIERS C-SS OR 64 LEGENDS)
        // ============================================================
        var wkSearchBox = new TextBox { Watermark = Loc.T("Find player in save…", "Tìm cầu thủ trong save…"), MinWidth = 220, Height = 32 };
        var wkPlayerCombo = new ComboBox
        {
            MinWidth = 280,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
                new TextBlock { Text = p is null ? "" : $"{p.DisplayName} ({p.ClubName} · {p.PrimaryPositionCode()} · CA {p.Ca}/PA {p.Pa})" }),
        };
        void RefreshWkPlayerCombo()
        {
            string q = wkSearchBox.Text?.Trim() ?? "";
            var clubId = _state.TargetClub?.Id ?? 0;
            var matches = _state.World.Players
                .Where(p => string.IsNullOrWhiteSpace(q) || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) || p.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.ClubId == clubId ? 0 : 1)
                .ThenBy(p => p.AgeAt(_state.World.GameDate))
                .Take(60)
                .ToArray();
            wkPlayerCombo.ItemsSource = matches;
            if (matches.Length > 0) wkPlayerCombo.SelectedIndex = 0;
        }
        wkSearchBox.TextChanged += (_, _) => RefreshWkPlayerCombo();
        RefreshWkPlayerCombo();

        WonderkidTier wkTier = WonderkidTier.S;
        bool wkUseLegend = true;
        LegendTemplate wkLegend = LegendCatalog.All.FirstOrDefault(l => l.Key == "pirlo") ?? LegendCatalog.All[0];

        var wkTierWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        var wkModeWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        var wkLegendFilterBox = new TextBox
        {
            Watermark = Loc.T($"Filter {LegendCatalog.All.Count} legends…", $"Lọc {LegendCatalog.All.Count} huyền thoại…"),
            Width = 175,
            Height = 32,
        };
        var wkLegendCombo = new ComboBox
        {
            ItemsSource = LegendCatalog.All,
            SelectedItem = wkLegend,
            MinWidth = 310,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<LegendTemplate>((l, _) =>
                new TextBlock { Text = l is null ? "" : $"{EnumCatalog.ShortPosCode(l.PrimaryPosition)} · {l.Name} · {l.RoleCode} ({l.FavouredClub} · {l.Era.Split('·')[0].Trim()})" }),
        };
        void RefreshWkLegendList()
        {
            string lq = wkLegendFilterBox.Text?.Trim() ?? "";
            var filtered = string.IsNullOrWhiteSpace(lq)
                ? LegendCatalog.All
                : LegendCatalog.All.Where(l =>
                    l.Name.Contains(lq, StringComparison.OrdinalIgnoreCase)
                    || l.FavouredClub.Contains(lq, StringComparison.OrdinalIgnoreCase)
                    || l.NationalityName.Contains(lq, StringComparison.OrdinalIgnoreCase)
                    || EnumCatalog.ShortPosCode(l.PrimaryPosition).Contains(lq, StringComparison.OrdinalIgnoreCase)
                    || l.RoleCode.Contains(lq, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (filtered.Count == 0) filtered = LegendCatalog.All;
            wkLegendCombo.ItemsSource = filtered;
            wkLegendCombo.SelectedItem = filtered.FirstOrDefault(l => l.Key == wkLegend.Key) ?? filtered[0];
        }
        wkLegendFilterBox.TextChanged += (_, _) => RefreshWkLegendList();
        var wkPreviewBox = new Border
        {
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12),
        };
        var wkKeepPos = new CheckBox { Content = Loc.T("Keep original positions", "Giữ vị trí gốc"), IsChecked = false };
        var wkTraits = new CheckBox { Content = Loc.T("Apply exact Legend Traits", "Gán bộ Traits chuẩn"), IsChecked = true };
        var wkPers = new CheckBox { Content = Loc.T("Optimize Hidden Personality", "Tối ưu Tính cách ẩn"), IsChecked = true };
        var wkTwoFoot = new CheckBox { Content = Loc.T("Two-Footed 20/20", "Thuận 2 chân 20/20"), IsChecked = false };
        var wkStarter = new CheckBox { Content = Loc.T("Instant 1st-Team CA", "Đá chính được ngay"), IsChecked = false };
        var wkResultBanner = new TextBlock { FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.AccentEmerald, TextWrapping = TextWrapping.Wrap };

        void RefreshWkPreview()
        {
            var spec = WonderkidTierCatalog.Get(wkTier);
            if (!wkUseLegend)
            {
                wkPreviewBox.Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = $"{spec.LabelVi} · PA {spec.PaMin}–{spec.PaMax}", FontSize = OriginTheme.TypeSubhead, FontWeight = FontWeight.Bold, Foreground = new SolidColorBrush(Color.Parse(spec.AccentHex)) },
                        new TextBlock { Text = spec.SubtitleVi, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary },
                    },
                };
                return;
            }
            var traits = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
            foreach (TraitFlag tf in EnumCatalog.AllTraits)
            {
                if ((wkLegend.SignatureTraits & tf) == tf)
                    traits.Children.Add(OriginTheme.Pill(EnumCatalog.TraitName(tf).Vi, OriginTheme.AccentViolet, 10.5));
            }
            var topAttrs = wkLegend.PrimeAttributes
                .Where(kv => kv.Key != Attr.InjuryProneness && kv.Key != Attr.Dirtiness)
                .OrderByDescending(kv => kv.Value).Take(7)
                .Select(kv => $"{EnumCatalog.AttrName(kv.Key).Vi} {kv.Value}");

            wkPreviewBox.Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = $"{wkLegend.Name} ({wkLegend.RoleCode} · Tier {spec.Code} · PA {spec.PaMin}–{spec.PaMax})", FontSize = OriginTheme.TypeSubhead, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan },
                    new TextBlock { Text = vi ? wkLegend.BackstoryVi : wkLegend.BackstoryEn, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = $"{Loc.T("Key Attributes:", "Chỉ số DNA chính:")} {string.Join(" · ", topAttrs)}", FontSize = OriginTheme.TypeSm, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.AccentEmerald, TextWrapping = TextWrapping.Wrap },
                    traits,
                },
            };
        }

        void RefreshWkControls()
        {
            wkTierWrap.Children.Clear();
            foreach (var sp in WonderkidTierCatalog.All)
            {
                bool active = sp.Tier == wkTier;
                var col = Color.Parse(sp.AccentHex);
                var b = new Button
                {
                    Content = $"{sp.Code} (PA {sp.PaMin}+)",
                    Classes = { "chip" },
                    Height = 30,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    Foreground = active ? new SolidColorBrush(col) : OriginTheme.TextSecondary,
                    BorderBrush = active ? new SolidColorBrush(col) : OriginTheme.BorderSubtle,
                };
                var cap = sp.Tier;
                b.Click += (_, _) => { wkTier = cap; RefreshWkControls(); RefreshWkPreview(); };
                wkTierWrap.Children.Add(b);
            }
            wkModeWrap.Children.Clear();
            foreach (var (isLeg, lbl) in new[] { (false, Loc.T("By Tier C–SS", "Theo cấp C–SS")), (true, Loc.T($"Clone Legend DNA & Traits ({LegendCatalog.All.Count})", $"Theo Huyền thoại + Traits chuẩn ({LegendCatalog.All.Count})")) })
            {
                bool active = wkUseLegend == isLeg;
                var b = new Button
                {
                    Content = lbl,
                    Classes = { "chip" },
                    Height = 30,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    Foreground = active ? OriginTheme.AccentCyan : OriginTheme.TextSecondary,
                    BorderBrush = active ? OriginTheme.AccentCyan : OriginTheme.BorderSubtle,
                };
                bool cap = isLeg;
                b.Click += (_, _) =>
                {
                    wkUseLegend = cap;
                    wkLegendFilterBox.IsVisible = wkUseLegend;
                    wkLegendCombo.IsVisible = wkUseLegend;
                    RefreshWkControls();
                    RefreshWkPreview();
                };
                wkModeWrap.Children.Add(b);
            }
        }
        wkLegendCombo.SelectionChanged += (_, _) => { if (wkLegendCombo.SelectedItem is LegendTemplate lt) { wkLegend = lt; RefreshWkPreview(); } };
        RefreshWkControls();
        RefreshWkPreview();

        var applyWkBtn = new Button { Content = Loc.T("Apply Make Wonderkid", "Áp dụng Make Wonderkid"), Classes = { "accent" }, Height = 34 };
        applyWkBtn.Click += (_, _) =>
        {
            if (wkPlayerCombo.SelectedItem is not PlayerEntity target) return;
            var res = WonderkidForge.ApplyToPlayer(
                target,
                new MakeWonderkidOptions(
                    Tier: wkTier,
                    LegendKey: wkUseLegend ? wkLegend.Key : null,
                    KeepOriginalPositions: wkKeepPos.IsChecked == true,
                    ApplyTraits: wkTraits.IsChecked == true,
                    OptimizePersonality: wkPers.IsChecked == true,
                    TwoFooted: wkTwoFoot.IsChecked == true,
                    ImmediateStarterCa: wkStarter.IsChecked == true),
                _state.LiveSession,
                _state.Ledger);
            wkResultBanner.Text = Loc.T(
                $"Forged {target.DisplayName}: CA {res.CaBefore} -> {res.CaAfter}, PA {res.PaBefore} -> {res.PaAfter}, Role {res.TopRoleLabel} ({res.TopRoleScore:0.0}), {res.AppliedTraitCount} Traits.",
                $"Đã nâng cấp {target.DisplayName}: CA {res.CaBefore} → {res.CaAfter}, PA {res.PaBefore} → {res.PaAfter}, Vai trò {res.TopRoleLabel} ({res.TopRoleScore:0.0}đ), {res.AppliedTraitCount} Traits.");
            _state.NotifyToast(wkResultBanner.Text);
        };
        var openWkPlayerBtn = new Button { Content = Loc.T("Open Profile", "Mở hồ sơ cầu thủ"), Height = 34 };
        openWkPlayerBtn.Click += (_, _) => { if (wkPlayerCombo.SelectedItem is PlayerEntity target) _openPlayer(target); };

        var makeWonderkidBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { wkSearchBox, wkPlayerCombo, applyWkBtn, openWkPlayerBtn } },
                wkModeWrap,
                new WrapPanel { ItemSpacing = 10, LineSpacing = 8, Children = { wkTierWrap, wkLegendFilterBox, wkLegendCombo } },
                new WrapPanel { ItemSpacing = 14, LineSpacing = 6, Children = { wkKeepPos, wkTraits, wkPers, wkTwoFoot, wkStarter } },
                wkPreviewBox,
                wkResultBanner,
            },
        };

        // ============================================================
        // TAB 2: NEWGEN DATABASE & ~30% LEGEND DESCENDANTS
        // ============================================================
        var ngCountBox = new NumericUpDown { Minimum = 10, Maximum = 200, Increment = 10, Value = 50, FormatString = "0", Width = 70, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ngPctBox = new NumericUpDown { Minimum = 0, Maximum = 60, Increment = 5, Value = 30, FormatString = "0", Width = 68, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ngNationCombo = new ComboBox
        {
            ItemsSource = new object[] { Loc.T("All Nations", "Tất cả Quốc gia") }.Concat(nations.Cast<object>()).ToArray(),
            SelectedIndex = 0,
            MinWidth = 155,
            Height = 32,
        };
        var ngGoldenEraCheck = new CheckBox { Content = Loc.T("Golden Era (Higher PA)", "Kỷ nguyên Vàng (PA cao)"), IsChecked = false };
        var ngOnlyDescendants = new CheckBox { Content = Loc.T("Legend Descendants Only", "Chỉ hiện Hậu duệ Huyền thoại"), IsChecked = false };
        var ngSummaryPill = OriginTheme.Pill("0", OriginTheme.AccentViolet, 11);

        var ngGrid = MakeGrid();
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Newgen", "Cầu thủ Newgen"), Binding = new Binding(nameof(NewgenRowVm.Name)), Width = new DataGridLength(1.0, DataGridLengthUnitType.Star), MinWidth = 136 });
        ngGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Age", "Tuổi"), nameof(NewgenRowVm.Age), 64));
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Nation / Club", "Quốc gia · CLB"), Binding = new Binding(nameof(NewgenRowVm.Origin)), Width = new DataGridLength(148) });
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Pos", "Vị trí"), Binding = new Binding(nameof(NewgenRowVm.Pos)), Width = new DataGridLength(64) });
        ngGrid.Columns.Add(OriginTheme.NumericColumn("CA/PA", nameof(NewgenRowVm.CaPa), 82));
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Tier", "Hạng"), Binding = new Binding(nameof(NewgenRowVm.TierText)), Width = new DataGridLength(72) });
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Lineage", "Dòng dõi / Lịch sử"), Binding = new Binding(nameof(NewgenRowVm.Lineage)), Width = new DataGridLength(1.1, DataGridLengthUnitType.Star), MinWidth = 145 });

        var ngDetailCard = new Border
        {
            Width = 340,
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12),
        };

        void UpdateNewgenDetail(NewgenEntry? e)
        {
            if (e is null)
            {
                ngDetailCard.Child = new TextBlock { Text = Loc.T("Select a Newgen to inspect lineage & attributes.", "Chọn một Newgen để xem dòng dõi & bộ chỉ số."), Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
                return;
            }
            var traitsWrap = new WrapPanel { ItemSpacing = 5, LineSpacing = 5 };
            foreach (TraitFlag tf in EnumCatalog.AllTraits)
            {
                if ((e.Traits & tf) == tf)
                    traitsWrap.Children.Add(OriginTheme.Pill(EnumCatalog.TraitName(tf).Vi, OriginTheme.AccentViolet, 10));
            }
            if (traitsWrap.Children.Count == 0)
                traitsWrap.Children.Add(new TextBlock { Text = Loc.T("Organic base traits", "Tự phát triển trong game"), FontSize = OriginTheme.TypeXs, Foreground = OriginTheme.TextMuted });

            var topAttrs = EnumCatalog.StandardPlayerAttrs
                .Concat(e.PrimaryPosition == PositionSlot.Goalkeeper ? EnumCatalog.GoalkeeperAttrs : [])
                .Distinct()
                .OrderByDescending(a => e.Attributes[(int)a])
                .Take(6)
                .Select(a => $"{EnumCatalog.AttrName(a).Vi} {e.Attributes[(int)a]}");

            ngDetailCard.Child = new ScrollViewer
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = e.IsLegendDescendant ? Loc.T("LEGEND DESCENDANT DOSSIER", "HỒ SƠ HẬU DUỆ HUYỀN THOẠI") : Loc.T("ACADEMY NEWGEN PROFILE", "HỒ SƠ TÀI NĂNG TRẺ NEWGEN"), FontSize = 10.5, FontWeight = FontWeight.Bold, LetterSpacing = 0.6, Foreground = e.IsLegendDescendant ? OriginTheme.AccentAmber : OriginTheme.AccentCyan },
                        new TextBlock { Text = $"{e.FullName} ({e.AgeAt(_state.World.GameDate)}t)", FontSize = OriginTheme.TypeSubhead, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary },
                        new TextBlock { Text = $"{e.NationalityName} · {e.SuggestedClubName} · {e.PosCode} · {e.HeightCm}cm · CA {e.Ca}/PA {e.Pa}", FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                        e.IsLegendDescendant
                            ? OriginTheme.Pill(vi ? e.RelationshipLabelVi ?? "" : e.RelationshipLabelEn ?? "", OriginTheme.AccentAmber, 11)
                            : OriginTheme.Pill($"Tier {e.Tier}", OriginTheme.AccentCyan, 11),
                        new TextBlock { Text = vi ? e.BackstoryVi : e.BackstoryEn, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                        new TextBlock { Text = $"{Loc.T("Top Stats:", "Chỉ số nổi bật:")} {string.Join(" · ", topAttrs)}", FontSize = OriginTheme.TypeSm, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.AccentEmerald, TextWrapping = TextWrapping.Wrap },
                        new StackPanel
                        {
                            Spacing = 4,
                            Children =
                            {
                                new TextBlock { Text = Loc.T("INHERITED TRAITS:", "TUYỆT KỸ KẾ THỪA:"), FontSize = 10, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted },
                                traitsWrap,
                            },
                        },
                    },
                },
            };
        }

        void RefreshNewgenGrid()
        {
            var src = ngOnlyDescendants.IsChecked == true
                ? _newgenEntries.Where(x => x.IsLegendDescendant).ToList()
                : _newgenEntries;
            var rows = src.Select(e => new NewgenRowVm(
                e,
                e.FullName,
                e.AgeAt(_state.World.GameDate),
                $"{e.NationalityName} · {e.SuggestedClubName}",
                e.PosCode,
                $"{e.Ca}/{e.Pa}",
                e.Tier.ToString(),
                e.IsLegendDescendant ? (vi ? e.RelationshipLabelVi ?? "" : e.RelationshipLabelEn ?? "") : Loc.T("Homegrown Newgen", "Tài năng trẻ CLB"))).ToArray();
            ngGrid.ItemsSource = rows;
            int descTotal = _newgenEntries.Count(x => x.IsLegendDescendant);
            int pct = _newgenEntries.Count > 0 ? (int)Math.Round(100.0 * descTotal / _newgenEntries.Count) : 0;
            if (ngSummaryPill.Child is TextBlock pt)
                pt.Text = $"{_newgenEntries.Count} Newgen · {descTotal} hậu duệ ({pct}%)";
            if (rows.Length > 0)
            {
                ngGrid.SelectedIndex = 0;
                UpdateNewgenDetail(rows[0].Entry);
            }
            else
            {
                UpdateNewgenDetail(null);
            }
        }
        ngGrid.SelectionChanged += (_, _) => { if (ngGrid.SelectedItem is NewgenRowVm r) UpdateNewgenDetail(r.Entry); };
        ngOnlyDescendants.IsCheckedChanged += (_, _) => RefreshNewgenGrid();

        var genNgBtn = new Button { Content = Loc.T("Generate Newgen DB", "Tạo Database Newgen"), Classes = { "accent" }, Height = 32 };
        genNgBtn.Click += (_, _) =>
        {
            string? nat = ngNationCombo.SelectedIndex > 0 ? ngNationCombo.SelectedItem as string : null;
            _newgenEntries = NewgenDatabaseGenerator.GenerateBatch(
                new NewgenBatchOptions(
                    Count: (int)(ngCountBox.Value ?? 50),
                    NationFilter: nat,
                    LegendDescendantPct: (int)(ngPctBox.Value ?? 30),
                    GoldenEraDistribution: ngGoldenEraCheck.IsChecked == true),
                _state.World.GameDate).ToList();
            _state.NewgenVault.ReplaceAll(_newgenEntries);
            RefreshNewgenGrid();
            RefreshKpis();
            int descCount = _newgenEntries.Count(x => x.IsLegendDescendant);
            _state.NotifyToast(Loc.T(
                $"Generated {_newgenEntries.Count} Newgens ({descCount} Legend Descendants).",
                $"Đã tạo {_newgenEntries.Count} cầu thủ Newgen ({descCount} hậu duệ Huyền thoại)."));
        };

        var injectNgBtn = new Button { Content = Loc.T("Inject into Save Youth", "Cấy vào cầu thủ trẻ trong save"), Height = 32 };
        injectNgBtn.Click += (_, _) =>
        {
            var src = ngOnlyDescendants.IsChecked == true ? _newgenEntries.Where(x => x.IsLegendDescendant).ToArray() : _newgenEntries.ToArray();
            var res = NewgenDatabaseGenerator.InjectIntoLiveYouth(
                src,
                _state.World,
                _state.TargetClub?.Id ?? 0,
                _state.LiveSession,
                _state.Ledger,
                maxCount: 25);
            _state.NotifyToast(Loc.T(
                $"Injected {res.InjectedCount} Newgen DNA profiles into youth squad.",
                $"Đã cấy bộ chỉ số & Traits của {res.InjectedCount} Newgen vào lứa trẻ trong save."));
        };

        var exportXmlBtn = new Button { Content = Loc.T("Export FM Editor (.xml)", "Xuất FM Editor (.xml)"), Height = 32 };
        exportXmlBtn.Click += async (_, _) => await ExportFileAsync(
            "fm27-newgen-legends.xml",
            "xml",
            () => NewgenDatabaseGenerator.ExportFmEditorXml(_newgenEntries, _state.World.GameDate));

        var exportJsonBtn = new Button { Content = Loc.T("Export JSON", "Xuất JSON"), Height = 32 };
        exportJsonBtn.Click += async (_, _) => await ExportFileAsync(
            "fm27-newgen-legends.json",
            "json",
            () => NewgenDatabaseGenerator.ExportJson(_newgenEntries, _state.World.GameDate));

        RefreshNewgenGrid();

        var newgenSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,340"), ColumnSpacing = OriginTheme.GridGutter };
        newgenSplit.Children.Add(ngGrid);
        Grid.SetColumn(ngDetailCard, 1);
        newgenSplit.Children.Add(ngDetailCard);

        var newgenBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new WrapPanel
                {
                    ItemSpacing = 10, LineSpacing = 8,
                    Children =
                    {
                        InlineLabeledBox(Loc.T("Players:", "Số lượng:"), ngCountBox),
                        ngNationCombo,
                        InlineLabeledBox(Loc.T("Legend Descendants %:", "% Hậu duệ:"), ngPctBox),
                        ngGoldenEraCheck,
                        ngOnlyDescendants,
                        ngSummaryPill,
                    },
                },
                new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { genNgBtn, injectNgBtn, exportXmlBtn, exportJsonBtn } },
                newgenSplit,
            },
        };

        _tabs = new TabControl
        {
            Items =
            {
                new TabItem { Header = Loc.T("Golden Generation (Club / Nation)", "Thế hệ Vàng (CLB / Quốc gia)"), Content = OriginTheme.Card(Loc.T("Forge a Golden Generation", "Tạo lứa Thế hệ Vàng cho CLB hoặc Quốc gia"), goldenGenBody) },
                new TabItem { Header = Loc.T("Make Wonderkid (C–SS)", "Make Wonderkid (C–SS)"), Content = OriginTheme.Card(Loc.T("Transform Player into Tier C–SS or Football Legend", "Biến cầu thủ thành Wonderkid C–SS hoặc Bản sao Huyền thoại"), makeWonderkidBody) },
                new TabItem { Header = Loc.T("Newgen DB & Descendants (30%)", "Database Newgen & Hậu duệ (30%)"), Content = OriginTheme.Card(Loc.T("Custom Newgen Database with Legend Lineage", "Tạo Database Newgen mới có dòng dõi Huyền thoại"), newgenBody) },
            },
        };
        if (_savedTabIndex >= 0 && _savedTabIndex < 3)
            _tabs.SelectedIndex = _savedTabIndex;
        _tabChangedHandler = (_, e) =>
        {
            if (ReferenceEquals(e.Source, _tabs) && _tabs.SelectedIndex >= 0)
                _savedTabIndex = _tabs.SelectedIndex;
        };
        _tabs.SelectionChanged += _tabChangedHandler;

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = OriginTheme.PageMargin,
                Spacing = OriginTheme.SectionSpacing,
                Children =
                {
                    OriginTheme.PageHeader(
                        Loc.T("Regen Lab, Make Wonderkid & Legend Legacy", "Lò Đào tạo, Make Wonderkid & Di sản Huyền thoại"),
                        Loc.T($"Randomize Golden Generations, transform players via Tiers C–SS or {LegendCatalog.All.Count} Football Legends, and build Newgen databases with 30% Legend descendants.", $"Tạo Thế hệ Vàng CLB/Quốc gia, Make Wonderkid hạng C–SS chuẩn {LegendCatalog.All.Count} Huyền thoại (đủ Traits) & sinh Database Newgen có ~30% hậu duệ danh thủ.")),
                    _kpiStrip,
                    _tabs,
                },
            },
        };
    }

    void RefreshKpis()
    {
        int descCount = _newgenEntries.Count(x => x.IsLegendDescendant);
        int descPct = _newgenEntries.Count > 0 ? (int)Math.Round(100.0 * descCount / _newgenEntries.Count) : 30;
        _kpiStrip.Children.Clear();
        _kpiStrip.Children.Add(OriginTheme.KpiTile(
            Loc.T("LEGEND BLUEPRINTS", "HUYỀN THOẠI MẪU"),
            $"{LegendCatalog.All.Count} {Loc.T("legends", "danh thủ")}",
            OriginTheme.AccentCyan,
            Loc.T("Retro & Modern + exact Traits", "Cổ điển & Hiện đại + đúng Traits")));

        var k2 = OriginTheme.KpiTile(
            Loc.T("GOLDEN GENERATION", "THẾ HỆ VÀNG"),
            _lastGoldenGen is not null ? $"{_lastGoldenGen.ModifiedCount} {Loc.T("forged", "cầu thủ")}" : Loc.T("Ready", "Sẵn sàng"),
            OriginTheme.AccentEmerald,
            Loc.T("Club or Domestic · C–SS", "CLB hoặc Trong nước · C–SS"));
        Grid.SetColumn(k2, 1);
        _kpiStrip.Children.Add(k2);

        var k3 = OriginTheme.KpiTile(
            Loc.T("NEWGEN DATABASE", "DATABASE NEWGEN"),
            $"{_newgenEntries.Count} {Loc.T("players", "cầu thủ")}",
            OriginTheme.AccentViolet,
            Loc.T("Inject Youth or Export XML", "Cấy vào save / Xuất FM XML"));
        Grid.SetColumn(k3, 2);
        _kpiStrip.Children.Add(k3);

        var k4 = OriginTheme.KpiTile(
            Loc.T("LEGEND DESCENDANTS", "HẬU DUỆ HUYỀN THOẠI"),
            $"{descCount} ({descPct}%)",
            OriginTheme.AccentAmber,
            Loc.T("Surname, Club & Trait DNA", "Trùng họ, CLB gốc & Traits"));
        Grid.SetColumn(k4, 3);
        _kpiStrip.Children.Add(k4);
    }

    async Task ExportFileAsync(string defaultFileName, string extension, Func<string> buildContent)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } sp) return;
        var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = defaultFileName,
            DefaultExtension = extension,
        });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(buildContent());
        _state.NotifyToast(Loc.T($"Exported {file.Name}.", $"Đã xuất file {file.Name}."));
    }

    static StackPanel InlineLabeledBox(string label, Control box) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        VerticalAlignment = VerticalAlignment.Center,
        Children =
        {
            new TextBlock { Text = label, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center },
            box,
        },
    };

    static DataGrid MakeGrid() => new()
    {
        IsReadOnly = true,
        AutoGenerateColumns = false,
        CanUserSortColumns = true,
        RowHeight = 36,
        MinHeight = 320,
        MaxHeight = 400,
        BorderThickness = new Thickness(0),
    };

    sealed record GoldenRowVm(PlayerEntity Player, string Name, int Age, string Club, string CaDiff, string PaDiff, string Dna, string RoleTraits);
    sealed record NewgenRowVm(NewgenEntry Entry, string Name, int Age, string Origin, string Pos, string CaPa, string TierText, string Lineage);
}
