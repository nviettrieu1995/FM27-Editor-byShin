using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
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
    int _clubSubTabIndex;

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
        bool vi = Loc.IsVi;
        var squad = _state.SquadOf(club);
        long squadWageSum = squad.Sum(p => (long)p.WageWeeklyEur);
        long effectiveUsedWage = club.WageUsedWeeklyEur > 0 ? club.WageUsedWeeklyEur : squadWageSum;

        // Helper builders wired cleanly to live RAM TransactionLedger
        void WriteFin(
            long? bal = null, long? tb = null, long? stb = null,
            long? wb = null, byte? pct = null, float? mt = null, float? st = null)
        {
            if (_state.LiveSession is not null)
                _state.LiveSession.WriteClubFinances(club, _state.Ledger, bal, tb, stb, wb, pct, mt, st);
            else
            {
                if (bal is long b) club.BalanceEur = b;
                if (tb is long t) club.TransferBudgetEur = t;
                if (stb is long s) club.SeasonTransferBudgetEur = s;
                if (wb is long w) club.WageBudgetWeeklyEur = w;
                if (pct is byte p) club.TransferRevenueRetainedPct = p;
                if (mt is float m) club.MatchdayTicketPriceEur = m;
                if (st is float sT) club.SeasonTicketPriceEur = sT;
            }
        }

        void WriteFac(
            short? rep = null, byte? morale = null,
            byte? trn = null, byte? yth = null, byte? jCoach = null,
            byte? yRec = null, byte? corp = null, byte? yImp = null,
            short? yr = null, int? att = null, int? holders = null, int? cap = null)
        {
            if (_state.LiveSession is not null)
                _state.LiveSession.WriteClubFacilitiesAndProfile(
                    club, _state.Ledger, rep, morale, trn, yth, jCoach, yRec, corp, yImp, yr, att, holders, cap);
            else
            {
                if (rep is short r) club.Reputation = r;
                if (morale is byte mo) club.Morale = mo;
                if (trn is byte t) club.TrainingFacilities = t;
                if (yth is byte y) club.YouthFacilities = y;
                if (jCoach is byte jc) club.JuniorCoaching = jc;
                if (yRec is byte yrc) club.YouthRecruitment = yrc;
                if (corp is byte co) club.CorporateFacilities = co;
                if (yImp is byte yi) club.YouthImportance = yi;
                if (yr is short yf) club.YearFounded = yf;
                if (att is int a) club.AverageAttendance = a;
                if (holders is int h) club.SeasonTicketHolders = h;
                if (cap is int cp) club.StadiumCapacity = cp;
            }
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
            WriteFac(trn: 20, yth: 20, jCoach: 20, yRec: 20, corp: 20, yImp: 20);
            _state.NotifyToast(Loc.T($"Maximized all facilities (20/20) for {club.Name}.", $"Đã nâng tối đa toàn bộ cơ sở vật chất (20/20) cho {club.Name}."));
            ShowClub(club);
        };

        var addBudgetBtn = new Button { Content = Loc.T("+€100M Finance", "+100M € Tài chính"), Height = 29, Classes = { "chip" } };
        addBudgetBtn.Click += (_, _) =>
        {
            WriteFin(
                bal: Math.Max(club.BalanceEur, 0) + 100_000_000L,
                tb: club.TransferBudgetEur + 100_000_000L,
                stb: Math.Max(club.SeasonTransferBudgetEur, club.TransferBudgetEur) + 100_000_000L,
                pct: 100);
            _state.NotifyToast(Loc.T($"Added +€100M to {club.Name} balance & budget.", $"Đã bơm +€100M vào quỹ và ngân sách CN cho {club.Name}."));
            ShowClub(club);
        };

        void HealWholeSquad()
        {
            MassEditEngine.ApplyBatch(squad, MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger);
            _state.NotifyToast(Loc.T($"Restored 100% fitness for {squad.Count} players.", $"Đã hồi phục 100% thể lực cho {squad.Count} cầu thủ."));
            ShowClub(club);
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
        NumericUpDown MoneyNud(long initVal, long min, long max, long inc, Action<long> commit)
        {
            var n = new NumericUpDown
            {
                Minimum = min, Maximum = max, Increment = inc, Value = Math.Clamp(initVal, min, max),
                FormatString = "N0", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 32, ShowButtonSpinner = false,
            };
            n.ValueChanged += (_, _) =>
            {
                if (n.Value is decimal d)
                {
                    commit((long)d);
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
        var qPlus100TbBtn = new Button { Content = Loc.T("+€100M Transfer", "+100M € Chuyển nhượng"), Classes = { "chip" }, Height = 26 };
        qPlus100TbBtn.Click += (_, _) => { WriteFin(tb: club.TransferBudgetEur + 100_000_000L, stb: club.SeasonTransferBudgetEur + 100_000_000L); ShowClub(club); };
        var qPlus500WageBtn = new Button { Content = Loc.T("+€500K/w Wage", "+500K €/tuần Lương"), Classes = { "chip" }, Height = 26 };
        qPlus500WageBtn.Click += (_, _) => { WriteFin(wb: club.WageBudgetWeeklyEur + 500_000L); ShowClub(club); };
        var q100PctBtn = new Button { Content = Loc.T("100% Sales Retained", "Giữ 100% tiền bán"), Classes = { "chip" }, Height = 26 };
        q100PctBtn.Click += (_, _) => { WriteFin(pct: 100); ShowClub(club); };
        var qWipeDebtBtn = new Button { Content = Loc.T("Wipe Debt & Set €250M", "Xóa nợ & Quỹ 250M €"), Classes = { "chip" }, Height = 26 };
        qWipeDebtBtn.Click += (_, _) =>
        {
            WriteFin(bal: Math.Max(250_000_000L, club.BalanceEur), tb: Math.Max(150_000_000L, club.TransferBudgetEur), pct: 100);
            ShowClub(club);
        };

        var finLeftBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                finFieldsGrid,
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
            },
        };

        // Right Card: Tickets, Attendance & Stadium
        NumericUpDown FloatNud(float initVal, float max, Action<float> commit)
        {
            var n = new NumericUpDown
            {
                Minimum = 0, Maximum = (decimal)max, Increment = 5, Value = (decimal)Math.Clamp(initVal, 0, max),
                FormatString = "0.00", HorizontalAlignment = HorizontalAlignment.Stretch, Height = 32, ShowButtonSpinner = false,
            };
            n.ValueChanged += (_, _) =>
            {
                if (n.Value is decimal d) { commit((float)d); RefreshClubIndicators(); }
            };
            return n;
        }

        var mtBox = FloatNud(club.MatchdayTicketPriceEur, 500f, v => WriteFin(mt: v));
        var stPriceBox = FloatNud(club.SeasonTicketPriceEur, 5000f, v => WriteFin(st: v));
        var attBox = MoneyNud(club.AverageAttendance, 0L, 250_000L, 1000L, v => WriteFac(att: (int)v));
        var stHoldersBox = MoneyNud(club.SeasonTicketHolders, 0L, 200_000L, 1000L, v => WriteFac(holders: (int)v));
        var stadCapBox = MoneyNud(club.StadiumCapacity, 0L, 250_000L, 2000L, v => WriteFac(cap: (int)v));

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
        expandStadBtn.Click += (_, _) => { WriteFac(cap: Math.Min(250_000, Math.Max(club.StadiumCapacity, 1000) + 10_000)); ShowClub(club); };
        var fillOutBtn = new Button { Content = Loc.T("Sell Out Attendance", "Khán giả kín sân 98%"), Classes = { "chip" }, Height = 26 };
        fillOutBtn.Click += (_, _) =>
        {
            int targetAtt = club.StadiumCapacity > 0 ? (int)(club.StadiumCapacity * 0.98) : 65000;
            WriteFac(att: targetAtt, holders: (int)(targetAtt * 0.72));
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
        finSplit.Children.Add(OriginTheme.Card(Loc.T("Budgets & Wage Payroll", "Ngân sách & Quỹ lương"), finLeftBody));
        var finRightCard = OriginTheme.Card(Loc.T("Tickets, Fans & Stadium", "Giá vé, Khán giả & Sân vận động"), finRightBody);
        Grid.SetColumn(finRightCard, 1);
        finSplit.Children.Add(finRightCard);

        // --- TAB 2: FACILITIES (1-20), REPUTATION & PROFILE ---
        Control BuildFacilityRow(string title, byte initVal, int rowIdx, Action<byte> commit)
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
                latestVal = clamped;
                var nextSt = OriginTheme.AttrStyle(clamped, false);
                numBox.Text = clamped.ToString();
                numBox.Foreground = nextSt.Text;
                numBox.FontWeight = nextSt.Weight;
                numBadge.Background = nextSt.Fill;
                numBadge.BorderBrush = nextSt.Border;
                barHost.Content = new MetricBar(clamped, 20, nextSt.Text) { Width = 44, Height = 4 };
                commit(clamped);
                RefreshClubIndicators();
            }

            void ParseText()
            {
                if (int.TryParse(numBox.Text?.Trim(), out int p)) CommitVal((byte)Math.Clamp(p, 1, 20));
                else numBox.Text = latestVal.ToString();
            }

            numBox.LostFocus += (_, _) => ParseText();
            numBox.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter) { ParseText(); e.Handled = true; }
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
        maxAllFacBtn.Click += (_, _) => { WriteFac(trn: 20, yth: 20, jCoach: 20, yRec: 20, corp: 20, yImp: 20); ShowClub(club); };
        var maxAcademyBtn = new Button { Content = Loc.T("Max Academy Setup (20/20)", "Tối đa Học viện trẻ (20/20)"), Classes = { "chip" }, Height = 28 };
        maxAcademyBtn.Click += (_, _) => { WriteFac(yth: 20, jCoach: 20, yRec: 20, yImp: 20); ShowClub(club); };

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

        var repNud = MoneyNud(club.Reputation, 1, 10000, 250, v => { WriteFac(rep: (short)v); RefreshRepMoraleBars(); });
        var clubMoraleNud = MoneyNud(club.Morale, 1, 20, 1, v => { WriteFac(morale: (byte)v); RefreshRepMoraleBars(); });
        var yearFoundedNud = MoneyNud(club.YearFounded, 1840, 2035, 1, v => WriteFac(yr: (short)v));

        var rep9500Btn = new Button { Content = Loc.T("Elite Rep (9,500)", "Danh tiếng 9,500"), Classes = { "chip" }, Height = 26 };
        rep9500Btn.Click += (_, _) => { WriteFac(rep: 9500); ShowClub(club); };
        var repMaxBtn = new Button { Content = Loc.T("Max Rep (10,000)", "Danh tiếng 10,000"), Classes = { "chip" }, Height = 26 };
        repMaxBtn.Click += (_, _) => { WriteFac(rep: 10000); ShowClub(club); };
        var moraleMaxBtn = new Button { Content = Loc.T("Peak Morale (20)", "Tinh thần 20/20"), Classes = { "chip" }, Height = 26 };
        moraleMaxBtn.Click += (_, _) => { WriteFac(morale: 20); ShowClub(club); };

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

        // --- TAB 3: SQUAD RISKS, MASS ACTIONS & TOP STARS ---
        var massMaxMoraleSquadBtn = new Button { Content = Loc.T("Max Morale Squad (20)", "Tinh thần 20/20 cả đội"), Classes = { "chip" }, Height = 28 };
        massMaxMoraleSquadBtn.Click += (_, _) =>
        {
            MassEditEngine.ApplyBatch(squad, MassEditActionKind.MaxMoraleAndFreshness, 0, _state.LiveSession?.Abi, _state.Ledger);
            _state.NotifyToast(Loc.T($"Maximized morale & freshness for {squad.Count} players.", $"Đã đặt tinh thần 20/20 cho {squad.Count} cầu thủ."));
            ShowClub(club);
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
            int count = 0;
            foreach (var p in squad.Where(p => p.ContractExpiry <= _state.World.GameDate.AddMonths(12)))
            {
                var next = p.ContractExpiry.AddYears(2);
                if (_state.LiveSession is not null) _state.LiveSession.WritePlayerContract(p, _state.Ledger, expiryDate: next);
                else p.ContractExpiry = next;
                count++;
            }
            _state.NotifyToast(Loc.T($"Extended {count} expiring contracts by +2 years.", $"Đã gia hạn +2 năm cho {count} cầu thủ sắp hết hợp đồng."));
            ShowClub(club);
        };

        var massU21CaBtn = new Button { Content = Loc.T("Match CA = PA (U21)", "Đẩy CA = PA lứa U21"), Classes = { "chip" }, Height = 28 };
        massU21CaBtn.Click += (_, _) =>
        {
            var u21 = squad.Where(p => p.AgeAt(_state.World.GameDate) <= 21).ToArray();
            MassEditEngine.ApplyBatch(u21, MassEditActionKind.MatchCaToPa, 0, _state.LiveSession?.Abi, _state.Ledger);
            _state.NotifyToast(Loc.T($"Matched CA=PA for {u21.Length} U21 players.", $"Đã đẩy CA = PA cho {u21.Length} cầu thủ U21."));
            ShowClub(club);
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

        _clubDetail.Content = new ScrollViewer
        {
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
