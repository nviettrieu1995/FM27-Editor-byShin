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
/// Make Wonderkid Studio (Tier C-SS &amp; 64 Legends + exact Traits), and Newgen Database (~30% Legend Descendants).
/// </summary>
public sealed class RegenLabView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;
    readonly Action _worldReloadedHandler;
    StackPanel _headerPills = new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        VerticalAlignment = VerticalAlignment.Center,
    };

    TabControl _tabs = new();
    int _savedTabIndex;
    EventHandler<SelectionChangedEventArgs>? _tabChangedHandler;
    Action<string>? _selectGoldenGenNation;

    GoldenGenBatchResult? _lastGoldenGen;
    List<NewgenEntry> _newgenEntries = [];

    public RegenLabView(WorkspaceState state, Action<PlayerEntity> openPlayer)
    {
        _state = state;
        _openPlayer = openPlayer;
        _newgenEntries = _state.NewgenVault.LoadAll().ToList();
        EnsureDefaultNewgens();

        BuildUi();
        _worldReloadedHandler = () =>
        {
            _lastGoldenGen = null;
            _savedTabIndex = _tabs.SelectedIndex;
            BuildUi();
        };
        _state.WorldReloaded += _worldReloadedHandler;
    }

    public void Detach() => _state.WorldReloaded -= _worldReloadedHandler;

    void EnsureDefaultNewgens()
    {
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
    }

    public void SelectTab(int index)
    {
        if (index >= 0 && index < _tabs.Items.Count)
            _tabs.SelectedIndex = index;
    }

    public void OpenGoldenGenerationForNation(string nationName)
    {
        _savedTabIndex = 0;
        SelectTab(0);
        _selectGoldenGenNation?.Invoke(nationName);
    }

    void BuildUi()
    {
        bool vi = Loc.IsVi;
        if (_tabChangedHandler is not null)
            _tabs.SelectionChanged -= _tabChangedHandler;

        Content = null;
        _headerPills = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        EnsureDefaultNewgens();
        RefreshHeaderPills();

        var clubs = _state.TopClubsForPicker(250);
        var nations = _state.World.Players
            .Select(p => p.NationalityName)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n)
            .ToArray();
        if (nations.Length == 0)
            nations = ["Italy", "England", "Spain", "France", "Germany", "Brazil", "Argentina", "Holland", "Portugal"];

        Control goldenGenBody = BuildGoldenGenTab(clubs, nations, vi);
        Control makeWonderkidBody = BuildMakeWonderkidTab(vi);
        Control newgenBody = BuildNewgenTab(nations, vi);

        _tabs = new TabControl
        {
            Items =
            {
                new TabItem { Header = Loc.T("Golden Generation (Club / Nation)", "Thế hệ Vàng (CLB / Quốc gia)"), Content = goldenGenBody },
                new TabItem { Header = Loc.T("Make Wonderkid (C–SS)", "Make Wonderkid (C–SS)"), Content = makeWonderkidBody },
                new TabItem { Header = Loc.T("Newgen DB & Descendants (30%)", "Database Newgen & Hậu duệ (30%)"), Content = newgenBody },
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
                Spacing = 12,
                Children =
                {
                    OriginTheme.PageHeader(
                        Loc.T("Regen Lab, Make Wonderkid & Legend Legacy", "Lò Đào tạo, Make Wonderkid & Di sản Huyền thoại"),
                        Loc.T(
                            $"Forge Golden Generations, upgrade players via {LegendCatalog.All.Count} Football Legends & 63 Traits, and manage custom Newgens.",
                            $"Tạo Thế hệ Vàng, nâng cấp cầu thủ chuẩn {LegendCatalog.All.Count} Huyền thoại (đủ Traits) & quản lý Database Newgen."),
                        _headerPills),
                    _tabs,
                },
            },
        };
    }

    Control BuildGoldenGenTab(IReadOnlyList<ClubEntity> clubs, string[] nations, bool vi)
    {
        GoldenGenScope ggScope = GoldenGenScope.Club;
        var ggScopeWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
        var clubList = clubs.ToList();
        if (_state.TargetClub is { } tcClub && clubList.All(c => c.Id != tcClub.Id))
            clubList.Insert(0, tcClub);
        var selectedClub = clubList.FirstOrDefault(c => c.Id == _state.TargetClub?.Id) ?? clubList.FirstOrDefault();

        var clubTpl = new Avalonia.Controls.Templates.FuncDataTemplate<ClubEntity>((c, _) =>
            new TextBlock { Text = c is null ? "" : $"{c.Name} ({c.NationName})", VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var ggClubCombo = new ComboBox
        {
            ItemsSource = clubList,
            SelectedItem = selectedClub,
            MinWidth = 220,
            Height = 32,
            ItemTemplate = clubTpl,
            SelectionBoxItemTemplate = clubTpl,
        };
        var ggNationCombo = new ComboBox
        {
            ItemsSource = nations,
            SelectedItem = _state.TargetClub is { NationName.Length: > 0 } tc && nations.Contains(tc.NationName) ? tc.NationName : nations.FirstOrDefault(),
            MinWidth = 180,
            Height = 32,
            IsVisible = false,
        };

        var ggCountBox = new NumericUpDown { Minimum = 2, Maximum = 15, Value = 5, FormatString = "0", Width = 62, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ggAgeBox = new NumericUpDown { Minimum = 17, Maximum = 23, Value = 21, FormatString = "0", Width = 62, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ggLegendPctBox = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 10, Value = 60, FormatString = "0", Width = 64, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };

        var tierChoices = new object[]
        {
            Loc.T("Random C → SS", "Ngẫu nhiên C → SS"),
            WonderkidTier.SS,
            WonderkidTier.S,
            WonderkidTier.A,
            WonderkidTier.B,
            WonderkidTier.C,
        };
        var tierTpl = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock { Text = v is WonderkidTier wt ? (vi ? WonderkidTierCatalog.Get(wt).LabelVi : WonderkidTierCatalog.Get(wt).LabelEn) : v?.ToString() ?? "", VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var ggTierCombo = new ComboBox
        {
            ItemsSource = tierChoices,
            SelectedIndex = 0,
            MinWidth = 170,
            Height = 32,
            ItemTemplate = tierTpl,
            SelectionBoxItemTemplate = tierTpl,
        };

        var ggOptPers = new CheckBox { Content = Loc.T("Pro Personality & Hidden", "Tối ưu Tính cách ẩn"), IsChecked = true };
        var ggOptTraits = new CheckBox { Content = Loc.T("Apply Legend Traits", "Gán Traits chuẩn"), IsChecked = true };
        var ggStarterCa = new CheckBox { Content = Loc.T("Instant 1st-Team CA", "Đá chính được ngay"), IsChecked = false };
        var ggBannerText = new TextBlock
        {
            Text = Loc.T(
                "Pick Club or Domestic Nation, tune cohort thresholds, and forge a new Golden Generation in 1 click.",
                "Chọn CLB hoặc Quốc gia nội địa, chỉnh thông số bên dưới rồi bấm 'Tạo Thế hệ Vàng ngay'."),
            FontSize = OriginTheme.TypeSm,
            Foreground = OriginTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
        };

        var ggGrid = MakeGrid();
        ggGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding(nameof(GoldenRowVm.Name)), Width = new DataGridLength(0.95, DataGridLengthUnitType.Star), MinWidth = 140 });
        ggGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Age", "Tuổi"), nameof(GoldenRowVm.Age), 64));
        ggGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding(nameof(GoldenRowVm.Club)), Width = new DataGridLength(90) });
        ggGrid.Columns.Add(OriginTheme.NumericColumn("CA", nameof(GoldenRowVm.CaDiff), 84, nameof(GoldenRowVm.CaAfterSort)));
        ggGrid.Columns.Add(OriginTheme.NumericColumn("PA", nameof(GoldenRowVm.PaDiff), 84, nameof(GoldenRowVm.PaAfterSort)));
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

        _selectGoldenGenNation = nationName =>
        {
            if (string.IsNullOrWhiteSpace(nationName)) return;
            ggScope = GoldenGenScope.DomesticNation;
            ggClubCombo.IsVisible = false;
            ggNationCombo.IsVisible = true;
            var currentNations = (ggNationCombo.ItemsSource as IEnumerable<string>)?.ToList() ?? [];
            string? match = currentNations.FirstOrDefault(n => string.Equals(n, nationName, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                currentNations.Insert(0, nationName);
                ggNationCombo.ItemsSource = currentNations;
                match = nationName;
            }
            ggNationCombo.SelectedItem = match;
            RefreshScopeChips();
        };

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
                r.CaAfter,
                r.PaAfter,
                r.Player.DisplayName,
                r.Player.AgeAt(_state.World.GameDate),
                r.Player.ClubName,
                $"{r.CaBefore} → {r.CaAfter}",
                $"{r.PaBefore} → {r.PaAfter}",
                r.LegendName is not null ? Loc.T($"Tier {r.Tier} · {r.LegendName}", $"Hạng {r.Tier} · {r.LegendName}") : Loc.T($"Tier {r.Tier}", $"Hạng {r.Tier}"),
                $"{r.TopRoleLabel} · {r.AppliedTraitCount} Traits")).ToArray();
        }

        var runGgBtn = new Button { Content = Loc.T("Forge Golden Generation", "Tạo Thế hệ Vàng ngay"), Classes = { "accent" }, Height = 34 };
        runGgBtn.Click += (_, _) =>
        {
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before editing.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chỉnh sửa."), isWarning: true);
                return;
            }
            if (_state.IsDisconnectedLiveWorld)
            {
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T(
                    $"{gameName} live connection lost — click Reload before modifying players.",
                    $"Mất kết nối RAM {gameName} — hãy bấm Tải lại trước khi chỉnh sửa cầu thủ."), isWarning: true);
                return;
            }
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
            foreach (var r in _lastGoldenGen.Results)
            {
                var leg = !string.IsNullOrWhiteSpace(r.LegendName)
                    ? LegendCatalog.All.FirstOrDefault(l => string.Equals(l.Name, r.LegendName, StringComparison.OrdinalIgnoreCase))
                    : null;
                WonderkidForge.AppendOriginLoreToNotes(r.Player, r.Tier, leg, _state.World.GameDate, gradualPotentialOnly: false);
            }
            BindGoldenGenRows();
            RefreshHeaderPills();
            _state.NotifyLedgerMutated();
            _state.NotifyTacticsChanged();
            _state.NotifyToast(vi ? _lastGoldenGen.ScopeSummaryVi : _lastGoldenGen.ScopeSummaryEn,
                isWarning: _lastGoldenGen.ModifiedCount == 0);
        };
        ggGrid.DoubleTapped += (_, _) => { if (ggGrid.SelectedItem is GoldenRowVm row) _openPlayer(row.Player); };
        BindGoldenGenRows();

        var topScopeRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        topScopeRow.Children.Add(ggScopeWrap);
        var targetPicker = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { ggClubCombo, ggNationCombo } };
        Grid.SetColumn(targetPicker, 1);
        topScopeRow.Children.Add(targetPicker);
        Grid.SetColumn(runGgBtn, 2);
        topScopeRow.Children.Add(runGgBtn);

        var settingsBar = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new WrapPanel
                    {
                        ItemSpacing = 12,
                        LineSpacing = 8,
                        Children =
                        {
                            InlineLabeledBox(Loc.T("Count:", "Số lượng:"), ggCountBox),
                            InlineLabeledBox(Loc.T("Age ≤:", "Tuổi ≤:"), ggAgeBox),
                            ggTierCombo,
                            InlineLabeledBox(Loc.T("Legend DNA %:", "% DNA Huyền thoại:"), ggLegendPctBox),
                        },
                    },
                    new WrapPanel { ItemSpacing = 16, LineSpacing = 6, Children = { ggOptPers, ggOptTraits, ggStarterCa } },
                },
            },
        };

        return OriginTheme.Card(
            Loc.T("Golden Generation Cohort", "Tạo lứa Thế hệ Vàng (CLB / Quốc gia)"),
            new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    topScopeRow,
                    settingsBar,
                    ggBannerText,
                    ggGrid,
                },
            });
    }

    Control BuildMakeWonderkidTab(bool vi)
    {
        var refDate = _state.World.GameDate;
        WonderkidTier wkTier = WonderkidTier.S;
        bool wkUseLegend = true;
        string wkPosFilter = "MATCH";
        bool suppressLegendSelect = false;
        LegendTemplate wkLegend = LegendCatalog.All.FirstOrDefault(l => l.Key == "pirlo") ?? LegendCatalog.All[0];

        var wkSearchBox = new TextBox
        {
            Watermark = Loc.T("Search name or club…", "Tìm tên hoặc CLB…"),
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
        };

        string FormatPlayerShort(PlayerEntity? p) =>
            p is null ? "" : $"{p.DisplayName} · {p.PrimaryPositionCode()} · {p.AgeAt(refDate)}t · CA {p.Ca}/{p.Pa}";

        var wkPlayerCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
                new TextBlock { Text = FormatPlayerShort(p), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }),
            SelectionBoxItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
                new TextBlock { Text = FormatPlayerShort(p), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }),
        };

        var playerInfoCard = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
        };

        var wkModeWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        var wkTierWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var wkTierHintText = new TextBlock { FontSize = OriginTheme.TypeXs, Foreground = OriginTheme.TextMuted };
        var wkPosFilterWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var wkLegendFilterBox = new TextBox
        {
            Watermark = Loc.T($"Filter {LegendCatalog.All.Count} legends…", $"Lọc {LegendCatalog.All.Count} huyền thoại…"),
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center,
        };

        string FormatLegendItem(LegendTemplate? l)
        {
            if (l is null) return "";
            var sel = wkPlayerCombo.SelectedItem as PlayerEntity;
            string prefix = sel is not null && LegendCatalog.PositionMatchTier(l, sel) <= 1 ? "★ " : "";
            return $"{prefix}{EnumCatalog.ShortPosCode(l.PrimaryPosition)} · {l.Name} · {l.RoleCode} ({l.FavouredClub})";
        }

        var wkLegendCombo = new ComboBox
        {
            ItemsSource = LegendCatalog.All,
            SelectedItem = wkLegend,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<LegendTemplate>((l, _) =>
                new TextBlock { Text = FormatLegendItem(l), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }),
            SelectionBoxItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<LegendTemplate>((l, _) =>
                new TextBlock { Text = FormatLegendItem(l), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }),
        };

        var wkLegendSection = new StackPanel { Spacing = 8 };
        var wkKeepPos = new CheckBox { Content = Loc.T("Keep original positions", "Giữ vị trí thi đấu gốc"), IsChecked = false, VerticalContentAlignment = VerticalAlignment.Center };
        var wkTraits = new CheckBox { Content = Loc.T("Apply exact Legend Traits", "Gán bộ Traits chuẩn"), IsChecked = true, VerticalContentAlignment = VerticalAlignment.Center };
        var wkPers = new CheckBox { Content = Loc.T("Optimize Hidden Personality", "Tối ưu Tính cách ẩn"), IsChecked = true, VerticalContentAlignment = VerticalAlignment.Center };
        var wkTwoFoot = new CheckBox { Content = Loc.T("Both Feet 20/20", "Thuận 2 chân (20/20)"), IsChecked = false, VerticalContentAlignment = VerticalAlignment.Center };
        var wkStarter = new CheckBox { Content = Loc.T("Immediate 1st-Team CA", "Đá chính ngay (tăng CA)"), IsChecked = false, VerticalContentAlignment = VerticalAlignment.Center };

        var previewContentHost = new StackPanel { Spacing = 12 };
        var wkResultBanner = new TextBlock { FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.AccentEmerald, TextWrapping = TextWrapping.Wrap };

        void RefreshPlayerChip()
        {
            var sel = wkPlayerCombo.SelectedItem as PlayerEntity;
            if (sel is null)
            {
                playerInfoCard.Child = new TextBlock
                {
                    Text = Loc.T("No matching player found.", "Chưa tìm thấy cầu thủ phù hợp."),
                    FontSize = OriginTheme.TypeSm,
                    Foreground = OriginTheme.TextMuted,
                };
                return;
            }

            var openBtn = new Button { Content = Loc.T("Profile →", "Hồ sơ →"), Classes = { "ghost" }, Height = 28, Padding = new Thickness(8, 2), FontSize = 11.5 };
            openBtn.Click += (_, _) => _openPlayer(sel);

            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
            g.Children.Add(new PlayerPortraitControl(sel, OriginTheme.ScoreBrush(sel.Ca / 2.0), 34, showPositionBadge: false));
            var info = new StackPanel
            {
                Spacing = 1,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = sel.DisplayName, FontSize = OriginTheme.TypeBody, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                    new TextBlock { Text = $"{sel.ClubName} · {sel.PrimaryPositionCode()} · {sel.AgeAt(refDate)}{Loc.T("y", "t")} · CA {sel.Ca} / PA {sel.Pa}", FontSize = OriginTheme.TypeXs, Foreground = OriginTheme.TextSecondary },
                },
            };
            Grid.SetColumn(info, 1);
            g.Children.Add(info);
            Grid.SetColumn(openBtn, 2);
            openBtn.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(openBtn);
            playerInfoCard.Child = g;
        }

        void RefreshWkPreview()
        {
            previewContentHost.Children.Clear();
            var spec = WonderkidTierCatalog.Get(wkTier);
            var target = wkPlayerCombo.SelectedItem as PlayerEntity;
            var tierBrush = new SolidColorBrush(Color.Parse(spec.AccentHex));

            string targetRole = wkUseLegend
                ? (wkKeepPos.IsChecked == true && target is not null ? $"{target.PrimaryPositionCode()} ({wkLegend.RoleCode})" : wkLegend.RoleCode)
                : (target is not null ? target.PrimaryPositionCode() : "Best Role");
            int caMin = wkStarter.IsChecked == true ? spec.StarterCaMin : spec.YouthCaMin;
            int caMax = wkStarter.IsChecked == true ? spec.StarterCaMax : spec.YouthCaMax;
            string caProj = target is null
                ? $"— → {caMin}–{caMax}"
                : target.Ca >= caMax
                    ? $"{target.Ca} ({Loc.T("kept", "giữ nguyên")})"
                    : target.Ca > caMin
                        ? $"{target.Ca} → {target.Ca}–{caMax}"
                        : $"{target.Ca} → {caMin}–{caMax}";
            string paProj = target is null
                ? $"— → {spec.PaMin}–{spec.PaMax}"
                : target.Pa >= spec.PaMax
                    ? $"{target.Pa} ({Loc.T("kept", "giữ nguyên")})"
                    : target.Pa > spec.PaMin
                        ? $"{target.Pa} → {target.Pa}–{spec.PaMax}"
                        : $"{target.Pa} → {spec.PaMin}–{spec.PaMax}";

            if (!wkUseLegend)
            {
                var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
                head.Children.Add(new TextBlock { Text = vi ? spec.LabelVi : spec.LabelEn, FontSize = OriginTheme.TypeSubhead, FontWeight = FontWeight.Bold, Foreground = tierBrush, VerticalAlignment = VerticalAlignment.Center });
                var badge = OriginTheme.Pill($"PA {spec.PaMin}–{spec.PaMax}", tierBrush, 11);
                Grid.SetColumn(badge, 1);
                head.Children.Add(badge);
                previewContentHost.Children.Add(head);
                previewContentHost.Children.Add(new TextBlock { Text = vi ? spec.SubtitleVi : spec.SubtitleEn, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap });
            }
            else
            {
                var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
                head.Children.Add(new TextBlock { Text = $"{wkLegend.Name} ({wkLegend.Era.Split('·')[0].Trim()})", FontSize = OriginTheme.TypeSubhead, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                var badge = OriginTheme.Pill($"{wkLegend.RoleCode} · Tier {spec.Code}", tierBrush, 11);
                Grid.SetColumn(badge, 1);
                head.Children.Add(badge);
                previewContentHost.Children.Add(head);
                previewContentHost.Children.Add(new TextBlock { Text = vi ? wkLegend.BackstoryVi : wkLegend.BackstoryEn, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap });
            }

            // Before -> After 3-tile strip
            var projGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 8 };
            projGrid.Children.Add(ProjectionTile(Loc.T("Projected CA", "CA dự kiến"), caProj, OriginTheme.AccentCyan));
            var t2 = ProjectionTile(Loc.T("Target PA", "PA mục tiêu"), paProj, tierBrush);
            Grid.SetColumn(t2, 1);
            projGrid.Children.Add(t2);
            var t3 = ProjectionTile(Loc.T("Role / Foot", "Vai trò / Chân"), wkTwoFoot.IsChecked == true ? $"{targetRole} · 20/20" : targetRole, OriginTheme.AccentEmerald);
            Grid.SetColumn(t3, 2);
            projGrid.Children.Add(t3);
            previewContentHost.Children.Add(projGrid);

            if (wkUseLegend)
            {
                var statsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
                foreach (var kv in wkLegend.PrimeAttributes
                    .Where(kv => kv.Key != Attr.InjuryProneness && kv.Key != Attr.Dirtiness)
                    .OrderByDescending(kv => kv.Value)
                    .Take(7))
                {
                    statsWrap.Children.Add(OriginTheme.Pill($"{(vi ? EnumCatalog.AttrName(kv.Key).Vi : EnumCatalog.AttrName(kv.Key).En)} {kv.Value}", OriginTheme.AccentEmerald, 10.5));
                }

                previewContentHost.Children.Add(new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock { Text = Loc.T("KEY LEGEND ATTRIBUTES", "CHỈ SỐ DNA NỔI BẬT"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.6, Foreground = OriginTheme.TextMuted },
                        statsWrap,
                    },
                });

                var traitsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
                int traitCount = 0;
                foreach (TraitFlag tf in EnumCatalog.AllTraits)
                {
                    if ((wkLegend.SignatureTraits & tf) == tf)
                    {
                        traitCount++;
                        traitsWrap.Children.Add(OriginTheme.Pill(vi ? EnumCatalog.TraitName(tf).Vi : EnumCatalog.TraitName(tf).En, OriginTheme.AccentViolet, 10.5));
                    }
                }
                string traitHeader = wkTraits.IsChecked == true
                    ? Loc.T($"SIGNATURE TRAITS TO APPLY ({traitCount})", $"TUYỆT KỸ CHUẨN SẼ GÁN ({traitCount})")
                    : Loc.T($"SIGNATURE TRAITS ({traitCount} · skipped)", $"TUYỆT KỸ CHUẨN ({traitCount} · đang tắt)");

                previewContentHost.Children.Add(new StackPanel
                {
                    Spacing = 5,
                    Opacity = wkTraits.IsChecked == true ? 1.0 : 0.45,
                    Children =
                    {
                        new TextBlock { Text = traitHeader, FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.6, Foreground = OriginTheme.TextMuted },
                        traitsWrap,
                    },
                });
            }
            else
            {
                previewContentHost.Children.Add(new TextBlock
                {
                    Text = Loc.T(
                        $"Boosts core role attributes ({spec.KeyAttrMin}–{spec.KeyAttrMax}), Professionalism/Determination ({spec.ProDetMin}–{spec.ProDetMax}), Consistency ≥ {spec.ConsImpMin}, Injury ≤ {spec.InjMax}.",
                        $"Nâng nhóm chỉ số sở trường ({spec.KeyAttrMin}–{spec.KeyAttrMax}), Chuyên nghiệp/Quyết tâm ({spec.ProDetMin}–{spec.ProDetMax}), Ổn định ≥ {spec.ConsImpMin}, Chấn thương ≤ {spec.InjMax}."),
                    FontSize = OriginTheme.TypeSm,
                    Foreground = OriginTheme.TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                });
            }
        }

        void RefreshWkLegendList(bool preferBestMatch = false)
        {
            var selPlayer = wkPlayerCombo.SelectedItem as PlayerEntity;
            string lq = wkLegendFilterBox.Text?.Trim() ?? "";

            IReadOnlyList<LegendTemplate> basePool = wkPosFilter == "MATCH" && selPlayer is not null
                ? LegendCatalog.RecommendForPlayer(selPlayer, strictPositionOnly: true)
                : LegendCatalog.RecommendForPlayer(selPlayer, strictPositionOnly: false)
                    .Where(l => wkPosFilter == "ALL" || LegendCatalog.LineCodeOf(l.PrimaryPosition) == wkPosFilter)
                    .ToArray();

            bool MatchesQuery(LegendTemplate l) =>
                string.IsNullOrWhiteSpace(lq)
                || l.Name.Contains(lq, StringComparison.OrdinalIgnoreCase)
                || l.FavouredClub.Contains(lq, StringComparison.OrdinalIgnoreCase)
                || l.NationalityName.Contains(lq, StringComparison.OrdinalIgnoreCase)
                || EnumCatalog.ShortPosCode(l.PrimaryPosition).Contains(lq, StringComparison.OrdinalIgnoreCase)
                || l.SecondaryPositions.Any(sp => EnumCatalog.ShortPosCode(sp).Contains(lq, StringComparison.OrdinalIgnoreCase))
                || l.RoleCode.Contains(lq, StringComparison.OrdinalIgnoreCase)
                || l.ArchetypeVi.Contains(lq, StringComparison.OrdinalIgnoreCase)
                || l.ArchetypeEn.Contains(lq, StringComparison.OrdinalIgnoreCase);

            var filtered = basePool.Where(MatchesQuery).ToArray();
            if (filtered.Length == 0 && !string.IsNullOrWhiteSpace(lq))
                filtered = LegendCatalog.RecommendForPlayer(selPlayer, strictPositionOnly: false).Where(MatchesQuery).ToArray();
            if (filtered.Length == 0)
                filtered = [.. LegendCatalog.RecommendForPlayer(selPlayer, strictPositionOnly: false)];

            suppressLegendSelect = true;
            try
            {
                wkLegendCombo.ItemsSource = filtered;
                var picked = preferBestMatch
                    ? filtered[0]
                    : filtered.FirstOrDefault(l => l.Key == wkLegend.Key) ?? filtered[0];
                wkLegend = picked;
                wkLegendCombo.SelectedItem = picked;
            }
            finally
            {
                suppressLegendSelect = false;
            }
        }

        void RefreshPosFilterChips()
        {
            wkPosFilterWrap.Children.Clear();
            string posTag = (wkPlayerCombo.SelectedItem as PlayerEntity)?.PrimaryPositionCode() ?? Loc.T("Pos", "Vị trí");
            foreach (var (code, label) in new[]
            {
                ("MATCH", Loc.T($"Match ({posTag})", $"Cùng vị trí ({posTag})")),
                ("ALL", Loc.T($"All ({LegendCatalog.All.Count})", $"Tất cả ({LegendCatalog.All.Count})")),
                ("GK", Loc.T("GK", "Thủ môn")),
                ("DEF", Loc.T("DEF", "Hậu vệ")),
                ("MID", Loc.T("MID", "Tiền vệ")),
                ("AM", Loc.T("AM/W", "TVC / Cánh")),
                ("ST", Loc.T("ST", "Tiền đạo")),
            })
            {
                bool active = wkPosFilter == code;
                var b = new Button
                {
                    Content = label,
                    Classes = { "chip" },
                    Height = 28,
                    Padding = new Thickness(10, 0),
                    FontSize = 11.5,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    BorderBrush = active ? OriginTheme.AccentViolet : OriginTheme.BorderSubtle,
                    Foreground = active ? OriginTheme.AccentViolet : OriginTheme.TextSecondary,
                };
                string cap = code;
                b.Click += (_, _) => { wkPosFilter = cap; RefreshPosFilterChips(); RefreshWkLegendList(preferBestMatch: cap == "MATCH"); RefreshWkPreview(); };
                wkPosFilterWrap.Children.Add(b);
            }
        }

        bool suppressPlayerSelect = false;
        void RefreshWkPlayerCombo()
        {
            string q = wkSearchBox.Text?.Trim() ?? "";
            var clubId = _state.TargetClub?.Id ?? 0;
            var matches = _state.World.Players
                .Where(p => !string.IsNullOrWhiteSpace(p.DisplayName)
                            && (string.IsNullOrWhiteSpace(q)
                                || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                                || p.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(p => p.ClubId == clubId ? 0 : 1)
                .ThenBy(p => { int age = p.AgeAt(refDate); return age is >= 15 and <= 23 ? 0 : 1; })
                .ThenByDescending(p => p.Pa)
                .Take(80)
                .ToArray();
            suppressPlayerSelect = true;
            try
            {
                wkPlayerCombo.ItemsSource = matches;
                if (matches.Length > 0)
                {
                    wkPlayerCombo.SelectedItem = matches[0];
                    wkPlayerCombo.SelectedIndex = 0;
                }
                else
                {
                    wkPlayerCombo.SelectedItem = null;
                }
            }
            finally
            {
                suppressPlayerSelect = false;
            }
            RefreshPlayerChip();
            RefreshPosFilterChips();
            RefreshWkLegendList(preferBestMatch: wkPosFilter == "MATCH");
            RefreshWkPreview();
        }
        OriginTheme.BindDebouncedTextChanged(wkSearchBox, RefreshWkPlayerCombo);
        wkPlayerCombo.SelectionChanged += (_, _) =>
        {
            if (suppressPlayerSelect) return;
            RefreshPlayerChip();
            RefreshPosFilterChips();
            RefreshWkLegendList(preferBestMatch: wkPosFilter == "MATCH");
            RefreshWkPreview();
        };

        void RefreshWkControls()
        {
            wkTierWrap.Children.Clear();
            foreach (var sp in WonderkidTierCatalog.All)
            {
                bool active = sp.Tier == wkTier;
                var col = Color.Parse(sp.AccentHex);
                var b = new Button
                {
                    Content = sp.Code,
                    MinWidth = 50,
                    Height = 30,
                    Classes = { "chip" },
                    FontWeight = active ? FontWeight.Bold : FontWeight.SemiBold,
                    Foreground = active ? new SolidColorBrush(col) : OriginTheme.TextSecondary,
                    BorderBrush = active ? new SolidColorBrush(col) : OriginTheme.BorderSubtle,
                    Background = active ? new SolidColorBrush(col, 0.14) : OriginTheme.SurfaceBg,
                };
                var cap = sp.Tier;
                b.Click += (_, _) => { wkTier = cap; RefreshWkControls(); RefreshWkPreview(); };
                wkTierWrap.Children.Add(b);
            }
            var curSpec = WonderkidTierCatalog.Get(wkTier);
            wkTierHintText.Text = $"{(vi ? curSpec.LabelVi : curSpec.LabelEn)} · {(vi ? curSpec.SubtitleVi : curSpec.SubtitleEn)}";

            wkModeWrap.Children.Clear();
            foreach (var (isLeg, lbl) in new[]
            {
                (false, Loc.T("By Tier C–SS", "Theo Cấp độ C–SS")),
                (true, Loc.T($"Football Legend ({LegendCatalog.All.Count})", $"Bản sao Huyền thoại ({LegendCatalog.All.Count})")),
            })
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
                    wkLegendSection.IsVisible = wkUseLegend;
                    RefreshWkControls();
                    RefreshWkPreview();
                };
                wkModeWrap.Children.Add(b);
            }
            wkLegendSection.IsVisible = wkUseLegend;
        }

        OriginTheme.BindDebouncedTextChanged(wkLegendFilterBox, () => { RefreshWkLegendList(); RefreshWkPreview(); });
        wkLegendCombo.SelectionChanged += (_, _) =>
        {
            if (suppressLegendSelect) return;
            if (wkLegendCombo.SelectedItem is LegendTemplate lt)
            {
                wkLegend = lt;
                RefreshWkPreview();
            }
        };
        wkKeepPos.IsCheckedChanged += (_, _) => RefreshWkPreview();
        wkTraits.IsCheckedChanged += (_, _) => RefreshWkPreview();
        wkTwoFoot.IsCheckedChanged += (_, _) => RefreshWkPreview();
        wkStarter.IsCheckedChanged += (_, _) => RefreshWkPreview();

        wkLegendSection.Children.Add(wkPosFilterWrap);
        var legendSearchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("0.40*,0.60*"), ColumnSpacing = 8 };
        legendSearchRow.Children.Add(wkLegendFilterBox);
        Grid.SetColumn(wkLegendCombo, 1);
        legendSearchRow.Children.Add(wkLegendCombo);
        wkLegendSection.Children.Add(legendSearchRow);

        RefreshWkPlayerCombo();
        RefreshWkControls();

        // Step 1 Card: Target Player
        var playerSearchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("0.42*,0.58*"), ColumnSpacing = 8 };
        playerSearchRow.Children.Add(wkSearchBox);
        Grid.SetColumn(wkPlayerCombo, 1);
        playerSearchRow.Children.Add(wkPlayerCombo);

        var step1Card = OriginTheme.Card(
            Loc.T("1. Select Target Player", "1. Chọn cầu thủ mục tiêu"),
            new StackPanel { Spacing = 8, Children = { playerSearchRow, playerInfoCard } });

        // Step 2 Card: Tier & Legend Blueprint
        var step2Card = OriginTheme.Card(
            Loc.T("2. Tier & Legend Blueprint", "2. Cấp độ & Khuôn mẫu Huyền thoại"),
            new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    wkModeWrap,
                    new StackPanel { Spacing = 4, Children = { wkTierWrap, wkTierHintText } },
                    wkLegendSection,
                },
            });

        // Step 3 Card: 2-col clean checkbox grid
        var optGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 12,
            RowSpacing = 4,
        };
        optGrid.Children.Add(wkTraits);
        Grid.SetColumn(wkTwoFoot, 1); optGrid.Children.Add(wkTwoFoot);
        Grid.SetRow(wkPers, 1); optGrid.Children.Add(wkPers);
        Grid.SetRow(wkStarter, 1); Grid.SetColumn(wkStarter, 1); optGrid.Children.Add(wkStarter);
        Grid.SetRow(wkKeepPos, 2); optGrid.Children.Add(wkKeepPos);

        var step3Card = OriginTheme.Card(
            Loc.T("3. Upgrade Options", "3. Tùy chọn nâng cấp"),
            optGrid);

        // Right Column: Live Preview & Apply CTA Footer
        var applyWkBtn = new Button
        {
            Content = Loc.T("Apply Make Wonderkid", "Áp dụng Make Wonderkid"),
            Classes = { "accent" },
            Height = 38,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            FontWeight = FontWeight.Bold,
        };
        applyWkBtn.Click += (_, _) =>
        {
            if (wkPlayerCombo.SelectedItem is not PlayerEntity target) return;
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before editing.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chỉnh sửa."), isWarning: true);
                return;
            }
            if (_state.IsDisconnectedLiveWorld)
            {
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T(
                    $"{gameName} live connection lost — click Reload before modifying players.",
                    $"Mất kết nối RAM {gameName} — hãy bấm Tải lại trước khi nâng cấp cầu thủ."), isWarning: true);
                return;
            }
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
                $"Forged {target.DisplayName}: CA {res.CaBefore} → {res.CaAfter}, PA {res.PaBefore} → {res.PaAfter}, Role {res.TopRoleLabel} ({res.TopRoleScore:0.0}), {res.AppliedTraitCount} Traits.",
                $"Đã nâng cấp {target.DisplayName}: CA {res.CaBefore} → {res.CaAfter}, PA {res.PaBefore} → {res.PaAfter}, Vai trò {res.TopRoleLabel} ({res.TopRoleScore:0.0}đ), {res.AppliedTraitCount} Traits.");
            RefreshPlayerChip();
            RefreshWkPreview();
            _state.NotifyLedgerMutated();
            _state.NotifyTacticsChanged();
            _state.NotifyToast(wkResultBanner.Text);
        };

        var footerPanel = new StackPanel { Spacing = 8, Children = { applyWkBtn, wkResultBanner } };
        var rightLayout = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                previewContentHost,
                new Border { Height = 1, Background = OriginTheme.BorderSubtle },
                footerPanel,
            },
        };

        var rightPreviewCard = new Border
        {
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18, 16),
            VerticalAlignment = VerticalAlignment.Top,
            BoxShadow = OriginTheme.CardShadow(),
            Child = rightLayout,
        };

        var leftColHost = new Border
        {
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(1),
            Child = new StackPanel { Spacing = 8, Children = { step1Card, step2Card, step3Card } },
        };
        var studioGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1.12*,0.88*"),
            ColumnSpacing = 14,
        };
        studioGrid.Children.Add(leftColHost);
        Grid.SetColumn(rightPreviewCard, 1);
        studioGrid.Children.Add(rightPreviewCard);
        OriginTheme.WireSoftFocusColumns(leftColHost, rightPreviewCard);
        return studioGrid;
    }

    Control BuildNewgenTab(string[] nations, bool vi)
    {
        var ngCountBox = new NumericUpDown { Minimum = 10, Maximum = 200, Increment = 10, Value = 50, FormatString = "0", Width = 64, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ngPctBox = new NumericUpDown { Minimum = 0, Maximum = 60, Increment = 5, Value = 30, FormatString = "0", Width = 62, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ngNationCombo = new ComboBox
        {
            ItemsSource = new object[] { Loc.T("All Nations", "Tất cả Quốc gia") }.Concat(nations.Cast<object>()).ToArray(),
            SelectedIndex = 0,
            MinWidth = 150,
            Height = 32,
        };
        var ngGoldenEraCheck = new CheckBox { Content = Loc.T("Golden Era (Higher PA)", "Kỷ nguyên Vàng (PA cao)"), IsChecked = false };

        bool ngOnlyDescendants = false;
        var ngFilterSegWrap = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        var ngSearchBox = new TextBox
        {
            Watermark = Loc.T("Search name, club or legend…", "Tìm tên, CLB hoặc huyền thoại…"),
            MinWidth = 170,
            MaxWidth = 260,
            Height = 30,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var ngGrid = MakeGrid();
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Newgen", "Cầu thủ Newgen"), Binding = new Binding(nameof(NewgenRowVm.Name)), Width = new DataGridLength(1.05, DataGridLengthUnitType.Star), MinWidth = 140 });
        ngGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Age", "Tuổi"), nameof(NewgenRowVm.Age), 64));
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Pos", "Vị trí"), Binding = new Binding(nameof(NewgenRowVm.Pos)), Width = new DataGridLength(72) });
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding(nameof(NewgenRowVm.Club)), Width = new DataGridLength(116) });
        ngGrid.Columns.Add(OriginTheme.NumericColumn("CA/PA", nameof(NewgenRowVm.CaPa), 86, nameof(NewgenRowVm.CaSort)));
        ngGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Lineage", "Dòng dõi"), Binding = new Binding(nameof(NewgenRowVm.Lineage)), Width = new DataGridLength(1.0, DataGridLengthUnitType.Star), MinWidth = 140 });

        var ngDetailCard = new Border
        {
            Width = 340,
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14),
        };

        var injectReportHeader = new TextBlock
        {
            FontSize = OriginTheme.TypeSm,
            FontWeight = FontWeight.SemiBold,
            Foreground = OriginTheme.AccentEmerald,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };
        var injectReportList = new StackPanel { Spacing = 4 };
        var injectReportPanel = new Border { IsVisible = false };
        var injectCloseBtn = new Button { Content = "✕", Height = 24, MinWidth = 26, Padding = new Thickness(6, 0), Classes = { "ghost" } };
        injectCloseBtn.Click += (_, _) => injectReportPanel.IsVisible = false;
        injectReportPanel.Background = new SolidColorBrush(OriginTheme.AccentEmerald.Color, 0.10);
        injectReportPanel.BorderBrush = new SolidColorBrush(OriginTheme.AccentEmerald.Color, 0.40);
        injectReportPanel.BorderThickness = new Thickness(1);
        injectReportPanel.CornerRadius = new CornerRadius(8);
        injectReportPanel.Padding = new Thickness(12, 8);
        injectReportPanel.Child = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    ColumnSpacing = 8,
                    Children =
                    {
                        injectReportHeader,
                        SetGridCol(injectCloseBtn, 1),
                    },
                },
                new ScrollViewer { MaxHeight = 170, Content = injectReportList },
            },
        };

        void ShowInjectMappings(NewgenInjectResult res)
        {
            if (res.InjectedCount == 0 || res.Mappings is null || res.Mappings.Count == 0)
            {
                injectReportPanel.IsVisible = false;
                return;
            }
            injectReportHeader.Text = Loc.T(
                $"Injected DNA onto {res.InjectedCount} existing youth player(s) (remember to click 'Save to FM27' top-right — click any row to inspect their real in-game profile):",
                $"Đã cấy DNA cho {res.InjectedCount} cầu thủ trẻ có sẵn trong save (nhớ bấm 'Lưu vào FM27' ở góc trên phải — bấm từng dòng để mở hồ sơ & xem tên thật trong FM27):");
            injectReportList.Children.Clear();
            foreach (var m in res.Mappings)
            {
                var host = m.HostPlayer;
                var ng = m.SourceNewgen;
                string desc = ng.IsLegendDescendant
                    ? $" ★ {(vi ? ng.RelationshipLabelVi : ng.RelationshipLabelEn) ?? ng.ParentLegendName}"
                    : "";
                var rowBtn = new Button
                {
                    Height = 28,
                    Padding = new Thickness(10, 0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Content = new TextBlock
                    {
                        Text = $"{host.DisplayName} ({host.ClubName} · CA {host.Ca}/PA {host.Pa})  ← DNA {ng.FullName}{desc}",
                        FontSize = OriginTheme.TypeSm,
                        Foreground = OriginTheme.TextPrimary,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                };
                PlayerEntity capturedHost = host;
                var leg = !string.IsNullOrWhiteSpace(ng.ParentLegendKey) ? LegendCatalog.Find(ng.ParentLegendKey) : null;
                string? customRel = ng.IsLegendDescendant ? $"{(vi ? ng.RelationshipLabelVi : ng.RelationshipLabelEn) ?? ng.ParentLegendName} ({ng.SuggestedClubName})" : null;
                WonderkidForge.AppendOriginLoreToNotes(host, ng.Tier, leg, _state.World.GameDate, gradualPotentialOnly: false, customRelationship: customRel);
                rowBtn.Click += (_, _) => _openPlayer(capturedHost);
                injectReportList.Children.Add(rowBtn);
            }
            injectReportPanel.IsVisible = true;
        }

        void UpdateNewgenDetail(NewgenEntry? e)
        {
            if (e is null)
            {
                ngDetailCard.Child = new TextBlock { Text = Loc.T("Select a Newgen to inspect lineage & attributes.", "Chọn một Newgen để xem dòng dõi & bộ chỉ số."), Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap };
                return;
            }
            var tierSpec = WonderkidTierCatalog.Get(e.Tier);
            var tierBrush = new SolidColorBrush(Color.Parse(tierSpec.AccentHex));

            var headerRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
            headerRow.Children.Add(new TextBlock
            {
                Text = $"{e.FullName} · {e.AgeAt(_state.World.GameDate)}{Loc.T("y", "t")}",
                FontSize = OriginTheme.TypeSubhead,
                FontWeight = FontWeight.Bold,
                Foreground = OriginTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            var tierPill = OriginTheme.Pill(Loc.T($"Tier {e.Tier}", $"Hạng {e.Tier}"), tierBrush, 11);
            Grid.SetColumn(tierPill, 1);
            headerRow.Children.Add(tierPill);

            var metricsStrip = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 6 };
            metricsStrip.Children.Add(ProjectionTile(Loc.T("Pos / Height", "Vị trí / Cao"), $"{e.PosCode} · {e.HeightCm}cm", OriginTheme.AccentCyan));
            var t2 = ProjectionTile("CA / PA", $"{e.Ca} / {e.Pa}", tierBrush);
            Grid.SetColumn(t2, 1);
            metricsStrip.Children.Add(t2);
            var t3 = ProjectionTile(Loc.T("Nation", "Quốc gia"), e.NationalityName, OriginTheme.AccentEmerald);
            Grid.SetColumn(t3, 2);
            metricsStrip.Children.Add(t3);

            var traitsWrap = new WrapPanel { ItemSpacing = 5, LineSpacing = 5 };
            foreach (TraitFlag tf in EnumCatalog.AllTraits)
            {
                if ((e.Traits & tf) == tf)
                    traitsWrap.Children.Add(OriginTheme.Pill(vi ? EnumCatalog.TraitName(tf).Vi : EnumCatalog.TraitName(tf).En, OriginTheme.AccentViolet, 10));
            }
            if (traitsWrap.Children.Count == 0)
                traitsWrap.Children.Add(new TextBlock { Text = Loc.T("Organic base traits", "Tự phát triển trong game"), FontSize = OriginTheme.TypeXs, Foreground = OriginTheme.TextMuted });

            var statsWrap = new WrapPanel { ItemSpacing = 5, LineSpacing = 5 };
            foreach (Attr a in EnumCatalog.StandardPlayerAttrs
                .Concat(e.PrimaryPosition == PositionSlot.Goalkeeper ? EnumCatalog.GoalkeeperAttrs : [])
                .Distinct()
                .OrderByDescending(a => e.Attributes[(int)a])
                .Take(6))
            {
                statsWrap.Children.Add(OriginTheme.Pill($"{(vi ? EnumCatalog.AttrName(a).Vi : EnumCatalog.AttrName(a).En)} {e.Attributes[(int)a]}", OriginTheme.AccentEmerald, 10));
            }

            Control originBadge = e.IsLegendDescendant
                ? OriginTheme.Pill(vi ? e.RelationshipLabelVi ?? "" : e.RelationshipLabelEn ?? "", OriginTheme.AccentAmber, 11)
                : new TextBlock
                {
                    Text = Loc.T($"Academy prospect · {e.SuggestedClubName}", $"Lò đào tạo {e.SuggestedClubName} · {e.NationalityName}"),
                    FontSize = OriginTheme.TypeXs,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.AccentCyan,
                };

            var singleInjectBtn = new Button
            {
                Content = Loc.T("Inject This DNA (1 Youth)", "Cấy riêng DNA này vào 1 cầu thủ trẻ"),
                Classes = { "accent" },
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            NewgenEntry capturedEntry = e;
            singleInjectBtn.Click += (_, _) =>
            {
                if (_state.IsLedgerBusy)
                {
                    _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before injecting DNA.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi cấy DNA."), isWarning: true);
                    return;
                }
                if (_state.IsDisconnectedLiveWorld)
                {
                    string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                    _state.NotifyToast(Loc.T(
                        $"{gameName} live connection lost — click Reload before injecting Newgen DNA.",
                        $"Mất kết nối RAM {gameName} — hãy bấm Tải lại trước khi cấy DNA."), isWarning: true);
                    return;
                }
                var singleRes = NewgenDatabaseGenerator.InjectIntoLiveYouth(
                    [capturedEntry],
                    _state.World,
                    _state.TargetClub?.Id ?? 0,
                    _state.LiveSession,
                    _state.Ledger,
                    maxCount: 1);
                ShowInjectMappings(singleRes);
                _state.NotifyLedgerMutated();
                _state.NotifyTacticsChanged();
                string firstTarget = singleRes.Mappings is { Count: > 0 }
                    ? $"{singleRes.Mappings[0].HostPlayer.DisplayName} ({singleRes.Mappings[0].HostPlayer.ClubName})"
                    : "youth player";
                string saveName = _state.IsTouchMode ? "FM Touch" : "FM27";
                _state.NotifyToast(singleRes.InjectedCount > 0
                    ? Loc.T(
                        $"Injected {capturedEntry.FullName}'s DNA onto {firstTarget} — search '{firstTarget}' in {saveName} after clicking Save to {saveName}!",
                        $"Đã cấy DNA '{capturedEntry.FullName}' vào {firstTarget} — hãy bấm 'Lưu vào {saveName}' rồi tìm '{firstTarget}' trong {saveName}!")
                    : Loc.T("No matching position youth player available to inject.", "Không tìm thấy cầu thủ trẻ cùng vị trí (GK/cầu thủ) phù hợp để cấy."),
                    isWarning: singleRes.InjectedCount == 0);
            };

            ngDetailCard.Child = new ScrollViewer
            {
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                Content = new StackPanel
                {
                    Spacing = 12,
                    Children =
                    {
                        headerRow,
                        metricsStrip,
                        originBadge,
                        new TextBlock { Text = vi ? e.BackstoryVi : e.BackstoryEn, FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                        singleInjectBtn,
                        new StackPanel
                        {
                            Spacing = 4,
                            Children =
                            {
                                new TextBlock { Text = Loc.T("TOP ATTRIBUTES", "CHỈ SỐ NỔI BẬT"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.6, Foreground = OriginTheme.TextMuted },
                                statsWrap,
                            },
                        },
                        new StackPanel
                        {
                            Spacing = 4,
                            Children =
                            {
                                new TextBlock { Text = Loc.T("INHERITED TRAITS", "TUYỆT KỸ KẾ THỪA"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.6, Foreground = OriginTheme.TextMuted },
                                traitsWrap,
                            },
                        },
                    },
                },
            };
        }

        void RefreshNgFilterChips()
        {
            ngFilterSegWrap.Children.Clear();
            int total = _newgenEntries.Count;
            int descTotal = _newgenEntries.Count(x => x.IsLegendDescendant);
            int pct = total > 0 ? (int)Math.Round(100.0 * descTotal / total) : 0;

            foreach (var (onlyDesc, lbl, accent) in new[]
            {
                (false, Loc.T($"All ({total})", $"Tất cả ({total})"), OriginTheme.AccentCyan),
                (true, Loc.T($"Descendants ({descTotal} · {pct}%)", $"Hậu duệ ({descTotal} · {pct}%)"), OriginTheme.AccentAmber),
            })
            {
                bool active = ngOnlyDescendants == onlyDesc;
                var b = new Button
                {
                    Content = lbl,
                    Classes = { "chip" },
                    Height = 30,
                    FontSize = 11.5,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    BorderBrush = active ? accent : OriginTheme.BorderSubtle,
                    Foreground = active ? accent : OriginTheme.TextSecondary,
                };
                bool cap = onlyDesc;
                b.Click += (_, _) =>
                {
                    ngOnlyDescendants = cap;
                    RefreshNgFilterChips();
                    RefreshNewgenGrid();
                };
                ngFilterSegWrap.Children.Add(b);
            }
        }

        void RefreshNewgenGrid()
        {
            string q = ngSearchBox.Text?.Trim() ?? "";
            var src = _newgenEntries.Where(x =>
                (!ngOnlyDescendants || x.IsLegendDescendant)
                && (string.IsNullOrWhiteSpace(q)
                    || x.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || x.SuggestedClubName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || x.NationalityName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (x.ParentLegendName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)))
                .ToList();

            var rows = src.Select(e => new NewgenRowVm(
                e,
                e.Ca,
                e.FullName,
                e.AgeAt(_state.World.GameDate),
                e.PosCode,
                e.SuggestedClubName,
                $"{e.Ca}/{e.Pa}",
                e.IsLegendDescendant ? $"★ {e.ParentLegendName}" : Loc.T("Academy", "Học viện"))).ToArray();
            ngGrid.ItemsSource = rows;
            RefreshNgFilterChips();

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
        OriginTheme.BindDebouncedTextChanged(ngSearchBox, RefreshNewgenGrid);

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
            RefreshHeaderPills();
            int descCount = _newgenEntries.Count(x => x.IsLegendDescendant);
            _state.NotifyToast(Loc.T(
                $"Generated {_newgenEntries.Count} Newgens ({descCount} Legend Descendants).",
                $"Đã tạo {_newgenEntries.Count} cầu thủ Newgen ({descCount} hậu duệ Huyền thoại)."));
        };

        var injectNgBtn = new Button { Content = Loc.T("Inject DNA into Youth", "Cấy DNA vào lứa trẻ"), Height = 30, FontSize = 11.5 };
        ToolTip.SetTip(injectNgBtn, Loc.T(
            "Writes attributes, PA & Traits onto existing youth players in Live RAM (names stay intact; use .xml for brand-new names).",
            "Ghi bộ chỉ số, PA & Traits của các Newgen vào cầu thủ trẻ có sẵn trong save (tên gốc trong game giữ nguyên; muốn tạo tên mới hoàn toàn hãy Xuất .xml)."));
        injectNgBtn.Click += (_, _) =>
        {
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before injecting DNA.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi cấy DNA."), isWarning: true);
                return;
            }
            if (_state.IsDisconnectedLiveWorld)
            {
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T(
                    $"{gameName} live connection lost — click Reload before injecting Newgen DNA.",
                    $"Mất kết nối RAM {gameName} — hãy bấm Tải lại trước khi cấy DNA vào save."), isWarning: true);
                return;
            }
            var src = ngOnlyDescendants ? _newgenEntries.Where(x => x.IsLegendDescendant).ToArray() : _newgenEntries.ToArray();
            var res = NewgenDatabaseGenerator.InjectIntoLiveYouth(
                src,
                _state.World,
                _state.TargetClub?.Id ?? 0,
                _state.LiveSession,
                _state.Ledger,
                maxCount: 25);
            ShowInjectMappings(res);
            _state.NotifyLedgerMutated();
            _state.NotifyTacticsChanged();
            if (res.InjectedCount == 0)
            {
                _state.NotifyToast(Loc.T(
                    "No matching youth players available to inject DNA into.",
                    "Không tìm thấy cầu thủ trẻ phù hợp trong save để cấy DNA."), isWarning: true);
                return;
            }
            string firstHint = res.Mappings is { Count: > 0 }
                ? $" ({res.Mappings[0].HostPlayer.DisplayName} ← {res.Mappings[0].SourceNewgen.FullName})"
                : "";
            string saveName = _state.IsTouchMode ? "FM Touch" : "FM27";
            _state.NotifyToast(Loc.T(
                $"Injected {res.InjectedCount} Newgen DNA profiles onto existing youth players{firstHint} — check mapping table below & click Save to {saveName}.",
                $"Đã cấy DNA của {res.InjectedCount} Newgen vào cầu thủ trẻ có sẵn{firstHint} — xem bảng tên thật bên dưới & nhớ bấm Lưu vào {saveName}."));
        };

        var exportXmlBtn = new Button { Content = Loc.T("FM Editor (.xml)", "Xuất .xml"), Height = 30, FontSize = 11.5 };
        exportXmlBtn.Click += async (_, _) => await ExportFileAsync(
            "fm27-newgen-legends.xml",
            "xml",
            () => NewgenDatabaseGenerator.ExportFmEditorXml(_newgenEntries, _state.World.GameDate));

        var exportJsonBtn = new Button { Content = Loc.T("Export JSON", "Xuất JSON"), Height = 30, FontSize = 11.5 };
        exportJsonBtn.Click += async (_, _) => await ExportFileAsync(
            "fm27-newgen-legends.json",
            "json",
            () => NewgenDatabaseGenerator.ExportJson(_newgenEntries, _state.World.GameDate));

        RefreshNewgenGrid();

        var genStrip = new Border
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
                        ItemSpacing = 10, LineSpacing = 8, VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            InlineLabeledBox(Loc.T("Players:", "Số lượng:"), ngCountBox),
                            ngNationCombo,
                            InlineLabeledBox(Loc.T("Descendants %:", "% Hậu duệ:"), ngPctBox),
                            ngGoldenEraCheck,
                        },
                    },
                    SetGridCol(genNgBtn, 1),
                },
            },
        };

        var utilityRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        utilityRow.Children.Add(ngFilterSegWrap);
        Grid.SetColumn(ngSearchBox, 1);
        utilityRow.Children.Add(ngSearchBox);
        var exportActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { injectNgBtn, exportXmlBtn, exportJsonBtn } };
        Grid.SetColumn(exportActions, 2);
        utilityRow.Children.Add(exportActions);

        var newgenSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,340"), ColumnSpacing = OriginTheme.GridGutter };
        newgenSplit.Children.Add(ngGrid);
        Grid.SetColumn(ngDetailCard, 1);
        newgenSplit.Children.Add(ngDetailCard);

        var liveRamNoteBanner = new Border
        {
            Background = new SolidColorBrush(OriginTheme.AccentCyan.Color, 0.10),
            BorderBrush = new SolidColorBrush(OriginTheme.AccentCyan.Color, 0.35),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 6),
            Child = new TextBlock
            {
                Text = Loc.T(
                    "FM27 Live RAM note: Running saves cannot allocate brand-new player names (e.g. 'Daan Cruyff'). 'Inject DNA into Youth' writes CA/PA, positions, attributes & Traits onto existing youth players in your club (original game names stay intact — use 'FM Editor (.xml)' for new named players or set a Nickname in FM27).",
                    "Lưu ý FM27 Live RAM: Game đang chạy không thể tạo tên cầu thủ mới (ví dụ 'Daan Cruyff'). Nút 'Cấy DNA vào lứa trẻ' sẽ nạp CA/PA, vị trí, chỉ số & Traits vào các cầu thủ trẻ có sẵn trong CLB (tên gốc trong game giữ nguyên — muốn tạo tên mới hoàn toàn hãy 'Xuất .xml' cho Pre-Game Editor hoặc đặt Biệt danh trong FM27)."),
                FontSize = OriginTheme.TypeXs,
                Foreground = OriginTheme.TextSecondary,
                TextWrapping = TextWrapping.Wrap,
            },
        };

        return OriginTheme.Card(
            Loc.T("Custom Newgen Database & Legend Lineage", "Database Newgen & Dòng dõi Huyền thoại"),
            new StackPanel { Spacing = 10, Children = { genStrip, utilityRow, liveRamNoteBanner, newgenSplit, injectReportPanel } });
    }

    void RefreshHeaderPills()
    {
        int descCount = _newgenEntries.Count(x => x.IsLegendDescendant);
        int descPct = _newgenEntries.Count > 0 ? (int)Math.Round(100.0 * descCount / _newgenEntries.Count) : 30;
        _headerPills.Children.Clear();
        _headerPills.Children.Add(OriginTheme.Pill($"{LegendCatalog.All.Count} {Loc.T("Legends", "Huyền thoại")}", OriginTheme.AccentCyan, 11));
        _headerPills.Children.Add(OriginTheme.Pill($"{_newgenEntries.Count} Newgen · {descCount} ({descPct}%)", OriginTheme.AccentAmber, 11));
        _headerPills.Children.Add(OriginTheme.Pill(
            _lastGoldenGen is not null ? $"{_lastGoldenGen.ModifiedCount} {Loc.T("Golden", "Thế hệ Vàng")}" : Loc.T("Golden Gen Ready", "Thế hệ Vàng: Sẵn sàng"),
            OriginTheme.AccentEmerald,
            11));
    }

    async Task ExportFileAsync(string defaultFileName, string extension, Func<string> buildContent)
    {
        try
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } sp) return;
            var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = defaultFileName,
                DefaultExtension = extension,
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek) stream.SetLength(0);
            await using var writer = new StreamWriter(stream, System.Text.Encoding.UTF8);
            await writer.WriteAsync(buildContent());
            _state.NotifyToast(Loc.T($"Exported {file.Name}.", $"Đã xuất file {file.Name}."));
        }
        catch (Exception ex)
        {
            _state.NotifyToast(Loc.T($"Export failed: {ex.Message}", $"Xuất file thất bại: {ex.Message}"), isWarning: true);
        }
    }

    static Border ProjectionTile(string label, string value, IBrush accent) => new()
    {
        Background = OriginTheme.SurfaceBg,
        BorderBrush = OriginTheme.BorderSubtle,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(10, 7),
        Child = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = label, FontSize = 10, Foreground = OriginTheme.TextMuted },
                new TextBlock { Text = value, FontSize = OriginTheme.TypeBody, FontWeight = FontWeight.Bold, Foreground = accent, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        },
    };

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
        MinHeight = 340,
        MaxHeight = 450,
        BorderThickness = new Thickness(0),
    };

    static Control SetGridCol(Control c, int col) { Grid.SetColumn(c, col); return c; }

    sealed record GoldenRowVm(PlayerEntity Player, short CaAfterSort, short PaAfterSort, string Name, int Age, string Club, string CaDiff, string PaDiff, string Dna, string RoleTraits);
    sealed record NewgenRowVm(NewgenEntry Entry, short CaSort, string Name, int Age, string Pos, string Club, string CaPa, string Lineage);
}
