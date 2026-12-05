using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

public sealed record PlayerRowVm(
    PlayerEntity Player,
    string Name,
    string Pos,
    int Age,
    string Club,
    string Nation,
    short Ca,
    short Pa,
    string ValueText,
    string WageText);

/// <summary>Player browser with smart query parser, multi-filter toolbar, CSV export, and Mass Edit actions.</summary>
public sealed class PlayersBrowserView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;

    readonly TextBox _queryBox = new() { MinWidth = 230, Height = 30 };
    readonly ComboBox _clubFilter = new() { MinWidth = 135, Height = 30 };
    readonly ComboBox _posFilter = new() { MinWidth = 115, Height = 30 };
    readonly ComboBox _massActionBox = new() { MinWidth = 205, Height = 30 };
    readonly Border _countPill = OriginTheme.Pill("0", OriginTheme.AccentCyan, 11.5);
    readonly PlayerSpotlightCard _spotlight = new();
    readonly DataGrid _grid = new()
    {
        IsReadOnly = true,
        AutoGenerateColumns = false,
        CanUserResizeColumns = true,
        CanUserSortColumns = true,
        SelectionMode = DataGridSelectionMode.Extended,
        RowHeight = 36,
        BorderThickness = new Thickness(0),
    };

    IReadOnlyList<PlayerEntity> _filtered = [];
    bool _suppress;

    public PlayersBrowserView(WorkspaceState state, Action<PlayerEntity> openPlayer)
    {
        _state = state;
        _openPlayer = openPlayer;
        BuildUi();
        RefreshFiltersAndGrid();
        _state.WorldReloaded += RefreshFiltersAndGrid;
    }

    void BuildUi()
    {
        Loc.Bind(() =>
        {
            _queryBox.Watermark = Loc.T("Query: st u21 ca>140 arsenal", "Tìm: st u21 ca>140 milan…");
        });

        _posFilter.ItemsSource = new object[] { Loc.T("All Positions", "Mọi vị trí") }
            .Concat(Enum.GetValues<PositionSlot>().Cast<object>())
            .ToArray();
        _posFilter.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock { Text = v is PositionSlot ps ? Loc.PositionLabel(ps) : v?.ToString() ?? "" });
        _posFilter.SelectedIndex = 0;

        _massActionBox.ItemsSource = Enum.GetValues<MassEditActionKind>();
        _massActionBox.SelectedIndex = 0;
        _massActionBox.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<object>((v, _) =>
            new TextBlock
            {
                Text = v switch
                {
                    MassEditActionKind.HealAndPeakCondition => Loc.T("Mass: Heal + 100% Fit", "Hàng loạt: Chữa chấn thương + Thể lực 100%"),
                    MassEditActionKind.MaxMoraleAndFreshness => Loc.T("Mass: Max Morale + Fresh", "Hàng loạt: Tinh thần tối đa"),
                    MassEditActionKind.MatchCaToPa => Loc.T("Mass: Match CA = PA", "Hàng loạt: Đẩy CA = PA"),
                    MassEditActionKind.BoostAllAttributes => Loc.T("Mass: +2 All Attributes", "Hàng loạt: +2 toàn bộ chỉ số"),
                    MassEditActionKind.SetPotentialAbility => Loc.T("Mass: Set PA = 195", "Hàng loạt: Đặt PA = 195"),
                    MassEditActionKind.ExtendContractsTwoYears => Loc.T("Mass: +2Y Contract", "Hàng loạt: Gia hạn HĐ +2 năm"),
                    _ => v?.ToString() ?? "",
                },
            });

        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding(nameof(PlayerRowVm.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 136 });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Pos", "Vị trí"), Binding = new Binding(nameof(PlayerRowVm.Pos)), Width = new DataGridLength(68) });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Age", "Tuổi"), Binding = new Binding(nameof(PlayerRowVm.Age)), Width = new DataGridLength(54) });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding(nameof(PlayerRowVm.Club)), Width = new DataGridLength(98) });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Nation", "Quốc tịch"), Binding = new Binding(nameof(PlayerRowVm.Nation)), Width = new DataGridLength(98) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "CA", Binding = new Binding(nameof(PlayerRowVm.Ca)), Width = new DataGridLength(52) });
        _grid.Columns.Add(new DataGridTextColumn { Header = "PA", Binding = new Binding(nameof(PlayerRowVm.Pa)), Width = new DataGridLength(52) });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Value", "Giá"), Binding = new Binding(nameof(PlayerRowVm.ValueText)), Width = new DataGridLength(78) });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Wage/wk", "Lương/tuần"), Binding = new Binding(nameof(PlayerRowVm.WageText)), Width = new DataGridLength(96) });

        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.SelectedItem is PlayerRowVm vm) UpdateSpotlight(vm.Player);
        };
        _grid.DoubleTapped += (_, _) =>
        {
            if (_grid.SelectedItem is PlayerRowVm vm) _openPlayer(vm.Player);
        };

        _queryBox.TextChanged += (_, _) => ApplyFilter();
        _clubFilter.SelectionChanged += (_, _) => { if (!_suppress) ApplyFilter(); };
        _posFilter.SelectionChanged += (_, _) => { if (!_suppress) ApplyFilter(); };

        var resetBtn = new Button { Content = Loc.T("Reset", "Đặt lại"), Height = 30 };
        resetBtn.Click += (_, _) =>
        {
            _suppress = true;
            _queryBox.Text = "";
            _clubFilter.SelectedIndex = 0;
            _posFilter.SelectedIndex = 0;
            _suppress = false;
            ApplyFilter();
        };

        var applyMassBtn = new Button { Content = Loc.T("Apply to Selected / Filtered", "Áp dụng"), Height = 30, Classes = { "accent" } };
        applyMassBtn.Click += (_, _) =>
        {
            if (_massActionBox.SelectedItem is not MassEditActionKind action) return;
            var targets = _grid.SelectedItems.OfType<PlayerRowVm>().Select(x => x.Player).ToArray();
            if (targets.Length == 0) targets = _filtered.ToArray();
            int param = action == MassEditActionKind.SetPotentialAbility ? 195 : 2;
            int count = MassEditEngine.ApplyBatch(targets, action, param, _state.LiveSession?.Abi, _state.Ledger);
            ApplyFilter();
            _state.NotifyToast(Loc.T($"Applied mass edit to {count} player(s).", $"Đã áp dụng lên {count} cầu thủ."));
        };

        var exportCsvBtn = new Button { Content = "CSV", Height = 30 };
        exportCsvBtn.Click += async (_, _) => await ExportCsvAsync();

        var comparePairBtn = new Button { Content = Loc.T("Compare 2 Selected", "So sánh 2 cầu thủ"), Height = 30 };
        comparePairBtn.Click += async (_, _) => await CompareSelectedPairAsync();

        var barRow1 = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Children =
            {
                new WrapPanel
                {
                    ItemSpacing = 6,
                    LineSpacing = 6,
                    Children = { _queryBox, _clubFilter, _posFilter, resetBtn, _countPill },
                },
                SetCol(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = { comparePairBtn, exportCsvBtn },
                }, 1),
            },
        };

        var chipsRow = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var chipButtons = new List<Button>();
        void AddQuickChip(string en, string vi, Action apply)
        {
            var cbtn = new Button { Content = Loc.T(en, vi), Classes = { "chip" }, Height = 26 };
            cbtn.Click += (_, _) =>
            {
                foreach (var b in chipButtons) { b.Classes.Clear(); b.Classes.Add("chip"); }
                cbtn.Classes.Add("chip-active");
                apply();
            };
            chipButtons.Add(cbtn);
            chipsRow.Children.Add(cbtn);
        }
        AddQuickChip("All Players", "Tất cả", () =>
        {
            _suppress = true; _queryBox.Text = ""; _clubFilter.SelectedIndex = 0; _posFilter.SelectedIndex = 0; _suppress = false; ApplyFilter();
        });
        chipButtons[0].Classes.Add("chip-active");
        AddQuickChip("Wonderkids U21", "Thần đồng U21", () =>
        {
            _suppress = true; _queryBox.Text = "u21 pa>=160"; _clubFilter.SelectedIndex = 0; _suppress = false; ApplyFilter();
        });
        AddQuickChip("Elite CA >= 165", "Siêu sao CA >= 165", () =>
        {
            _suppress = true; _queryBox.Text = "ca>=165"; _clubFilter.SelectedIndex = 0; _suppress = false; ApplyFilter();
        });
        AddQuickChip("High Potential PA >= 175", "Tiềm năng PA >= 175", () =>
        {
            _suppress = true; _queryBox.Text = "pa>=175"; _clubFilter.SelectedIndex = 0; _suppress = false; ApplyFilter();
        });
        AddQuickChip("My Club", "CLB đang chọn", () =>
        {
            _suppress = true;
            _queryBox.Text = "";
            if (_state.TargetClub is { } tc && _clubFilter.ItemsSource is IEnumerable<string> items)
            {
                int idx = items.TakeWhile(x => x != tc.Name).Count();
                if (idx < items.Count()) _clubFilter.SelectedIndex = idx;
            }
            _suppress = false;
            ApplyFilter();
        });

        var barRow2 = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
            Children =
            {
                chipsRow,
                SetCol(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = { _massActionBox, applyMassBtn },
                }, 1),
            },
        };

        var masterDetail = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,336"),
            ColumnSpacing = OriginTheme.GridGutter,
            Children =
            {
                OriginTheme.Card(Loc.T("Players (select to inspect · double-click to edit)", "Danh sách cầu thủ (chọn xem nhanh · nhấp đúp mở hồ sơ)"), _grid),
                SetCol(_spotlight, 1),
            },
        };

        Content = new Grid
        {
            Margin = OriginTheme.PageMargin,
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*"),
            RowSpacing = 12,
            Children =
            {
                OriginTheme.PageHeader(Loc.T("Players Database & Mass Edit", "Danh sách cầu thủ & Chỉnh sửa hàng loạt")),
                SetRow(barRow1, 1),
                SetRow(barRow2, 2),
                SetRow(masterDetail, 3),
            },
        };
    }

    public void RefreshFiltersAndGrid()
    {
        _suppress = true;
        try
        {
            var clubs = new[] { Loc.T("All Clubs", "Mọi CLB") }
                .Concat(_state.TopClubsForPicker().Select(c => c.Name))
                .ToArray();
            _clubFilter.ItemsSource = clubs;
            _clubFilter.SelectedIndex = 0;
        }
        finally { _suppress = false; }
        ApplyFilter();
    }

    void ApplyFilter()
    {
        string? club = _clubFilter.SelectedIndex > 0 ? _clubFilter.SelectedItem as string : null;
        PositionSlot? pos = _posFilter.SelectedItem is PositionSlot ps ? ps : null;
        _filtered = QueryParser.Filter(_state.World.Players, _queryBox.Text, _state.World.GameDate, pos, club)
            .OrderByDescending(p => p.Ca)
            .ToArray();

        _grid.ItemsSource = _filtered
            .Take(300)
            .Select(p => new PlayerRowVm(
                p,
                p.DisplayName,
                p.PrimaryPositionCode(),
                p.AgeAt(_state.World.GameDate),
                p.ClubName,
                p.NationalityName,
                p.Ca,
                p.Pa,
                $"€{p.AskingPriceEur / 1_000_000.0:0.0}M",
                $"€{p.WageWeeklyEur:N0}"))
            .ToArray();
        if (_countPill.Child is TextBlock tb)
            tb.Text = Loc.T($"{_filtered.Count:N0} players", $"{_filtered.Count:N0} cầu thủ");
        if (_filtered.Count > 0)
            _grid.SelectedIndex = 0;
        UpdateSpotlight(_filtered.FirstOrDefault());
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
            },
            onCompareVs: pl => _ = CompareSpotlightPlayerAsync(pl));
    }

    async Task CompareSpotlightPlayerAsync(PlayerEntity target)
    {
        var topRole = RoleEvaluator.TopRoles(target, 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = topRole.ValidSlots.Count > 0 ? topRole.ValidSlots[0] : PositionSlot.Striker;
        var rival = _state.World.Players
            .Where(x => x.Id != target.Id && x.GetPos(primarySlot) >= 13)
            .OrderByDescending(x => x.Ca)
            .FirstOrDefault();
        if (rival is null) return;
        var slot = FormationCatalog.FindOrDefault(_state.SelectedFormationName).Slots.FirstOrDefault(s => s.Position == primarySlot)
                   ?? new FormationSlot(0, EnumCatalog.ShortPosCode(primarySlot), primarySlot, PitchLine.Attack, topRole, 0.5, 0.2);
        var report = TacticsEngine.BuildCandidateComparison(slot, topRole, _state.SelectedPreset, target, rival, Loc.IsVi);
        var dlg = new CandidateReviewDialog(report, _state.World.GameDate, _openPlayer);
        if (TopLevel.GetTopLevel(this) is Window owner)
            await dlg.ShowDialog(owner);
    }

    async Task CompareSelectedPairAsync()
    {
        var targets = _grid.SelectedItems.OfType<PlayerRowVm>().Select(x => x.Player).ToArray();
        if (targets.Length < 2)
        {
            _state.NotifyToast(Loc.T("Select 2 players (Ctrl+Click) to compare.", "Giữ Ctrl chọn đúng 2 cầu thủ để so sánh."), isWarning: true);
            return;
        }
        var topRole = RoleEvaluator.TopRoles(targets[0], 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = topRole.ValidSlots.Count > 0 ? topRole.ValidSlots[0] : PositionSlot.Striker;
        var slot = FormationCatalog.FindOrDefault(_state.SelectedFormationName).Slots.FirstOrDefault(s => s.Position == primarySlot)
                   ?? new FormationSlot(0, EnumCatalog.ShortPosCode(primarySlot), primarySlot, PitchLine.Attack, topRole, 0.5, 0.2);
        var report = TacticsEngine.BuildCandidateComparison(slot, topRole, _state.SelectedPreset, targets[0], targets[1], Loc.IsVi);
        var dlg = new CandidateReviewDialog(report, _state.World.GameDate, _openPlayer);
        if (TopLevel.GetTopLevel(this) is Window owner)
            await dlg.ShowDialog(owner);
    }

    async Task ExportCsvAsync()
    {
        var top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider is null) return;
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "shinryo-players.csv",
            DefaultExtension = "csv",
        });
        if (file is null) return;
        string csv = ShortlistVault.ExportPlayersCsv(_filtered, _state.World.GameDate);
        await using var s = await file.OpenWriteAsync();
        await using var w = new StreamWriter(s);
        await w.WriteAsync(csv);
    }

    static Control SetRow(Control c, int r) { Grid.SetRow(c, r); return c; }
    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
}

