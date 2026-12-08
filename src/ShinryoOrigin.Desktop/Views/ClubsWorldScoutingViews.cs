using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Clubs, Finances/Facilities editor, Staff, Competitions, Nations, and Stadiums browser.</summary>
public sealed class ClubsAndWorldView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity>? _openPlayer;
    readonly Action<string>? _openGoldenGenForNation;
    readonly Action<string>? _openScoutNationU21;
    readonly TextBox _clubSearchBox = new() { Height = 30 };
    readonly ListBox _clubsList = new() { MinHeight = 340, MaxHeight = 500 };
    readonly ContentControl _clubDetail = new();
    Action? _bindWorldTablesHandler;
    Action? _refreshNationView;
    int _clubSubTabIndex;
    int _clubGenderFilter; // 0 = All, 1 = Men, 2 = Women
    int _compGenderFilter; // 0 = All, 1 = Men, 2 = Women
    bool _rebuildingClub;
    bool _suppressSelfLedgerRefresh;
    int? _pendingJumpClubId;
    string? _pendingJumpSearchText;

    public ClubsAndWorldView(
        WorkspaceState state,
        Action<PlayerEntity>? openPlayer = null,
        Action<string>? openGoldenGenForNation = null,
        Action<string>? openScoutNationU21 = null)
    {
        _state = state;
        _openPlayer = openPlayer;
        _openGoldenGenForNation = openGoldenGenForNation;
        _openScoutNationU21 = openScoutNationU21;
        BuildUi();
        RefreshAll();
        _state.WorldReloaded += RefreshAll;
        _state.LedgerMutated += RefreshActiveView;
    }

    public void RefreshActiveView()
    {
        if (_suppressSelfLedgerRefresh) return;
        if (_clubsList.SelectedItem is ClubEntity club)
            ShowClub(club);
        _refreshNationView?.Invoke();
    }

    public void Detach()
    {
        _state.WorldReloaded -= RefreshAll;
        _state.LedgerMutated -= RefreshActiveView;
        if (_bindWorldTablesHandler is not null)
            _state.WorldReloaded -= _bindWorldTablesHandler;
    }

    void BuildUi()
    {
        _clubSearchBox.Watermark = Loc.T("Search club or league…", "Tìm tên CLB hoặc giải đấu…");
        OriginTheme.BindDebouncedTextChanged(_clubSearchBox, ApplyClubFilter);

        _clubsList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<ClubEntity>((c, _) =>
        {
            if (c is null) return new TextBlock();
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            g.Children.Add(new ClubCrestControl(c, 26));
            var sp = new StackPanel
            {
                Spacing = 1,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = c.IsWomensClub ? $"{c.Name} [{Loc.T("W", "Nữ")}]" : c.Name, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = $"{c.CompetitionName} · {Loc.T($"Rep {c.Reputation}", $"Danh tiếng {c.Reputation}")}", FontSize = 11, Foreground = OriginTheme.TextMuted, TextTrimming = TextTrimming.CharacterEllipsis },
                },
            };
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);
            return g;
        });
        _clubsList.SelectionChanged += (_, _) =>
        {
            if (_clubsList.SelectedItem is ClubEntity club)
            {
                if (_pendingJumpClubId != club.Id)
                {
                    _pendingJumpClubId = null;
                    _pendingJumpSearchText = null;
                }
                ShowClub(club);
            }
        };

        var clubGenderWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        void RebuildClubGenderChips()
        {
            clubGenderWrap.Children.Clear();
            foreach (var (mode, lbl) in new[] { (0, Loc.T("All", "Tất cả")), (1, Loc.T("Men's", "Bóng đá Nam")), (2, Loc.T("Women's", "Bóng đá Nữ")) })
            {
                bool active = _clubGenderFilter == mode;
                var b = new Button { Content = lbl, Classes = { active ? "chip-active" : "chip" }, Height = 26, FontSize = 11 };
                int cap = mode;
                b.Click += (_, _) => { _clubGenderFilter = cap; RebuildClubGenderChips(); ApplyClubFilter(); };
                clubGenderWrap.Children.Add(b);
            }
        }
        RebuildClubGenderChips();

        var clubsLeft = new StackPanel { Spacing = 8, Children = { _clubSearchBox, clubGenderWrap, _clubsList } };
        var clubsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("280,*"), ColumnSpacing = OriginTheme.GridGutter, Margin = new Thickness(0, 12, 0, 0) };
        clubsGrid.Children.Add(OriginTheme.Card(Loc.T("Clubs", "Câu lạc bộ"), clubsLeft));
        Grid.SetColumn(_clubDetail, 1);
        clubsGrid.Children.Add(_clubDetail);

        var staffSearchBox = new TextBox { Watermark = Loc.T("Filter staff by name, role, or club…", "Lọc HLV/nhân sự theo tên, vai trò hoặc CLB…"), Width = 320, Height = 32, HorizontalAlignment = HorizontalAlignment.Left };
        var staffGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 380, BorderThickness = new Thickness(0) };
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Name", "Họ tên"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 175 });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Role", "Vai trò"), Binding = new Binding("Role"), Width = new DataGridLength(135) });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding("Club"), Width = new DataGridLength(135) });
        staffGrid.Columns.Add(OriginTheme.NumericColumn("CA", "Ca", 64));
        staffGrid.Columns.Add(OriginTheme.NumericColumn("PA", "Pa", 64));
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Pref Formation", "Sơ đồ ưa thích"), Binding = new Binding("Formation"), Width = new DataGridLength(125) });

        var compGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 360, BorderThickness = new Thickness(0) };
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Competition", "Tên giải đấu"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 210 });
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Code", "Mã"), Binding = new Binding("ShortName"), Width = new DataGridLength(105) });
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Nation", "Quốc gia"), Binding = new Binding("Nation"), Width = new DataGridLength(195) });
        compGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Reputation", "Danh tiếng"), "Reputation", 125));

        var natGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 360, BorderThickness = new Thickness(0) };
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Nation", "Quốc gia"), Binding = new Binding(nameof(NationRowVm.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 175 });
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Code", "Mã"), Binding = new Binding(nameof(NationRowVm.ShortName)), Width = new DataGridLength(72) });
        natGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Players", "Cầu thủ"), nameof(NationRowVm.PlayerCount), 92));
        natGrid.Columns.Add(OriginTheme.NumericColumn("U21", nameof(NationRowVm.U21Count), 78));
        natGrid.Columns.Add(OriginTheme.NumericColumn("WK (PA≥155)", nameof(NationRowVm.WonderkidCount), 124));
        natGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Youth Rating", "Đào tạo trẻ"), nameof(NationRowVm.YouthRating), 118));

        var stadGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 360, BorderThickness = new Thickness(0) };
        stadGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Stadium", "Tên sân vận động"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 220 });
        stadGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB chủ quản"), Binding = new Binding("Club"), Width = new DataGridLength(200) });
        stadGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Capacity", "Sức chứa"), "Capacity", 135));
        stadGrid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Seating", "Ghế ngồi"), "Seating", 135));

        var tabs = new TabControl();
        var staffSpotlightHost = new Border
        {
            Width = 292,
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(13, 12),
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        void UpdateStaffSpotlight(StaffEntity? s)
        {
            if (s is null)
            {
                staffSpotlightHost.BorderBrush = OriginTheme.BorderSubtle;
                staffSpotlightHost.Child = new TextBlock
                {
                    Text = Loc.T("Select a staff member to inspect", "Chọn nhân sự / HLV để xem chi tiết"),
                    Foreground = OriginTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                };
                return;
            }

            string safeClubName = s.ClubName ?? "";
            var clubObj = _state.World.Clubs.FirstOrDefault(c => string.Equals(c.Name, safeClubName, StringComparison.OrdinalIgnoreCase));
            string clubShort = clubObj?.ShortName is { Length: > 0 } sn ? sn : (safeClubName.Length >= 3 ? safeClubName[..3].ToUpperInvariant() : safeClubName.ToUpperInvariant());
            IBrush staffAccent = OriginTheme.ScoreBrush(s.Ca / 2.0);
            staffSpotlightHost.BorderBrush = new SolidColorBrush(((SolidColorBrush)staffAccent).Color, 0.55);

            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
            head.Children.Add(new PlayerPortraitControl(s.Id, s.DisplayName, safeClubName, "MGR", staffAccent, 64, showPositionBadge: false));
            var meta = new StackPanel
            {
                Spacing = 4,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = s.DisplayName, FontSize = 15.5, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 5,
                        Children =
                        {
                            new ClubCrestControl(clubObj?.Id ?? 0, safeClubName, clubShort, 17),
                            new TextBlock { Text = $"{s.RoleTitle} · {safeClubName}", FontSize = 11.5, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
                        },
                    },
                    new WrapPanel
                    {
                        ItemSpacing = 5,
                        LineSpacing = 4,
                        Children =
                        {
                            OriginTheme.Pill($"{Loc.T("Form", "Sơ đồ")}: {s.PreferredFormation}", OriginTheme.AccentCyan, 10.5),
                            OriginTheme.Pill($"CA {s.Ca} / PA {s.Pa}", staffAccent, 10.5),
                        },
                    },
                },
            };
            Grid.SetColumn(meta, 1);
            head.Children.Add(meta);

            var coachingMetrics = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    MetricBar.Row("CA", s.Ca, $"{s.Ca}/200", 200, staffAccent, 115),
                    MetricBar.Row("PA", s.Pa, $"{s.Pa}/200", 200, OriginTheme.AccentCyan, 115),
                    MetricBar.Row(Loc.T("Tactical", "Chiến thuật"), s.CoachingTactical, $"{s.CoachingTactical}/20", 20, OriginTheme.AttrBrush(s.CoachingTactical), 115),
                    MetricBar.Row(Loc.T("Attacking", "Tấn công"), s.CoachingAttacking, $"{s.CoachingAttacking}/20", 20, OriginTheme.AttrBrush(s.CoachingAttacking), 115),
                    MetricBar.Row(Loc.T("Defending", "Phòng ngự"), s.CoachingDefending, $"{s.CoachingDefending}/20", 20, OriginTheme.AttrBrush(s.CoachingDefending), 115),
                    MetricBar.Row(Loc.T("Youth Work", "Đào tạo trẻ"), s.WorkingWithYoungsters, $"{s.WorkingWithYoungsters}/20", 20, OriginTheme.AttrBrush(s.WorkingWithYoungsters), 115),
                    MetricBar.Row(Loc.T("Judge PA", "Nhìn tiềm năng"), s.JudgingPlayerPotential, $"{s.JudgingPlayerPotential}/20", 20, OriginTheme.AttrBrush(s.JudgingPlayerPotential), 115),
                },
            };

            var bodyStack = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = Loc.T("STAFF SPOTLIGHT", "CHI TIẾT BAN HUẤN LUYỆN"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentCyan },
                    head,
                    OriginTheme.SectionDivider(),
                    coachingMetrics,
                },
            };

            if (clubObj is not null)
            {
                var jumpBtn = new Button { Content = Loc.T($"Inspect {clubObj.Name}", $"Xem CLB {clubObj.Name}"), Height = 28, Classes = { "accent" }, HorizontalAlignment = HorizontalAlignment.Left };
                ClubEntity targetJumpClub = clubObj;
                jumpBtn.Click += (_, _) =>
                {
                    _pendingJumpClubId = targetJumpClub.Id;
                    _pendingJumpSearchText = null;
                    if (_clubGenderFilter != 0)
                    {
                        _clubGenderFilter = 0;
                        RebuildClubGenderChips();
                        ApplyClubFilter();
                    }
                    if (_clubsList.ItemsSource is IEnumerable<ClubEntity> curList && curList.Any(c => c.Id == targetJumpClub.Id))
                    {
                        _clubsList.SelectedItem = targetJumpClub;
                        _pendingJumpClubId = null;
                        _pendingJumpSearchText = null;
                    }
                    else
                    {
                        _pendingJumpSearchText = targetJumpClub.Name;
                        _clubSearchBox.Text = targetJumpClub.Name;
                        ApplyClubFilter();
                        if (_clubsList.ItemsSource is IEnumerable<ClubEntity> afterList && afterList.Any(c => c.Id == targetJumpClub.Id))
                            _clubsList.SelectedItem = targetJumpClub;
                        else
                            ShowClub(targetJumpClub);
                    }
                    tabs.SelectedIndex = 0;
                };
                bodyStack.Children.Add(OriginTheme.SectionDivider());
                bodyStack.Children.Add(jumpBtn);
            }

            staffSpotlightHost.Child = bodyStack;
        }

        var staffEmptyHint = new TextBlock
        {
            Text = Loc.T("No staff match your filter or none loaded.", "Chưa có nhân sự / HLV nào hoặc không khớp từ khóa lọc."),
            Foreground = OriginTheme.TextMuted,
            FontSize = OriginTheme.TypeBody,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16),
            IsVisible = false,
        };

        void BindStaff()
        {
            string q = staffSearchBox.Text?.Trim() ?? "";
            var rows = _state.World.Staff
                .Where(s => string.IsNullOrEmpty(q)
                         || s.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || s.RoleTitle.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || (s.ClubName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(300)
                .Select(s => new StaffRowVm(s, s.DisplayName, s.RoleTitle, s.ClubName ?? "", s.Ca, s.Pa, s.PreferredFormation))
                .ToArray();
            staffGrid.ItemsSource = rows;
            staffGrid.IsVisible = rows.Length > 0;
            staffEmptyHint.IsVisible = rows.Length == 0;
            if (rows.Length > 0) staffGrid.SelectedIndex = 0;
            UpdateStaffSpotlight(rows.FirstOrDefault()?.Staff);
        }

        staffGrid.SelectionChanged += (_, _) =>
        {
            if (staffGrid.SelectedItem is StaffRowVm vm) UpdateStaffSpotlight(vm.Staff);
        };

        var compSearch = new TextBox { Watermark = Loc.T("Filter competitions…", "Lọc giải đấu…"), Width = 240, Height = 30 };
        var compCountPill = OriginTheme.Pill("0", OriginTheme.AccentCyan, 11);
        var compTop3 = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };

        var natSearch = new TextBox { Watermark = Loc.T("Filter nations…", "Lọc quốc gia…"), Width = 240, Height = 30 };
        var natCountPill = OriginTheme.Pill("0", OriginTheme.AccentEmerald, 11);
        var natTop3 = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };

        var stadSearch = new TextBox { Watermark = Loc.T("Filter stadiums or clubs…", "Lọc sân vận động hoặc CLB…"), Width = 240, Height = 30 };
        var stadCountPill = OriginTheme.Pill("0", OriginTheme.AccentViolet, 11);
        var stadTop3 = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };

        Border MiniLeaderTile(string rank, string title, string sub, IBrush accent) => new()
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(9, 5),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = rank, FontSize = 11, FontWeight = FontWeight.Black, Foreground = accent, VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = title, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                    OriginTheme.Pill(sub, accent, 10),
                },
            },
        };

        var compGenderWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        void BindComp()
        {
            string q = compSearch.Text?.Trim() ?? "";
            var matches = _state.World.Competitions
                .Where(c => (_compGenderFilter == 0 || (_compGenderFilter == 1 && !c.IsWomensCompetition) || (_compGenderFilter == 2 && c.IsWomensCompetition))
                         && (string.IsNullOrEmpty(q) || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || c.NationName.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(c => c.Reputation)
                .ToArray();
            compGrid.ItemsSource = matches.Take(300).Select(c => new CompRowVm(c.IsWomensCompetition ? $"{c.Name} [{Loc.T("W", "Nữ")}]" : c.Name, c.ShortName, c.NationName, c.Reputation)).ToArray();
            if (compCountPill.Child is TextBlock ct) ct.Text = $"{matches.Length:N0} {Loc.T("leagues", "giải")}";
        }
        void RebuildCompGenderChips()
        {
            compGenderWrap.Children.Clear();
            foreach (var (mode, lbl) in new[] { (0, Loc.T("All", "Tất cả")), (1, Loc.T("Men's", "Nam")), (2, Loc.T("Women's", "Nữ")) })
            {
                bool active = _compGenderFilter == mode;
                var b = new Button { Content = lbl, Classes = { active ? "chip-active" : "chip" }, Height = 26, FontSize = 11 };
                int cap = mode;
                b.Click += (_, _) => { _compGenderFilter = cap; RebuildCompGenderChips(); BindComp(); };
                compGenderWrap.Children.Add(b);
            }
        }
        RebuildCompGenderChips();
        var nationStats = new Dictionary<string, (int Total, int U21, int Wonderkids, double AvgU21Pa)>(StringComparer.OrdinalIgnoreCase);
        var natSpotlightHost = new Border
        {
            Width = 308,
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(13, 12),
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        NationEntity? selectedNation = null;

        void RecomputeNationStats()
        {
            nationStats.Clear();
            var acc = new Dictionary<string, (int Total, int U21, int Wk, long U21PaSum)>(StringComparer.OrdinalIgnoreCase);
            var gDate = _state.World.GameDate;
            foreach (var p in _state.World.Players)
            {
                if (string.IsNullOrWhiteSpace(p.NationalityName)) continue;
                acc.TryGetValue(p.NationalityName, out var cur);
                int age = p.AgeAt(gDate);
                bool isU21 = age <= 21;
                bool isWk = p.Pa >= 155 && age <= 21;
                acc[p.NationalityName] = (
                    cur.Total + 1,
                    cur.U21 + (isU21 ? 1 : 0),
                    cur.Wk + (isWk ? 1 : 0),
                    cur.U21PaSum + (isU21 ? p.Pa : 0));
            }
            foreach (var kv in acc)
            {
                double avgPa = kv.Value.U21 > 0 ? Math.Round((double)kv.Value.U21PaSum / kv.Value.U21, 1) : 0;
                nationStats[kv.Key] = (kv.Value.Total, kv.Value.U21, kv.Value.Wk, avgPa);
            }
        }

        void RefreshNatTop3()
        {
            natTop3.Children.Clear();
            int ni = 0;
            bool hasLiveYouth = _state.World.Nations.Any(x => x.YouthRating > 0);
            if (hasLiveYouth)
            {
                foreach (var n in _state.World.Nations.OrderByDescending(x => x.YouthRating).Take(3))
                    natTop3.Children.Add(MiniLeaderTile($"#{++ni}", n.Name, Loc.T($"Youth {n.YouthRating}", $"Trẻ {n.YouthRating}"), OriginTheme.AccentEmerald));
            }
            else
            {
                foreach (var n in _state.World.Nations
                    .OrderByDescending(x => nationStats.TryGetValue(x.Name, out var st) ? st.Wonderkids : 0)
                    .ThenByDescending(x => nationStats.TryGetValue(x.Name, out var st) ? st.U21 : 0)
                    .Take(3))
                {
                    int wkCount = nationStats.TryGetValue(n.Name, out var st) ? st.Wonderkids : 0;
                    natTop3.Children.Add(MiniLeaderTile($"#{++ni}", n.Name, Loc.T($"{wkCount} U21 WK", $"{wkCount} WK U21"), OriginTheme.AccentEmerald));
                }
            }
        }

        void UpdateNationSpotlight(NationEntity? n)
        {
            selectedNation = n;
            if (n is null)
            {
                natSpotlightHost.BorderBrush = OriginTheme.BorderSubtle;
                natSpotlightHost.Child = new TextBlock
                {
                    Text = Loc.T("Select a nation to open Academy Hub", "Chọn một quốc gia để mở Trạm Đào tạo"),
                    Foreground = OriginTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                };
                return;
            }

            nationStats.TryGetValue(n.Name, out var ns);
            natSpotlightHost.BorderBrush = new SolidColorBrush(OriginTheme.AccentEmerald.Color, 0.55);

            var kpiGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                RowDefinitions = new RowDefinitions("Auto,Auto"),
                ColumnSpacing = 8,
                RowSpacing = 8,
            };
            Border MiniStat(string label, string val, IBrush accent) => new()
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(9, 7),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = label, FontSize = 10.5, Foreground = OriginTheme.TextMuted },
                        new TextBlock { Text = val, FontSize = 15, FontWeight = FontWeight.Black, Foreground = accent },
                    },
                },
            };
            kpiGrid.Children.Add(MiniStat(Loc.T("Loaded Players", "Tổng cầu thủ"), $"{ns.Total:N0}", OriginTheme.TextPrimary));
            var c1 = MiniStat(Loc.T("U21 Talent Pool", "Lứa U21"), $"{ns.U21:N0}", OriginTheme.AccentCyan);
            Grid.SetColumn(c1, 1); kpiGrid.Children.Add(c1);
            var r1c0 = MiniStat(Loc.T("Wonderkids PA≥155", "Wonderkid PA≥155"), $"{ns.Wonderkids:N0}", OriginTheme.AccentEmerald);
            Grid.SetRow(r1c0, 1); kpiGrid.Children.Add(r1c0);
            var r1c1 = MiniStat(Loc.T("Avg U21 PA", "PA TB lứa U21"), ns.AvgU21Pa > 0 ? $"{ns.AvgU21Pa:0.0}" : "-", OriginTheme.AccentAmber);
            Grid.SetRow(r1c1, 1); Grid.SetColumn(r1c1, 1); kpiGrid.Children.Add(r1c1);

            bool canEditYouth = !_state.World.IsLiveProcess || (_state.LiveSession?.Abi.NationYouthRating ?? 0) > 0;
            var youthNud = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 200,
                Increment = 5,
                Value = Math.Clamp((int)(n.YouthRating > 0 ? n.YouthRating : 100), 1, 200),
                FormatString = "0",
                Width = 96,
                Height = 32,
                ShowButtonSpinner = false,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsEnabled = canEditYouth,
            };
            var applyYouthBtn = new Button
            {
                Content = Loc.T("Apply", "Áp dụng"),
                Classes = { "accent" },
                Height = 32,
                Padding = new Thickness(12, 0),
                IsEnabled = canEditYouth,
            };
            applyYouthBtn.Click += (_, _) =>
            {
                if (_state.IsLedgerBusy)
                {
                    _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before editing.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chỉnh sửa."), isWarning: true);
                    return;
                }
                if (_state.IsDisconnectedLiveWorld)
                {
                    string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
                    string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                    _state.NotifyToast(Loc.T(
                        $"{gameName} disconnected — press {reloadKey} to reconnect before editing.",
                        $"Đã mất kết nối {gameName} — hãy bấm {reloadKey} để kết nối lại trước khi sửa."), isWarning: true);
                    return;
                }
                if (youthNud.Value is not decimal d) return;
                short targetYr = (short)Math.Clamp((int)d, 1, 200);
                short oldYr = n.YouthRating;
                if (targetYr == oldYr) return;
                if (_state.LiveSession is { } sess)
                {
                    if (!sess.WriteNationYouthRating(n, _state.Ledger, targetYr))
                    {
                        string gameName = _state.IsTouchMode ? "FM Touch" : "FM27";
                        _state.NotifyToast(Loc.T(
                            $"Nation Youth Rating cannot be written to {gameName} RAM.",
                            $"Chỉ số đào tạo trẻ quốc gia này chưa hỗ trợ ghi RAM {gameName}."), isWarning: true);
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    n.YouthRating = targetYr;
                    _state.Ledger.Record(
                        (ulong)Math.Max(1, n.Id),
                        TransactionLedger.Int16Bytes(oldYr),
                        TransactionLedger.Int16Bytes(targetYr),
                        $"{n.Name}: Youth Rating -> {targetYr}",
                        onUndo: () => n.YouthRating = oldYr,
                        onRedo: () => n.YouthRating = targetYr,
                        isRamBacked: false);
                }
                else
                {
                    return;
                }
                _suppressSelfLedgerRefresh = true;
                try { _state.NotifyLedgerMutated(); }
                finally { _suppressSelfLedgerRefresh = false; }
                _refreshNationView?.Invoke();
                _state.NotifyToast(Loc.T($"Updated {n.Name} Youth Rating to {targetYr}.", $"Đã chỉnh Youth Rating {n.Name} thành {targetYr}."));
            };

            var youthEditBox = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = Loc.T("Nation Youth Rating (1–200)", "Chỉ số đào tạo trẻ quốc gia (1–200)"), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextSecondary },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { youthNud, applyYouthBtn } },
                },
            };
            if (!canEditYouth)
            {
                youthEditBox.Children.Add(new TextBlock
                {
                    Text = Loc.T(
                        "Youth Rating RAM offset is not mapped in this FM27 build profile yet — you can still forge a Golden Generation or scout U21 below.",
                        "Offset Youth Rating chưa có trong profile bản FM27 này — bạn vẫn có thể Tạo Thế hệ Vàng hoặc Tuyển trạch U21 ngay bên dưới."),
                    FontSize = 11,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            var forgeNationBtn = new Button
            {
                Content = Loc.T($"Forge Golden Generation ({n.ShortName}) →", $"Tạo Thế hệ Vàng cho {n.Name} →"),
                Classes = { "accent" },
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            forgeNationBtn.Click += (_, _) => _openGoldenGenForNation?.Invoke(n.Name);

            var scoutNationBtn = new Button
            {
                Content = Loc.T($"Scout U21 Wonderkids ({n.ShortName}) →", $"Tuyển trạch Wonderkid U21 {n.ShortName} →"),
                Classes = { "chip" },
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                BorderBrush = OriginTheme.AccentEmerald,
                Foreground = OriginTheme.AccentEmerald,
            };
            scoutNationBtn.Click += (_, _) => _openScoutNationU21?.Invoke(n.Name);

            natSpotlightHost.Child = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = Loc.T("NATION ACADEMY HUB", "TRẠM ĐÀO TẠO QUỐC GIA"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentEmerald },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            new TextBlock { Text = n.Name, FontSize = 16, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                            OriginTheme.Pill(n.ShortName, OriginTheme.AccentEmerald, 10.5),
                        },
                    },
                    kpiGrid,
                    OriginTheme.SectionDivider(),
                    youthEditBox,
                    OriginTheme.SectionDivider(),
                    forgeNationBtn,
                    scoutNationBtn,
                },
            };
        }

        bool bindingNat = false;
        void BindNat()
        {
            bindingNat = true;
            try
            {
                string q = natSearch.Text?.Trim() ?? "";
                var matches = _state.World.Nations
                    .Where(n => string.IsNullOrEmpty(q) || n.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || n.ShortName.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .ToArray();
                var rows = matches.Take(300).Select(n =>
                {
                    nationStats.TryGetValue(n.Name, out var st);
                    return new NationRowVm(n, n.Name, n.ShortName, st.Total, st.U21, st.Wonderkids, n.YouthRating);
                }).ToArray();
                natGrid.ItemsSource = rows;
                if (natCountPill.Child is TextBlock nt) nt.Text = $"{matches.Length:N0} {Loc.T("nations", "quốc gia")}";

                var keep = selectedNation is null
                    ? rows.FirstOrDefault()
                    : rows.FirstOrDefault(r => r.Nation.Id == selectedNation.Id) ?? rows.FirstOrDefault();
                if (keep is not null)
                    natGrid.SelectedItem = keep;
                UpdateNationSpotlight(keep?.Nation);
            }
            finally
            {
                bindingNat = false;
            }
        }
        natGrid.SelectionChanged += (_, _) =>
        {
            if (bindingNat) return;
            if (natGrid.SelectedItem is NationRowVm vm)
                UpdateNationSpotlight(vm.Nation);
        };
        void BindStad()
        {
            string q = stadSearch.Text?.Trim() ?? "";
            var matches = _state.World.Stadiums
                .Where(st => string.IsNullOrEmpty(q) || st.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || st.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            stadGrid.ItemsSource = matches.Take(300).Select(st => new StadiumRowVm(st.Name, st.ClubName, st.Capacity, st.SeatingCapacity)).ToArray();
            if (stadCountPill.Child is TextBlock stTxt) stTxt.Text = $"{matches.Length:N0} {Loc.T("stadiums", "SVĐ")}";
        }

        void BindWorldTables()
        {
            RecomputeNationStats();
            BindStaff();
            BindComp();
            BindNat();
            BindStad();

            compTop3.Children.Clear();
            int ci = 0;
            foreach (var c in _state.World.Competitions.OrderByDescending(x => x.Reputation).Take(3))
                compTop3.Children.Add(MiniLeaderTile($"#{++ci}", c.Name, Loc.T($"Rep {c.Reputation}", $"DT {c.Reputation}"), OriginTheme.AccentCyan));

            RefreshNatTop3();

            stadTop3.Children.Clear();
            int si = 0;
            foreach (var st in _state.World.Stadiums.OrderByDescending(x => x.Capacity).Take(3))
                stadTop3.Children.Add(MiniLeaderTile($"#{++si}", st.Name, $"{st.Capacity:N0}", OriginTheme.AccentViolet));
        }
        _refreshNationView = () =>
        {
            RecomputeNationStats();
            BindNat();
            RefreshNatTop3();
        };
        OriginTheme.BindDebouncedTextChanged(staffSearchBox, BindStaff);
        OriginTheme.BindDebouncedTextChanged(compSearch, BindComp);
        OriginTheme.BindDebouncedTextChanged(natSearch, BindNat);
        OriginTheme.BindDebouncedTextChanged(stadSearch, BindStad);
        BindWorldTables();
        _bindWorldTablesHandler = BindWorldTables;
        _state.WorldReloaded += _bindWorldTablesHandler;

        var staffGridContainer = new Grid { Children = { staffGrid, staffEmptyHint } };
        Grid.SetRow(staffGridContainer, 1);
        var staffTabBody = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 8,
            Children =
            {
                staffSearchBox,
                staffGridContainer,
            },
        };
        var staffSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,296"), ColumnSpacing = 12 };
        staffSplit.Children.Add(OriginTheme.Card(Loc.T("Staff Directory", "Ban huấn luyện"), staffTabBody));
        Grid.SetColumn(staffSpotlightHost, 1);
        staffSplit.Children.Add(staffSpotlightHost);

        Control WrapDirectoryTab(TextBox search, Border countPill, WrapPanel top3Strip, DataGrid grid, Control? extraFilter = null)
        {
            var topBar = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
                ColumnSpacing = 10,
                Children =
                {
                    search,
                    SetCol(countPill, 1),
                    SetCol(new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { top3Strip } }, 2),
                },
            };
            var container = new Grid
            {
                RowDefinitions = extraFilter is not null ? new RowDefinitions("Auto,Auto,*") : new RowDefinitions("Auto,*"),
                RowSpacing = 8,
            };
            container.Children.Add(topBar);
            if (extraFilter is not null)
            {
                Grid.SetRow(extraFilter, 1);
                container.Children.Add(extraFilter);
                Grid.SetRow(grid, 2);
            }
            else
            {
                Grid.SetRow(grid, 1);
            }
            container.Children.Add(grid);
            return container;
        }

        var natSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,312"), ColumnSpacing = 12 };
        natSplit.Children.Add(OriginTheme.Card(Loc.T("Nations & Talent Pipeline", "Liên đoàn & Trạm Đào tạo Quốc gia"), WrapDirectoryTab(natSearch, natCountPill, natTop3, natGrid)));
        Grid.SetColumn(natSpotlightHost, 1);
        natSplit.Children.Add(natSpotlightHost);

        tabs.Items.Add(new TabItem { Header = Loc.T("Clubs & Finances", "CLB & Tài chính"), Content = clubsGrid });
        tabs.Items.Add(new TabItem { Header = Loc.T("Staff", "Nhân sự / HLV"), Content = staffSplit });
        tabs.Items.Add(new TabItem { Header = Loc.T("Competitions", "Giải đấu"), Content = OriginTheme.Card(Loc.T("Competitions", "Các giải đấu"), WrapDirectoryTab(compSearch, compCountPill, compTop3, compGrid, compGenderWrap)) });
        tabs.Items.Add(new TabItem { Header = Loc.T("Nations", "Quốc gia"), Content = natSplit });
        tabs.Items.Add(new TabItem { Header = Loc.T("Stadiums", "Sân vận động"), Content = OriginTheme.Card(Loc.T("Stadiums", "Hệ thống sân vận động"), WrapDirectoryTab(stadSearch, stadCountPill, stadTop3, stadGrid)) });
        tabs.SelectedIndex = 0;

        var rootGrid = new Grid
        {
            Margin = OriginTheme.PageMargin,
            RowDefinitions = new RowDefinitions("Auto,*"),
            RowSpacing = 14,
        };
        rootGrid.Children.Add(OriginTheme.PageHeader(Loc.T("Clubs, Staff & World Directory", "CLB, Ban huấn luyện & Dữ liệu thế giới")));
        Grid.SetRow(tabs, 1);
        rootGrid.Children.Add(tabs);
        Content = rootGrid;
    }

    public void RefreshAll() => ApplyClubFilter();

    void ApplyClubFilter()
    {
        string q = _clubSearchBox.Text?.Trim() ?? "";
        var clubs = _state.World.Clubs
            .Where(c => (_clubGenderFilter == 0 || (_clubGenderFilter == 1 && !c.IsWomensClub) || (_clubGenderFilter == 2 && c.IsWomensClub))
                     && (string.IsNullOrEmpty(q)
                         || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || c.CompetitionName.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(c => c.IsUserControlled)
            .ThenByDescending(c => c.Reputation)
            .Take(250)
            .ToArray();
        _clubsList.ItemsSource = clubs;
        if (_pendingJumpSearchText is not null && !string.Equals(q, _pendingJumpSearchText, StringComparison.OrdinalIgnoreCase))
        {
            _pendingJumpClubId = null;
            _pendingJumpSearchText = null;
        }
        int preferredId = _pendingJumpClubId ?? _state.SelectedClubId;
        _clubsList.SelectedItem = clubs.FirstOrDefault(c => c.Id == preferredId) ?? clubs.FirstOrDefault();
        if (clubs.Length == 0)
        {
            string msg = _state.World.Clubs.Count == 0
                ? Loc.T("No clubs loaded yet. Attach running FM27 to inspect live clubs, finances & facilities.", "Chưa có CLB nào. Kết nối FM27 đang chạy để xem tài chính, sân tập & đội hình.")
                : Loc.T($"No club matches \"{q}\".", $"Không tìm thấy CLB nào khớp với \"{q}\".");
            _clubDetail.Content = new Border
            {
                Padding = new Thickness(24),
                Child = new TextBlock
                {
                    Text = msg,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
            };
        }
    }

    void ShowClub(ClubEntity club)
    {
        _rebuildingClub = true;
        try
        {
            ShowClubCore(club);
        }
        finally
        {
            _rebuildingClub = false;
        }
    }

    void ShowClubCore(ClubEntity club)
    {
        bool vi = Loc.IsVi;
        var squad = _state.SquadOf(club);
        long squadWageSum = squad.Sum(p => (long)p.WageWeeklyEur);
        long effectiveUsedWage = club.WageUsedWeeklyEur > 0 ? club.WageUsedWeeklyEur : squadWageSum;

        ulong ClubSandboxKey(uint fieldTag) => ((ulong)(uint)club.Id << 16) | (0x1000u + fieldTag);

        bool GuardDisconnectedClub()
        {
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before editing.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chỉnh sửa."), isWarning: true);
                return true;
            }
            if (!_state.IsDisconnectedLiveWorld) return false;
            string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
            string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
            _state.NotifyToast(Loc.T(
                $"{gameName} disconnected — press {reloadKey} to reconnect before editing.",
                $"Đã mất kết nối {gameName} — hãy bấm {reloadKey} để kết nối lại trước khi sửa."), isWarning: true);
            return true;
        }

        void NotifyLedgerMutatedSilently()
        {
            _suppressSelfLedgerRefresh = true;
            try { _state.NotifyLedgerMutated(); }
            finally { _suppressSelfLedgerRefresh = false; }
        }

        // Helper builders wired cleanly to live RAM & Sandbox TransactionLedger
        bool WriteFin(
            long? bal = null, long? tb = null, long? stb = null,
            long? wb = null, byte? pct = null, float? mt = null, float? st = null)
        {
            if (GuardDisconnectedClub()) return false;
            if (_state.LiveSession is { } sess)
            {
                if (!sess.WriteClubFinances(club, _state.Ledger, bal, tb, stb, wb, pct, mt, st))
                {
                    string gameName = _state.IsTouchMode ? "FM Touch" : "FM27";
                    _state.NotifyToast(Loc.T(
                        $"Finance field cannot be written to {gameName} RAM for this club.",
                        $"Mục tài chính này chưa hỗ trợ ghi RAM {gameName} cho CLB này."), isWarning: true);
                    return false;
                }
                NotifyLedgerMutatedSilently();
                return true;
            }
            if (!_state.CanEditSandbox) return false;
            _state.Ledger.BeginBatch();
            try
            {
                if (bal is long nextBal && nextBal != club.BalanceEur)
                {
                    long oldBal = club.BalanceEur;
                    club.BalanceEur = nextBal;
                    _state.Ledger.Record(ClubSandboxKey(1), TransactionLedger.Int32Bytes((int)Math.Clamp(oldBal, -1_500_000_000L, 2_000_000_000L)),
                        TransactionLedger.Int32Bytes((int)Math.Clamp(nextBal, -1_500_000_000L, 2_000_000_000L)),
                        $"{club.Name}: Balance -> €{nextBal:N0}",
                        onUndo: () => club.BalanceEur = oldBal, onRedo: () => club.BalanceEur = nextBal, isRamBacked: false);
                }
                if (tb is long nextTb && nextTb != club.TransferBudgetEur)
                {
                    long oldTb = club.TransferBudgetEur;
                    club.TransferBudgetEur = nextTb;
                    _state.Ledger.Record(ClubSandboxKey(2), TransactionLedger.Int32Bytes((int)Math.Clamp(oldTb, 0, 2_000_000_000L)),
                        TransactionLedger.Int32Bytes((int)Math.Clamp(nextTb, 0, 2_000_000_000L)),
                        $"{club.Name}: Transfer Budget -> €{nextTb:N0}",
                        onUndo: () => club.TransferBudgetEur = oldTb, onRedo: () => club.TransferBudgetEur = nextTb, isRamBacked: false);
                }
                if (stb is long nextStb && nextStb != club.SeasonTransferBudgetEur)
                {
                    long oldStb = club.SeasonTransferBudgetEur;
                    club.SeasonTransferBudgetEur = nextStb;
                    _state.Ledger.Record(ClubSandboxKey(3), TransactionLedger.Int32Bytes((int)Math.Clamp(oldStb, 0, 2_000_000_000L)),
                        TransactionLedger.Int32Bytes((int)Math.Clamp(nextStb, 0, 2_000_000_000L)),
                        $"{club.Name}: Season Transfer Budget -> €{nextStb:N0}",
                        onUndo: () => club.SeasonTransferBudgetEur = oldStb, onRedo: () => club.SeasonTransferBudgetEur = nextStb, isRamBacked: false);
                }
                if (wb is long nextWb && nextWb != club.WageBudgetWeeklyEur)
                {
                    long oldWb = club.WageBudgetWeeklyEur;
                    club.WageBudgetWeeklyEur = nextWb;
                    _state.Ledger.Record(ClubSandboxKey(4), TransactionLedger.Int32Bytes((int)Math.Clamp(oldWb, 0, 1_500_000_000L)),
                        TransactionLedger.Int32Bytes((int)Math.Clamp(nextWb, 0, 1_500_000_000L)),
                        $"{club.Name}: Wage Budget -> €{nextWb:N0}/w",
                        onUndo: () => club.WageBudgetWeeklyEur = oldWb, onRedo: () => club.WageBudgetWeeklyEur = nextWb, isRamBacked: false);
                }
                if (pct is byte nextPct && nextPct != club.TransferRevenueRetainedPct)
                {
                    byte oldPct = club.TransferRevenueRetainedPct;
                    club.TransferRevenueRetainedPct = nextPct;
                    _state.Ledger.Record(ClubSandboxKey(5), [oldPct], [nextPct],
                        $"{club.Name}: Revenue Retained -> {nextPct}%",
                        onUndo: () => club.TransferRevenueRetainedPct = oldPct, onRedo: () => club.TransferRevenueRetainedPct = nextPct, isRamBacked: false);
                }
                if (mt is float nextMt && Math.Abs(nextMt - club.MatchdayTicketPriceEur) > 0.01f)
                {
                    float oldMt = club.MatchdayTicketPriceEur;
                    club.MatchdayTicketPriceEur = nextMt;
                    _state.Ledger.Record(ClubSandboxKey(6), TransactionLedger.SingleBytes(oldMt), TransactionLedger.SingleBytes(nextMt),
                        $"{club.Name}: Ticket Price -> €{nextMt:0.00}",
                        onUndo: () => club.MatchdayTicketPriceEur = oldMt, onRedo: () => club.MatchdayTicketPriceEur = nextMt, isRamBacked: false);
                }
                if (st is float nextSt && Math.Abs(nextSt - club.SeasonTicketPriceEur) > 0.01f)
                {
                    float oldSt = club.SeasonTicketPriceEur;
                    club.SeasonTicketPriceEur = nextSt;
                    _state.Ledger.Record(ClubSandboxKey(7), TransactionLedger.SingleBytes(oldSt), TransactionLedger.SingleBytes(nextSt),
                        $"{club.Name}: Season Ticket -> €{nextSt:0.00}",
                        onUndo: () => club.SeasonTicketPriceEur = oldSt, onRedo: () => club.SeasonTicketPriceEur = nextSt, isRamBacked: false);
                }
            }
            finally
            {
                _state.Ledger.EndBatch();
            }
            NotifyLedgerMutatedSilently();
            return true;
        }

        bool WriteFac(
            short? rep = null, byte? morale = null,
            byte? trn = null, byte? yth = null, byte? jCoach = null,
            byte? yRec = null, byte? corp = null, byte? yImp = null,
            short? yr = null, int? att = null, int? holders = null, int? cap = null)
        {
            if (GuardDisconnectedClub()) return false;
            if (_state.LiveSession is { } sess)
            {
                if (!sess.WriteClubFacilitiesAndProfile(
                    club, _state.Ledger, rep, morale, trn, yth, jCoach, yRec, corp, yImp, yr, att, holders, cap))
                {
                    _state.NotifyToast(Loc.T(
                        "Club profile/facility field has no writable RAM address.",
                        "Mục cơ sở vật chất / hồ sơ CLB này chưa có địa chỉ RAM để ghi."), isWarning: true);
                    return false;
                }
                NotifyLedgerMutatedSilently();
                return true;
            }
            if (!_state.CanEditSandbox) return false;
            _state.Ledger.BeginBatch();
            try
            {
                void FacByte(byte? next, byte oldVal, Action<byte> setter, uint tag, string label)
                {
                    if (next is not byte v) return;
                    byte clamped = Math.Clamp(v, (byte)1, (byte)20);
                    if (clamped == oldVal) return;
                    setter(clamped);
                    _state.Ledger.Record(ClubSandboxKey(tag), [oldVal], [clamped], $"{club.Name}: {label} -> {clamped}",
                        onUndo: () => setter(oldVal), onRedo: () => setter(clamped), isRamBacked: false);
                }
                if (rep is short nextRep && nextRep != club.Reputation)
                {
                    short oldRep = club.Reputation;
                    short clamped = Math.Clamp(nextRep, (short)1, (short)10000);
                    club.Reputation = clamped;
                    _state.Ledger.Record(ClubSandboxKey(10), TransactionLedger.Int16Bytes(oldRep), TransactionLedger.Int16Bytes(clamped), $"{club.Name}: Reputation -> {clamped}",
                        onUndo: () => club.Reputation = oldRep, onRedo: () => club.Reputation = clamped, isRamBacked: false);
                }
                FacByte(morale, club.Morale, v => club.Morale = v, 11, "Morale");
                FacByte(trn, club.TrainingFacilities, v => club.TrainingFacilities = v, 12, "Training Facilities");
                FacByte(yth, club.YouthFacilities, v => club.YouthFacilities = v, 13, "Youth Facilities");
                FacByte(jCoach, club.JuniorCoaching, v => club.JuniorCoaching = v, 14, "Junior Coaching");
                FacByte(yRec, club.YouthRecruitment, v => club.YouthRecruitment = v, 15, "Youth Recruitment");
                FacByte(corp, club.CorporateFacilities, v => club.CorporateFacilities = v, 16, "Corporate Facilities");
                FacByte(yImp, club.YouthImportance, v => club.YouthImportance = v, 17, "Youth Importance");
                if (yr is short nextYr && nextYr != club.YearFounded)
                {
                    short oldYr = club.YearFounded;
                    club.YearFounded = nextYr;
                    _state.Ledger.Record(ClubSandboxKey(18), TransactionLedger.Int16Bytes(oldYr), TransactionLedger.Int16Bytes(nextYr), $"{club.Name}: Founded -> {nextYr}",
                        onUndo: () => club.YearFounded = oldYr, onRedo: () => club.YearFounded = nextYr, isRamBacked: false);
                }
                if (att is int nextAtt && nextAtt != club.AverageAttendance)
                {
                    int oldAtt = club.AverageAttendance;
                    club.AverageAttendance = nextAtt;
                    _state.Ledger.Record(ClubSandboxKey(19), TransactionLedger.Int32Bytes(oldAtt), TransactionLedger.Int32Bytes(nextAtt), $"{club.Name}: Avg Attendance -> {nextAtt:N0}",
                        onUndo: () => club.AverageAttendance = oldAtt, onRedo: () => club.AverageAttendance = nextAtt, isRamBacked: false);
                }
                if (holders is int nextHolders && nextHolders != club.SeasonTicketHolders)
                {
                    int oldHolders = club.SeasonTicketHolders;
                    club.SeasonTicketHolders = nextHolders;
                    _state.Ledger.Record(ClubSandboxKey(20), TransactionLedger.Int32Bytes(oldHolders), TransactionLedger.Int32Bytes(nextHolders), $"{club.Name}: Season Ticket Holders -> {nextHolders:N0}",
                        onUndo: () => club.SeasonTicketHolders = oldHolders, onRedo: () => club.SeasonTicketHolders = nextHolders, isRamBacked: false);
                }
                if (cap is int nextCap && nextCap != club.StadiumCapacity)
                {
                    int oldCap = club.StadiumCapacity;
                    club.StadiumCapacity = nextCap;
                    _state.Ledger.Record(ClubSandboxKey(21), TransactionLedger.Int32Bytes(oldCap), TransactionLedger.Int32Bytes(nextCap), $"{club.Name}: Stadium Capacity -> {nextCap:N0}",
                        onUndo: () => club.StadiumCapacity = oldCap, onRedo: () => club.StadiumCapacity = nextCap, isRamBacked: false);
                }
            }
            finally
            {
                _state.Ledger.EndBatch();
            }
            NotifyLedgerMutatedSilently();
            return true;
        }

        // KPI live hosts
        var kpiBalHost = new ContentControl();
        var kpiTbHost = new ContentControl();
        var kpiWageHost = new ContentControl();
        var kpiFacHost = new ContentControl();
        var wageBarHost = new ContentControl();
        var fillBarHost = new ContentControl();
        var annualWageSummary = new TextBlock { FontSize = 12, Foreground = OriginTheme.AccentCyan, VerticalAlignment = VerticalAlignment.Center };

        void RefreshClubIndicators()
        {
            double balM = club.BalanceEur / 1_000_000.0;
            kpiBalHost.Content = OriginTheme.KpiTile(
                Loc.T("Club Balance", "Số dư quỹ"),
                $"€{balM:0.0}M",
                club.BalanceEur >= 0 ? OriginTheme.AccentEmerald : OriginTheme.AccentRed);

            double tbM = club.TransferBudgetEur / 1_000_000.0;
            kpiTbHost.Content = OriginTheme.KpiTile(
                Loc.T("Transfer Budget", "Ngân sách CN"),
                $"€{tbM:0.0}M",
                OriginTheme.AccentCyan);

            double wbM = club.WageBudgetWeeklyEur / 1_000_000.0;
            double ratio = club.WageBudgetWeeklyEur > 0 ? (double)effectiveUsedWage / club.WageBudgetWeeklyEur : 0;
            IBrush wageBrush = ratio > 1.0 ? OriginTheme.AccentRed : (ratio > 0.85 ? OriginTheme.AccentAmber : OriginTheme.AccentEmerald);
            kpiWageHost.Content = OriginTheme.KpiTile(
                Loc.T("Wage Budget / wk", "Quỹ lương / tuần"),
                $"€{wbM:0.00}M",
                wageBrush);

            double facAvg = (club.TrainingFacilities + club.YouthFacilities + club.JuniorCoaching + club.YouthRecruitment + club.CorporateFacilities) / 5.0;
            kpiFacHost.Content = OriginTheme.KpiTile(
                Loc.T("Facilities Avg", "Cơ sở TB"),
                $"{facAvg:0.0}/20",
                OriginTheme.ScoreBrush(facAvg * 5.0));

            annualWageSummary.Text = Loc.T(
                $"Annual Cap ≈ €{club.WageBudgetWeeklyEur * 52.0 / 1_000_000.0:0.00}M / yr",
                $"Trần lương năm ≈ €{club.WageBudgetWeeklyEur * 52.0 / 1_000_000.0:0.00}M / năm");

            double wageMax = Math.Max(Math.Max(club.WageBudgetWeeklyEur, effectiveUsedWage), 1);
            long headroom = club.WageBudgetWeeklyEur - effectiveUsedWage;
            string wageTxt = headroom >= 0
                ? Loc.T($"€{effectiveUsedWage / 1_000_000.0:0.00}M / €{wbM:0.00}M (+€{headroom / 1000.0:N0}k free)", $"€{effectiveUsedWage / 1_000_000.0:0.00}M / €{wbM:0.00}M (dư €{headroom / 1000.0:N0}k)")
                : Loc.T($"€{effectiveUsedWage / 1_000_000.0:0.00}M / €{wbM:0.00}M (OVER €{-headroom / 1000.0:N0}k)", $"€{effectiveUsedWage / 1_000_000.0:0.00}M / €{wbM:0.00}M (VƯỢT €{-headroom / 1000.0:N0}k)");
            wageBarHost.Content = MetricBar.Row(Loc.T("Wage Usage", "Mức dùng quỹ lương"), effectiveUsedWage, wageTxt, wageMax, wageBrush, 145);

            int capEff = Math.Max(club.StadiumCapacity, Math.Max(club.AverageAttendance, 1));
            double fillPct = club.StadiumCapacity > 0 ? Math.Min(100.0, club.AverageAttendance * 100.0 / club.StadiumCapacity) : 0;
            fillBarHost.Content = MetricBar.Row(
                Loc.T("Stadium Fill", "Tỉ lệ lấp đầy SVĐ"),
                fillPct,
                club.StadiumCapacity > 0 ? $"{fillPct:0.0}% ({club.AverageAttendance:N0} / {club.StadiumCapacity:N0})" : $"{club.AverageAttendance:N0}",
                100.0,
                OriginTheme.ScoreBrush(fillPct),
                145);
        }
        RefreshClubIndicators();

        // Hero action buttons
        var maxFacBtn = new Button { Content = Loc.T("Max Facilities (20)", "Tối đa cơ sở (20)"), Height = 29, Classes = { "accent" } };
        maxFacBtn.Click += (_, _) =>
        {
            if (!WriteFac(trn: 20, yth: 20, jCoach: 20, yRec: 20, corp: 20, yImp: 20)) return;
            _state.NotifyToast(Loc.T($"Maximized all facilities (20/20) for {club.Name}.", $"Đã nâng tối đa toàn bộ cơ sở vật chất (20/20) cho {club.Name}."));
            ShowClub(club);
        };

        var addBudgetBtn = new Button { Content = Loc.T("+€100M Finance", "+100M € Tài chính"), Height = 29, Classes = { "chip" } };
        addBudgetBtn.Click += (_, _) =>
        {
            if (club.HasFullFinances)
            {
                if (!WriteFin(
                    bal: Math.Max(club.BalanceEur, 0) + 100_000_000L,
                    tb: club.TransferBudgetEur + 100_000_000L,
                    stb: Math.Max(club.SeasonTransferBudgetEur, club.TransferBudgetEur) + 100_000_000L,
                    pct: 100)) return;
                _state.NotifyToast(Loc.T($"Added +€100M to {club.Name} balance & budget.", $"Đã bơm +€100M vào quỹ và ngân sách CN cho {club.Name}."));
            }
            else
            {
                if (!WriteFin(bal: Math.Max(club.BalanceEur, 0) + 100_000_000L)) return;
                _state.NotifyToast(Loc.T($"Added +€100M to {club.Name} balance (balance-only club).", $"Đã cộng +€100M vào Số dư của {club.Name} (CLB này dùng CLUB_FINANCE_BASE)."));
            }
            ShowClub(club);
        };

        void HealWholeSquad()
        {
            if (GuardDisconnectedClub()) return;
            int count = MassEditEngine.ApplyBatch(squad, MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(
                count > 0
                    ? Loc.T($"Restored 100% fitness for {count} players.", $"Đã hồi phục 100% thể lực cho {count} cầu thủ.")
                    : Loc.T("No valid RAM-backed players modified.", "Không có cầu thủ nào có địa chỉ RAM hợp lệ để sửa."),
                isWarning: count == 0);
            if (count > 0) ShowClub(club);
        }

        var healHeroBtn = new Button { Content = Loc.T("Heal Whole Squad", "Hồi 100% cả đội"), Height = 29, Classes = { "chip" } };
        healHeroBtn.Click += (_, _) => HealWholeSquad();

        string ClubStatusLabel() => club.ClubStatusCode switch
        {
            1 => Loc.T("Professional", "Chuyên nghiệp"),
            2 => Loc.T("Semi-Pro", "Bán chuyên"),
            3 => Loc.T("Amateur", "Nghiệp dư"),
            _ => Loc.T("Academy / Club", "CLB"),
        };

        var clubHeroBody = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        clubHeroBody.Children.Add(new ClubCrestControl(club, 48));
        var clubTitleStack = new StackPanel
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = $"{club.Name} ({club.ShortName})", FontSize = 18.5, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                        OriginTheme.Pill(ClubStatusLabel(), OriginTheme.AccentEmerald, 10.5),
                    },
                },
                new WrapPanel
                {
                    ItemSpacing = 6,
                    LineSpacing = 4,
                    Children =
                    {
                        OriginTheme.Pill(string.IsNullOrWhiteSpace(club.NationName) ? club.CompetitionName : $"{club.CompetitionName} · {club.NationName}", OriginTheme.AccentCyan, 10.5),
                        OriginTheme.Pill(club.StadiumCapacity > 0 ? $"{Loc.T("Stadium", "SVĐ")}: {club.StadiumName} ({club.StadiumCapacity:N0})" : $"{Loc.T("Stadium", "SVĐ")}: {club.StadiumName}", OriginTheme.TextSecondary, 10.5),
                        OriginTheme.Pill($"{Loc.T("Est.", "Thành lập")} {club.YearFounded}", OriginTheme.TextSecondary, 10.5),
                        OriginTheme.Pill($"Rep {club.Reputation:N0}", OriginTheme.AccentAmber, 10.5),
                    },
                },
            },
        };
        Grid.SetColumn(clubTitleStack, 1);
        clubHeroBody.Children.Add(clubTitleStack);

        var heroBtnsWrap = new WrapPanel { MaxWidth = 310, ItemSpacing = 6, LineSpacing = 6, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Children = { maxFacBtn, addBudgetBtn, healHeroBtn } };
        Grid.SetColumn(heroBtnsWrap, 2);
        clubHeroBody.Children.Add(heroBtnsWrap);

        var kpiRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        kpiRow.Children.Add(kpiBalHost);
        Grid.SetColumn(kpiTbHost, 1); kpiRow.Children.Add(kpiTbHost);
        Grid.SetColumn(kpiWageHost, 2); kpiRow.Children.Add(kpiWageHost);
        Grid.SetColumn(kpiFacHost, 3); kpiRow.Children.Add(kpiFacHost);

        // --- TAB 1: FINANCES & TICKETS ---
        NumericUpDown MoneyNud(long initVal, long min, long max, long inc, Func<long, bool> commit)
        {
            long acceptedVal = Math.Clamp(initVal, min, max);
            var n = new NumericUpDown
            {
                Minimum = min, Maximum = max, Increment = inc, Value = acceptedVal,
                FormatString = "N0", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 32, ShowButtonSpinner = false,
            };
            n.ValueChanged += (_, _) =>
            {
                if (_rebuildingClub || !n.IsAttachedToVisualTree()) return;
                if (n.Value is decimal d)
                {
                    long nextVal = (long)d;
                    if (!commit(nextVal))
                    {
                        _rebuildingClub = true; n.Value = acceptedVal; _rebuildingClub = false;
                        return;
                    }
                    acceptedVal = nextVal;
                    RefreshClubIndicators();
                }
            };
            return n;
        }

        var balBox = MoneyNud(club.BalanceEur, -1_500_000_000L, 2_000_000_000L, 5_000_000L, v => WriteFin(bal: v));
        var tbBox = MoneyNud(club.TransferBudgetEur, 0L, 2_000_000_000L, 2_000_000L, v => WriteFin(tb: v));
        var stbBox = MoneyNud(club.SeasonTransferBudgetEur, 0L, 2_000_000_000L, 2_000_000L, v => WriteFin(stb: v));
        var wbBox = MoneyNud(club.WageBudgetWeeklyEur, 0L, 500_000_000L, 100_000L, v => WriteFin(wb: v));
        var pctBox = MoneyNud(club.TransferRevenueRetainedPct, 0L, 100L, 5L, v => WriteFin(pct: (byte)v));

        bool financeBaseWritable = !_state.IsDisconnectedLiveWorld && (!_state.World.IsLiveProcess || club.FinanceAddress >= 0x10000);
        if (!financeBaseWritable)
        {
            balBox.IsEnabled = false;
            ToolTip.SetTip(balBox, _state.IsDisconnectedLiveWorld
                ? Loc.T("FM27 disconnected — reconnect before editing.", "Đã mất kết nối FM27 — kết nối lại trước khi sửa.")
                : Loc.T("Read-only: club finance pointer unavailable.", "Chỉ đọc: CLB chưa có địa chỉ tài chính trên RAM."));
        }
        bool fullFinWritable = !_state.IsDisconnectedLiveWorld && (!_state.World.IsLiveProcess || club.HasFullFinances);
        if (!fullFinWritable)
        {
            string finTip = _state.IsDisconnectedLiveWorld
                ? Loc.T("FM27 disconnected — reconnect before editing.", "Đã mất kết nối FM27 — kết nối lại trước khi sửa.")
                : Loc.T("Read-only: club uses CLUB_FINANCE_BASE (balance-only in FM27 RAM).", "Chỉ đọc: CLB này dùng CLUB_FINANCE_BASE (chỉ sửa được Số dư quỹ trên RAM).");
            tbBox.IsEnabled = false; ToolTip.SetTip(tbBox, finTip);
            stbBox.IsEnabled = false; ToolTip.SetTip(stbBox, finTip);
            wbBox.IsEnabled = false; ToolTip.SetTip(wbBox, finTip);
            pctBox.IsEnabled = false; ToolTip.SetTip(pctBox, finTip);
        }

        var finFieldsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 10,
            RowSpacing = 8,
        };
        finFieldsGrid.Children.Add(Labeled(Loc.T("Overall Balance (€)", "Số dư quỹ tổng (€)"), balBox));
        var cTb = Labeled(Loc.T("Transfer Budget Remaining (€)", "Ngân sách chuyển nhượng (€)"), tbBox);
        Grid.SetColumn(cTb, 1); finFieldsGrid.Children.Add(cTb);

        var cStb = Labeled(Loc.T("Season Initial Transfer Budget (€)", "Ngân sách CN ban đầu mùa (€)"), stbBox);
        Grid.SetRow(cStb, 1); finFieldsGrid.Children.Add(cStb);
        var cWb = Labeled(Loc.T("Weekly Wage Budget (€/wk)", "Quỹ lương tuần (€/tuần)"), wbBox);
        Grid.SetRow(cWb, 1); Grid.SetColumn(cWb, 1); finFieldsGrid.Children.Add(cWb);

        var cPct = Labeled(Loc.T("% Transfer Revenue Retained", "% Doanh thu bán giữ lại (0–100%)"), pctBox);
        Grid.SetRow(cPct, 2); finFieldsGrid.Children.Add(cPct);
        var cAnnual = new Border
        {
            Background = OriginTheme.SurfaceBg, BorderBrush = OriginTheme.BorderSubtle, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Height = 32, Padding = new Thickness(10, 0),
            Child = annualWageSummary,
        };
        var cAnnualBox = Labeled(Loc.T("Annual Wage Cap Summary", "Tổng trần lương năm"), cAnnual);
        Grid.SetRow(cAnnualBox, 2); Grid.SetColumn(cAnnualBox, 1); finFieldsGrid.Children.Add(cAnnualBox);

        var qPlus50BalBtn = new Button { Content = Loc.T("+€50M Balance", "+50M € Số dư"), Classes = { "chip" }, Height = 26 };
        qPlus50BalBtn.Click += (_, _) => { WriteFin(bal: club.BalanceEur + 50_000_000L); ShowClub(club); };
        var qPlus100TbBtn = new Button { Content = Loc.T("+€100M Transfer", "+100M € Chuyển nhượng"), Classes = { "chip" }, Height = 26, IsEnabled = fullFinWritable };
        qPlus100TbBtn.Click += (_, _) => { WriteFin(tb: club.TransferBudgetEur + 100_000_000L, stb: club.SeasonTransferBudgetEur + 100_000_000L); ShowClub(club); };
        var qPlus500WageBtn = new Button { Content = Loc.T("+€500K/w Wage", "+500K €/tuần Lương"), Classes = { "chip" }, Height = 26, IsEnabled = fullFinWritable };
        qPlus500WageBtn.Click += (_, _) => { WriteFin(wb: club.WageBudgetWeeklyEur + 500_000L); ShowClub(club); };
        var q100PctBtn = new Button { Content = Loc.T("100% Sales Retained", "Giữ 100% tiền bán"), Classes = { "chip" }, Height = 26, IsEnabled = fullFinWritable };
        q100PctBtn.Click += (_, _) => { WriteFin(pct: 100); ShowClub(club); };
        var qWipeDebtBtn = new Button { Content = Loc.T("Wipe Debt & Set €250M", "Xóa nợ & Quỹ 250M €"), Classes = { "chip" }, Height = 26 };
        qWipeDebtBtn.Click += (_, _) =>
        {
            if (club.HasFullFinances)
                WriteFin(bal: Math.Max(250_000_000L, club.BalanceEur), tb: Math.Max(150_000_000L, club.TransferBudgetEur), pct: 100);
            else
                WriteFin(bal: Math.Max(250_000_000L, club.BalanceEur));
            ShowClub(club);
        };

        var finLeftBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                finFieldsGrid,
            },
        };
        if (!fullFinWritable)
        {
            finLeftBody.Children.Add(OriginTheme.Pill(
                Loc.T("Balance-only club (CLUB_FINANCE_BASE) — Transfer/Wage budgets locked for safety", "CLB chỉ có Số dư (CLUB_FINANCE_BASE) — khóa sửa Ngân sách/Quỹ lương để bảo vệ RAM"),
                OriginTheme.AccentAmber,
                11));
        }
        finLeftBody.Children.AddRange(
        [
            OriginTheme.SectionDivider(),
            wageBarHost,
            new TextBlock
            {
                Text = Loc.T(
                    $"Squad Payroll (players read): €{squadWageSum / 1_000_000.0:0.00}M/wk · Total Committed (incl. bonuses/staff): €{club.CommittedWageWeeklyEur / 1_000_000.0:0.00}M/wk",
                    $"Lương cầu thủ đang đọc: €{squadWageSum / 1_000_000.0:0.00}M/tuần · Tổng cam kết CLB: €{club.CommittedWageWeeklyEur / 1_000_000.0:0.00}M/tuần"),
                FontSize = 11,
                Foreground = OriginTheme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
            },
            OriginTheme.SectionDivider(),
            new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { qPlus50BalBtn, qPlus100TbBtn, qPlus500WageBtn, q100PctBtn, qWipeDebtBtn } },
        ]);

        // Right Card: Tickets, Attendance & Stadium
        NumericUpDown FloatNud(float initVal, float max, Func<float, bool> commit)
        {
            decimal acceptedVal = (decimal)Math.Clamp(initVal, 0, max);
            var n = new NumericUpDown
            {
                Minimum = 0, Maximum = (decimal)max, Increment = 5, Value = acceptedVal,
                FormatString = "0.00", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 32, ShowButtonSpinner = false,
            };
            n.ValueChanged += (_, _) =>
            {
                if (_rebuildingClub || !n.IsAttachedToVisualTree()) return;
                if (n.Value is decimal d)
                {
                    if (!commit((float)d))
                    {
                        _rebuildingClub = true; n.Value = acceptedVal; _rebuildingClub = false;
                        return;
                    }
                    acceptedVal = d;
                    RefreshClubIndicators();
                }
            };
            return n;
        }

        var mtBox = FloatNud(club.MatchdayTicketPriceEur, 500f, v => WriteFin(mt: v));
        var stPriceBox = FloatNud(club.SeasonTicketPriceEur, 5000f, v => WriteFin(st: v));
        var attBox = MoneyNud(club.AverageAttendance, 0L, 250_000L, 1000L, v => WriteFac(att: (int)v));
        var stHoldersBox = MoneyNud(club.SeasonTicketHolders, 0L, 200_000L, 1000L, v => WriteFac(holders: (int)v));
        var stadCapBox = MoneyNud(Math.Max(500L, club.StadiumCapacity), 500L, 250_000L, 2000L, v => WriteFac(cap: (int)v));

        var ticketGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 10,
            RowSpacing = 8,
        };
        ticketGrid.Children.Add(Labeled(Loc.T("Matchday Ticket (€)", "Giá vé trận đấu TB (€)"), mtBox));
        var cStP = Labeled(Loc.T("Season Ticket (€)", "Giá vé mùa TB (€)"), stPriceBox);
        Grid.SetColumn(cStP, 1); ticketGrid.Children.Add(cStP);

        var cAtt = Labeled(Loc.T("Average Attendance", "Khán giả TB / trận"), attBox);
        Grid.SetRow(cAtt, 1); ticketGrid.Children.Add(cAtt);
        var cHolders = Labeled(Loc.T("Season Ticket Holders", "Số người mua vé mùa"), stHoldersBox);
        Grid.SetRow(cHolders, 1); Grid.SetColumn(cHolders, 1); ticketGrid.Children.Add(cHolders);

        var cStadCap = Labeled(Loc.T($"Stadium Capacity ({club.StadiumName})", $"Sức chứa SVĐ ({club.StadiumName})"), stadCapBox);
        Grid.SetRow(cStadCap, 2); Grid.SetColumnSpan(cStadCap, 2); ticketGrid.Children.Add(cStadCap);

        var expandStadBtn = new Button { Content = Loc.T("+10,000 Capacity", "+10,000 chỗ SVĐ"), Classes = { "chip" }, Height = 26 };
        expandStadBtn.Click += (_, _) => { if (WriteFac(cap: Math.Min(250_000, Math.Max(club.StadiumCapacity, 1000) + 10_000))) ShowClub(club); };
        var fillOutBtn = new Button { Content = Loc.T("Sell Out Attendance", "Khán giả kín sân 98%"), Classes = { "chip" }, Height = 26 };
        fillOutBtn.Click += (_, _) =>
        {
            int targetAtt = club.StadiumCapacity > 0 ? (int)(club.StadiumCapacity * 0.98) : 65000;
            if (WriteFac(att: targetAtt, holders: (int)(targetAtt * 0.72)))
                ShowClub(club);
        };

        var finRightBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                ticketGrid,
                OriginTheme.SectionDivider(),
                fillBarHost,
                new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { expandStadBtn, fillOutBtn } },
            },
        };

        var finSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("1.18*,0.85*"), ColumnSpacing = 12, Margin = new Thickness(0, 8, 0, 0) };
        var finLeftCard = OriginTheme.Card(Loc.T("Budgets & Wage Payroll", "Ngân sách & Quỹ lương"), finLeftBody);
        finSplit.Children.Add(finLeftCard);
        var finRightCard = OriginTheme.Card(Loc.T("Tickets, Fans & Stadium", "Giá vé, Khán giả & Sân vận động"), finRightBody);
        Grid.SetColumn(finRightCard, 1);
        finSplit.Children.Add(finRightCard);
        OriginTheme.WireSoftFocusColumns(finLeftCard, finRightCard);

        // --- TAB 2: FACILITIES (1-20), REPUTATION & PROFILE ---
        Control BuildFacilityRow(string title, byte initVal, int rowIdx, Func<byte, bool> commit)
        {
            int latestVal = Math.Clamp((int)initVal, 1, 20);
            var st = OriginTheme.AttrStyle(latestVal, false);
            var barHost = new ContentControl { Content = new MetricBar(latestVal, 20, st.Text) { Width = 44, Height = 4 }, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var numBox = new TextBox
            {
                Text = latestVal.ToString(), MinHeight = 0, MinWidth = 0, Height = 22, MaxLength = 2,
                Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 12.5, FontWeight = st.Weight, Foreground = st.Text, Classes = { "attr-num" },
            };
            var numBadge = new Border
            {
                Width = 40, Height = 24, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
                Background = st.Fill, BorderBrush = st.Border, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right,
                Child = numBox,
            };

            void CommitVal(byte v)
            {
                byte clamped = Math.Clamp(v, (byte)1, (byte)20);
                if (!commit(clamped))
                {
                    numBox.Text = latestVal.ToString();
                    var revSt = OriginTheme.AttrStyle(latestVal, false);
                    numBox.Foreground = revSt.Text;
                    numBox.FontWeight = revSt.Weight;
                    numBadge.Background = revSt.Fill;
                    numBadge.BorderBrush = revSt.Border;
                    barHost.Content = new MetricBar(latestVal, 20, revSt.Text) { Width = 44, Height = 4 };
                    return;
                }
                latestVal = clamped;
                var nextSt = OriginTheme.AttrStyle(clamped, false);
                numBox.Text = clamped.ToString();
                numBox.Foreground = nextSt.Text;
                numBox.FontWeight = nextSt.Weight;
                numBadge.Background = nextSt.Fill;
                numBadge.BorderBrush = nextSt.Border;
                barHost.Content = new MetricBar(clamped, 20, nextSt.Text) { Width = 44, Height = 4 };
                RefreshClubIndicators();
            }

            void ParseText()
            {
                if (_rebuildingClub || !numBox.IsAttachedToVisualTree()) return;
                if (int.TryParse(numBox.Text?.Trim(), out int p))
                {
                    CommitVal((byte)Math.Clamp(p, 1, 20));
                }
                else
                {
                    numBox.Text = latestVal.ToString();
                    var stRest = OriginTheme.AttrStyle(latestVal, false);
                    numBadge.Background = stRest.Fill;
                    numBadge.BorderBrush = stRest.Border;
                }
            }

            numBox.GotFocus += (_, _) =>
            {
                numBadge.Background = OriginTheme.SurfaceBg;
                numBadge.BorderBrush = OriginTheme.AccentCyan;
            };
            numBox.LostFocus += (_, _) => ParseText();
            numBox.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    ParseText();
                    TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up) { CommitVal((byte)Math.Min(20, latestVal + 1)); e.Handled = true; }
                else if (e.Key == Key.Down) { CommitVal((byte)Math.Max(1, latestVal - 1)); e.Handled = true; }
            };

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,46,44"),
                ColumnSpacing = 8,
                Children = { new TextBlock { Text = title, FontSize = 12.5, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center } },
            };
            Grid.SetColumn(barHost, 1); row.Children.Add(barHost);
            Grid.SetColumn(numBadge, 2); row.Children.Add(numBadge);
            return new Border
            {
                Height = 31, CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2),
                Background = rowIdx % 2 == 1 ? new SolidColorBrush(OriginTheme.IsDark ? Colors.White : Color.Parse("#0F172A"), OriginTheme.IsDark ? 0.025 : 0.03) : Brushes.Transparent,
                Child = row,
            };
        }

        var facRowsStack = new StackPanel
        {
            Spacing = 3,
            Children =
            {
                BuildFacilityRow(Loc.T("Training Facilities", "Sân tập đội 1"), club.TrainingFacilities, 0, v => WriteFac(trn: v)),
                BuildFacilityRow(Loc.T("Youth Facilities", "Cơ sở đào tạo trẻ"), club.YouthFacilities, 1, v => WriteFac(yth: v)),
                BuildFacilityRow(Loc.T("Junior Coaching", "Chất lượng huấn luyện trẻ"), club.JuniorCoaching, 2, v => WriteFac(jCoach: v)),
                BuildFacilityRow(Loc.T("Youth Recruitment", "Mạng lưới tuyển trạch trẻ"), club.YouthRecruitment, 3, v => WriteFac(yRec: v)),
                BuildFacilityRow(Loc.T("Corporate Facilities", "Cơ sở thương mại & VIP"), club.CorporateFacilities, 4, v => WriteFac(corp: v)),
                BuildFacilityRow(Loc.T("Youth Importance", "Độ ưu tiên đào tạo trẻ"), club.YouthImportance, 5, v => WriteFac(yImp: v)),
            },
        };

        var maxAllFacBtn = new Button { Content = Loc.T("Maximize All Facilities (20/20)", "Tối đa toàn bộ cơ sở (20/20)"), Classes = { "accent" }, Height = 28 };
        maxAllFacBtn.Click += (_, _) => { if (WriteFac(trn: 20, yth: 20, jCoach: 20, yRec: 20, corp: 20, yImp: 20)) ShowClub(club); };
        var maxAcademyBtn = new Button { Content = Loc.T("Max Academy Setup (20/20)", "Tối đa Học viện trẻ (20/20)"), Classes = { "chip" }, Height = 28 };
        maxAcademyBtn.Click += (_, _) => { if (WriteFac(yth: 20, jCoach: 20, yRec: 20, yImp: 20)) ShowClub(club); };

        var facLeftCard = OriginTheme.Card(Loc.T("Facilities & Academy (1–20)", "Cơ sở vật chất & Học viện (1–20)"), new StackPanel
        {
            Spacing = 10,
            Children =
            {
                facRowsStack,
                OriginTheme.SectionDivider(),
                new WrapPanel { ItemSpacing = 8, LineSpacing = 6, Children = { maxAllFacBtn, maxAcademyBtn } },
            },
        });

        var repBarHost = new ContentControl();
        var clubMoraleBarHost = new ContentControl();
        void RefreshRepMoraleBars()
        {
            repBarHost.Content = MetricBar.Row(Loc.T("Reputation", "Danh tiếng CLB"), club.Reputation, $"{club.Reputation:N0} / 10,000", 10000, OriginTheme.ScoreBrush(club.Reputation / 100.0), 130);
            clubMoraleBarHost.Content = MetricBar.Row(Loc.T("Club Morale", "Tinh thần CLB"), club.Morale, $"{club.Morale} / 20", 20, OriginTheme.AttrBrush(club.Morale), 130);
        }
        RefreshRepMoraleBars();

        var repNud = MoneyNud(club.Reputation, 1, 10000, 250, v => { if (!WriteFac(rep: (short)v)) return false; RefreshRepMoraleBars(); return true; });
        var clubMoraleNud = MoneyNud(club.Morale, 1, 20, 1, v => { if (!WriteFac(morale: (byte)v)) return false; RefreshRepMoraleBars(); return true; });
        var yearFoundedNud = MoneyNud(club.YearFounded, 1840, 2035, 1, v => WriteFac(yr: (short)v));
        yearFoundedNud.FormatString = "0";

        var rep9500Btn = new Button { Content = Loc.T("Elite Rep (9,500)", "Danh tiếng 9,500"), Classes = { "chip" }, Height = 26 };
        rep9500Btn.Click += (_, _) => { if (WriteFac(rep: 9500)) ShowClub(club); };
        var repMaxBtn = new Button { Content = Loc.T("Max Rep (10,000)", "Danh tiếng 10,000"), Classes = { "chip" }, Height = 26 };
        repMaxBtn.Click += (_, _) => { if (WriteFac(rep: 10000)) ShowClub(club); };
        var moraleMaxBtn = new Button { Content = Loc.T("Peak Morale (20)", "Tinh thần 20/20"), Classes = { "chip" }, Height = 26 };
        moraleMaxBtn.Click += (_, _) => { if (WriteFac(morale: 20)) ShowClub(club); };

        var facRightCard = OriginTheme.Card(Loc.T("Reputation, Morale & Identity", "Danh tiếng, Tinh thần & Bản sắc"), new StackPanel
        {
            Spacing = 10,
            Children =
            {
                repBarHost,
                clubMoraleBarHost,
                OriginTheme.SectionDivider(),
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,*,*"),
                    ColumnSpacing = 10,
                    Children =
                    {
                        Labeled(Loc.T("Reputation (1–10k)", "Danh tiếng"), repNud),
                        SetCol(Labeled(Loc.T("Morale (1–20)", "Tinh thần CLB"), clubMoraleNud), 1),
                        SetCol(Labeled(Loc.T("Year Founded", "Năm thành lập"), yearFoundedNud), 2),
                    },
                },
                new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { rep9500Btn, repMaxBtn, moraleMaxBtn } },
                OriginTheme.SectionDivider(),
                new TextBlock
                {
                    Text = Loc.T(
                        $"League: {club.CompetitionName} · Nation: {club.NationName} · Squad Read: {squad.Count} players · Avg CA: {(squad.Count > 0 ? squad.Average(p => p.Ca) : 0):0.0}",
                        $"Giải đấu: {club.CompetitionName} · Quốc gia: {club.NationName} · Đội hình đọc được: {squad.Count} cầu thủ · CA TB: {(squad.Count > 0 ? squad.Average(p => p.Ca) : 0):0.0}"),
                    FontSize = 11.5,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        });

        var facSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("1.05*,0.95*"), ColumnSpacing = 12, Margin = new Thickness(0, 8, 0, 0) };
        facSplit.Children.Add(facLeftCard);
        Grid.SetColumn(facRightCard, 1);
        facSplit.Children.Add(facRightCard);
        OriginTheme.WireSoftFocusColumns(facLeftCard, facRightCard);

        // --- TAB 3: SQUAD RISKS, MASS ACTIONS & TOP STARS ---
        var massMaxMoraleSquadBtn = new Button { Content = Loc.T("Max Morale Squad (20)", "Tinh thần 20/20 cả đội"), Classes = { "chip" }, Height = 28 };
        massMaxMoraleSquadBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedClub()) return;
            int count = MassEditEngine.ApplyBatch(squad, MassEditActionKind.MaxMoraleAndFreshness, 0, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(
                count > 0
                    ? Loc.T($"Maximized morale & freshness for {count} players.", $"Đã đặt tinh thần 20/20 cho {count} cầu thủ.")
                    : Loc.T("No valid RAM-backed players modified.", "Không có cầu thủ nào có địa chỉ RAM hợp lệ để sửa."),
                isWarning: count == 0);
            if (count > 0) ShowClub(club);
        };

        var expiringCount = squad.Count(p => p.ContractExpiry <= _state.World.GameDate.AddMonths(12));
        var massExtendExpiringBtn = new Button
        {
            Content = Loc.T($"Extend {expiringCount} Expiring (+2y)", $"Gia hạn +2 năm ({expiringCount} sắp hết HĐ)"),
            Classes = { "chip" },
            Height = 28,
            IsEnabled = expiringCount > 0,
        };
        massExtendExpiringBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedClub()) return;
            int count = 0;
            _state.Ledger.BeginBatch();
            try
            {
                foreach (var p in squad.Where(p => p.ContractExpiry <= _state.World.GameDate.AddMonths(12)))
                {
                    var oldExp = p.ContractExpiry;
                    var next = oldExp.AddYears(2);
                    if (_state.LiveSession is not null)
                    {
                        if (_state.LiveSession.WritePlayerContract(p, _state.Ledger, expiryDate: next))
                            count++;
                    }
                    else if (_state.CanEditSandbox)
                    {
                        p.ContractExpiry = next;
                        _state.Ledger.Record(
                            ((ulong)(uint)p.Id << 16) | 0x408u,
                            TransactionLedger.UInt32Bytes((uint)oldExp.DayNumber),
                            TransactionLedger.UInt32Bytes((uint)next.DayNumber),
                            $"{p.DisplayName}: Contract Expiry -> {next:dd/MM/yyyy}",
                            onUndo: () => p.ContractExpiry = oldExp,
                            onRedo: () => p.ContractExpiry = next,
                            isRamBacked: false);
                        count++;
                    }
                }
            }
            finally
            {
                _state.Ledger.EndBatch();
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(
                count > 0
                    ? Loc.T($"Extended {count} expiring contracts by +2 years.", $"Đã gia hạn +2 năm cho {count} cầu thủ sắp hết hợp đồng.")
                    : Loc.T("No contracts could be written to FM27 RAM.", "Không có hợp đồng nào ghi được vào RAM FM27."),
                isWarning: count == 0);
            if (count > 0) ShowClub(club);
        };

        var massU21CaBtn = new Button { Content = Loc.T("Match CA = PA (U21)", "Đẩy CA = PA lứa U21"), Classes = { "chip" }, Height = 28 };
        massU21CaBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedClub()) return;
            var u21 = squad.Where(p => p.AgeAt(_state.World.GameDate) <= 21).ToArray();
            int count = MassEditEngine.ApplyBatch(u21, MassEditActionKind.MatchCaToPa, 0, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(
                count > 0
                    ? Loc.T($"Matched CA=PA for {count} U21 players.", $"Đã đẩy CA = PA cho {count} cầu thủ U21.")
                    : Loc.T("No U21 players eligible or modified.", "Không có cầu thủ U21 nào được cập nhật."),
                isWarning: count == 0);
            if (count > 0) ShowClub(club);
        };

        var risks = ScoutingAnalytics.AuditClubSquad(squad, _state.World.GameDate);
        var riskStack = new StackPanel { Spacing = 6 };
        foreach (var r in risks)
        {
            IBrush sevColor = r.Severity == "Ok" ? OriginTheme.AccentEmerald : r.Severity == "Danger" ? OriginTheme.AccentRed : OriginTheme.AccentAmber;
            string sevTag = r.Severity == "Ok" ? "OK" : r.Severity == "Danger" ? Loc.T("RISK", "RỦI RO") : Loc.T("WARN", "CẢNH BÁO");
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            row.Children.Add(OriginTheme.Pill(sevTag, sevColor, 10));
            row.Children.Add(SetCol(new TextBlock
            {
                Text = $"{(vi ? r.TitleVi : r.TitleEn)}: {(vi ? r.DetailVi : r.DetailEn)}",
                FontSize = 12,
                Foreground = OriginTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            }, 1));
            riskStack.Children.Add(row);
        }

        var starsWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        foreach (var star in squad.OrderByDescending(p => p.Ca).Take(12))
        {
            var sb = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        new PlayerPortraitControl(star, OriginTheme.ScoreBrush(star.Ca / 2.0), 22, showPositionBadge: false),
                        new TextBlock
                        {
                            Text = $"{star.DisplayName} · {star.PrimaryPositionCode()} ({star.Ca}/{star.Pa}) · {Loc.T("Exp", "HĐ")} {star.ContractExpiry.Year}",
                            VerticalAlignment = VerticalAlignment.Center,
                            FontSize = 12,
                        },
                    },
                },
                Classes = { "chip" },
                Height = 32,
                Padding = new Thickness(7, 3, 10, 3),
            };
            PlayerEntity capturedStar = star;
            sb.Click += (_, _) => _openPlayer?.Invoke(capturedStar);
            starsWrap.Children.Add(sb);
        }

        var massHealSquadTabBtn = new Button { Content = Loc.T("Heal & 100% Fit Squad", "Hồi 100% thể lực cả đội"), Classes = { "chip" }, Height = 28 };
        massHealSquadTabBtn.Click += (_, _) => HealWholeSquad();

        var squadTabBody = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(0, 8, 0, 0),
            Children =
            {
                OriginTheme.Card(Loc.T("Club-Wide Squad Mass Actions", "Tác vụ hàng loạt toàn CLB"), new WrapPanel { ItemSpacing = 8, LineSpacing = 6, Children = { massHealSquadTabBtn, massMaxMoraleSquadBtn, massExtendExpiringBtn, massU21CaBtn } }),
                OriginTheme.Card(Loc.T("Squad Risk Audit", "Cảnh báo rủi ro đội hình"), riskStack),
                OriginTheme.Card(Loc.T("Top 12 Club Stars (click to edit)", "Top 12 Ngôi sao CLB (bấm để mở hồ sơ)"), starsWrap),
            },
        };

        var clubSubTabs = new TabControl();
        clubSubTabs.Items.Add(new TabItem { Header = Loc.T("Finances & Budgets", "Tài chính & Ngân sách"), Content = finSplit });
        clubSubTabs.Items.Add(new TabItem { Header = Loc.T("Facilities & Reputation", "Cơ sở vật chất & Danh tiếng"), Content = facSplit });
        clubSubTabs.Items.Add(new TabItem { Header = Loc.T("Squad & Mass Actions", "Đội hình & Tác vụ hàng loạt"), Content = squadTabBody });
        clubSubTabs.SelectedIndex = Math.Clamp(_clubSubTabIndex, 0, 2);
        clubSubTabs.SelectionChanged += (_, _) =>
        {
            if (clubSubTabs.SelectedIndex >= 0) _clubSubTabIndex = clubSubTabs.SelectedIndex;
        };

        Vector savedOffset = (_clubDetail.Content is ScrollViewer prevSv && Equals(prevSv.Tag, club.Id))
            ? prevSv.Offset
            : default;
        _clubDetail.Content = new ScrollViewer
        {
            Tag = club.Id,
            Offset = savedOffset,
            Content = new StackPanel
            {
                Spacing = 10,
                Children =
                {
                    OriginTheme.HeroCard(Loc.T("Club Profile, Finances & Facilities", "Hồ sơ CLB, Tài chính & Cơ sở vật chất"), clubHeroBody, OriginTheme.AccentCyan),
                    kpiRow,
                    clubSubTabs,
                },
            },
        };
    }

    static Control Labeled(string label, Control c) => new StackPanel
    {
        Spacing = 3,
        Children = { new TextBlock { Text = label, FontSize = 11.5, Foreground = OriginTheme.TextMuted }, c },
    };

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }

    sealed record StaffRowVm(StaffEntity Staff, string Name, string Role, string Club, short Ca, short Pa, string Formation);
    sealed record CompRowVm(string Name, string ShortName, string Nation, short Reputation);
    sealed record NationRowVm(NationEntity Nation, string Name, string ShortName, int PlayerCount, int U21Count, int WonderkidCount, short YouthRating);
    sealed record StadiumRowVm(string Name, string Club, int Capacity, int Seating);
}

