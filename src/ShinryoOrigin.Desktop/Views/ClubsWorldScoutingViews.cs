using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Clubs, Finances/Facilities editor, Staff, Competitions, Nations, and Stadiums browser.</summary>
public sealed class ClubsAndWorldView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity>? _openPlayer;
    readonly TextBox _clubSearchBox = new() { Height = 30 };
    readonly ListBox _clubsList = new() { MinHeight = 340, MaxHeight = 500 };
    readonly ContentControl _clubDetail = new();

    public ClubsAndWorldView(WorkspaceState state, Action<PlayerEntity>? openPlayer = null)
    {
        _state = state;
        _openPlayer = openPlayer;
        BuildUi();
        RefreshAll();
        _state.WorldReloaded += RefreshAll;
    }

    void BuildUi()
    {
        _clubSearchBox.Watermark = Loc.T("Search club or league…", "Tìm tên CLB hoặc giải đấu…");
        _clubSearchBox.TextChanged += (_, _) => ApplyClubFilter();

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
                    new TextBlock { Text = c.Name, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = $"{c.CompetitionName} · {Loc.T($"Rep {c.Reputation}", $"Danh tiếng {c.Reputation}")}", FontSize = 11, Foreground = OriginTheme.TextMuted, TextTrimming = TextTrimming.CharacterEllipsis },
                },
            };
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);
            return g;
        });
        _clubsList.SelectionChanged += (_, _) =>
        {
            if (_clubsList.SelectedItem is ClubEntity club) ShowClub(club);
        };

        var clubsLeft = new StackPanel { Spacing = 10, Children = { _clubSearchBox, _clubsList } };
        var clubsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("280,*"), ColumnSpacing = OriginTheme.GridGutter, Margin = new Thickness(0, 12, 0, 0) };
        clubsGrid.Children.Add(OriginTheme.Card(Loc.T("Clubs", "Câu lạc bộ"), clubsLeft));
        Grid.SetColumn(_clubDetail, 1);
        clubsGrid.Children.Add(_clubDetail);

        var staffSearchBox = new TextBox { Watermark = Loc.T("Filter staff by name, role, or club…", "Lọc HLV/nhân sự theo tên, vai trò hoặc CLB…"), Width = 320, Height = 32, HorizontalAlignment = HorizontalAlignment.Left };
        var staffGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 380, BorderThickness = new Thickness(0) };
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Name", "Họ tên"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 175 });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Role", "Vai trò"), Binding = new Binding("Role"), Width = new DataGridLength(135) });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding("Club"), Width = new DataGridLength(135) });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = "CA", Binding = new Binding("Ca"), Width = new DataGridLength(60) });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = "PA", Binding = new Binding("Pa"), Width = new DataGridLength(60) });
        staffGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Pref Formation", "Sơ đồ ưa thích"), Binding = new Binding("Formation"), Width = new DataGridLength(125) });

        var compGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 360, BorderThickness = new Thickness(0) };
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Competition", "Tên giải đấu"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 210 });
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Code", "Mã"), Binding = new Binding("ShortName"), Width = new DataGridLength(105) });
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Nation", "Quốc gia"), Binding = new Binding("Nation"), Width = new DataGridLength(195) });
        compGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Reputation", "Danh tiếng"), Binding = new Binding("Reputation"), Width = new DataGridLength(125) });

        var natGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 360, BorderThickness = new Thickness(0) };
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Nation", "Quốc gia"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 200 });
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Code", "Mã"), Binding = new Binding("ShortName"), Width = new DataGridLength(95) });
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Youth Rating", "Chỉ số đào tạo trẻ"), Binding = new Binding("YouthRating"), Width = new DataGridLength(160) });
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("FIFA Rank", "Hạng FIFA"), Binding = new Binding("FifaRanking"), Width = new DataGridLength(125) });
        natGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("FIFA Points", "Điểm FIFA"), Binding = new Binding("FifaPoints"), Width = new DataGridLength(130) });

        var stadGrid = new DataGrid { IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true, RowHeight = 36, MinHeight = 360, BorderThickness = new Thickness(0) };
        stadGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Stadium", "Tên sân vận động"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 220 });
        stadGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB chủ quản"), Binding = new Binding("Club"), Width = new DataGridLength(200) });
        stadGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Capacity", "Sức chứa"), Binding = new Binding("Capacity"), Width = new DataGridLength(135) });
        stadGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Seating", "Ghế ngồi"), Binding = new Binding("Seating"), Width = new DataGridLength(135) });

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

            var clubObj = _state.World.Clubs.FirstOrDefault(c => string.Equals(c.Name, s.ClubName, StringComparison.OrdinalIgnoreCase));
            string clubShort = clubObj?.ShortName is { Length: > 0 } sn ? sn : (s.ClubName.Length >= 3 ? s.ClubName[..3].ToUpperInvariant() : s.ClubName.ToUpperInvariant());
            IBrush staffAccent = OriginTheme.ScoreBrush(s.Ca / 2.0);
            staffSpotlightHost.BorderBrush = new SolidColorBrush(((SolidColorBrush)staffAccent).Color, 0.55);

            var head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
            head.Children.Add(new PlayerPortraitControl(s.Id, s.DisplayName, s.ClubName, "MGR", staffAccent, 64, showPositionBadge: false));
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
                            new ClubCrestControl(clubObj?.Id ?? 0, s.ClubName, clubShort, 17),
                            new TextBlock { Text = $"{s.RoleTitle} · {s.ClubName}", FontSize = 11.5, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis },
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
                jumpBtn.Click += (_, _) =>
                {
                    _clubsList.SelectedItem = clubObj;
                    tabs.SelectedIndex = 0;
                };
                bodyStack.Children.Add(OriginTheme.SectionDivider());
                bodyStack.Children.Add(jumpBtn);
            }

            staffSpotlightHost.Child = bodyStack;
        }

        void BindStaff()
        {
            string q = staffSearchBox.Text?.Trim() ?? "";
            var rows = _state.World.Staff
                .Where(s => string.IsNullOrEmpty(q)
                         || s.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || s.RoleTitle.Contains(q, StringComparison.OrdinalIgnoreCase)
                         || s.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .Take(300)
                .Select(s => new StaffRowVm(s, s.DisplayName, s.RoleTitle, s.ClubName, s.Ca, s.Pa, s.PreferredFormation))
                .ToArray();
            staffGrid.ItemsSource = rows;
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

        void BindComp()
        {
            string q = compSearch.Text?.Trim() ?? "";
            var matches = _state.World.Competitions
                .Where(c => string.IsNullOrEmpty(q) || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || c.NationName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            compGrid.ItemsSource = matches.Take(300).Select(c => new CompRowVm(c.Name, c.ShortName, c.NationName, c.Reputation)).ToArray();
            if (compCountPill.Child is TextBlock ct) ct.Text = $"{matches.Length:N0} {Loc.T("leagues", "giải")}";
        }
        void BindNat()
        {
            string q = natSearch.Text?.Trim() ?? "";
            var matches = _state.World.Nations
                .Where(n => string.IsNullOrEmpty(q) || n.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || n.ShortName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            natGrid.ItemsSource = matches.Take(300).Select(n => new NationRowVm(n.Name, n.ShortName, n.YouthRating, n.FifaRanking, n.FifaPoints)).ToArray();
            if (natCountPill.Child is TextBlock nt) nt.Text = $"{matches.Length:N0} {Loc.T("nations", "quốc gia")}";
        }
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
            BindStaff();
            BindComp();
            BindNat();
            BindStad();

            compTop3.Children.Clear();
            int ci = 0;
            foreach (var c in _state.World.Competitions.OrderByDescending(x => x.Reputation).Take(3))
                compTop3.Children.Add(MiniLeaderTile($"#{++ci}", c.Name, Loc.T($"Rep {c.Reputation}", $"DT {c.Reputation}"), OriginTheme.AccentCyan));

            natTop3.Children.Clear();
            int ni = 0;
            foreach (var n in _state.World.Nations.OrderByDescending(x => x.YouthRating).Take(3))
                natTop3.Children.Add(MiniLeaderTile($"#{++ni}", n.Name, Loc.T($"Youth {n.YouthRating}", $"Trẻ {n.YouthRating}"), OriginTheme.AccentEmerald));

            stadTop3.Children.Clear();
            int si = 0;
            foreach (var st in _state.World.Stadiums.OrderByDescending(x => x.Capacity).Take(3))
                stadTop3.Children.Add(MiniLeaderTile($"#{++si}", st.Name, $"{st.Capacity:N0}", OriginTheme.AccentViolet));
        }
        staffSearchBox.TextChanged += (_, _) => BindStaff();
        compSearch.TextChanged += (_, _) => BindComp();
        natSearch.TextChanged += (_, _) => BindNat();
        stadSearch.TextChanged += (_, _) => BindStad();
        BindWorldTables();
        _state.WorldReloaded += BindWorldTables;

        var staffTabBody = new StackPanel { Spacing = 8, Children = { staffSearchBox, staffGrid } };
        var staffSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,296"), ColumnSpacing = 12 };
        staffSplit.Children.Add(OriginTheme.Card(Loc.T("Staff Directory", "Ban huấn luyện"), staffTabBody));
        Grid.SetColumn(staffSpotlightHost, 1);
        staffSplit.Children.Add(staffSpotlightHost);

        Control WrapDirectoryTab(TextBox search, Border countPill, WrapPanel top3Strip, DataGrid grid) => new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
                    ColumnSpacing = 10,
                    Children =
                    {
                        search,
                        SetCol(countPill, 1),
                        SetCol(new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Children = { top3Strip } }, 2),
                    },
                },
                grid,
            },
        };

        tabs.Items.Add(new TabItem { Header = Loc.T("Clubs & Finances", "CLB & Tài chính"), Content = clubsGrid });
        tabs.Items.Add(new TabItem { Header = Loc.T("Staff", "Nhân sự / HLV"), Content = staffSplit });
        tabs.Items.Add(new TabItem { Header = Loc.T("Competitions", "Giải đấu"), Content = OriginTheme.Card(Loc.T("Competitions", "Các giải đấu"), WrapDirectoryTab(compSearch, compCountPill, compTop3, compGrid)) });
        tabs.Items.Add(new TabItem { Header = Loc.T("Nations", "Quốc gia"), Content = OriginTheme.Card(Loc.T("Nations", "Liên đoàn & Youth Rating"), WrapDirectoryTab(natSearch, natCountPill, natTop3, natGrid)) });
        tabs.Items.Add(new TabItem { Header = Loc.T("Stadiums", "Sân vận động"), Content = OriginTheme.Card(Loc.T("Stadiums", "Hệ thống sân vận động"), WrapDirectoryTab(stadSearch, stadCountPill, stadTop3, stadGrid)) });
        tabs.SelectedIndex = 0;

        Content = new StackPanel
        {
            Margin = OriginTheme.PageMargin,
            Spacing = 14,
            Children =
            {
                OriginTheme.PageHeader(Loc.T("Clubs, Staff & World Directory", "CLB, Ban huấn luyện & Dữ liệu thế giới")),
                tabs,
            },
        };
    }

    public void RefreshAll() => ApplyClubFilter();

    void ApplyClubFilter()
    {
        string q = _clubSearchBox.Text?.Trim() ?? "";
        var clubs = _state.World.Clubs
            .Where(c => string.IsNullOrEmpty(q)
                     || c.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                     || c.CompetitionName.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Take(250)
            .ToArray();
        _clubsList.ItemsSource = clubs;
        _clubsList.SelectedItem = clubs.FirstOrDefault(c => c.Id == _state.SelectedClubId) ?? clubs.FirstOrDefault();
        if (clubs.Length == 0)
        {
            _clubDetail.Content = new Border
            {
                Padding = new Thickness(24),
                Child = new TextBlock
                {
                    Text = Loc.T("No clubs loaded yet. Attach running FM27 to inspect live clubs, finances & facilities.", "Chưa có CLB nào. Kết nối FM27 đang chạy để xem tài chính, sân tập & đội hình."),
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
        var balBox = new NumericUpDown { Value = club.BalanceEur, Increment = 5_000_000, FormatString = "N0", Width = 195, ShowButtonSpinner = false };
        var budBox = new NumericUpDown { Value = club.TransferBudgetEur, Increment = 2_000_000, FormatString = "N0", Width = 195, ShowButtonSpinner = false };
        var trnBox = new NumericUpDown { Minimum = 1, Maximum = 20, Value = club.TrainingFacilities, FormatString = "0", Width = 60, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        var ythBox = new NumericUpDown { Minimum = 1, Maximum = 20, Value = club.YouthFacilities, FormatString = "0", Width = 60, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };

        balBox.ValueChanged += (_, _) => { if (balBox.Value is decimal d) club.BalanceEur = (long)d; };
        budBox.ValueChanged += (_, _) => { if (budBox.Value is decimal d) club.TransferBudgetEur = (long)d; };
        trnBox.ValueChanged += (_, _) => { if (trnBox.Value is decimal d) club.TrainingFacilities = (byte)d; };
        ythBox.ValueChanged += (_, _) => { if (ythBox.Value is decimal d) club.YouthFacilities = (byte)d; };

        var boostBtn = new Button { Content = Loc.T("Maximize Facilities (20) & +€50M Budget", "Tối đa cơ sở (20) & +50M €"), Height = 30, Classes = { "accent" } };
        boostBtn.Click += (_, _) =>
        {
            club.TrainingFacilities = 20;
            club.YouthFacilities = 20;
            club.JuniorCoaching = 20;
            club.YouthRecruitment = 20;
            club.TransferBudgetEur += 50_000_000;
            ShowClub(club);
        };

        var kpiRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        kpiRow.Children.Add(OriginTheme.KpiTile(Loc.T("Club Balance", "Số dư quỹ"), $"€{club.BalanceEur / 1_000_000.0:0.0}M", OriginTheme.AccentEmerald));
        var kpiB = OriginTheme.KpiTile(Loc.T("Transfer Budget", "Ngân sách CN"), $"€{club.TransferBudgetEur / 1_000_000.0:0.0}M", OriginTheme.AccentCyan);
        Grid.SetColumn(kpiB, 1); kpiRow.Children.Add(kpiB);
        var kpiT = OriginTheme.KpiTile(Loc.T("Training", "Sân tập"), $"{club.TrainingFacilities}/20", OriginTheme.ScoreBrush(club.TrainingFacilities * 5.0));
        Grid.SetColumn(kpiT, 2); kpiRow.Children.Add(kpiT);
        var kpiY = OriginTheme.KpiTile(Loc.T("Youth Setup", "Đào tạo trẻ"), $"{club.YouthFacilities}/20", OriginTheme.ScoreBrush(club.YouthFacilities * 5.0));
        Grid.SetColumn(kpiY, 3); kpiRow.Children.Add(kpiY);

        var risks = ScoutingAnalytics.AuditClubSquad(_state.SquadOf(club), _state.World.GameDate);
        var riskStack = new StackPanel { Spacing = 6 };
        foreach (var r in risks)
        {
            IBrush sevColor = r.Severity == "Ok" ? OriginTheme.AccentEmerald : r.Severity == "Danger" ? OriginTheme.AccentRed : OriginTheme.AccentAmber;
            string sevTag = r.Severity == "Ok" ? "OK" : r.Severity == "Danger" ? Loc.T("RISK", "RỦI RO") : Loc.T("WARN", "CẢNH BÁO");
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
            row.Children.Add(OriginTheme.Pill(sevTag, sevColor, 10));
            row.Children.Add(SetCol(new TextBlock
            {
                Text = $"{(Loc.IsVi ? r.TitleVi : r.TitleEn)}: {(Loc.IsVi ? r.DetailVi : r.DetailEn)}",
                FontSize = 12,
                Foreground = OriginTheme.TextPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            }, 1));
            riskStack.Children.Add(row);
        }

        var starsWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        foreach (var star in _state.SquadOf(club).OrderByDescending(p => p.Ca).Take(5))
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
                            Text = $"{star.DisplayName} · {star.PrimaryPositionCode()} ({star.Ca}/{star.Pa})",
                            VerticalAlignment = VerticalAlignment.Center,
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

        var clubHeroBody = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        clubHeroBody.Children.Add(new ClubCrestControl(club, 46));
        var clubTitleStack = new StackPanel
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = $"{club.Name} ({club.ShortName})", FontSize = 18, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary },
                new WrapPanel
                {
                    ItemSpacing = 8,
                    LineSpacing = 4,
                    Children =
                    {
                        OriginTheme.Pill(club.CompetitionName, OriginTheme.AccentCyan, 11),
                        OriginTheme.Pill($"{Loc.T("Stadium", "SVĐ")}: {club.StadiumName}", OriginTheme.TextSecondary, 11),
                        OriginTheme.Pill($"Rep {club.Reputation}", OriginTheme.AccentAmber, 11),
                    },
                },
            },
        };
        Grid.SetColumn(clubTitleStack, 1);
        clubHeroBody.Children.Add(clubTitleStack);
        boostBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(boostBtn, 2);
        clubHeroBody.Children.Add(boostBtn);

        _clubDetail.Content = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                OriginTheme.HeroCard(Loc.T("Club Overview & Facilities", "Hồ sơ CLB & Cơ sở vật chất"), clubHeroBody, OriginTheme.AccentCyan),
                kpiRow,
                OriginTheme.Card(Loc.T("Finance & Facilities Quick Editor", "Chỉnh nhanh Tài chính & Cơ sở"), new WrapPanel
                {
                    ItemSpacing = 12, LineSpacing = 8,
                    Children =
                    {
                        Labeled(Loc.T("Balance (€)", "Số dư (€)"), balBox),
                        Labeled(Loc.T("Transfer Budget (€)", "Ngân sách CN (€)"), budBox),
                        Labeled(Loc.T("Training (1-20)", "Tập luyện"), trnBox),
                        Labeled(Loc.T("Youth Fac (1-20)", "Đào tạo trẻ"), ythBox),
                    },
                }),
                OriginTheme.Card(Loc.T("Squad Risk Audit", "Cảnh báo rủi ro đội hình"), riskStack),
                OriginTheme.Card(Loc.T("Top 5 Squad Stars (click to edit)", "Top 5 Ngôi sao CLB (bấm để mở hồ sơ)"), starsWrap),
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
    sealed record NationRowVm(string Name, string ShortName, short YouthRating, int FifaRanking, float FifaPoints);
    sealed record StadiumRowVm(string Name, string Club, int Capacity, int Seating);
}

/// <summary>Scouting Hub: Wonderkids, Moneyball Recruitment Radar, Youth Intake Radar, and Multi-Bucket Shortlist Matrix.</summary>
public sealed class ScoutingHubView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;
    readonly TabControl _tabs = new();
    readonly Grid _kpiStrip = new() { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = OriginTheme.GridGutter };
    readonly PlayerSpotlightCard _spotlight = new();
    EventHandler<SelectionChangedEventArgs>? _tabChangedHandler;

    public ScoutingHubView(WorkspaceState state, Action<PlayerEntity> openPlayer)
    {
        _state = state;
        _openPlayer = openPlayer;
        BuildUi();
        RefreshAll();
        _state.WorldReloaded += RefreshAll;
    }

    void BuildUi()
    {
        var masterDetail = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,336"),
            ColumnSpacing = OriginTheme.GridGutter,
            Children =
            {
                _tabs,
                SetCol(_spotlight, 1),
            },
        };
        Grid.SetRow(_kpiStrip, 1);
        Grid.SetRow(masterDetail, 2);

        Content = new Grid
        {
            Margin = OriginTheme.PageMargin,
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 14,
            Children =
            {
                OriginTheme.PageHeader(Loc.T("Scouting & Recruitment Hub", "Trung tâm Tuyển trạch & Shortlist")),
                _kpiStrip,
                masterDetail,
            },
        };
    }

    void UpdateSpotlight(PlayerEntity? player)
    {
        _spotlight.SetPlayer(
            player,
            _state.World.GameDate,
            _openPlayer,
            onAddShortlist: pl =>
            {
                _state.ShortlistVault.AddPlayer("primary", pl.Id);
                _state.NotifyToast(Loc.T($"Added {pl.DisplayName} to Primary Shortlist.", $"Đã thêm {pl.DisplayName} vào Shortlist chính."));
                RefreshAll();
            });
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }

    public void RefreshAll()
    {
        // Tab 1: Wonderkids U21
        var wkGrid = MakeGrid();
        wkGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 152 });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Age", "Tuổi"), Binding = new Binding("Age"), Width = new DataGridLength(66) });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding("Club"), Width = new DataGridLength(114) });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = "CA", Binding = new Binding("Ca"), Width = new DataGridLength(60) });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = "PA", Binding = new Binding("Pa"), Width = new DataGridLength(60) });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Growth", "Tiềm năng +"), Binding = new Binding("Headroom"), Width = new DataGridLength(106) });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Best Role", "Vai trò"), Binding = new Binding("TopRole"), Width = new DataGridLength(116) });
        wkGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Value", "Giá"), Binding = new Binding("ValueLabel"), Width = new DataGridLength(90) });

        var wonderkids = ScoutingAnalytics.FindWonderkids(_state.World.Players, _state.World.GameDate, 21, 155);
        wkGrid.ItemsSource = wonderkids.Select(w => new WonderkidRowVm(w.Player, w.Player.DisplayName, w.Age, w.Player.ClubName, w.Player.Ca, w.Player.Pa, w.Headroom, w.TopRole, w.ValueLabel)).ToArray();
        wkGrid.SelectionChanged += (_, _) => { if (wkGrid.SelectedItem is WonderkidRowVm row) UpdateSpotlight(row.Player); };
        wkGrid.DoubleTapped += (_, _) => { if (wkGrid.SelectedItem is WonderkidRowVm row) _openPlayer(row.Player); };
        if (wonderkids.Count > 0) wkGrid.SelectedIndex = 0;

        var youthListPreview = ScoutingAnalytics.FindWonderkids(_state.World.Players, _state.World.GameDate, 18, 140);
        int trackedIds = _state.ShortlistVault.LoadBuckets().SelectMany(b => b.PlayerIds).Distinct().Count();
        int peakPa = _state.World.Players.Count > 0 ? _state.World.Players.Max(p => (int)p.Pa) : 0;

        _kpiStrip.Children.Clear();
        _kpiStrip.Children.Add(OriginTheme.KpiTile(Loc.T("Wonderkids U21", "Thần đồng U21"), wonderkids.Count.ToString("N0"), OriginTheme.AccentEmerald, Loc.T("PA >= 155", "Tiềm năng PA >= 155")));
        var kYth = OriginTheme.KpiTile(Loc.T("U18 Youth Intake", "Lứa trẻ U18"), youthListPreview.Count.ToString("N0"), OriginTheme.AccentCyan, Loc.T("PA >= 140", "Tiềm năng PA >= 140"));
        Grid.SetColumn(kYth, 1); _kpiStrip.Children.Add(kYth);
        var kPeak = OriginTheme.KpiTile(Loc.T("Peak World PA", "Đỉnh PA Thế giới"), peakPa.ToString(), OriginTheme.AccentViolet, Loc.T("Across database", "Toàn bộ cơ sở dữ liệu"));
        Grid.SetColumn(kPeak, 2); _kpiStrip.Children.Add(kPeak);
        var kTrack = OriginTheme.KpiTile(Loc.T("Shortlist Tracked", "Đang theo dõi"), trackedIds.ToString("N0"), OriginTheme.AccentAmber, Loc.T("Unique targets", "Cầu thủ trong danh sách"));
        Grid.SetColumn(kTrack, 3); _kpiStrip.Children.Add(kTrack);

        // Tab 2: Youth Intake U18 Radar (with Personality Archetype & Professionalism)
        var youthGrid = MakeGrid();
        youthGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding("Name"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 152 });
        youthGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Age", "Tuổi"), Binding = new Binding("Age"), Width = new DataGridLength(66) });
        youthGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding("Club"), Width = new DataGridLength(114) });
        youthGrid.Columns.Add(new DataGridTextColumn { Header = "PA", Binding = new Binding("Pa"), Width = new DataGridLength(60) });
        youthGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Det", "Quyết tâm"), Binding = new Binding("Det"), Width = new DataGridLength(88) });
        youthGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Prof", "Chuyên nghiệp"), Binding = new Binding("Prof"), Width = new DataGridLength(112) });
        youthGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Personality", "Tính cách"), Binding = new Binding("Personality"), Width = new DataGridLength(155) });

        var youthList = ScoutingAnalytics.FindWonderkids(_state.World.Players, _state.World.GameDate, 18, 140);
        youthGrid.ItemsSource = youthList.Select(w =>
        {
            var arch = PersonalityClassifier.Classify(w.Player);
            return new YouthRowVm(w.Player, w.Player.DisplayName, w.Age, w.Player.ClubName, w.Player.Pa,
                w.Player.GetAttr(Attr.Determination), w.Player.Personality[(int)PersonalityTrait.Professionalism],
                Loc.IsVi ? arch.NameVi : arch.NameEn);
        }).ToArray();
        youthGrid.SelectionChanged += (_, _) => { if (youthGrid.SelectedItem is YouthRowVm yr) UpdateSpotlight(yr.Player); };
        youthGrid.DoubleTapped += (_, _) => { if (youthGrid.SelectedItem is YouthRowVm yr) _openPlayer(yr.Player); };

        // Tab 3: Interactive 98-role Moneyball Radar
        var mbGrid = MakeGrid();
        mbGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding("Name"), Width = new DataGridLength(0.85, DataGridLengthUnitType.Star), MinWidth = 140 });
        mbGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding("Club"), Width = new DataGridLength(104) });
        mbGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Role", "Vai trò"), Binding = new Binding("RoleCode"), Width = new DataGridLength(78) });
        mbGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Score", "Điểm"), Binding = new Binding("RoleScore"), Width = new DataGridLength(72) });
        mbGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Asking €", "Giá €"), Binding = new Binding("Price"), Width = new DataGridLength(80) });
        mbGrid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Verdict", "Đánh giá"), Binding = new Binding("Verdict"), Width = new DataGridLength(1.15, DataGridLengthUnitType.Star), MinWidth = 215 });

        var posCombo = new ComboBox { ItemsSource = Enum.GetValues<PositionSlot>(), SelectedItem = PositionSlot.Striker, MinWidth = 155, Height = 30 };
        posCombo.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock { Text = v is PositionSlot ps ? Loc.PositionLabel(ps) : v?.ToString() ?? "" });
        var roleCombo = new ComboBox { ItemsSource = RoleCatalog.ForSlot(PositionSlot.Striker), SelectedIndex = 0, MinWidth = 205, Height = 30 };
        roleCombo.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RoleDefinition>((r, _) => new TextBlock { Text = r?.DisplayName(Loc.IsVi) ?? "" });
        var maxPriceBox = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 300,
            Value = 45,
            FormatString = "0",
            Width = 72,
            Height = 30,
            ShowButtonSpinner = false,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(4, 2),
        };
        var mbCountPill = OriginTheme.Pill("0", OriginTheme.AccentEmerald, 11);
        PlayerEntity? firstMoneyballPlayer = null;

        void RefreshMoneyball()
        {
            var slot = posCombo.SelectedItem is PositionSlot ps ? ps : PositionSlot.Striker;
            var role = roleCombo.SelectedItem as RoleDefinition ?? RoleCatalog.DefaultForSlot(slot);
            double maxEur = (double)(maxPriceBox.Value ?? 45) * 1_000_000.0;
            var mb = ScoutingAnalytics.FindMoneyballTargets(_state.World.Players, slot, role, maxEur);
            var rows = mb.Select(m => new MoneyballRowVm(m.Player, m.Player.DisplayName, m.Player.ClubName, m.RoleCode, m.RoleScore, $"€{m.Player.AskingPriceEur / 1_000_000.0:0.0}M", Loc.IsVi ? m.VerdictVi : m.VerdictEn)).ToArray();
            mbGrid.ItemsSource = rows;
            firstMoneyballPlayer = rows.FirstOrDefault()?.Player;
            if (mbCountPill.Child is TextBlock mt) mt.Text = $"{rows.Length} {Loc.T("targets", "mục tiêu")}";
            if (_tabs.SelectedIndex == 2) UpdateSpotlight(firstMoneyballPlayer);
        }
        posCombo.SelectionChanged += (_, _) =>
        {
            var slot = posCombo.SelectedItem is PositionSlot ps ? ps : PositionSlot.Striker;
            roleCombo.ItemsSource = RoleCatalog.ForSlot(slot);
            roleCombo.SelectedIndex = 0;
            RefreshMoneyball();
        };
        roleCombo.SelectionChanged += (_, _) => RefreshMoneyball();
        maxPriceBox.ValueChanged += (_, _) => RefreshMoneyball();
        mbGrid.SelectionChanged += (_, _) => { if (mbGrid.SelectedItem is MoneyballRowVm mr) UpdateSpotlight(mr.Player); };
        mbGrid.DoubleTapped += (_, _) => { if (mbGrid.SelectedItem is MoneyballRowVm mr) _openPlayer(mr.Player); };
        RefreshMoneyball();
        UpdateSpotlight(wonderkids.Count > 0 ? wonderkids[0].Player : null);

        var capChips = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        foreach (int cap in new[] { 15, 30, 50, 80 })
        {
            int capVal = cap;
            var capBtn = new Button { Content = $"≤ €{cap}M", Classes = { "chip" }, Height = 26 };
            capBtn.Click += (_, _) => maxPriceBox.Value = capVal;
            capChips.Children.Add(capBtn);
        }

        var mbBody = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new WrapPanel
                {
                    ItemSpacing = 8, LineSpacing = 8,
                    Children =
                    {
                        posCombo, roleCombo,
                        new TextBlock { Text = Loc.T("Max (€M):", "Tối đa (€M):"), VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextMuted },
                        maxPriceBox,
                        capChips,
                        mbCountPill,
                    },
                },
                mbGrid,
            },
        };

        // Tab 4: Interactive Shortlists + Create Bucket + Export CSV/JSON
        var slListHost = new StackPanel { Spacing = 8 };
        var newBucketBox = new TextBox { Watermark = Loc.T("New bucket name…", "Tên danh sách mới…"), Width = 200, Height = 30 };
        var createBucketBtn = new Button { Content = Loc.T("Create Shortlist", "Tạo Shortlist"), Height = 30, Classes = { "accent" } };
        var exportJsonBtn = new Button { Content = Loc.T("Export Primary JSON", "Xuất JSON"), Height = 30 };
        var slStatus = new TextBlock { FontSize = 12, Foreground = OriginTheme.AccentEmerald, VerticalAlignment = VerticalAlignment.Center };

        void RebuildShortlistBuckets()
        {
            slListHost.Children.Clear();
            foreach (var bucket in _state.ShortlistVault.LoadBuckets())
            {
                var playersInBucket = _state.World.Players.Where(p => bucket.PlayerIds.Contains(p.Id)).ToArray();
                var delBtn = new Button { Content = Loc.T("Delete", "Xóa"), Height = 26, IsVisible = bucket.Id != "primary" };
                string bId = bucket.Id;
                delBtn.Click += (_, _) => { _state.ShortlistVault.DeleteBucket(bId); RebuildShortlistBuckets(); };

                Control bucketBody;
                if (playersInBucket.Length == 0)
                {
                    bucketBody = new TextBlock
                    {
                        Text = Loc.T("Empty shortlist bucket. Open any player profile or click '+ Shortlist' in the Spotlight card.", "Danh sách trống. Mở hồ sơ cầu thủ hoặc bấm '+ Shortlist' ở khung Chi tiết cầu thủ."),
                        Foreground = OriginTheme.TextMuted,
                        TextWrapping = TextWrapping.Wrap,
                    };
                }
                else
                {
                    var chips = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
                    foreach (var p in playersInBucket)
                    {
                        var chipBtn = new Button
                        {
                            Content = new StackPanel
                            {
                                Orientation = Orientation.Horizontal,
                                Spacing = 6,
                                Children =
                                {
                                    new PlayerPortraitControl(p, OriginTheme.ScoreBrush(p.Ca / 2.0), 22, showPositionBadge: false),
                                    new TextBlock { Text = $"{p.DisplayName} · {p.PrimaryPositionCode()} ({p.Ca}/{p.Pa})", VerticalAlignment = VerticalAlignment.Center },
                                },
                            },
                            Classes = { "chip" },
                            Height = 30,
                            Padding = new Thickness(6, 2, 10, 2),
                        };
                        PlayerEntity targetP = p;
                        chipBtn.Click += (_, _) => _openPlayer(targetP);
                        chips.Children.Add(chipBtn);
                    }
                    bucketBody = chips;
                }

                slListHost.Children.Add(OriginTheme.Card($"{bucket.Name} ({playersInBucket.Length})", bucketBody, headerRight: delBtn));
            }
        }
        createBucketBtn.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(newBucketBox.Text)) return;
            string name = newBucketBox.Text.Trim();
            _state.ShortlistVault.CreateBucket(name);
            newBucketBox.Text = "";
            RebuildShortlistBuckets();
            _state.NotifyToast(Loc.T($"Created shortlist '{name}'.", $"Đã tạo shortlist '{name}'."));
        };
        exportJsonBtn.Click += (_, _) =>
        {
            var b = _state.ShortlistVault.LoadBuckets().FirstOrDefault(x => x.Id == "primary");
            var playersInBucket = _state.World.Players.Where(p => b?.PlayerIds.Contains(p.Id) == true).ToArray();
            string path = ShinryoOrigin.Core.Storage.OriginPaths.File("shortlist-export.json");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, ShinryoOrigin.Core.Storage.ShortlistVault.ExportPlayersJson(playersInBucket, _state.World.GameDate));
            slStatus.Text = Loc.T($"Exported JSON -> {path}", $"Đã xuất JSON -> {path}");
            _state.NotifyToast(Loc.T("Exported Shortlist JSON.", "Đã xuất file Shortlist JSON."));
        };
        RebuildShortlistBuckets();

        var slPanel = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { newBucketBox, createBucketBtn, exportJsonBtn, slStatus } }, slListHost },
        };

        _tabs.Items.Clear();
        _tabs.Items.Add(new TabItem { Header = Loc.T("Wonderkids U21", "Thần đồng U21"), Content = OriginTheme.Card(Loc.T("Top U21 Prospects (PA >= 155)", "Tài năng trẻ U21 tiềm năng cao"), wkGrid) });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Youth Intake U18", "Radar Lứa trẻ U18"), Content = OriginTheme.Card(Loc.T("U18 Regen & Youth Personality Radar", "Radar U18 · Quyết tâm & Tính cách"), youthGrid) });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Moneyball Radar", "Radar Moneyball (98 Role)"), Content = OriginTheme.Card(Loc.T("Role-Specific Bargain Hunter", "Săn cầu thủ giá hời theo đúng vai trò FM27"), mbBody) });
        _tabs.Items.Add(new TabItem { Header = Loc.T("Shortlists", "Danh sách Shortlist"), Content = new ScrollViewer { Content = slPanel } });
        _tabs.SelectedIndex = 0;

        if (_tabChangedHandler is not null)
            _tabs.SelectionChanged -= _tabChangedHandler;
        _tabChangedHandler = (_, e) =>
        {
            if (!ReferenceEquals(e.Source, _tabs)) return;
            switch (_tabs.SelectedIndex)
            {
                case 0:
                    UpdateSpotlight((wkGrid.SelectedItem as WonderkidRowVm)?.Player ?? (wonderkids.Count > 0 ? wonderkids[0].Player : null));
                    break;
                case 1:
                    if (youthGrid.SelectedIndex < 0 && youthList.Count > 0) youthGrid.SelectedIndex = 0;
                    UpdateSpotlight((youthGrid.SelectedItem as YouthRowVm)?.Player ?? (youthList.Count > 0 ? youthList[0].Player : null));
                    break;
                case 2:
                    if (mbGrid.SelectedIndex < 0 && firstMoneyballPlayer is not null) mbGrid.SelectedIndex = 0;
                    UpdateSpotlight((mbGrid.SelectedItem as MoneyballRowVm)?.Player ?? firstMoneyballPlayer);
                    break;
            }
        };
        _tabs.SelectionChanged += _tabChangedHandler;
    }

    sealed record WonderkidRowVm(PlayerEntity Player, string Name, int Age, string Club, short Ca, short Pa, int Headroom, string TopRole, string ValueLabel);
    sealed record YouthRowVm(PlayerEntity Player, string Name, int Age, string Club, short Pa, int Det, byte Prof, string Personality);
    sealed record MoneyballRowVm(PlayerEntity Player, string Name, string Club, string RoleCode, double RoleScore, string Price, string Verdict);

    static DataGrid MakeGrid() => new()
    {
        IsReadOnly = true, AutoGenerateColumns = false, CanUserSortColumns = true,
        RowHeight = 36, MinHeight = 380, BorderThickness = new Thickness(0),
    };
}