/// <summary>Full player profile & attribute/trait/contract editor.</summary>
public sealed class PlayerProfileEditorView : UserControl
{
    readonly WorkspaceState _state;
    readonly PlayerEntity _player;
    readonly TextBlock _statusLabel = new() { FontSize = 12, Foreground = OriginTheme.AccentEmerald };

    public PlayerProfileEditorView(WorkspaceState state, PlayerEntity player)
    {
        _state = state;
        _player = player;
        BuildUi();
    }

    void BuildUi()
    {
        bool vi = Loc.IsVi;
        var healBtn = new Button { Content = Loc.T("Heal + 100% Condition", "Hồi phục 100% thể lực"), Height = 30, Classes = { "accent" } };
        healBtn.Click += (_, _) =>
        {
            MassEditEngine.ApplyBatch([_player], MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger);
            _statusLabel.Text = Loc.T("Player condition & sharpness set to 100%.", "Đã hồi 100% thể lực & cảm giác bóng.");
        };

        var maxPotBtn = new Button { Content = Loc.T("Match CA = PA", "Đẩy CA = PA"), Height = 30 };
        maxPotBtn.Click += (_, _) =>
        {
            MassEditEngine.ApplyBatch([_player], MassEditActionKind.MatchCaToPa, 0, _state.LiveSession?.Abi, _state.Ledger);
            BuildUi();
        };

        var addShortlistBtn = new Button { Content = Loc.T("+ Add to Shortlist", "+ Thêm vào Shortlist"), Height = 30 };
        addShortlistBtn.Click += (_, _) =>
        {
            _state.ShortlistVault.AddPlayer("primary", _player.Id);
            _statusLabel.Text = Loc.T("Added to Primary Shortlist.", "Đã thêm vào Shortlist chính.");
        };

        var compareVsBtn = new Button { Content = Loc.T("Compare vs…", "So sánh với…"), Height = 30 };
        compareVsBtn.Click += async (_, _) => await CompareWithRivalAsync();

        var freezeBtn = new Button { Content = Loc.T("Freeze 100% Fit", "Đóng băng 100%"), Height = 30 };
        freezeBtn.Click += (_, _) =>
        {
            MassEditEngine.ApplyBatch([_player], MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger);
            ulong addr = _player.Address >= 0x10000 && _state.LiveSession?.Abi is { } abi
                ? _player.Address + abi.PlayerCondition
                : (ulong)(0x100000 + _player.Id);
            _state.Freezes.AddOrReplace(new FreezeEntry(_player.Id, _player.DisplayName, addr, TransactionLedger.Int16Bytes(10000), "Condition=100%"));
            _statusLabel.Text = Loc.T("Player frozen at 100% fitness.", "Đã đóng băng cầu thủ ở 100% thể lực.");
        };

        var topRoles = RoleEvaluator.TopRoles(_player, 5);
        var primaryRoleAttrs = topRoles.Count > 0 ? topRoles[0].Role.Primary.ToHashSet() : new HashSet<Attr>();
        var secondaryRoleAttrs = topRoles.Count > 0 ? topRoles[0].Role.Secondary.ToHashSet() : new HashSet<Attr>();
        bool isGk = _player.GetPos(PositionSlot.Goalkeeper) >= 15;

        // Attributes columns (Technical/GK, Mental, Physical + separated Hidden)
        var attrGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12 };

        Control BuildAttrRow(Attr a, int rowIdx)
        {
            bool lowerIsBetter = a is Attr.InjuryProneness or Attr.Dirtiness;
            bool isPrimary = primaryRoleAttrs.Contains(a);
            bool isSecondary = !isPrimary && secondaryRoleAttrs.Contains(a);
            var (en, vn) = EnumCatalog.AttrName(a);
            string displayLabel = (vi ? vn : en) + (lowerIsBetter ? " ↓" : "");

            int initVal = _player.GetAttr(a);
            var st = OriginTheme.AttrStyle(initVal, lowerIsBetter);

            var roleDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = isPrimary ? OriginTheme.AccentEmerald : (isSecondary ? OriginTheme.AccentCyan : Brushes.Transparent),
            };
            var nameBlock = new TextBlock
            {
                Text = displayLabel,
                FontSize = 12.5,
                FontWeight = isPrimary ? FontWeight.SemiBold : FontWeight.Normal,
                Foreground = isPrimary || isSecondary ? OriginTheme.TextPrimary : OriginTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var nameHost = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { roleDot },
            };
            Grid.SetColumn(nameBlock, 1);
            nameHost.Children.Add(nameBlock);

            var miniBarHost = new ContentControl
            {
                Content = new MetricBar(initVal, 20, st.Text) { Width = 44, Height = 4 },
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            var numBox = new TextBox
            {
                Text = initVal.ToString(),
                MinHeight = 0,
                MinWidth = 0,
                Height = 22,
                MaxLength = 2,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 12.5,
                FontWeight = st.Weight,
                Foreground = st.Text,
                Classes = { "attr-num" },
            };
            var numBadge = new Border
            {
                Width = 40,
                Height = 24,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Background = st.Fill,
                BorderBrush = st.Border,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = numBox,
            };

            Attr captured = a;
            void CommitValue(byte v)
            {
                var nextSt = OriginTheme.AttrStyle(v, lowerIsBetter);
                numBox.Text = v.ToString();
                numBox.Foreground = nextSt.Text;
                numBox.FontWeight = nextSt.Weight;
                numBadge.Background = nextSt.Fill;
                numBadge.BorderBrush = nextSt.Border;
                miniBarHost.Content = new MetricBar(v, 20, nextSt.Text) { Width = 44, Height = 4 };
                if (_state.LiveSession is not null)
                    _state.LiveSession.WritePlayerField(_player, _state.Ledger, captured, v);
                else
                    _player.SetAttr(captured, v);
            }

            void ParseAndCommitText()
            {
                if (int.TryParse(numBox.Text?.Trim(), out int parsed))
                    CommitValue((byte)Math.Clamp(parsed, 1, 20));
                else
                    numBox.Text = _player.GetAttr(captured).ToString();
            }

            numBox.LostFocus += (_, _) => ParseAndCommitText();
            numBox.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    ParseAndCommitText();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up)
                {
                    CommitValue((byte)Math.Min(20, _player.GetAttr(captured) + 1));
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    CommitValue((byte)Math.Max(1, _player.GetAttr(captured) - 1));
                    e.Handled = true;
                }
            };

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,46,44"),
                ColumnSpacing = 8,
                Children = { nameHost },
            };
            Grid.SetColumn(miniBarHost, 1);
            row.Children.Add(miniBarHost);
            Grid.SetColumn(numBadge, 2);
            row.Children.Add(numBadge);

            return new Border
            {
                Height = 29,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 2),
                Background = rowIdx % 2 == 1
                    ? new SolidColorBrush(OriginTheme.IsDark ? Colors.White : Color.Parse("#0F172A"), OriginTheme.IsDark ? 0.025 : 0.03)
                    : Brushes.Transparent,
                Child = row,
            };
        }

        Control AttrGroupCard(string title, IEnumerable<Attr> attrs, Action<StackPanel>? appendExtra = null)
        {
            var list = attrs.ToList();
            double avg = list.Count > 0 ? list.Average(x => _player.GetAttr(x)) : 0;
            var avgPill = OriginTheme.Pill(Loc.T($"Avg {avg:0.0}", $"TB {avg:0.0}"), OriginTheme.AttrBrush((int)Math.Round(avg)), 11);
            var sp = new StackPanel { Spacing = 2 };
            for (int i = 0; i < list.Count; i++)
                sp.Children.Add(BuildAttrRow(list[i], i));
            appendExtra?.Invoke(sp);
            return OriginTheme.Card(title, sp, avgPill);
        }

        attrGrid.Children.Add(AttrGroupCard(
            isGk ? Loc.T("Goalkeeping", "Thủ môn") : Loc.T("Technical", "Kỹ thuật"),
            isGk ? EnumCatalog.GoalkeeperAttrs : EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Technical)));
        var mCard = AttrGroupCard(
            Loc.T("Mental", "Tinh thần"),
            EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Mental));
        Grid.SetColumn(mCard, 1);
        attrGrid.Children.Add(mCard);

        var pCard = AttrGroupCard(
            Loc.T("Physical", "Thể chất"),
            EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Physical),
            sp =>
            {
                sp.Children.Add(OriginTheme.SectionDivider());
                sp.Children.Add(new TextBlock
                {
                    Text = Loc.T("HIDDEN · ↓ LOWER = BETTER", "CHỈ SỐ ẨN · ↓ THẤP = TỐT"),
                    FontSize = 10.5,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.6,
                    Foreground = OriginTheme.TextMuted,
                    Margin = new Thickness(8, 2, 0, 2),
                });
                int hIdx = 0;
                foreach (Attr ha in EnumCatalog.HiddenAttrs)
                    sp.Children.Add(BuildAttrRow(ha, hIdx++));
            });
        Grid.SetColumn(pCard, 2);
        attrGrid.Children.Add(pCard);

        Control TierLegendChip(string label, IBrush dotBrush)
        {
            var c = ((SolidColorBrush)dotBrush).Color;
            return new Border
            {
                Background = new SolidColorBrush(c, 0.10),
                BorderBrush = new SolidColorBrush(c, 0.35),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 3),
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 5,
                    Children =
                    {
                        new Ellipse { Width = 7, Height = 7, Fill = dotBrush, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = label, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = dotBrush, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            };
        }

        var attrLegendBar = new WrapPanel
        {
            ItemSpacing = 8,
            LineSpacing = 6,
            Children =
            {
                TierLegendChip(Loc.T("1–5 Very Low", "1–5 Yếu quá"), OriginTheme.AttrStyle(3).Text),
                TierLegendChip(Loc.T("6–9 Low", "6–9 Thấp"), OriginTheme.AttrStyle(7).Text),
                TierLegendChip(Loc.T("10–13 Average", "10–13 Trung bình"), OriginTheme.AttrStyle(11).Text),
                TierLegendChip(Loc.T("14–16 Good", "14–16 Tốt"), OriginTheme.AttrStyle(15).Text),
                TierLegendChip(Loc.T("17–20 Elite", "17–20 Rất mạnh"), OriginTheme.AttrStyle(18).Text),
            },
        };
        if (topRoles.Count > 0)
        {
            attrLegendBar.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                Children =
                {
                    new TextBlock { Text = $"· {topRoles[0].Role.ShortLabel}:", FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 4,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new Ellipse { Width = 6, Height = 6, Fill = OriginTheme.AccentEmerald, VerticalAlignment = VerticalAlignment.Center },
                            new TextBlock { Text = Loc.T("Key", "Chính"), FontSize = 11, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center },
                        },
                    },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 4,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new Ellipse { Width = 6, Height = 6, Fill = OriginTheme.AccentCyan, VerticalAlignment = VerticalAlignment.Center },
                            new TextBlock { Text = Loc.T("Secondary", "Phụ"), FontSize = 11, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center },
                        },
                    },
                },
            });
        }

        // Traits editor with live search, Owned-only filter, and styled Toggle Cards
        var traitsSearch = new TextBox { Watermark = Loc.T("Filter traits by name…", "Tìm tên tuyệt kỹ / trait…"), Width = 240, Height = 30 };
        var ownedOnlyCheck = new CheckBox { Content = Loc.T("Owned only", "Chỉ hiện đã sở hữu"), VerticalAlignment = VerticalAlignment.Center };
        var clearTraitsBtn = new Button { Content = Loc.T("Clear All", "Bỏ chọn hết"), Classes = { "chip" }, Height = 26 };
        var traitCountBadge = OriginTheme.Pill($"{EnumCatalog.AllTraits.Count(t => (_player.Traits & t) == t)} / {EnumCatalog.AllTraits.Count}", OriginTheme.AccentCyan, 11.5);
        var traitsWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        var traitItems = new List<(Border Card, CheckBox Box, TraitFlag Flag, string En, string Vi)>();

        void RefreshTraitFilter()
        {
            string q = traitsSearch.Text?.Trim() ?? "";
            bool onlyOwned = ownedOnlyCheck.IsChecked == true;
            int ownedCount = 0;
            Color emColor = OriginTheme.AccentEmerald.Color;
            foreach (var (card, box, flag, en, vn) in traitItems)
            {
                bool has = (_player.Traits & flag) == flag;
                if (has) ownedCount++;
                card.Background = has ? new SolidColorBrush(emColor, 0.14) : OriginTheme.SurfaceBg;
                card.BorderBrush = has ? OriginTheme.AccentEmerald : OriginTheme.BorderSubtle;
                box.FontWeight = has ? FontWeight.SemiBold : FontWeight.Normal;
                box.Foreground = has ? OriginTheme.TextPrimary : OriginTheme.TextSecondary;
                bool match = (string.IsNullOrEmpty(q) || en.Contains(q, StringComparison.OrdinalIgnoreCase) || vn.Contains(q, StringComparison.OrdinalIgnoreCase))
                             && (!onlyOwned || has);
                card.IsVisible = match;
            }
            if (traitCountBadge.Child is TextBlock tb)
                tb.Text = Loc.T($"{ownedCount} / {EnumCatalog.AllTraits.Count} active", $"{ownedCount} / {EnumCatalog.AllTraits.Count} đang sở hữu");
        }

        foreach (TraitFlag tf in EnumCatalog.AllTraits)
        {
            var (en, vn) = EnumCatalog.TraitName(tf);
            var cb = new CheckBox
            {
                Content = vi ? vn : en,
                IsChecked = (_player.Traits & tf) == tf,
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            var card = new Border
            {
                Width = 256,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5),
                Child = cb,
            };
            TraitFlag captured = tf;
            cb.IsCheckedChanged += (_, _) =>
            {
                TraitFlag next = cb.IsChecked == true ? (_player.Traits | captured) : (_player.Traits & ~captured);
                if (_state.LiveSession is not null)
                    _state.LiveSession.WritePlayerTraits(_player, _state.Ledger, next);
                else
                    _player.Traits = next;
                RefreshTraitFilter();
            };
            traitItems.Add((card, cb, captured, en, vn));
            traitsWrap.Children.Add(card);
        }
        clearTraitsBtn.Click += (_, _) =>
        {
            if (_state.LiveSession is not null)
                _state.LiveSession.WritePlayerTraits(_player, _state.Ledger, TraitFlag.None);
            else
                _player.Traits = TraitFlag.None;
            foreach (var (_, box, _, _, _) in traitItems) box.IsChecked = false;
            RefreshTraitFilter();
            _state.NotifyToast(Loc.T("Cleared all traits.", "Đã bỏ chọn toàn bộ tuyệt kỹ."));
        };
        traitsSearch.TextChanged += (_, _) => RefreshTraitFilter();
        ownedOnlyCheck.IsCheckedChanged += (_, _) => RefreshTraitFilter();
        RefreshTraitFilter();

        // Top 5 Roles (MetricBar gauges matching DNA radar height) + Notes
        var topRolesList = new StackPanel { Spacing = 9, VerticalAlignment = VerticalAlignment.Center };
        foreach (var r in topRoles)
            topRolesList.Children.Add(MetricBar.Row(r.Role.DisplayName(vi), r.Score, $"{r.Score:0.0} ({r.Grade})", 100, OriginTheme.ScoreBrush(r.Score), 235));

        var notesBox = new TextBox
        {
            Text = PlayerNotesVault.Load(_player.Id),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 160,
            Watermark = Loc.T("Personal scouting notes for this player…", "Ghi chú riêng cho cầu thủ này…"),
        };
        var notesStatus = new TextBlock
        {
            Text = Loc.T($"Saved locally · {(notesBox.Text?.Length ?? 0)} chars", $"Tự động lưu cục bộ · {(notesBox.Text?.Length ?? 0)} ký tự"),
            FontSize = 11.5,
            Foreground = OriginTheme.TextMuted,
        };
        notesBox.TextChanged += (_, _) =>
        {
            string txt = notesBox.Text ?? "";
            PlayerNotesVault.Save(_player.Id, txt);
            notesStatus.Text = Loc.T($"Saved locally · {txt.Length} chars", $"Tự động lưu cục bộ · {txt.Length} ký tự");
        };

        var notesTagBar = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        foreach (var (tagEn, tagVi) in new[]
        {
            ("[Wonderkid]", "[Thần đồng]"),
            ("[Key Starter]", "[Trụ cột XI]"),
            ("[Bargain]", "[Giá hời]"),
            ("[Contract Priority]", "[Ưu tiên gia hạn]"),
            ("[Sell / Loan]", "[Bán / Cho mượn]"),
        })
        {
            string chosen = vi ? tagVi : tagEn;
            var tBtn = new Button { Content = chosen, Classes = { "chip" }, Height = 26 };
            tBtn.Click += (_, _) =>
            {
                string cur = notesBox.Text?.TrimEnd() ?? "";
                notesBox.Text = string.IsNullOrEmpty(cur) ? chosen + " " : $"{cur}\n{chosen} ";
            };
            notesTagBar.Children.Add(tBtn);
        }

        var caBox = new NumericUpDown { Minimum = 1, Maximum = 200, Value = _player.Ca, FormatString = "0", Width = 64, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(6, 2) };
        var paBox = new NumericUpDown { Minimum = 1, Maximum = 200, Value = _player.Pa, FormatString = "0", Width = 64, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(6, 2) };
        caBox.ValueChanged += (_, _) =>
        {
            short ca = (short)(caBox.Value ?? _player.Ca);
            short pa = (short)(paBox.Value ?? _player.Pa);
            if (_state.LiveSession is not null) _state.LiveSession.WritePlayerAbilities(_player, _state.Ledger, ca, pa);
            else _player.Ca = ca;
        };
        paBox.ValueChanged += (_, _) =>
        {
            short ca = (short)(caBox.Value ?? _player.Ca);
            short pa = (short)(paBox.Value ?? _player.Pa);
            if (_state.LiveSession is not null) _state.LiveSession.WritePlayerAbilities(_player, _state.Ledger, ca, pa);
            else _player.Pa = pa;
        };

        // Positions (14) tab with live 2D PositionMapControl
        var posMap = new PositionMapControl(376, 458);
        posMap.SetPlayer(_player);
        var posWrap = new WrapPanel { ItemSpacing = 10, LineSpacing = 8 };
        var naturalSummaryWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var posNuds = new List<(PositionSlot Slot, NumericUpDown Nud, Border Pill)>();

        void RefreshNaturalSummary()
        {
            naturalSummaryWrap.Children.Clear();
            var nat = Enum.GetValues<PositionSlot>().Where(sl => _player.GetPos(sl) >= 18).ToArray();
            if (nat.Length == 0)
            {
                naturalSummaryWrap.Children.Add(OriginTheme.Pill(Loc.T("None >= 18", "Chưa có vị trí >= 18"), OriginTheme.TextMuted, 11));
                return;
            }
            foreach (var sl in nat)
                naturalSummaryWrap.Children.Add(OriginTheme.Pill($"{EnumCatalog.ShortPosCode(sl)} · {_player.GetPos(sl)}", OriginTheme.AccentEmerald, 11));
        }

        foreach (PositionSlot slot in Enum.GetValues<PositionSlot>())
        {
            int cur = _player.GetPos(slot);
            var famPill = OriginTheme.Pill(EnumCatalog.ShortPosCode(slot), OriginTheme.ScoreBrush(cur * 5.0), 11.5);
            var posNud = new NumericUpDown { Minimum = 1, Maximum = 20, Value = cur, FormatString = "0", Width = 54, Height = 28, MinHeight = 28, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 2) };
            PositionSlot capturedSlot = slot;
            void RefreshPosPill(byte v)
            {
                var br = OriginTheme.ScoreBrush(v * 5.0);
                var col = ((SolidColorBrush)br).Color;
                famPill.Background = new SolidColorBrush(col, 0.14);
                famPill.BorderBrush = new SolidColorBrush(col, 0.55);
                if (famPill.Child is TextBlock tb) tb.Foreground = br;
            }
            posNud.ValueChanged += (_, _) =>
            {
                if (posNud.Value is decimal d)
                {
                    byte v = (byte)Math.Clamp((int)d, 1, 20);
                    _player.Positions[(int)capturedSlot] = v;
                    RefreshPosPill(v);
                    posMap.SetPlayer(_player);
                    RefreshNaturalSummary();
                }
            };
            posNuds.Add((capturedSlot, posNud, famPill));
            posWrap.Children.Add(new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 6),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { famPill, posNud } },
            });
        }
        RefreshNaturalSummary();

        void ApplyPosPreset(IEnumerable<PositionSlot> slots, string toastEn, string toastVi)
        {
            foreach (var sl in slots)
            {
                _player.Positions[(int)sl] = 20;
                var match = posNuds.FirstOrDefault(x => x.Slot == sl);
                if (match.Nud is not null) match.Nud.Value = 20;
            }
            posMap.SetPlayer(_player);
            RefreshNaturalSummary();
            _state.NotifyToast(Loc.T(toastEn, toastVi));
        }

        var allNaturalBtn = new Button { Content = Loc.T("All Positions Natural (20)", "Đặt tất cả 14 vị trí = 20"), Height = 28, Classes = { "accent" } };
        allNaturalBtn.Click += (_, _) => ApplyPosPreset(Enum.GetValues<PositionSlot>(), "All 14 positions set to Natural (20).", "Đã đặt cả 14 vị trí lên mức Tự nhiên (20).");

        var presetFront3Btn = new Button { Content = Loc.T("Front 3 (AML/ST/AMR)", "Bộ ba công (AML/ST/AMR)"), Classes = { "chip" }, Height = 26 };
        presetFront3Btn.Click += (_, _) => ApplyPosPreset([PositionSlot.AttackingMidLeft, PositionSlot.Striker, PositionSlot.AttackingMidRight], "Front 3 set to 20.", "Đã đặt AML/ST/AMR = 20.");

        var presetMidBtn = new Button { Content = Loc.T("Midfield Trio (DM/MC/AMC)", "Tuyến giữa (DM/MC/AMC)"), Classes = { "chip" }, Height = 26 };
        presetMidBtn.Click += (_, _) => ApplyPosPreset([PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderCentral, PositionSlot.AttackingMidCentral], "Midfield trio set to 20.", "Đã đặt DM/MC/AMC = 20.");

        var presetBackBtn = new Button { Content = Loc.T("Back 4 (DL/DC/DR)", "Hàng thủ (DL/DC/DR)"), Classes = { "chip" }, Height = 26 };
        presetBackBtn.Click += (_, _) => ApplyPosPreset([PositionSlot.DefenderLeft, PositionSlot.DefenderCentral, PositionSlot.DefenderRight], "Back line set to 20.", "Đã đặt DL/DC/DR = 20.");

        var presetWbBtn = new Button { Content = Loc.T("Wingbacks (WBL/WBR)", "Hậu vệ biên (WBL/WBR)"), Classes = { "chip" }, Height = 26 };
        presetWbBtn.Click += (_, _) => ApplyPosPreset([PositionSlot.WingBackLeft, PositionSlot.WingBackRight], "Wingbacks set to 20.", "Đã đặt WBL/WBR = 20.");

        var posSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14, Margin = new Thickness(0, 8, 0, 0) };
        posSplit.Children.Add(OriginTheme.Card(Loc.T("2D Position Familiarity Pitch", "Bản đồ 14 vị trí trên sân"), posMap));
        var posRightCard = OriginTheme.Card(Loc.T("Edit Positional Familiarity (1-20)", "Chỉnh độ quen 14 vị trí (1-20)"), new StackPanel
        {
            Spacing = 10,
            Children =
            {
                allNaturalBtn,
                posWrap,
                OriginTheme.SectionDivider(),
                new TextBlock { Text = Loc.T("QUICK POSITIONAL PRESETS", "MẪU VỊ TRÍ NHANH"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentCyan },
                new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { presetFront3Btn, presetMidBtn, presetBackBtn, presetWbBtn } },
                OriginTheme.SectionDivider(),
                new TextBlock { Text = Loc.T("NATURAL POSITIONS (18–20)", "VỊ TRÍ SỞ TRƯỜNG (18–20)"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentEmerald },
                naturalSummaryWrap,
            },
        });
        Grid.SetColumn(posRightCard, 1);
        posSplit.Children.Add(posRightCard);

        // Bio, Contract & 8 Hidden Personality tab
        var archBadgeHost = new ContentControl();
        void RefreshArchetype()
        {
            var arch = PersonalityClassifier.Classify(_player);
            archBadgeHost.Content = OriginTheme.Pill(vi ? arch.NameVi : arch.NameEn, new SolidColorBrush(Color.Parse(arch.TierColorHex)), 12.5);
        }
        RefreshArchetype();

        static string PersonalityLabel(PersonalityTrait pt, bool isVi) => pt switch
        {
            PersonalityTrait.Adaptability => isVi ? "Thích nghi" : "Adaptability",
            PersonalityTrait.Ambition => isVi ? "Tham vọng" : "Ambition",
            PersonalityTrait.Loyalty => isVi ? "Trung thành" : "Loyalty",
            PersonalityTrait.Pressure => isVi ? "Bản lĩnh áp lực" : "Pressure",
            PersonalityTrait.Professionalism => isVi ? "Chuyên nghiệp" : "Professionalism",
            PersonalityTrait.Sportsmanship => isVi ? "Tinh thần thể thao" : "Sportsmanship",
            PersonalityTrait.Temperament => isVi ? "Điềm tĩnh" : "Temperament",
            PersonalityTrait.Controversy => isVi ? "Gây tranh cãi" : "Controversy",
            _ => pt.ToString(),
        };

        var persPanel = new StackPanel { Spacing = 8 };
        persPanel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = Loc.T("Personality Archetype:", "Tính cách tổng thể:"), VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextSecondary }, archBadgeHost } });
        foreach (PersonalityTrait pt in Enum.GetValues<PersonalityTrait>())
        {
            int initPt = _player.Personality[(int)pt];
            IBrush BarColorFor(int v, PersonalityTrait trait) => trait == PersonalityTrait.Controversy
                ? (v <= 6 ? OriginTheme.AccentEmerald : v <= 12 ? OriginTheme.AccentAmber : OriginTheme.AccentRed)
                : OriginTheme.AttrBrush(v);

            var ptBarHost = new ContentControl { Content = new MetricBar(initPt, 20, BarColorFor(initPt, pt)) { Height = 7 }, VerticalAlignment = VerticalAlignment.Center };
            var ptNud = new NumericUpDown { Minimum = 1, Maximum = 20, Value = initPt, FormatString = "0", Width = 56, Height = 26, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, Padding = new Thickness(4, 2) };
            PersonalityTrait capturedPt = pt;
            ptNud.ValueChanged += (_, _) =>
            {
                if (ptNud.Value is decimal d)
                {
                    int val = Math.Clamp((int)d, 1, 20);
                    _player.Personality[(int)capturedPt] = (byte)val;
                    ptBarHost.Content = new MetricBar(val, 20, BarColorFor(val, capturedPt)) { Height = 7 };
                    RefreshArchetype();
                }
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*,58"), ColumnSpacing = 8 };
            row.Children.Add(new TextBlock { Text = PersonalityLabel(pt, vi), FontSize = 12.5, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(ptBarHost, 1);
            row.Children.Add(ptBarHost);
            Grid.SetColumn(ptNud, 2);
            row.Children.Add(ptNud);
            persPanel.Children.Add(row);
        }

        var condNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.Condition, FormatString = "0", Width = 95, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        condNud.ValueChanged += (_, _) => { if (condNud.Value is decimal d) _player.Condition = (short)d; };
        var sharpNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.MatchSharpness, FormatString = "0", Width = 95, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        sharpNud.ValueChanged += (_, _) => { if (sharpNud.Value is decimal d) _player.MatchSharpness = (short)d; };
        var moraleNud = new NumericUpDown { Minimum = 1, Maximum = 20, Value = _player.Morale, FormatString = "0", Width = 60, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center };
        moraleNud.ValueChanged += (_, _) => { if (moraleNud.Value is decimal d) _player.Morale = (byte)d; };
        var wageNud = new NumericUpDown { Minimum = 0, Maximum = 2_000_000, Increment = 5000, Value = _player.WageWeeklyEur, FormatString = "0", Width = 120, ShowButtonSpinner = false };
        wageNud.ValueChanged += (_, _) => { if (wageNud.Value is decimal d) _player.WageWeeklyEur = (int)d; };
        var priceNud = new NumericUpDown { Minimum = 0, Maximum = 350_000_000, Increment = 1_000_000, Value = _player.AskingPriceEur, FormatString = "0", Width = 135, ShowButtonSpinner = false };
        priceNud.ValueChanged += (_, _) => { if (priceNud.Value is decimal d) _player.AskingPriceEur = (int)d; };

        var bioQuickFitBtn = new Button { Content = Loc.T("100% Condition & Sharpness", "100% Thể lực & Cảm giác"), Classes = { "chip" }, Height = 26 };
        bioQuickFitBtn.Click += (_, _) =>
        {
            MassEditEngine.ApplyBatch([_player], MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger);
            _state.NotifyToast(Loc.T("Condition & Match Sharpness maximized.", "Đã đưa thể lực & cảm giác bóng lên 100%."));
            BuildUi();
        };
        var bioMaxMoraleBtn = new Button { Content = Loc.T("Max Morale (20)", "Tinh thần tối đa (20)"), Classes = { "chip" }, Height = 26 };
        bioMaxMoraleBtn.Click += (_, _) =>
        {
            _player.Morale = 20;
            _state.NotifyToast(Loc.T("Morale set to 20/20.", "Đã đặt tinh thần tối đa 20/20."));
            BuildUi();
        };
        var bioHalvePriceBtn = new Button { Content = Loc.T("Halve Asking Price (-50%)", "Giảm 50% giá chuyển nhượng"), Classes = { "chip" }, Height = 26 };
        bioHalvePriceBtn.Click += (_, _) =>
        {
            _player.AskingPriceEur = Math.Max(0, _player.AskingPriceEur / 2);
            _state.NotifyToast(Loc.T("Asking price halved.", "Đã giảm 50% giá bán cầu thủ."));
            BuildUi();
        };

        var bioLeftStack = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = Loc.T("FITNESS & MORALE STATUS", "TRẠNG THÁI THỂ LỰC & TINH THẦN"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentCyan },
                MetricBar.Row(Loc.T("Condition", "Thể lực thi đấu"), _player.Condition / 100.0, $"{_player.Condition / 100.0:0.0}%", 100, OriginTheme.ScoreBrush(_player.Condition / 100.0), 145),
                MetricBar.Row(Loc.T("Match Sharpness", "Cảm giác bóng"), _player.MatchSharpness / 100.0, $"{_player.MatchSharpness / 100.0:0.0}%", 100, OriginTheme.ScoreBrush(_player.MatchSharpness / 100.0), 145),
                MetricBar.Row(Loc.T("Morale", "Tinh thần"), _player.Morale, $"{_player.Morale}/20", 20, OriginTheme.AttrBrush(_player.Morale), 145),
                OriginTheme.SectionDivider(),
                new TextBlock { Text = Loc.T("DIRECT VALUES & CONTRACT", "CHỈNH CHỈ SỐ & HỢP ĐỒNG"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.AccentEmerald },
                new WrapPanel
                {
                    ItemSpacing = 12, LineSpacing = 8,
                    Children =
                    {
                        LabeledBox(Loc.T("Condition (0-10000)", "Thể lực"), condNud),
                        LabeledBox(Loc.T("Match Sharpness", "Cảm giác bóng"), sharpNud),
                        LabeledBox(Loc.T("Morale (1-20)", "Tinh thần"), moraleNud),
                        LabeledBox(Loc.T("Wage €/wk", "Lương tuần (€)"), wageNud),
                        LabeledBox(Loc.T("Value / Asking €", "Giá (€)"), priceNud),
                    },
                },
                OriginTheme.SectionDivider(),
                new TextBlock { Text = Loc.T("QUICK PRESETS", "TÁC VỤ NHANH"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.7, Foreground = OriginTheme.TextMuted },
                new WrapPanel { ItemSpacing = 8, LineSpacing = 6, Children = { bioQuickFitBtn, bioMaxMoraleBtn, bioHalvePriceBtn } },
            },
        };

        var bioGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, Margin = new Thickness(0, 8, 0, 0) };
        bioGrid.Children.Add(OriginTheme.Card(Loc.T("Fitness & Contract", "Thể trạng & Hợp đồng"), bioLeftStack));
        var applyModelCitizenBtn = new Button { Content = Loc.T("Apply Model Citizen", "Đặt tính cách Công dân gương mẫu"), Height = 28, Classes = { "accent" } };
        applyModelCitizenBtn.Click += (_, _) =>
        {
            _player.SetAttr(Attr.Determination, 18);
            _player.Personality[(int)PersonalityTrait.Professionalism] = 19;
            _player.Personality[(int)PersonalityTrait.Ambition] = 17;
            _player.Personality[(int)PersonalityTrait.Loyalty] = 17;
            _player.Personality[(int)PersonalityTrait.Pressure] = 18;
            _player.Personality[(int)PersonalityTrait.Sportsmanship] = 18;
            _player.Personality[(int)PersonalityTrait.Temperament] = 18;
            _player.Personality[(int)PersonalityTrait.Controversy] = 2;
            _state.NotifyToast(Loc.T("Applied Model Citizen personality preset.", "Đã áp dụng tính cách Công dân gương mẫu."));
            BuildUi();
        };
        persPanel.Children.Add(applyModelCitizenBtn);

        var persCard = OriginTheme.Card(Loc.T("Hidden Personality (8)", "Tính cách ẩn (8 chỉ số)"), persPanel);
        Grid.SetColumn(persCard, 1);
        bioGrid.Children.Add(persCard);

        double techAvg = (isGk
            ? EnumCatalog.GoalkeeperAttrs
            : EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Technical)).Average(a => _player.GetAttr(a));
        double mentAvg = EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Mental).Average(a => _player.GetAttr(a));
        double physAvg = EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Physical).Average(a => _player.GetAttr(a));
        var playerArch = PersonalityClassifier.Classify(_player);

        var kpiGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        kpiGrid.Children.Add(OriginTheme.KpiTile(isGk ? Loc.T("Goalkeeping Avg", "TB Thủ môn") : Loc.T("Technical Avg", "TB Kỹ thuật"), $"{techAvg:0.0}", OriginTheme.ScoreBrush(techAvg * 5.0)));
        var kpi2 = OriginTheme.KpiTile(Loc.T("Mental Avg", "TB Tinh thần"), $"{mentAvg:0.0}", OriginTheme.ScoreBrush(mentAvg * 5.0));
        Grid.SetColumn(kpi2, 1); kpiGrid.Children.Add(kpi2);
        var kpi3 = OriginTheme.KpiTile(Loc.T("Physical Avg", "TB Thể chất"), $"{physAvg:0.0}", OriginTheme.ScoreBrush(physAvg * 5.0));
        Grid.SetColumn(kpi3, 2); kpiGrid.Children.Add(kpi3);
        var kpi4 = OriginTheme.KpiTile(Loc.T("Personality", "Tính cách"), vi ? playerArch.NameVi : playerArch.NameEn, new SolidColorBrush(Color.Parse(playerArch.TierColorHex)));
        Grid.SetColumn(kpi4, 3); kpiGrid.Children.Add(kpi4);

        var profileRadar = new HexRadarChart
        {
            Axes = [Loc.T("Pace", "Tốc độ"), Loc.T("Shooting", "Dứt điểm"), Loc.T("Passing", "Chuyền"), Loc.T("Dribbling", "Rê bóng"), Loc.T("Mental", "Tinh thần"), Loc.T("Physical", "Thể chất")],
            PrimaryValues =
            [
                (_player.GetAttr(Attr.Pace) + _player.GetAttr(Attr.Acceleration)) / 2.0,
                (_player.GetAttr(Attr.Finishing) + _player.GetAttr(Attr.LongShots)) / 2.0,
                (_player.GetAttr(Attr.Passing) + _player.GetAttr(Attr.Vision)) / 2.0,
                (_player.GetAttr(Attr.Dribbling) + _player.GetAttr(Attr.FirstTouch)) / 2.0,
                mentAvg,
                physAvg,
            ],
            MaxScale = 20.0,
            PrimaryColor = Color.Parse("#38BDF8"),
            MinHeight = 195,
        };

        var topOverviewSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("1.4*,*"), ColumnSpacing = 12 };
        topOverviewSplit.Children.Add(OriginTheme.Card(Loc.T("Top 5 FM27 Role Suitability", "Top 5 Vai trò FM27 hợp nhất"), topRolesList));
        var radarCard = OriginTheme.Card(Loc.T("Player DNA (1-20)", "Biểu đồ DNA Cầu thủ"), profileRadar);
        Grid.SetColumn(radarCard, 1);
        topOverviewSplit.Children.Add(radarCard);

        var traitsTabBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new WrapPanel { ItemSpacing = 10, LineSpacing = 8, Children = { traitsSearch, ownedOnlyCheck, traitCountBadge, clearTraitsBtn } },
                traitsWrap,
            },
        };

        var quickBoostAllBtn = new Button { Content = Loc.T("+2 All Attributes", "+2 Toàn bộ chỉ số"), Classes = { "chip" }, Height = 26 };
        quickBoostAllBtn.Click += (_, _) =>
        {
            MassEditEngine.ApplyBatch([_player], MassEditActionKind.BoostAllAttributes, 2, _state.LiveSession?.Abi, _state.Ledger);
            _state.NotifyToast(Loc.T("Boosted all attributes by +2.", "Đã tăng +2 toàn bộ chỉ số."));
            BuildUi();
        };
        var quickMentalBtn = new Button { Content = Loc.T("Peak Mentals (18+)", "Tinh thần 18+"), Classes = { "chip" }, Height = 26 };
        quickMentalBtn.Click += (_, _) =>
        {
            foreach (Attr a in EnumCatalog.StandardPlayerAttrs.Where(x => EnumCatalog.CategoryOf(x) == AttrCategory.Mental))
            {
                byte v = (byte)Math.Max(18, _player.GetAttr(a));
                if (_state.LiveSession is not null) _state.LiveSession.WritePlayerField(_player, _state.Ledger, a, v);
                else _player.SetAttr(a, v);
            }
            _state.NotifyToast(Loc.T("Mental attributes boosted to 18+.", "Đã nâng các chỉ số Tinh thần lên 18+."));
            BuildUi();
        };
        var quickPhysicalBtn = new Button { Content = Loc.T("Peak Physicals (18+)", "Thể chất 18+"), Classes = { "chip" }, Height = 26 };
        quickPhysicalBtn.Click += (_, _) =>
        {
            foreach (Attr a in EnumCatalog.StandardPlayerAttrs.Where(x => EnumCatalog.CategoryOf(x) == AttrCategory.Physical))
            {
                byte v = (byte)Math.Max(18, _player.GetAttr(a));
                if (_state.LiveSession is not null) _state.LiveSession.WritePlayerField(_player, _state.Ledger, a, v);
                else _player.SetAttr(a, v);
            }
            _state.NotifyToast(Loc.T("Physical attributes boosted to 18+.", "Đã nâng các chỉ số Thể chất lên 18+."));
            BuildUi();
        };
        var attrPresetBar = new WrapPanel
        {
            ItemSpacing = 8,
            LineSpacing = 6,
            Children =
            {
                new TextBlock { Text = Loc.T("Quick Presets:", "Tăng nhanh:"), FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                quickBoostAllBtn, quickMentalBtn, quickPhysicalBtn,
            },
        };

        var attrToolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            Children = { attrLegendBar },
        };
        Grid.SetColumn(attrPresetBar, 1);
        attrToolbar.Children.Add(attrPresetBar);

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = Loc.T("Attributes & Abilities", "Chỉ số & CA/PA"), Content = new StackPanel { Spacing = 10, Margin = new Thickness(0, 8, 0, 0), Children = { kpiGrid, topOverviewSplit, attrToolbar, attrGrid } } });
        tabs.Items.Add(new TabItem { Header = Loc.T("Positions (14)", "Vị trí (14)"), Content = posSplit });
        tabs.Items.Add(new TabItem { Header = Loc.T("Bio & Personality", "Hợp đồng & Tính cách"), Content = bioGrid });
        tabs.Items.Add(new TabItem { Header = Loc.T("Player Traits (48)", "Tuyệt kỹ / Traits (48)"), Content = new ScrollViewer { Margin = new Thickness(0, 8, 0, 0), Content = OriginTheme.Card(Loc.T("Toggle Player Traits", "Bật/tắt Traits sở hữu"), traitsTabBody) } });
        tabs.Items.Add(new TabItem
        {
            Header = Loc.T("Scouting Notes", "Ghi chú"),
            Content = new StackPanel
            {
                Margin = new Thickness(0, 8, 0, 0),
                Children =
                {
                    OriginTheme.Card(Loc.T("Scouting Dossier & Verdict Tags", "Ghi chú tuyển trạch & Thẻ đánh giá nhanh"), new StackPanel
                    {
                        Spacing = 10,
                        Children = { notesTagBar, notesBox, notesStatus },
                    }),
                },
            },
        });
        tabs.SelectedIndex = 0;

        string clubShort = _player.ClubName.Length >= 3 ? _player.ClubName[..3].ToUpperInvariant() : _player.ClubName.ToUpperInvariant();
        IBrush playerAccent = OriginTheme.ScoreBrush(_player.Ca / 2.0);
        var heroGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 14 };
        heroGrid.Children.Add(new PlayerPortraitControl(_player, playerAccent, 68, showPositionBadge: true));

        var heroMiddle = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = _player.DisplayName, FontSize = 19, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                        OriginTheme.Pill(_player.PrimaryPositionCode(), OriginTheme.AccentCyan, 11.5),
                    },
                },
                new WrapPanel
                {
                    ItemSpacing = 8,
                    LineSpacing = 4,
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 5,
                            VerticalAlignment = VerticalAlignment.Center,
                            Children =
                            {
                                new ClubCrestControl(_player.ClubId, _player.ClubName, clubShort, 18),
                                new TextBlock { Text = _player.ClubName, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center },
                            },
                        },
                        OriginTheme.Pill($"{_player.AgeAt(_state.World.GameDate)} {(vi ? "tuổi" : "y")} · {_player.NationalityName}", OriginTheme.TextSecondary, 11),
                        OriginTheme.Pill($"€{_player.AskingPriceEur / 1_000_000.0:0.0}M · €{_player.WageWeeklyEur:N0}/w", OriginTheme.AccentAmber, 11),
                    },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "CA:", FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextMuted },
                        caBox,
                        new TextBlock { Text = "PA:", FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextMuted, Margin = new Thickness(4, 0, 0, 0) },
                        paBox,
                        _statusLabel,
                    },
                },
            },
        };
        Grid.SetColumn(heroMiddle, 1);
        heroGrid.Children.Add(heroMiddle);

        var heroActions = new WrapPanel
        {
            MaxWidth = 365,
            ItemSpacing = 6,
            LineSpacing = 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { healBtn, maxPotBtn, freezeBtn, compareVsBtn, addShortlistBtn },
        };
        Grid.SetColumn(heroActions, 2);
        heroGrid.Children.Add(heroActions);

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = OriginTheme.PageMargin,
                Spacing = OriginTheme.SectionSpacing,
                Children =
                {
                    OriginTheme.HeroCard(Loc.T("Player Profile & Attribute Editor", "Hồ sơ cầu thủ & Chỉnh sửa trực tiếp"), heroGrid, playerAccent),
                    tabs,
                },
            },
        };
    }

    async Task CompareWithRivalAsync()
    {
        var topRole = RoleEvaluator.TopRoles(_player, 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = topRole.ValidSlots.Count > 0 ? topRole.ValidSlots[0] : PositionSlot.Striker;
        var rivals = _state.World.Players
            .Where(p => p.Id != _player.Id && p.GetPos(primarySlot) >= 13)
            .OrderByDescending(p => p.Ca)
            .Take(25)
            .ToArray();
        if (rivals.Length == 0) return;

        var list = new ListBox { ItemsSource = rivals, MaxHeight = 320, SelectedIndex = 0 };
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
            p is null ? new TextBlock() : new TextBlock { Text = $"{p.DisplayName} · {p.ClubName} · {p.PrimaryPositionCode()} (CA {p.Ca}/PA {p.Pa})" });

        PlayerEntity? chosen = null;
        var okBtn = new Button { Content = Loc.T("Compare", "So sánh"), Classes = { "accent" }, Height = 30, HorizontalAlignment = HorizontalAlignment.Right };
        var picker = new Window
        {
            Title = Loc.T($"Compare {_player.DisplayName} vs…", $"So sánh {_player.DisplayName} với…"),
            Width = 520,
            SizeToContent = SizeToContent.Height,
            Background = OriginTheme.CardBg,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel { Margin = new Thickness(14), Spacing = 10, Children = { list, okBtn } },
        };
        okBtn.Click += (_, _) => { chosen = list.SelectedItem as PlayerEntity; picker.Close(); };
        list.DoubleTapped += (_, _) => { chosen = list.SelectedItem as PlayerEntity; picker.Close(); };

        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            await picker.ShowDialog(owner);
            if (chosen is null) return;
            var slot = FormationCatalog.FindOrDefault(_state.SelectedFormationName).Slots.FirstOrDefault(s => s.Position == primarySlot)
                       ?? new FormationSlot(0, EnumCatalog.ShortPosCode(primarySlot), primarySlot, PitchLine.Attack, topRole, 0.5, 0.2);
            var report = TacticsEngine.BuildCandidateComparison(slot, topRole, _state.SelectedPreset, _player, chosen, Loc.IsVi);
            var dlg = new CandidateReviewDialog(report, _state.World.GameDate);
            await dlg.ShowDialog(owner);
        }
    }

    static Control LabeledBox(string lbl, Control c) => new StackPanel
    {
        Spacing = 3,
        Children = { new TextBlock { Text = lbl, FontSize = 11.5, Foreground = OriginTheme.TextMuted }, c },
    };
}
