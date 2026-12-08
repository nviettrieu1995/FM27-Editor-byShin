using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Analytics.Traits;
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
    long ValueSort,
    int WageSort,
    string ValueText,
    string WageText);

/// <summary>Player browser with smart query parser, multi-filter toolbar, CSV export, and Mass Edit actions.</summary>
public sealed class PlayersBrowserView : UserControl
{
    readonly WorkspaceState _state;
    readonly Action<PlayerEntity> _openPlayer;
    readonly Action<PlayerEntity>? _onTestInXi;

    readonly TextBox _queryBox = new() { MinWidth = 230, Height = 30 };
    readonly ComboBox _clubFilter = new() { MinWidth = 135, Height = 30 };
    readonly ComboBox _posFilter = new() { MinWidth = 115, Height = 30 };
    readonly ComboBox _massActionBox = new() { MinWidth = 205, Height = 30 };
    readonly Border _countPill = OriginTheme.Pill("0", OriginTheme.AccentCyan, 11.5);
    readonly PlayerSpotlightCard _spotlight = new();
    readonly TextBlock _emptyGridHint = new()
    {
        Text = Loc.T("No players match your query or filter.", "Không tìm thấy cầu thủ nào phù hợp với bộ lọc."),
        FontSize = OriginTheme.TypeBody,
        Foreground = OriginTheme.TextMuted,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(16),
        IsVisible = false,
    };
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
    IDisposable? _locSub;

    public PlayersBrowserView(WorkspaceState state, Action<PlayerEntity> openPlayer, Action<PlayerEntity>? onTestInXi = null)
    {
        _state = state;
        _openPlayer = openPlayer;
        _onTestInXi = onTestInXi;
        BuildUi();
        RefreshFiltersAndGrid();
        _state.WorldReloaded += RefreshFiltersAndGrid;
        _state.LedgerMutated += ApplyFilter;
    }

    public void Detach()
    {
        _state.WorldReloaded -= RefreshFiltersAndGrid;
        _state.LedgerMutated -= ApplyFilter;
        _locSub?.Dispose();
        _locSub = null;
    }

    void BuildUi()
    {
        _locSub?.Dispose();
        _locSub = Loc.Bind(() =>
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

        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Player", "Cầu thủ"), Binding = new Binding(nameof(PlayerRowVm.Name)), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 148 });
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Pos", "Vị trí"), Binding = new Binding(nameof(PlayerRowVm.Pos)), Width = new DataGridLength(84) });
        _grid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Age", "Tuổi"), nameof(PlayerRowVm.Age), 68));
        _grid.Columns.Add(new DataGridTextColumn { Header = Loc.T("Club", "CLB"), Binding = new Binding(nameof(PlayerRowVm.Club)), Width = new DataGridLength(108) });
        _grid.Columns.Add(OriginTheme.NumericColumn("CA", nameof(PlayerRowVm.Ca), 64));
        _grid.Columns.Add(OriginTheme.NumericColumn("PA", nameof(PlayerRowVm.Pa), 64));
        _grid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Value", "Giá"), nameof(PlayerRowVm.ValueText), 92, nameof(PlayerRowVm.ValueSort)));
        _grid.Columns.Add(OriginTheme.NumericColumn(Loc.T("Wage/w", "Lương/w"), nameof(PlayerRowVm.WageText), 106, nameof(PlayerRowVm.WageSort)));

        _grid.SelectionChanged += (_, _) =>
        {
            if (_grid.SelectedItem is PlayerRowVm vm) UpdateSpotlight(vm.Player);
        };
        _grid.DoubleTapped += (_, _) =>
        {
            if (_grid.SelectedItem is PlayerRowVm vm) _openPlayer(vm.Player);
        };

        OriginTheme.BindDebouncedTextChanged(_queryBox, ApplyFilter);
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

        var applyMassBtn = new Button { Content = Loc.T("Apply to Selected", "Áp dụng"), Height = 30, Classes = { "accent" } };
        applyMassBtn.Click += (_, _) =>
        {
            if (_state.IsDisconnectedLiveWorld)
            {
                string reloadKey = OperatingSystem.IsMacOS() ? "⌘R" : "F5";
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T(
                    $"{gameName} disconnected — press {reloadKey} to reconnect before editing players.",
                    $"Mất kết nối {gameName} — hãy bấm {reloadKey} để kết nối lại trước khi sửa cầu thủ."), isWarning: true);
                return;
            }
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before editing.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chỉnh sửa."), isWarning: true);
                return;
            }
            if (_massActionBox.SelectedItem is not MassEditActionKind action) return;
            var targets = _grid.SelectedItems.OfType<PlayerRowVm>().Select(x => x.Player).ToArray();
            if (targets.Length == 0)
            {
                if (_filtered.Count is > 0 and <= 50)
                {
                    targets = _filtered.ToArray();
                }
                else
                {
                    _state.NotifyToast(
                        Loc.T(
                            "Select player rows in the table first (or narrow your filter to ≤ 50 players) before running Mass Edit.",
                            "Hãy chọn cầu thủ trong bảng trước (hoặc thu hẹp bộ lọc xuống ≤ 50 cầu thủ) rồi mới Sửa hàng loạt."),
                        isWarning: true);
                    return;
                }
            }
            int param = action == MassEditActionKind.SetPotentialAbility ? 195 : 2;
            int count = MassEditEngine.ApplyBatch(targets, action, param, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            ApplyFilter();
            _state.NotifyToast(
                count > 0
                    ? Loc.T($"Applied mass edit to {count} player(s).", $"Đã áp dụng lên {count} cầu thủ.")
                    : Loc.T("No valid RAM-backed players modified.", "Không có cầu thủ nào có địa chỉ RAM hợp lệ để sửa."),
                isWarning: count == 0);
        };

        var exportCsvBtn = new Button { Content = "CSV", Height = 30 };
        exportCsvBtn.Click += async (_, _) => await ExportCsvAsync();

        var comparePairBtn = new Button { Content = Loc.T("Compare 2 Selected", "So sánh 2 cầu thủ"), Height = 30 };
        comparePairBtn.Click += async (_, _) =>
        {
            try { await CompareSelectedPairAsync(); }
            catch (Exception ex) { _state.NotifyToast(Loc.T($"Compare error: {ex.Message}", $"Lỗi so sánh: {ex.Message}"), isWarning: true); }
        };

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

        var gridContainer = new Grid { Children = { _grid, _emptyGridHint } };
        var masterDetail = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,336"),
            ColumnSpacing = OriginTheme.GridGutter,
            Children =
            {
                OriginTheme.Card(Loc.T("Players (select to inspect · double-click to edit)", "Danh sách cầu thủ (chọn xem nhanh · nhấp đúp mở hồ sơ)"), gridContainer),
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
            var topNames = _state.TopClubsForPicker().Select(c => c.Name);
            if (_state.TargetClub is { } tc && !string.IsNullOrWhiteSpace(tc.Name))
                topNames = topNames.Prepend(tc.Name).Distinct(StringComparer.OrdinalIgnoreCase);
            var clubs = new[] { Loc.T("All Clubs", "Mọi CLB") }
                .Concat(topNames)
                .ToArray();
            _clubFilter.ItemsSource = clubs;
            _clubFilter.SelectedIndex = 0;
        }
        finally { _suppress = false; }
        ApplyFilter();
    }

    void ApplyFilter()
    {
        int? prevSelectedPid = (_grid.SelectedItem as PlayerRowVm)?.Player.Id;
        string? club = _clubFilter.SelectedIndex > 0 ? _clubFilter.SelectedItem as string : null;
        PositionSlot? pos = _posFilter.SelectedItem is PositionSlot ps ? ps : null;
        _filtered = QueryParser.Filter(_state.World.Players, _queryBox.Text, _state.World.GameDate, pos, club)
            .OrderByDescending(p => p.Ca)
            .ToArray();

        var rows = _filtered
            .Take(300)
            .Select(p =>
            {
                long estVal = p.AskingPriceEur > 0 ? p.AskingPriceEur : ScoutingAnalytics.EstimateIndicativePriceEur(p, _state.World.GameDate);
                return new PlayerRowVm(
                    p,
                    p.DisplayName,
                    p.PrimaryPositionCode(),
                    p.AgeAt(_state.World.GameDate),
                    p.ClubName,
                    p.NationalityName,
                    p.Ca,
                    p.Pa,
                    estVal,
                    p.WageWeeklyEur,
                    estVal > 0 ? $"€{estVal / 1_000_000.0:0.0}M" : "€0",
                    $"€{p.WageWeeklyEur:N0}");
            })
            .ToArray();
        _grid.ItemsSource = rows;
        _emptyGridHint.IsVisible = rows.Length == 0;
        _grid.IsVisible = rows.Length > 0;
        if (_countPill.Child is TextBlock tb)
        {
            tb.Text = _filtered.Count > 300
                ? Loc.T($"{rows.Length} / {_filtered.Count:N0} players", $"Hiện {rows.Length} / {_filtered.Count:N0} cầu thủ")
                : Loc.T($"{_filtered.Count:N0} players", $"{_filtered.Count:N0} cầu thủ");
        }
        int selIdx = prevSelectedPid is { } targetPid
            ? Array.FindIndex(rows, r => r.Player.Id == targetPid)
            : -1;
        if (rows.Length > 0)
            _grid.SelectedIndex = selIdx >= 0 ? selIdx : 0;
        UpdateSpotlight(selIdx >= 0 ? rows[selIdx].Player : _filtered.FirstOrDefault());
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
            onCompareVs: pl => _ = CompareSpotlightPlayerAsync(pl),
            onTestInXi: _onTestInXi,
            onPinCompare: (pl, slotB) =>
            {
                _state.PinForCompare(pl, slotB);
                _state.NotifyToast(Loc.T($"Pinned {pl.DisplayName} to Compare Tray.", $"Đã ghim {pl.DisplayName} vào khay so sánh A/B."));
            });
    }

    async Task CompareSpotlightPlayerAsync(PlayerEntity target)
    {
        var topRole = RoleEvaluator.TopRoles(target, 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = RoleEvaluator.BestSlotForRole(target, topRole);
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
            string modKey = OperatingSystem.IsMacOS() ? "⌘" : "Ctrl";
            _state.NotifyToast(Loc.T($"Select 2 players ({modKey}+Click) to compare.", $"Giữ {modKey} chọn đúng 2 cầu thủ để so sánh."), isWarning: true);
            return;
        }
        var topRole = RoleEvaluator.TopRoles(targets[0], 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = RoleEvaluator.BestSlotForRole(targets[0], topRole);
        var slot = FormationCatalog.FindOrDefault(_state.SelectedFormationName).Slots.FirstOrDefault(s => s.Position == primarySlot)
                   ?? new FormationSlot(0, EnumCatalog.ShortPosCode(primarySlot), primarySlot, PitchLine.Attack, topRole, 0.5, 0.2);
        var report = TacticsEngine.BuildCandidateComparison(slot, topRole, _state.SelectedPreset, targets[0], targets[1], Loc.IsVi);
        var dlg = new CandidateReviewDialog(report, _state.World.GameDate, _openPlayer);
        if (TopLevel.GetTopLevel(this) is Window owner)
            await dlg.ShowDialog(owner);
    }

    async Task ExportCsvAsync()
    {
        try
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
            if (s.CanSeek) s.SetLength(0);
            await using var w = new StreamWriter(s, System.Text.Encoding.UTF8);
            await w.WriteAsync(csv);
            _state.NotifyToast(Loc.T($"Exported {file.Name}.", $"Đã xuất file {file.Name}."));
        }
        catch (Exception ex)
        {
            _state.NotifyToast(Loc.T($"CSV export failed: {ex.Message}", $"Xuất CSV thất bại: {ex.Message}"), isWarning: true);
        }
    }

    static Control SetRow(Control c, int r) { Grid.SetRow(c, r); return c; }
    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
}

/// <summary>Full player profile & attribute/trait/contract editor.</summary>
public sealed class PlayerProfileEditorView : UserControl
{
    readonly WorkspaceState _state;
    readonly PlayerEntity _player;
    readonly Action<PlayerEntity>? _onTestInXi;
    readonly TextBlock _statusLabel = new() { FontSize = 12, Foreground = OriginTheme.AccentEmerald };
    int _selectedTabIndex;
    PositionSlot? _traitTargetSlot;
    string? _traitTargetRoleKey;
    TacticalPresetKind? _traitTargetPreset;
    TeamMentality? _traitTargetMentality;
    bool _traitContextCustomized;
    bool _neutralTraitsExpanded;
    bool _conflictTraitsExpanded;
    Action? _syncAndRefreshTraits;
    string _traitFitFilter = "all";
    int _traitCategoryIndex;
    string _traitSearchText = "";
    bool _rebuilding;

    public PlayerProfileEditorView(WorkspaceState state, PlayerEntity player, Action<PlayerEntity>? onTestInXi = null)
    {
        _state = state;
        _player = player;
        _onTestInXi = onTestInXi;
        BuildUi();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!_rebuilding)
            _syncAndRefreshTraits?.Invoke();
    }

    public void RefreshFromEntity() => BuildUi();

    void BuildUi()
    {
        var savedOffset = (Content as ScrollViewer)?.Offset ?? default;
        _rebuilding = true;
        try
        {
            if (_statusLabel.Parent is Panel oldStatusParent)
                oldStatusParent.Children.Remove(_statusLabel);
            Content = null;
            BuildUiCore(savedOffset);
        }
        finally
        {
            _rebuilding = false;
        }
    }

    void BuildUiCore(Vector savedOffset)
    {
        bool vi = Loc.IsVi;

        bool GuardDisconnectedLive()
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

        void WarnLiveWriteFailed()
        {
            string gameName = _state.IsTouchMode ? "FM Touch" : "FM27";
            _state.NotifyToast(Loc.T(
                $"This field cannot be written to {gameName} RAM (missing offset or pointer).",
                $"Mục này chưa ghi được vào RAM {gameName} (thiếu offset hoặc con trỏ)."), isWarning: true);
        }

        var healBtn = new Button { Content = Loc.T("Heal + 100% Condition", "Hồi phục 100% thể lực"), Height = 30, Classes = { "accent" } };
        healBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            int count = MassEditEngine.ApplyBatch([_player], MassEditActionKind.HealAndPeakCondition, 0, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            if (count == 0) { WarnLiveWriteFailed(); return; }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            BuildUi();
            _statusLabel.Text = Loc.T("Player condition & sharpness set to 100%.", "Đã hồi 100% thể lực & cảm giác bóng.");
        };

        var maxPotBtn = new Button { Content = Loc.T("Match CA = PA", "Đẩy CA = PA"), Height = 30 };
        maxPotBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            int count = MassEditEngine.ApplyBatch([_player], MassEditActionKind.MatchCaToPa, 0, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            BuildUi();
            _statusLabel.Text = count > 0
                ? Loc.T($"Matched CA = PA ({_player.Ca}).", $"Đã đẩy CA = PA ({_player.Ca}).")
                : Loc.T("CA already matches PA (or CA offset unavailable).", "CA đã bằng PA (hoặc chưa có offset CA).");
            _state.NotifyToast(_statusLabel.Text, isWarning: count == 0);
        };

        var makeWkBtn = new Button { Content = Loc.T("Make Wonderkid…", "Biến thành Wonderkid…"), Height = 30 };
        makeWkBtn.Click += async (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            try
            {
                var dlg = new MakeWonderkidDialog(_state, _player);
                await dlg.ShowDialog(owner);
                if (dlg.AppliedResult is { } res)
                {
                    _state.NotifyTacticsChanged();
                    _state.NotifyLedgerMutated();
                    BuildUi();
                    _statusLabel.Text = Loc.T(
                        $"Applied Wonderkid Tier {res.Tier}{(res.LegendName is not null ? $" ({res.LegendName})" : "")}: PA {res.PaAfter}, CA {res.CaAfter}.",
                        $"Đã nâng cấp Wonderkid Hạng {res.Tier}{(res.LegendName is not null ? $" ({res.LegendName})" : "")}: PA {res.PaAfter}, CA {res.CaAfter}.");
                }
            }
            catch (Exception ex)
            {
                _state.NotifyToast(Loc.T($"Wonderkid dialog error: {ex.Message}", $"Lỗi hộp thoại Wonderkid: {ex.Message}"), isWarning: true);
            }
        };

        var addShortlistBtn = new Button { Content = Loc.T("+ Add to Shortlist", "+ Thêm vào Shortlist"), Height = 30 };
        addShortlistBtn.Click += (_, _) =>
        {
            _state.ShortlistVault.AddPlayer("primary", _player.Id);
            _statusLabel.Text = Loc.T("Added to Primary Shortlist.", "Đã thêm vào Shortlist chính.");
        };

        var compareVsBtn = new Button { Content = Loc.T("Compare vs…", "So sánh với…"), Height = 30 };
        compareVsBtn.Click += async (_, _) =>
        {
            try { await CompareWithRivalAsync(); }
            catch (Exception ex) { _state.NotifyToast(Loc.T($"Compare error: {ex.Message}", $"Lỗi so sánh: {ex.Message}"), isWarning: true); }
        };

        var freezeBtn = new Button { Content = Loc.T("Freeze 100% Fit", "Đóng băng 100%"), Height = 30 };
        freezeBtn.Click += async (_, _) =>
        {
            if (GuardDisconnectedLive() || _state.IsLedgerBusy) return;
            var abi = _state.LiveSession?.Abi;
            bool canCondRam = _state.World.IsLiveProcess && _player.Address >= 0x10000 && abi is not null && abi.PlayerCondition > 0;
            if (!canCondRam && !_state.CanEditSandbox)
            {
                WarnLiveWriteFailed();
                return;
            }

            _state.Ledger.BeginBatch();
            int freezeBatchId = _state.Ledger.ActiveBatchId;
            try
            {
                MassEditEngine.ApplyBatch([_player], MassEditActionKind.HealAndPeakCondition, 0, abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            }
            finally
            {
                _state.Ledger.EndBatch();
            }

            uint baseSubOff = _state.LiveSession?.Build.PlayerSubobjectOffsets?.Values.Where(v => v > 0).DefaultIfEmpty(0x288u).Min() ?? 0x288u;
            uint relId = FreezeRegistry.ResolvePersonIdOffset(abi, baseSubOff);
            var guard = abi is not null
                ? (_player.PersonSubobjectAddress >= 0x10000
                    ? new MemoryTargetGuard(_player.PersonSubobjectAddress, relId, _player.Id)
                    : (_player.Address >= 0x10000 && abi.PlayerId > 0 ? new MemoryTargetGuard(_player.Address, abi.PlayerId, _player.Id) : null))
                : null;
            ulong addr = canCondRam ? _player.Address + abi!.PlayerCondition : (ulong)(0x100000L + _player.Id);
            _state.Freezes.AddOrReplace(new FreezeEntry(_player.Id, _player.DisplayName, addr, TransactionLedger.Int16Bytes(10000), "Condition=100%", "Condition", canCondRam, guard));
            if (_state.World.IsLiveProcess && _player.Address >= 0x10000 && abi is not null)
            {
                if (abi.PlayerSharpness > 0)
                    _state.Freezes.AddOrReplace(new FreezeEntry(_player.Id, _player.DisplayName, _player.Address + abi.PlayerSharpness, TransactionLedger.Int16Bytes(10000), "100% Sharpness", "Sharpness", true, guard));
                if (abi.PlayerJadedness > 0)
                    _state.Freezes.AddOrReplace(new FreezeEntry(_player.Id, _player.DisplayName, _player.Address + abi.PlayerJadedness, TransactionLedger.Int16Bytes(0), "0 Jadedness", "Jadedness", true, guard));
            }
            try
            {
                int committed = _state.LiveSession is not null
                    ? await _state.CommitBatchAndEnforceAsync(freezeBatchId)
                    : (_state.CanEditSandbox ? _state.Ledger.CommitBatch(null, freezeBatchId) : 0);
                if (!this.IsAttachedToVisualTree() || _state.IsDisconnectedLiveWorld || !_state.World.Players.Any(p => ReferenceEquals(p, _player)))
                    return;
                if (committed > 0 || _state.CanEditSandbox)
                {
                    _state.SetAutoFreeze(true);
                    _state.NotifyFreezeChanged();
                    _state.NotifyLedgerMutated();
                    _state.NotifyToast(Loc.T($"{_player.DisplayName} frozen at 100% fitness (Auto-Freeze ON).", $"Đã đóng băng {_player.DisplayName} ở 100% thể lực (Auto-Freeze BẬT)."));
                    BuildUi();
                }
                else
                {
                    _state.NotifyFreezeChanged();
                    _state.NotifyLedgerMutated();
                    _state.NotifyToast(Loc.T($"Could not write freeze to live RAM for {_player.DisplayName}.", $"Không thể ghi đóng băng xuống RAM cho {_player.DisplayName}."), isWarning: true);
                }
            }
            catch (Exception ex)
            {
                _state.NotifyToast(Loc.T($"Freeze error: {ex.Message}", $"Lỗi đóng băng: {ex.Message}"), isWarning: true);
            }
        };

        var topRoles = RoleEvaluator.TopRoles(_player, 5);
        var primaryRoleAttrs = topRoles.Count > 0 ? topRoles[0].Role.Primary.ToHashSet() : new HashSet<Attr>();
        var secondaryRoleAttrs = topRoles.Count > 0 ? topRoles[0].Role.Secondary.ToHashSet() : new HashSet<Attr>();
        bool isGk = _player.GetPos(PositionSlot.Goalkeeper) >= 15;

        var attrSyncCallbacks = new Dictionary<Attr, List<Action<byte>>>();
        bool syncingAttr = false;
        Action? refreshPersonalityUi = null;
        Action? refreshStudioIndicators = null;
        Action? refreshFootIndicators = null;
        var heroFootHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };

        static string FootStrengthLabel(int v, bool isVi) => v switch
        {
            >= 18 => isVi ? "Rất mạnh" : "Very Strong",
            >= 15 => isVi ? "Mạnh" : "Strong",
            >= 12 => isVi ? "Khá" : "Reasonable",
            >= 9 => isVi ? "Trung bình" : "Fairly Weak",
            >= 5 => isVi ? "Yếu" : "Weak",
            _ => isVi ? "Rất yếu" : "Very Weak",
        };

        static string FootSummaryLabel(int l, int r, bool isVi)
        {
            if (l >= 18 && r >= 18) return isVi ? $"Thuận 2 chân ({l}/{r})" : $"Either ({l}/{r})";
            if (l >= r + 3) return isVi ? $"Chân trái ({l}/{r})" : $"Left ({l}/{r})";
            if (r >= l + 3) return isVi ? $"Chân phải ({l}/{r})" : $"Right ({l}/{r})";
            return isVi ? $"Cân bằng ({l}/{r})" : $"Balanced ({l}/{r})";
        }

        IReadOnlyList<MemoryPatch> GetPendingPatchesForAttr(Attr a)
        {
            bool isRam = _state.LiveSession is { } s && _player.Address >= 0x10000
                && s.Abi.PlayerAttributeOffsets.TryGetValue(a, out uint off) && off > 0;
            ulong expectedAddr = isRam
                ? _player.Address + _state.LiveSession!.Abi.PlayerAttributeOffsets[a]
                : AttributeStudioEngine.SandboxAttrKey(_player.Id, a);
            return _state.Ledger.PendingPatches
                .Where(p => p.Address == expectedAddr && p.IsRamBacked == isRam)
                .ToArray();
        }

        int ComputePendingAttrDelta(Attr a)
        {
            var patches = GetPendingPatchesForAttr(a);
            if (patches.Count == 0 || patches[0].Before.Length == 0) return 0;
            int scale = _state.LiveSession is { } sess && patches[0].IsRamBacked
                ? Math.Max(1, sess.Abi.PlayerAttributeScale)
                : 1;
            int orig = Math.Clamp((patches[0].Before[0] + scale / 2) / scale, 1, 20);
            return _player.GetAttr(a) - orig;
        }

        Control BuildCompactRatingRow(
            string displayLabel,
            int initVal,
            bool lowerIsBetter,
            int rowIdx,
            bool isPrimary,
            bool isSecondary,
            Action<byte> onCommit,
            out Action<byte> updateVisual,
            Func<int>? currentValGetter = null,
            Func<int>? deltaGetter = null,
            Action? onRevertField = null)
        {
            var st = OriginTheme.AttrStyle(initVal, lowerIsBetter);
            int latestVal = Math.Clamp(initVal, 1, 20);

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
            var deltaText = new TextBlock
            {
                FontSize = 10,
                FontWeight = FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var deltaPill = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 0),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = false,
                Child = deltaText,
            };
            void RefreshDeltaVisual()
            {
                int delta = deltaGetter?.Invoke() ?? 0;
                if (delta == 0)
                {
                    deltaPill.IsVisible = false;
                    return;
                }
                bool good = lowerIsBetter ? delta < 0 : delta > 0;
                IBrush col = good ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber;
                var c = ((SolidColorBrush)col).Color;
                deltaText.Text = delta > 0 ? $"+{delta}" : delta.ToString();
                deltaText.Foreground = col;
                deltaPill.Background = new SolidColorBrush(c, 0.14);
                deltaPill.BorderBrush = new SolidColorBrush(c, 0.45);
                deltaPill.IsVisible = true;
            }
            RefreshDeltaVisual();

            var nameHost = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { roleDot },
            };
            Grid.SetColumn(nameBlock, 1);
            nameHost.Children.Add(nameBlock);
            Grid.SetColumn(deltaPill, 2);
            nameHost.Children.Add(deltaPill);

            var miniBarHost = new ContentControl
            {
                Content = new MetricBar(latestVal, 20, st.Text) { Width = 44, Height = 4 },
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };

            var numBox = new TextBox
            {
                Text = latestVal.ToString(),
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

            void ApplyVisual(byte v)
            {
                latestVal = Math.Clamp((int)v, 1, 20);
                var nextSt = OriginTheme.AttrStyle(latestVal, lowerIsBetter);
                numBox.Text = latestVal.ToString();
                numBox.Foreground = nextSt.Text;
                numBox.FontWeight = nextSt.Weight;
                numBadge.Background = nextSt.Fill;
                numBadge.BorderBrush = nextSt.Border;
                miniBarHost.Content = new MetricBar(latestVal, 20, nextSt.Text) { Width = 44, Height = 4 };
                RefreshDeltaVisual();
            }
            updateVisual = ApplyVisual;

            void CommitValue(byte v)
            {
                byte clamped = Math.Clamp(v, (byte)1, (byte)20);
                onCommit(clamped);
                ApplyVisual((byte)(currentValGetter?.Invoke() ?? clamped));
            }

            void ParseAndCommitText()
            {
                if (_rebuilding || !numBox.IsAttachedToVisualTree()) return;
                if (int.TryParse(numBox.Text?.Trim(), out int parsed))
                    CommitValue((byte)Math.Clamp(parsed, 1, 20));
                else
                    ApplyVisual((byte)(currentValGetter?.Invoke() ?? latestVal));
            }

            numBox.GotFocus += (_, _) =>
            {
                numBadge.Background = OriginTheme.SurfaceBg;
                numBadge.BorderBrush = OriginTheme.AccentCyan;
            };
            numBox.LostFocus += (_, _) => ParseAndCommitText();
            numBox.KeyDown += (_, e) =>
            {
                int cur = currentValGetter?.Invoke() ?? latestVal;
                if (e.Key == Key.Enter)
                {
                    ParseAndCommitText();
                    TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up)
                {
                    CommitValue((byte)Math.Min(20, cur + 1));
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    CommitValue((byte)Math.Max(1, cur - 1));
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

            var outer = new Border
            {
                Height = 29,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8, 2),
                Background = rowIdx % 2 == 1
                    ? new SolidColorBrush(OriginTheme.IsDark ? Colors.White : Color.Parse("#0F172A"), OriginTheme.IsDark ? 0.025 : 0.03)
                    : Brushes.Transparent,
                Child = row,
            };

            if (onRevertField is not null)
            {
                var revertItem = new MenuItem { Header = Loc.T("Revert Field", "Khôi phục ô này") };
                revertItem.Click += (_, _) => onRevertField();
                var ctx = new ContextMenu { Items = { revertItem } };
                ctx.Opening += (_, _) => revertItem.IsEnabled = (deltaGetter?.Invoke() ?? 0) != 0;
                outer.ContextMenu = ctx;
            }
            return outer;
        }

        // Attributes columns (Technical/GK, Mental, Physical + separated Hidden)
        var attrGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 12 };

        Control BuildAttrRow(Attr a, int rowIdx, bool highlightAsDriver = false)
        {
            bool lowerIsBetter = a is Attr.InjuryProneness or Attr.Dirtiness;
            bool isPrimary = highlightAsDriver || primaryRoleAttrs.Contains(a);
            bool isSecondary = !isPrimary && secondaryRoleAttrs.Contains(a);
            var (en, vn) = EnumCatalog.AttrName(a);
            string displayLabel = (vi ? vn : en) + (lowerIsBetter ? " ↓" : "");
            Attr captured = a;

            var row = BuildCompactRatingRow(
                displayLabel,
                _player.GetAttr(captured),
                lowerIsBetter,
                rowIdx,
                isPrimary,
                isSecondary,
                v =>
                {
                    if (syncingAttr || GuardDisconnectedLive()) return;
                    syncingAttr = true;
                    try
                    {
                        bool ok = AttributeStudioEngine.WriteAttr(_player, captured, v, _state.LiveSession, _state.Ledger);
                        if (!ok && _state.LiveSession is not null)
                        {
                            WarnLiveWriteFailed();
                            return;
                        }
                        byte actual = (byte)_player.GetAttr(captured);

                        if (attrSyncCallbacks.TryGetValue(captured, out var list))
                        {
                            foreach (var cb in list) cb(actual);
                        }
                        if (captured is Attr.Determination or Attr.Leadership)
                            refreshPersonalityUi?.Invoke();
                        _state.NotifyTacticsChanged();
                        _state.NotifyLedgerMutated();
                        refreshStudioIndicators?.Invoke();
                    }
                    finally
                    {
                        syncingAttr = false;
                    }
                },
                out var updateVisual,
                () => _player.GetAttr(captured),
                () => ComputePendingAttrDelta(captured),
                () =>
                {
                    if (_state.IsLedgerBusy)
                    {
                        _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before reverting.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi khôi phục."), isWarning: true);
                        return;
                    }
                    var patches = GetPendingPatchesForAttr(captured);
                    for (int pi = patches.Count - 1; pi >= 0; pi--)
                        _state.Ledger.DiscardPending(patches[pi]);
                    _state.NotifyLedgerMutated();
                    _state.NotifyTacticsChanged();
                    BuildUi();
                });

            if (!attrSyncCallbacks.TryGetValue(captured, out var listeners))
            {
                listeners = [];
                attrSyncCallbacks[captured] = listeners;
            }
            listeners.Add(updateVisual);
            return row;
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

        // Role-Aware Trait Advisor & Filter Workbench (63 FM27 Traits) — Synced with Player Attributes, Tactics Preset/Mentality & Active XI Slot
        PositionSlot bestNaturalSlot = Enum.GetValues<PositionSlot>()
            .OrderByDescending(sl => _player.GetPos(sl))
            .FirstOrDefault();

        (PositionSlot Slot, RoleDefinition Role, TacticalPresetKind Preset, TeamMentality Mentality, ActiveTacticAssignment? Assignment) ResolveDefaultTraitContext()
        {
            var assign = _state.ResolveActiveTacticAssignment(_player);
            if (assign is not null)
                return (assign.Slot.Position, assign.Role, assign.Preset, assign.Mentality, assign);

            return (
                bestNaturalSlot,
                RoleEvaluator.BestRoleForSlot(_player, bestNaturalSlot),
                _state.SelectedPreset,
                _state.SelectedMentality,
                null);
        }

        var defaultCtx = ResolveDefaultTraitContext();
        PositionSlot defaultTraitSlot = defaultCtx.Slot;
        if (!_traitContextCustomized || _traitTargetSlot is null)
        {
            _traitTargetSlot = defaultCtx.Slot;
            _traitTargetRoleKey = defaultCtx.Role.UniqueKey;
            _traitTargetPreset = defaultCtx.Preset;
            _traitTargetMentality = defaultCtx.Mentality;
        }

        PositionSlot activeTraitSlot = _traitTargetSlot ?? defaultCtx.Slot;
        var slotRoles = RoleCatalog.ForSlot(activeTraitSlot).ToList();
        RoleDefinition activeTraitRole = (!string.IsNullOrEmpty(_traitTargetRoleKey)
            ? slotRoles.FirstOrDefault(r => r.UniqueKey == _traitTargetRoleKey)
            : null) ?? RoleEvaluator.BestRoleForSlot(_player, activeTraitSlot);
        _traitTargetSlot = activeTraitSlot;
        _traitTargetRoleKey = activeTraitRole.UniqueKey;
        TacticalPresetKind activeTraitPreset = _traitTargetPreset ?? defaultCtx.Preset;
        _traitTargetPreset = activeTraitPreset;
        TeamMentality activeTraitMentality = _traitTargetMentality ?? defaultCtx.Mentality;
        _traitTargetMentality = activeTraitMentality;

        var posOptions = Enum.GetValues<PositionSlot>()
            .OrderByDescending(sl => _player.GetPos(sl))
            .ThenBy(sl => (int)sl)
            .ToArray();
        var traitPosCombo = new ComboBox
        {
            ItemsSource = posOptions,
            SelectedItem = activeTraitSlot,
            Width = 165,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PositionSlot>((sl, _) =>
            {
                int fam = _player.GetPos(sl);
                string famTag = fam >= 18 ? (vi ? "Tự nhiên" : "Natural") : fam >= 14 ? (vi ? "Quen" : "Accomp.") : (vi ? "Lạ" : "Unfam.");
                return new TextBlock
                {
                    Text = $"{EnumCatalog.ShortPosCode(sl)} · {fam} ({famTag})",
                    FontSize = 12,
                    Foreground = fam >= 18 ? OriginTheme.AccentEmerald : (fam >= 14 ? OriginTheme.AccentCyan : OriginTheme.TextSecondary),
                };
            }),
        };

        var traitRoleCombo = new ComboBox
        {
            Width = 275,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<RoleDefinition>((r, _) =>
            {
                if (r is null) return new TextBlock();
                double sc = RoleEvaluator.ScoreForSlot(_player, _traitTargetSlot ?? activeTraitSlot, r);
                return new TextBlock
                {
                    Text = $"{r.DisplayName(vi)} · {sc:0.0} ({RoleEvaluator.GradeOf(sc)})",
                    FontSize = 12,
                };
            }),
        };

        var presetItems = TacticalPresets.OfficialTen
            .Select(p => (Kind: p.Kind, En: p.NameEn, Vi: p.NameVi))
            .Append((Kind: TacticalPresetKind.Balanced, En: "Balanced", Vi: "Cân bằng"))
            .ToArray();
        var traitPresetCombo = new ComboBox
        {
            ItemsSource = presetItems,
            SelectedItem = presetItems.FirstOrDefault(x => x.Kind == activeTraitPreset),
            Width = 168,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(TacticalPresetKind Kind, string En, string Vi)>((x, _) =>
                new TextBlock { Text = vi ? x.Vi : x.En, FontSize = 12 }),
        };

        var mentalityItems = TacticalPresets.AllMentalities.ToArray();
        var traitMentalityCombo = new ComboBox
        {
            ItemsSource = mentalityItems,
            SelectedItem = activeTraitMentality,
            Width = 175,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<TeamMentality>((m, _) =>
                new TextBlock { Text = TacticalPresets.MentalityName(m, vi), FontSize = 12 }),
        };

        var traitSyncBannerHost = new ContentControl();

        var categoryOptions = new (int Idx, TraitCategory? Cat, string En, string Vi)[]
        {
            (0, null, $"All Categories ({EnumCatalog.AllTraits.Count})", $"Tất cả nhóm ({EnumCatalog.AllTraits.Count})"),
            (1, TraitCategory.Movement, "Movement & Positioning", "Di chuyển & Vị trí"),
            (2, TraitCategory.Finishing, "Finishing", "Dứt điểm"),
            (3, TraitCategory.Passing, "Passing & Tempo", "Chuyền & Nhịp độ"),
            (4, TraitCategory.DribblingAndWide, "Dribbling & Carrying", "Rê dắt & Chạy cánh"),
            (5, TraitCategory.Defending, "Defending", "Phòng ngự"),
            (6, TraitCategory.MentalAndSetPiece, "Mental & Set Pieces", "Tâm lý & Cố định"),
        };
        var traitCatCombo = new ComboBox
        {
            ItemsSource = categoryOptions,
            SelectedItem = categoryOptions[Math.Clamp(_traitCategoryIndex, 0, categoryOptions.Length - 1)],
            Width = 158,
            Height = 30,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(int Idx, TraitCategory? Cat, string En, string Vi)>((c, _) =>
                new TextBlock { Text = vi ? c.Vi : c.En, FontSize = 12 }),
        };

        var traitsSearch = new TextBox
        {
            Text = _traitSearchText,
            Watermark = Loc.T("Search traits…", "Tìm tuyệt kỹ…"),
            Width = 195,
            Height = 30,
        };

        var filterChipsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
        var ownedStripHost = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8),
        };

        var suggestTopBtn = new Button { Content = Loc.T("+ Add Top 4 Fitting", "+ Gợi ý Top 4 hợp"), Classes = { "accent" }, Height = 30 };
        var removeConflictsBtn = new Button { Content = Loc.T("Remove Conflicts", "Gỡ xung đột"), Classes = { "chip" }, Height = 30 };
        var clearTraitsBtn = new Button { Content = Loc.T("Clear All", "Bỏ chọn hết"), Classes = { "ghost" }, Height = 30 };
        var traitCountBadge = OriginTheme.Pill($"{EnumCatalog.AllTraits.Count(t => (_player.Traits & t) == t)} / {EnumCatalog.AllTraits.Count}", OriginTheme.AccentCyan, 11.5);
        var traitsClustersHost = new StackPanel { Spacing = 12 };

        bool updatingTraitSelectors = false;
        IReadOnlyList<TraitRecommendation> currentRecs = [];

        void RebuildRoleDropdown(PositionSlot slot)
        {
            updatingTraitSelectors = true;
            try
            {
                var roles = RoleCatalog.ForSlot(slot).ToArray();
                traitRoleCombo.ItemsSource = roles;
                var bestRole = (!string.IsNullOrEmpty(_traitTargetRoleKey)
                    ? roles.FirstOrDefault(r => r.UniqueKey == _traitTargetRoleKey)
                    : null) ?? RoleEvaluator.BestRoleForSlot(_player, slot);
                _traitTargetRoleKey = bestRole.UniqueKey;
                traitRoleCombo.SelectedItem = bestRole;
            }
            finally
            {
                updatingTraitSelectors = false;
            }
        }

        Border BuildTraitCard(TraitRecommendation rec, bool showFitBadge)
        {
            Color emColor = OriginTheme.AccentEmerald.Color;
            Color redColor = OriginTheme.AccentRed.Color;
            Color cyanColor = OriginTheme.AccentCyan.Color;

            var cb = new CheckBox
            {
                Content = vi ? rec.NameVi : rec.NameEn,
                IsChecked = rec.IsOwned,
                FontSize = 12.5,
                FontWeight = rec.IsOwned ? FontWeight.SemiBold : FontWeight.Normal,
                Foreground = rec.IsOwned ? OriginTheme.TextPrimary : OriginTheme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            TraitFlag capturedTrait = rec.Trait;
            cb.IsCheckedChanged += (_, _) =>
            {
                if (_rebuilding || !cb.IsAttachedToVisualTree()) return;
                if (GuardDisconnectedLive())
                {
                    _rebuilding = true;
                    cb.IsChecked = (_player.Traits & capturedTrait) == capturedTrait;
                    _rebuilding = false;
                    return;
                }
                TraitFlag next = cb.IsChecked == true ? (_player.Traits | capturedTrait) : (_player.Traits & ~capturedTrait);
                bool ok = AttributeStudioEngine.WriteTraits(_player, next, _state.LiveSession, _state.Ledger);
                if (!ok && _state.LiveSession is not null)
                {
                    WarnLiveWriteFailed();
                    _rebuilding = true;
                    cb.IsChecked = (_player.Traits & capturedTrait) == capturedTrait;
                    _rebuilding = false;
                    return;
                }
                _state.NotifyTacticsChanged();
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
                RenderTraitWorkbench();
            };

            var topRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 5, Children = { cb } };
            IBrush scoreBrush = rec.FitScore >= 82 ? OriginTheme.AccentEmerald
                : rec.FitScore >= 68 ? OriginTheme.AccentCyan
                : rec.FitScore >= 45 ? OriginTheme.TextMuted
                : OriginTheme.AccentRed;
            var scorePill = OriginTheme.Pill(Loc.T($"{rec.FitScore}", $"{rec.FitScore}đ"), scoreBrush, 10);
            Grid.SetColumn(scorePill, 1);
            topRow.Children.Add(scorePill);

            if (showFitBadge)
            {
                IBrush fitBrush = rec.Fit switch
                {
                    TraitFitLevel.Synergistic => OriginTheme.AccentEmerald,
                    TraitFitLevel.Conflict => OriginTheme.AccentRed,
                    _ => OriginTheme.TextMuted,
                };
                string fitText = rec.Fit switch
                {
                    TraitFitLevel.Synergistic => Loc.T("Fits", "Hợp"),
                    TraitFitLevel.Conflict => Loc.T("Conflict", "Không hợp"),
                    _ => Loc.T("Neutral", "Trung tính"),
                };
                var fitPill = OriginTheme.Pill(fitText, fitBrush, 10);
                Grid.SetColumn(fitPill, 2);
                topRow.Children.Add(fitPill);
            }

            string detailTxt = vi ? rec.ReasonVi : rec.ReasonEn;
            string? styleHint = vi ? rec.StyleNoteVi : rec.StyleNoteEn;
            if (!string.IsNullOrEmpty(styleHint))
                detailTxt += $" · {styleHint}";

            string? attrHint = vi ? rec.AttrNoteVi : rec.AttrNoteEn;
            if (!string.IsNullOrEmpty(attrHint) && !rec.DemotedByAttributes)
                detailTxt += $" · {attrHint}";

            var cardStack = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    topRow,
                    new TextBlock
                    {
                        Text = detailTxt,
                        FontSize = 11,
                        Foreground = OriginTheme.TextMuted,
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
            };

            if (rec.DemotedByAttributes && !string.IsNullOrEmpty(attrHint))
            {
                cardStack.Children.Add(new TextBlock
                {
                    Text = Loc.T($"↓ Attribute gate: {attrHint}", $"↓ Hạ hạng theo chỉ số: {attrHint}"),
                    FontSize = 10.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.AccentAmber,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            if (rec.ClashesWithOwned is TraitFlag partner)
            {
                var (pEn, pVi) = EnumCatalog.TraitName(partner);
                cardStack.Children.Add(new TextBlock
                {
                    Text = Loc.T($"⚠ Conflicts with owned: {pEn}", $"⚠ Ngược với trait đang có: {pVi}"),
                    FontSize = 10.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.AccentAmber,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            IBrush cardBg = rec.IsOwned
                ? rec.Fit switch
                {
                    TraitFitLevel.Synergistic => new SolidColorBrush(emColor, 0.14),
                    TraitFitLevel.Conflict => new SolidColorBrush(redColor, 0.14),
                    _ => new SolidColorBrush(cyanColor, 0.10),
                }
                : OriginTheme.SurfaceBg;

            IBrush cardBorder = rec.IsOwned
                ? rec.Fit switch
                {
                    TraitFitLevel.Synergistic => OriginTheme.AccentEmerald,
                    TraitFitLevel.Conflict => OriginTheme.AccentRed,
                    _ => OriginTheme.AccentCyan,
                }
                : OriginTheme.BorderSubtle;

            return new Border
            {
                Width = 318,
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8),
                Background = cardBg,
                BorderBrush = cardBorder,
                Opacity = !rec.IsOwned && rec.Fit == TraitFitLevel.Conflict ? 0.85 : 1.0,
                Child = cardStack,
            };
        }

        static WrapPanel BuildCardGrid(IEnumerable<TraitRecommendation> items, Func<TraitRecommendation, Border> builder)
        {
            var wp = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
            foreach (var item in items) wp.Children.Add(builder(item));
            return wp;
        }

        void RenderTraitWorkbench()
        {
            var latestCtx = ResolveDefaultTraitContext();
            PositionSlot curSlot = _traitTargetSlot ?? latestCtx.Slot;
            var curRoles = RoleCatalog.ForSlot(curSlot);
            RoleDefinition curRole = curRoles.FirstOrDefault(r => r.UniqueKey == _traitTargetRoleKey) ?? RoleEvaluator.BestRoleForSlot(_player, curSlot);
            TacticalPresetKind curPreset = _traitTargetPreset ?? latestCtx.Preset;
            TeamMentality curMentality = _traitTargetMentality ?? latestCtx.Mentality;

            void RenderSyncBanner()
            {
                var bannerRow = new WrapPanel { ItemSpacing = 8, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
                if (_traitContextCustomized)
                {
                    bannerRow.Children.Add(OriginTheme.Pill(
                        Loc.T("Manual Filter Override", "Đang chọn lọc thủ công"),
                        OriginTheme.AccentAmber, 11));
                    var resetSyncBtn = new Button
                    {
                        Content = Loc.T("↺ Sync Active Tactics", "↺ Đồng bộ lại Tactics"),
                        Classes = { "chip" },
                        Height = 25,
                    };
                    resetSyncBtn.Click += (_, _) =>
                    {
                        _traitContextCustomized = false;
                        _syncAndRefreshTraits?.Invoke();
                    };
                    bannerRow.Children.Add(resetSyncBtn);
                }
                else if (latestCtx.Assignment is { } assign)
                {
                    string roleStatus = assign.Status switch
                    {
                        TacticAssignmentStatus.Starter => Loc.T("Starter XI", "Đá chính XI"),
                        TacticAssignmentStatus.Backup => Loc.T("Backup", "Dự bị"),
                        _ => Loc.T("Formation Slot", "Khớp sơ đồ"),
                    };
                    IBrush pillBrush = assign.Status == TacticAssignmentStatus.Starter
                        ? OriginTheme.AccentEmerald
                        : OriginTheme.AccentCyan;
                    bannerRow.Children.Add(OriginTheme.Pill(
                        $"⚡ {Loc.T("Synced Tactics", "Theo Tactics")} ({assign.FormationName}) · {roleStatus}: {assign.Slot.Label} · {assign.Role.ShortLabel} · {TacticalPresets.NameOf(assign.Preset, vi)} · {TacticalPresets.MentalityName(assign.Mentality, vi)}",
                        pillBrush, 11));
                }
                else
                {
                    bannerRow.Children.Add(OriginTheme.Pill(
                        Loc.T($"Best Natural Role ({TacticalPresets.NameOf(curPreset, vi)} · {TacticalPresets.MentalityName(curMentality, vi)})", $"Theo vị trí sở trường ({TacticalPresets.NameOf(curPreset, vi)} · {TacticalPresets.MentalityName(curMentality, vi)})"),
                        OriginTheme.TextSecondary, 11));
                }
                traitSyncBannerHost.Content = bannerRow;
            }
            RenderSyncBanner();

            currentRecs = TraitFitEngine.EvaluateAllTraits(_player, curSlot, curRole, curPreset, curMentality);
            int totalFit = currentRecs.Count(r => r.Fit == TraitFitLevel.Synergistic);
            int totalCon = currentRecs.Count(r => r.Fit == TraitFitLevel.Conflict);
            int totalOwned = currentRecs.Count(r => r.IsOwned);
            int ownedCon = currentRecs.Count(r => r.IsOwned && r.Fit == TraitFitLevel.Conflict);

            if (traitCountBadge.Child is TextBlock tb)
                tb.Text = Loc.T($"{totalOwned} / {EnumCatalog.AllTraits.Count} active", $"{totalOwned} / {EnumCatalog.AllTraits.Count} đang sở hữu");

            removeConflictsBtn.IsVisible = ownedCon > 0;
            removeConflictsBtn.Content = Loc.T($"Remove {ownedCon} Conflict(s)", $"Gỡ {ownedCon} xung đột");
            clearTraitsBtn.IsVisible = totalOwned > 0;

            // Active Owned Chip Strip
            var ownedList = currentRecs.Where(r => r.IsOwned).ToArray();
            if (ownedList.Length == 0)
            {
                ownedStripHost.Child = new TextBlock
                {
                    Text = Loc.T(
                        "No traits active yet — click '+ Add Top 4 Fitting' or check any recommended trait below.",
                        "Chưa có tuyệt kỹ nào — bấm '+ Gợi ý Top 4 hợp' hoặc chọn ở cụm 'Nên dùng cho vai trò này' bên dưới."),
                    FontSize = OriginTheme.TypeSm,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                };
            }
            else
            {
                var ownedWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6, VerticalAlignment = VerticalAlignment.Center };
                ownedWrap.Children.Add(new TextBlock
                {
                    Text = Loc.T("OWNED:", "ĐANG CÓ:"),
                    FontSize = 10.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = OriginTheme.TextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 4, 0),
                });
                foreach (var ow in ownedList)
                {
                    IBrush chipAcc = ow.Fit switch
                    {
                        TraitFitLevel.Synergistic => OriginTheme.AccentEmerald,
                        TraitFitLevel.Conflict => OriginTheme.AccentRed,
                        _ => OriginTheme.AccentCyan,
                    };
                    var chCol = ((SolidColorBrush)chipAcc).Color;
                    var chBtn = new Button
                    {
                        Content = $"✓ {(vi ? ow.NameVi : ow.NameEn)} ×",
                        Height = 26,
                        Padding = new Thickness(9, 2),
                        CornerRadius = new CornerRadius(13),
                        FontSize = 11.5,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = chipAcc,
                        Background = new SolidColorBrush(chCol, 0.14),
                        BorderBrush = new SolidColorBrush(chCol, 0.48),
                    };
                    TraitFlag capTf = ow.Trait;
                    chBtn.Click += (_, _) =>
                    {
                        if (GuardDisconnectedLive()) return;
                        TraitFlag next = _player.Traits & ~capTf;
                        if (next != _player.Traits && !AttributeStudioEngine.WriteTraits(_player, next, _state.LiveSession, _state.Ledger) && _state.LiveSession is not null)
                        {
                            WarnLiveWriteFailed();
                            return;
                        }
                        _state.NotifyTacticsChanged();
                        _state.NotifyLedgerMutated();
                        refreshStudioIndicators?.Invoke();
                        RenderTraitWorkbench();
                    };
                    ownedWrap.Children.Add(chBtn);
                }
                ownedStripHost.Child = ownedWrap;
            }

            // 4 Clean Segmented Filter Pills
            filterChipsWrap.Children.Clear();
            var chipDefs = new (string Key, string Label, IBrush Accent)[]
            {
                ("all", Loc.T($"All ({currentRecs.Count})", $"Tất cả ({currentRecs.Count})"), OriginTheme.AccentCyan),
                ("fit", Loc.T($"Fitting ({totalFit})", $"✓ Hợp vai trò ({totalFit})"), OriginTheme.AccentEmerald),
                ("owned", Loc.T($"Owned ({totalOwned})", $"★ Đang sở hữu ({totalOwned})"), OriginTheme.AccentAmber),
                ("conflict", Loc.T($"Not Fitting ({totalCon})", $"✕ Không hợp ({totalCon})"), OriginTheme.AccentRed),
            };
            foreach (var (key, lbl, acc) in chipDefs)
            {
                bool active = _traitFitFilter == key;
                Color accCol = ((SolidColorBrush)acc).Color;
                var chipBtn = new Button
                {
                    Content = lbl,
                    Height = 28,
                    Padding = new Thickness(10, 4),
                    CornerRadius = new CornerRadius(14),
                    FontSize = 11.5,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    Foreground = active ? acc : OriginTheme.TextSecondary,
                    Background = active ? new SolidColorBrush(accCol, 0.16) : OriginTheme.SurfaceBg,
                    BorderBrush = active ? acc : OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                };
                string capturedKey = key;
                chipBtn.Click += (_, _) =>
                {
                    _traitFitFilter = capturedKey;
                    RenderTraitWorkbench();
                };
                filterChipsWrap.Children.Add(chipBtn);
            }

            string q = (_traitSearchText ?? "").Trim();
            TraitCategory? selectedCat = categoryOptions[Math.Clamp(_traitCategoryIndex, 0, categoryOptions.Length - 1)].Cat;

            traitsClustersHost.Children.Clear();
            bool isClusterDefaultView = _traitFitFilter == "all" && !selectedCat.HasValue && string.IsNullOrEmpty(q);

            if (isClusterDefaultView)
            {
                var fitList = currentRecs.Where(r => r.Fit == TraitFitLevel.Synergistic).ToArray();
                var neuList = currentRecs.Where(r => r.Fit == TraitFitLevel.Neutral).ToArray();
                var conList = currentRecs.Where(r => r.Fit == TraitFitLevel.Conflict).ToArray();

                traitsClustersHost.Children.Add(new TextBlock
                {
                    Text = Loc.T($"✓ RECOMMENDED FOR THIS ROLE ({fitList.Length})", $"✓ NÊN DÙNG CHO VAI TRÒ NÀY ({fitList.Length})"),
                    FontSize = 11,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.6,
                    Foreground = OriginTheme.AccentEmerald,
                });

                if (fitList.Length > 0)
                    traitsClustersHost.Children.Add(BuildCardGrid(fitList, r => BuildTraitCard(r, showFitBadge: false)));
                else
                    traitsClustersHost.Children.Add(new TextBlock { Text = Loc.T("No strong synergistic traits for this specific role — expand Neutral options below.", "Vai trò này ít trait bắt buộc — mở rộng nhóm Trung tính bên dưới nếu cần."), FontSize = 12, Foreground = OriginTheme.TextMuted });

                if (neuList.Length > 0)
                {
                    var neuExp = new Expander
                    {
                        IsExpanded = _neutralTraitsExpanded,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Header = new TextBlock
                        {
                            Text = Loc.T($"• Neutral / Style-Dependent ({neuList.Length})", $"• Trung tính / Tùy phong cách ({neuList.Length})"),
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = OriginTheme.TextSecondary,
                        },
                        Content = new Border
                        {
                            Padding = new Thickness(0, 8, 0, 0),
                            Child = BuildCardGrid(neuList, r => BuildTraitCard(r, showFitBadge: false)),
                        },
                    };
                    neuExp.PropertyChanged += (_, ev) =>
                    {
                        if (ev.Property == Expander.IsExpandedProperty)
                            _neutralTraitsExpanded = neuExp.IsExpanded;
                    };
                    traitsClustersHost.Children.Add(neuExp);
                }

                if (conList.Length > 0)
                {
                    var conExp = new Expander
                    {
                        IsExpanded = _conflictTraitsExpanded,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Header = new TextBlock
                        {
                            Text = Loc.T($"✕ Not Recommended / Conflicting ({conList.Length})", $"✕ Không hợp vai trò này ({conList.Length})"),
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = OriginTheme.AccentRed,
                        },
                        Content = new Border
                        {
                            Padding = new Thickness(0, 8, 0, 0),
                            Child = BuildCardGrid(conList, r => BuildTraitCard(r, showFitBadge: false)),
                        },
                    };
                    conExp.PropertyChanged += (_, ev) =>
                    {
                        if (ev.Property == Expander.IsExpandedProperty)
                            _conflictTraitsExpanded = conExp.IsExpanded;
                    };
                    traitsClustersHost.Children.Add(conExp);
                }
            }
            else
            {
                var filtered = currentRecs.Where(rec =>
                {
                    bool matchesFit = _traitFitFilter switch
                    {
                        "fit" => rec.Fit == TraitFitLevel.Synergistic,
                        "conflict" => rec.Fit == TraitFitLevel.Conflict,
                        "neutral" => rec.Fit == TraitFitLevel.Neutral,
                        "owned" => rec.IsOwned,
                        _ => true,
                    };
                    if (!matchesFit) return false;
                    if (selectedCat.HasValue && rec.Category != selectedCat.Value) return false;
                    if (!string.IsNullOrEmpty(q))
                    {
                        return rec.NameEn.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || rec.NameVi.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || rec.ReasonEn.Contains(q, StringComparison.OrdinalIgnoreCase)
                               || rec.ReasonVi.Contains(q, StringComparison.OrdinalIgnoreCase);
                    }
                    return true;
                }).ToArray();

                if (filtered.Length == 0)
                {
                    traitsClustersHost.Children.Add(new TextBlock
                    {
                        Text = Loc.T("No traits match the current filters.", "Không có tuyệt kỹ nào khớp bộ lọc hiện tại."),
                        FontSize = 12.5,
                        Foreground = OriginTheme.TextMuted,
                        Margin = new Thickness(4, 12),
                    });
                }
                else
                {
                    bool mixed = _traitFitFilter is "all" or "owned" || !string.IsNullOrEmpty(q) || selectedCat.HasValue;
                    traitsClustersHost.Children.Add(BuildCardGrid(filtered, r => BuildTraitCard(r, showFitBadge: mixed)));
                }
            }
        }

        traitPosCombo.SelectionChanged += (_, _) =>
        {
            if (updatingTraitSelectors || traitPosCombo.SelectedItem is not PositionSlot sl) return;
            _traitContextCustomized = true;
            _traitTargetSlot = sl;
            _traitTargetRoleKey = null;
            RebuildRoleDropdown(sl);
            RenderTraitWorkbench();
        };
        traitRoleCombo.SelectionChanged += (_, _) =>
        {
            if (updatingTraitSelectors || traitRoleCombo.SelectedItem is not RoleDefinition r) return;
            _traitContextCustomized = true;
            _traitTargetRoleKey = r.UniqueKey;
            RenderTraitWorkbench();
        };
        traitPresetCombo.SelectionChanged += (_, _) =>
        {
            if (updatingTraitSelectors || traitPresetCombo.SelectedItem is not ValueTuple<TacticalPresetKind, string, string> sel) return;
            _traitContextCustomized = true;
            _traitTargetPreset = sel.Item1;
            RenderTraitWorkbench();
        };
        traitMentalityCombo.SelectionChanged += (_, _) =>
        {
            if (updatingTraitSelectors || traitMentalityCombo.SelectedItem is not TeamMentality ment) return;
            _traitContextCustomized = true;
            _traitTargetMentality = ment;
            RenderTraitWorkbench();
        };
        traitCatCombo.SelectionChanged += (_, _) =>
        {
            if (traitCatCombo.SelectedItem is ValueTuple<int, TraitCategory?, string, string> sel)
            {
                _traitCategoryIndex = sel.Item1;
                RenderTraitWorkbench();
            }
        };
        traitsSearch.TextChanged += (_, _) =>
        {
            _traitSearchText = traitsSearch.Text ?? "";
            RenderTraitWorkbench();
        };

        suggestTopBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            TraitFlag next = _player.Traits;
            int added = 0;
            foreach (var rec in currentRecs.Where(r => !r.IsOwned && r.Fit == TraitFitLevel.Synergistic && r.ClashesWithOwned is null))
            {
                bool clashesNew = TraitFitEngine.MutuallyExclusivePartners(rec.Trait).Any(p => (next & p) == p);
                if (clashesNew) continue;
                next |= rec.Trait;
                added++;
                if (added >= 4) break;
            }
            if (added > 0 && !AttributeStudioEngine.WriteTraits(_player, next, _state.LiveSession, _state.Ledger) && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                return;
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
            RenderTraitWorkbench();
            _state.NotifyToast(added > 0
                ? Loc.T($"Added {added} fitting trait(s) for this role.", $"Đã thêm {added} tuyệt kỹ hợp vai trò đang chọn.")
                : Loc.T("No additional non-conflicting fitting traits to add.", "Không còn tuyệt kỹ hợp nào chưa chọn."));
        };

        removeConflictsBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            TraitFlag next = _player.Traits;
            int removed = 0;
            foreach (var rec in currentRecs.Where(r => r.IsOwned && r.Fit == TraitFitLevel.Conflict))
            {
                next &= ~rec.Trait;
                removed++;
            }
            if (removed > 0 && !AttributeStudioEngine.WriteTraits(_player, next, _state.LiveSession, _state.Ledger) && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                return;
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
            RenderTraitWorkbench();
            _state.NotifyToast(Loc.T($"Removed {removed} conflicting trait(s).", $"Đã gỡ {removed} tuyệt kỹ không hợp vai trò."));
        };

        clearTraitsBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            if (_player.Traits != TraitFlag.None && !AttributeStudioEngine.WriteTraits(_player, TraitFlag.None, _state.LiveSession, _state.Ledger) && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                return;
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
            RenderTraitWorkbench();
            _state.NotifyToast(Loc.T("Cleared all traits.", "Đã bỏ chọn toàn bộ tuyệt kỹ."));
        };

        _syncAndRefreshTraits = () =>
        {
            if (_rebuilding) return;
            if (!_traitContextCustomized)
            {
                var ctx = ResolveDefaultTraitContext();
                updatingTraitSelectors = true;
                try
                {
                    _traitTargetSlot = ctx.Slot;
                    _traitTargetRoleKey = ctx.Role.UniqueKey;
                    _traitTargetPreset = ctx.Preset;
                    _traitTargetMentality = ctx.Mentality;
                    traitPosCombo.SelectedItem = ctx.Slot;
                    var roles = RoleCatalog.ForSlot(ctx.Slot).ToArray();
                    traitRoleCombo.ItemsSource = roles;
                    traitRoleCombo.SelectedItem = roles.FirstOrDefault(r => r.UniqueKey == ctx.Role.UniqueKey) ?? ctx.Role;
                    traitPresetCombo.SelectedItem = presetItems.FirstOrDefault(x => x.Kind == ctx.Preset);
                    traitMentalityCombo.SelectedItem = ctx.Mentality;
                }
                finally
                {
                    updatingTraitSelectors = false;
                }
            }
            else
            {
                RebuildRoleDropdown(_traitTargetSlot ?? defaultTraitSlot);
            }
            RenderTraitWorkbench();
        };

        RebuildRoleDropdown(activeTraitSlot);
        RenderTraitWorkbench();

        var traitContextRow = new WrapPanel
        {
            ItemSpacing = 12,
            LineSpacing = 8,
            Children =
            {
                LabeledBox(Loc.T("Target Position", "Vị trí lọc"), traitPosCombo),
                LabeledBox(Loc.T("Specific Role (98 FM27 Roles)", "Vai trò cụ thể"), traitRoleCombo),
                LabeledBox(Loc.T("Tactical Style", "Lối đá"), traitPresetCombo),
                LabeledBox(Loc.T("Mentality", "Tâm lý"), traitMentalityCombo),
            },
        };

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
        string lastSavedNotes = notesBox.Text ?? "";
        void SaveNotesNow()
        {
            string txt = notesBox.Text ?? "";
            if (txt == lastSavedNotes) return;
            PlayerNotesVault.Save(_player.Id, txt);
            lastSavedNotes = txt;
            notesStatus.Text = Loc.T($"Saved locally · {txt.Length} chars", $"Tự động lưu cục bộ · {txt.Length} ký tự");
        }
        OriginTheme.BindDebouncedTextChanged(notesBox, SaveNotesNow, 400);
        notesBox.LostFocus += (_, _) => SaveNotesNow();
        notesBox.DetachedFromVisualTree += (_, _) => SaveNotesNow();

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
            if (_rebuilding || !caBox.IsAttachedToVisualTree()) return;
            if (GuardDisconnectedLive())
            {
                _rebuilding = true; caBox.Value = _player.Ca; _rebuilding = false;
                return;
            }
            short ca = (short)(caBox.Value ?? _player.Ca);
            short pa = (short)(paBox.Value ?? _player.Pa);
            bool ok = AttributeStudioEngine.WriteAbilities(_player, ca, pa, _state.LiveSession, _state.Ledger);
            if (!ok && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                _rebuilding = true; caBox.Value = _player.Ca; paBox.Value = _player.Pa; _rebuilding = false;
                return;
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
        };
        paBox.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !paBox.IsAttachedToVisualTree()) return;
            if (GuardDisconnectedLive())
            {
                _rebuilding = true; paBox.Value = _player.Pa; _rebuilding = false;
                return;
            }
            short ca = (short)(caBox.Value ?? _player.Ca);
            short pa = (short)(paBox.Value ?? _player.Pa);
            bool ok = AttributeStudioEngine.WriteAbilities(_player, ca, pa, _state.LiveSession, _state.Ledger);
            if (!ok && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                _rebuilding = true; caBox.Value = _player.Ca; paBox.Value = _player.Pa; _rebuilding = false;
                return;
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
        };

        // Positions (14) tab with live 2D PositionMapControl & 4-zone Tactical Matrix
        var posMap = new PositionMapControl(376, 458);
        posMap.SetPlayer(_player);
        var naturalSummaryWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var posSyncCallbacks = new Dictionary<PositionSlot, Action<byte>>();

        static (IBrush Text, IBrush Fill, IBrush Border, FontWeight Weight) PosFamStyle(int v)
        {
            if (v >= 18)
            {
                var c = OriginTheme.AccentEmerald.Color;
                return (OriginTheme.AccentEmerald, new SolidColorBrush(c, 0.18), new SolidColorBrush(c, 0.62), FontWeight.Bold);
            }
            if (v >= 15)
            {
                var c = OriginTheme.AccentCyan.Color;
                return (OriginTheme.AccentCyan, new SolidColorBrush(c, 0.14), new SolidColorBrush(c, 0.48), FontWeight.SemiBold);
            }
            if (v >= 11)
            {
                var c = OriginTheme.AccentAmber.Color;
                return (OriginTheme.AccentAmber, new SolidColorBrush(c, 0.12), new SolidColorBrush(c, 0.42), FontWeight.SemiBold);
            }
            return (OriginTheme.TextMuted, OriginTheme.SurfaceBg, OriginTheme.BorderSubtle, FontWeight.Normal);
        }

        static string PositionShortLabel(PositionSlot slot, bool isVi) => slot switch
        {
            PositionSlot.Goalkeeper => isVi ? "Thủ môn" : "Goalkeeper",
            PositionSlot.DefenderLeft => isVi ? "Hậu vệ trái" : "Left Back",
            PositionSlot.DefenderCentral => isVi ? "Trung vệ" : "Centre Back",
            PositionSlot.DefenderRight => isVi ? "Hậu vệ phải" : "Right Back",
            PositionSlot.WingBackLeft => isVi ? "Chạy cánh trái (WBL)" : "Left Wing-Back",
            PositionSlot.WingBackRight => isVi ? "Chạy cánh phải (WBR)" : "Right Wing-Back",
            PositionSlot.DefensiveMidfielder => isVi ? "Tiền vệ trụ" : "Defensive Mid",
            PositionSlot.MidfielderLeft => isVi ? "Tiền vệ trái" : "Left Mid",
            PositionSlot.MidfielderCentral => isVi ? "Tiền vệ trung tâm" : "Central Mid",
            PositionSlot.MidfielderRight => isVi ? "Tiền vệ phải" : "Right Mid",
            PositionSlot.AttackingMidLeft => isVi ? "Tiền đạo cánh trái" : "Attacking Mid L",
            PositionSlot.AttackingMidCentral => isVi ? "Hộ công trung lộ" : "Attacking Mid C",
            PositionSlot.AttackingMidRight => isVi ? "Tiền đạo cánh phải" : "Attacking Mid R",
            PositionSlot.Striker => isVi ? "Tiền đạo cắm" : "Striker",
            _ => slot.ToString(),
        };

        void RefreshNaturalSummary()
        {
            naturalSummaryWrap.Children.Clear();
            var nat = Enum.GetValues<PositionSlot>().Where(sl => _player.GetPos(sl) >= 18).ToArray();
            if (nat.Length == 0)
            {
                naturalSummaryWrap.Children.Add(OriginTheme.Pill(Loc.T("None ≥ 18", "Chưa có vị trí ≥ 18"), OriginTheme.TextMuted, 11));
                return;
            }
            foreach (var sl in nat)
                naturalSummaryWrap.Children.Add(OriginTheme.Pill($"{EnumCatalog.ShortPosCode(sl)} · {_player.GetPos(sl)}", OriginTheme.AccentEmerald, 11));
        }

        Control BuildPosRow(PositionSlot slot, int rowIdx)
        {
            int cur = Math.Clamp(_player.GetPos(slot), 1, 20);
            var st = PosFamStyle(cur);

            var codeBtn = new Button
            {
                Content = EnumCatalog.ShortPosCode(slot),
                Height = 23,
                MinHeight = 23,
                Width = 48,
                Padding = new Thickness(4, 1),
                CornerRadius = new CornerRadius(5),
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Foreground = st.Text,
                Background = st.Fill,
                BorderBrush = st.Border,
                BorderThickness = new Thickness(1),
            };
            ToolTip.SetTip(codeBtn, Loc.T("Click to toggle 20 ↔ 1", "Bấm để bật/tắt nhanh 20 ↔ 1"));

            var labelBlock = new TextBlock
            {
                Text = PositionShortLabel(slot, vi),
                FontSize = OriginTheme.TypeSm,
                Foreground = cur >= 15 ? OriginTheme.TextPrimary : OriginTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };

            var barHost = new ContentControl
            {
                Width = 42,
                VerticalAlignment = VerticalAlignment.Center,
                Content = new MetricBar(cur, 20, st.Text) { Width = 42, Height = 4 },
            };

            var numBox = new TextBox
            {
                Text = cur.ToString(),
                Classes = { "attr-num" },
                FontSize = OriginTheme.TypeBody,
                FontWeight = st.Weight,
                Foreground = st.Text,
                TextAlignment = TextAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                MaxLength = 2,
                Width = 42,
                Height = 22,
                MinHeight = 22,
            };
            var numBadge = new Border
            {
                Width = 46,
                Height = 24,
                CornerRadius = new CornerRadius(5),
                Background = st.Fill,
                BorderBrush = st.Border,
                BorderThickness = new Thickness(1),
                Child = numBox,
            };

            void ApplyVisual(byte v)
            {
                int val = Math.Clamp((int)v, 1, 20);
                var nst = PosFamStyle(val);
                codeBtn.Foreground = nst.Text;
                codeBtn.Background = nst.Fill;
                codeBtn.BorderBrush = nst.Border;
                labelBlock.Foreground = val >= 15 ? OriginTheme.TextPrimary : OriginTheme.TextSecondary;
                barHost.Content = new MetricBar(val, 20, nst.Text) { Width = 42, Height = 4 };
                numBox.Text = val.ToString();
                numBox.Foreground = nst.Text;
                numBox.FontWeight = nst.Weight;
                numBadge.Background = nst.Fill;
                numBadge.BorderBrush = nst.Border;
            }
            posSyncCallbacks[slot] = ApplyVisual;

            void CommitValue(byte v)
            {
                if (GuardDisconnectedLive())
                {
                    ApplyVisual((byte)Math.Clamp(_player.GetPos(slot), 1, 20));
                    return;
                }
                byte curPos = (byte)Math.Clamp(_player.GetPos(slot), 1, 20);
                byte clamped = Math.Clamp(v, (byte)1, (byte)20);
                if (clamped != curPos && !AttributeStudioEngine.WritePosition(_player, slot, clamped, _state.LiveSession, _state.Ledger) && _state.LiveSession is not null)
                {
                    WarnLiveWriteFailed();
                    ApplyVisual((byte)Math.Clamp(_player.GetPos(slot), 1, 20));
                    return;
                }
                _state.NotifyTacticsChanged();
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
                ApplyVisual((byte)Math.Clamp(_player.GetPos(slot), 1, 20));
                posMap.SetPlayer(_player);
                RefreshNaturalSummary();
            }

            codeBtn.Click += (_, _) =>
            {
                byte next = _player.GetPos(slot) >= 18 ? (byte)1 : (byte)20;
                CommitValue(next);
            };

            void ParseAndCommit()
            {
                if (_rebuilding || !numBox.IsAttachedToVisualTree()) return;
                if (int.TryParse(numBox.Text?.Trim(), out int parsed))
                    CommitValue((byte)Math.Clamp(parsed, 1, 20));
                else
                    numBox.Text = Math.Clamp(_player.GetPos(slot), 1, 20).ToString();
            }

            numBox.LostFocus += (_, _) => ParseAndCommit();
            numBox.KeyDown += (_, e) =>
            {
                int curVal = Math.Clamp(_player.GetPos(slot), 1, 20);
                if (e.Key == Key.Enter)
                {
                    ParseAndCommit();
                    TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up) { CommitValue((byte)Math.Min(20, curVal + 1)); e.Handled = true; }
                else if (e.Key == Key.Down) { CommitValue((byte)Math.Max(1, curVal - 1)); e.Handled = true; }
            };

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("50,*,42,46"),
                ColumnSpacing = 8,
                Children = { codeBtn },
            };
            Grid.SetColumn(labelBlock, 1); row.Children.Add(labelBlock);
            Grid.SetColumn(barHost, 2); row.Children.Add(barHost);
            Grid.SetColumn(numBadge, 3); row.Children.Add(numBadge);

            return new Border
            {
                Height = 29,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(6, 1),
                Background = rowIdx % 2 == 1
                    ? new SolidColorBrush(OriginTheme.IsDark ? Colors.White : Color.Parse("#0F172A"), OriginTheme.IsDark ? 0.025 : 0.03)
                    : Brushes.Transparent,
                Child = row,
            };
        }

        Border BuildZoneCard(string titleEn, string titleVi, IBrush accent, PositionSlot[] zoneSlots, Control? extraFooter = null)
        {
            var sp = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"{Loc.T(titleEn, titleVi)} ({zoneSlots.Length})".ToUpperInvariant(),
                        FontSize = 10.5,
                        FontWeight = FontWeight.Bold,
                        LetterSpacing = 0.6,
                        Foreground = accent,
                        Margin = new Thickness(4, 0, 0, 2),
                    },
                },
            };
            for (int i = 0; i < zoneSlots.Length; i++)
                sp.Children.Add(BuildPosRow(zoneSlots[i], i));
            if (extraFooter is not null)
                sp.Children.Add(extraFooter);

            return new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 8),
                Child = sp,
            };
        }

        RefreshNaturalSummary();

        void ApplyPosPreset(IEnumerable<PositionSlot> slots, string toastEn, string toastVi)
        {
            if (GuardDisconnectedLive()) return;
            var slotList = slots as PositionSlot[] ?? slots.ToArray();
            int needed = slotList.Count(sl => _player.GetPos(sl) != 20);
            int written = 0;
            _state.Ledger.BeginBatch();
            try
            {
                foreach (var sl in slotList)
                {
                    if (_player.GetPos(sl) != 20 && AttributeStudioEngine.WritePosition(_player, sl, 20, _state.LiveSession, _state.Ledger))
                        written++;
                    if (posSyncCallbacks.TryGetValue(sl, out var sync))
                        sync((byte)Math.Clamp(_player.GetPos(sl), 1, 20));
                }
            }
            finally
            {
                _state.Ledger.EndBatch();
            }
            if (needed > 0 && written == 0 && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                return;
            }
            posMap.SetPlayer(_player);
            RefreshNaturalSummary();
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
            _state.NotifyToast(Loc.T(toastEn, toastVi));
        }

        var allNaturalBtn = new Button { Content = Loc.T("All 14 = 20", "Đặt tất cả = 20"), Height = 28, Classes = { "accent" } };
        allNaturalBtn.Click += (_, _) => ApplyPosPreset(Enum.GetValues<PositionSlot>(), "All 14 positions set to Natural (20).", "Đã đặt cả 14 vị trí lên mức Tự nhiên (20).");

        var presetFront3Btn = new Button { Content = Loc.T("Front 3 (AML/ST/AMR)", "Bộ ba công (AML/ST/AMR)"), Classes = { "chip" }, Height = 26 };
        presetFront3Btn.Click += (_, _) => ApplyPosPreset([PositionSlot.AttackingMidLeft, PositionSlot.Striker, PositionSlot.AttackingMidRight], "Front 3 set to 20.", "Đã đặt AML/ST/AMR = 20.");

        var presetMidBtn = new Button { Content = Loc.T("Midfield Trio (DM/MC/AMC)", "Tuyến giữa (DM/MC/AMC)"), Classes = { "chip" }, Height = 26 };
        presetMidBtn.Click += (_, _) => ApplyPosPreset([PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderCentral, PositionSlot.AttackingMidCentral], "Midfield trio set to 20.", "Đã đặt DM/MC/AMC = 20.");

        var presetBackBtn = new Button { Content = Loc.T("Back Line (DL/DC/DR)", "Hàng thủ (DL/DC/DR)"), Classes = { "chip" }, Height = 26 };
        presetBackBtn.Click += (_, _) => ApplyPosPreset([PositionSlot.DefenderLeft, PositionSlot.DefenderCentral, PositionSlot.DefenderRight], "Back line set to 20.", "Đã đặt DL/DC/DR = 20.");

        var presetWbBtn = new Button { Content = Loc.T("Wingbacks (WBL/WBR)", "Hậu vệ biên (WBL/WBR)"), Classes = { "chip" }, Height = 26 };
        presetWbBtn.Click += (_, _) => ApplyPosPreset([PositionSlot.WingBackLeft, PositionSlot.WingBackRight], "Wingbacks set to 20.", "Đã đặt WBL/WBR = 20.");

        var zoneGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = 12,
            RowSpacing = 8,
        };
        var attackCard = BuildZoneCard("Attacking Line", "Hàng công", OriginTheme.AccentEmerald,
            [PositionSlot.Striker, PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidCentral, PositionSlot.AttackingMidRight]);
        var midCard = BuildZoneCard("Midfield", "Tuyến giữa", OriginTheme.AccentCyan,
            [PositionSlot.MidfielderCentral, PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderLeft, PositionSlot.MidfielderRight]);
        var defCard = BuildZoneCard("Defence", "Hàng thủ", OriginTheme.AccentAmber,
            [PositionSlot.DefenderCentral, PositionSlot.DefenderLeft, PositionSlot.DefenderRight, PositionSlot.WingBackLeft, PositionSlot.WingBackRight]);
        var gkSummaryFooter = new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(2, 8, 2, 0),
            Children =
            {
                OriginTheme.SectionDivider(),
                new TextBlock { Text = Loc.T("NATURAL POSITIONS (18–20)", "VỊ TRÍ SỞ TRƯỜNG (18–20)"), FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.6, Foreground = OriginTheme.AccentEmerald },
                naturalSummaryWrap,
                new TextBlock
                {
                    Text = Loc.T("Tip: Click any position badge (ST, MC…) to toggle 20 ↔ 1, or type 1–20 directly.", "Mẹo: Bấm thẳng mã vị trí (ST, MC…) để bật/tắt 20, hoặc gõ số 1–20 trực tiếp."),
                    FontSize = OriginTheme.TypeXs,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
        var gkCard = BuildZoneCard("Goalkeeper", "Thủ môn", OriginTheme.AccentViolet, [PositionSlot.Goalkeeper], gkSummaryFooter);

        zoneGrid.Children.Add(attackCard);
        Grid.SetColumn(midCard, 1); zoneGrid.Children.Add(midCard);
        Grid.SetRow(defCard, 1); zoneGrid.Children.Add(defCard);
        Grid.SetRow(gkCard, 1); Grid.SetColumn(gkCard, 1); zoneGrid.Children.Add(gkCard);

        var posPresetBar = new WrapPanel
        {
            ItemSpacing = 6,
            LineSpacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = Loc.T("Quick Presets:", "Mẫu nhanh:"), FontSize = OriginTheme.TypeSm, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) },
                presetFront3Btn, presetMidBtn, presetBackBtn, presetWbBtn,
            },
        };

        // Preferred Feet (Left / Right 1-20) section inside Positions & Feet tab
        var footSummaryPillHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var footSyncCallbacks = new Dictionary<Attr, Action<byte>>();

        void UpdateAllFootSummaries()
        {
            int lf = Math.Clamp(_player.GetAttr(Attr.LeftFoot), 1, 20);
            int rf = Math.Clamp(_player.GetAttr(Attr.RightFoot), 1, 20);
            IBrush fb = lf >= 18 && rf >= 18 ? OriginTheme.AccentEmerald : OriginTheme.AccentCyan;
            string lbl = FootSummaryLabel(lf, rf, vi);
            footSummaryPillHost.Content = OriginTheme.Pill(lbl, fb, 11);
            heroFootHost.Content = OriginTheme.Pill(lbl, fb, 11);
        }
        refreshFootIndicators = UpdateAllFootSummaries;
        UpdateAllFootSummaries();

        Control BuildFootRow(Attr footAttr, string code, string footTitle)
        {
            int cur = Math.Clamp(_player.GetAttr(footAttr), 1, 20);
            var st = PosFamStyle(cur);

            var codeBtn = new Button
            {
                Content = code,
                Height = 23,
                MinHeight = 23,
                Width = 34,
                Padding = new Thickness(2, 1),
                CornerRadius = new CornerRadius(5),
                FontSize = 11,
                FontWeight = FontWeight.Bold,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Foreground = st.Text,
                Background = st.Fill,
                BorderBrush = st.Border,
                BorderThickness = new Thickness(1),
            };
            ToolTip.SetTip(codeBtn, Loc.T("Click to toggle 20 ↔ 10", "Bấm để bật/tắt nhanh 20 ↔ 10"));

            var nameTxt = new TextBlock
            {
                Text = $"{footTitle} · {FootStrengthLabel(cur, vi)}",
                FontSize = OriginTheme.TypeSm,
                FontWeight = cur >= 15 ? FontWeight.SemiBold : FontWeight.Normal,
                Foreground = cur >= 15 ? OriginTheme.TextPrimary : OriginTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };

            var deltaTxt = new TextBlock { FontSize = 10, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
            var deltaPill = new Border
            {
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 0),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = false,
                Child = deltaTxt,
            };
            void RefreshDelta()
            {
                int delta = ComputePendingAttrDelta(footAttr);
                if (delta == 0) { deltaPill.IsVisible = false; return; }
                IBrush col = delta > 0 ? OriginTheme.AccentEmerald : OriginTheme.AccentAmber;
                var c = ((SolidColorBrush)col).Color;
                deltaTxt.Text = delta > 0 ? $"+{delta}" : delta.ToString();
                deltaTxt.Foreground = col;
                deltaPill.Background = new SolidColorBrush(c, 0.14);
                deltaPill.BorderBrush = new SolidColorBrush(c, 0.45);
                deltaPill.IsVisible = true;
            }
            RefreshDelta();

            var labelHost = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { nameTxt },
            };
            Grid.SetColumn(deltaPill, 1);
            labelHost.Children.Add(deltaPill);

            var barHost = new ContentControl
            {
                Width = 46,
                VerticalAlignment = VerticalAlignment.Center,
                Content = new MetricBar(cur, 20, st.Text) { Width = 46, Height = 4 },
            };

            var numBox = new TextBox
            {
                Text = cur.ToString(),
                Classes = { "attr-num" },
                FontSize = OriginTheme.TypeBody,
                FontWeight = st.Weight,
                Foreground = st.Text,
                TextAlignment = TextAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                MaxLength = 2,
                Width = 42,
                Height = 22,
                MinHeight = 22,
            };
            var numBadge = new Border
            {
                Width = 46,
                Height = 24,
                CornerRadius = new CornerRadius(5),
                Background = st.Fill,
                BorderBrush = st.Border,
                BorderThickness = new Thickness(1),
                Child = numBox,
            };

            void ApplyVisual(byte v)
            {
                int val = Math.Clamp((int)v, 1, 20);
                var nst = PosFamStyle(val);
                codeBtn.Foreground = nst.Text;
                codeBtn.Background = nst.Fill;
                codeBtn.BorderBrush = nst.Border;
                nameTxt.Text = $"{footTitle} · {FootStrengthLabel(val, vi)}";
                nameTxt.FontWeight = val >= 15 ? FontWeight.SemiBold : FontWeight.Normal;
                nameTxt.Foreground = val >= 15 ? OriginTheme.TextPrimary : OriginTheme.TextSecondary;
                barHost.Content = new MetricBar(val, 20, nst.Text) { Width = 46, Height = 4 };
                numBox.Text = val.ToString();
                numBox.Foreground = nst.Text;
                numBox.FontWeight = nst.Weight;
                numBadge.Background = nst.Fill;
                numBadge.BorderBrush = nst.Border;
                RefreshDelta();
            }
            footSyncCallbacks[footAttr] = ApplyVisual;

            void CommitFoot(byte v)
            {
                if (GuardDisconnectedLive())
                {
                    ApplyVisual((byte)_player.GetAttr(footAttr));
                    return;
                }
                byte curFoot = (byte)_player.GetAttr(footAttr);
                byte clamped = Math.Clamp(v, (byte)1, (byte)20);
                if (clamped != curFoot && !AttributeStudioEngine.WriteAttr(_player, footAttr, clamped, _state.LiveSession, _state.Ledger) && _state.LiveSession is not null)
                {
                    WarnLiveWriteFailed();
                    ApplyVisual((byte)_player.GetAttr(footAttr));
                    return;
                }
                ApplyVisual((byte)_player.GetAttr(footAttr));
                refreshFootIndicators?.Invoke();
                _state.NotifyTacticsChanged();
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }

            codeBtn.Click += (_, _) =>
            {
                byte next = _player.GetAttr(footAttr) >= 18 ? (byte)10 : (byte)20;
                CommitFoot(next);
            };

            void ParseAndCommit()
            {
                if (_rebuilding || !numBox.IsAttachedToVisualTree()) return;
                if (int.TryParse(numBox.Text?.Trim(), out int parsed))
                    CommitFoot((byte)Math.Clamp(parsed, 1, 20));
                else
                    ApplyVisual((byte)_player.GetAttr(footAttr));
            }

            numBox.LostFocus += (_, _) => ParseAndCommit();
            numBox.KeyDown += (_, e) =>
            {
                int curVal = Math.Clamp(_player.GetAttr(footAttr), 1, 20);
                if (e.Key == Key.Enter)
                {
                    ParseAndCommit();
                    TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up) { CommitFoot((byte)Math.Min(20, curVal + 1)); e.Handled = true; }
                else if (e.Key == Key.Down) { CommitFoot((byte)Math.Max(1, curVal - 1)); e.Handled = true; }
            };

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("36,*,48,46"),
                ColumnSpacing = 8,
                Children = { codeBtn },
            };
            Grid.SetColumn(labelHost, 1); row.Children.Add(labelHost);
            Grid.SetColumn(barHost, 2); row.Children.Add(barHost);
            Grid.SetColumn(numBadge, 3); row.Children.Add(numBadge);

            var border = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 6),
                Child = row,
            };
            var revertItem = new MenuItem { Header = Loc.T("Revert Field", "Khôi phục ô này") };
            revertItem.Click += (_, _) =>
            {
                if (_state.IsLedgerBusy)
                {
                    _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before reverting.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi khôi phục."), isWarning: true);
                    return;
                }
                var patches = GetPendingPatchesForAttr(footAttr);
                for (int pi = patches.Count - 1; pi >= 0; pi--)
                    _state.Ledger.DiscardPending(patches[pi]);
                _state.NotifyLedgerMutated();
                _state.NotifyTacticsChanged();
                BuildUi();
            };
            var ctx = new ContextMenu { Items = { revertItem } };
            ctx.Opening += (_, _) => revertItem.IsEnabled = ComputePendingAttrDelta(footAttr) != 0;
            border.ContextMenu = ctx;
            return border;
        }

        void ApplyFootPreset(byte leftVal, byte rightVal, string toastEn, string toastVi)
        {
            if (GuardDisconnectedLive()) return;
            int needed = (_player.GetAttr(Attr.LeftFoot) != leftVal ? 1 : 0) + (_player.GetAttr(Attr.RightFoot) != rightVal ? 1 : 0);
            int written = 0;
            _state.Ledger.BeginBatch();
            try
            {
                if (AttributeStudioEngine.WriteAttr(_player, Attr.LeftFoot, leftVal, _state.LiveSession, _state.Ledger)) written++;
                if (AttributeStudioEngine.WriteAttr(_player, Attr.RightFoot, rightVal, _state.LiveSession, _state.Ledger)) written++;
            }
            finally
            {
                _state.Ledger.EndBatch();
            }
            if (needed > 0 && written == 0 && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                return;
            }
            if (footSyncCallbacks.TryGetValue(Attr.LeftFoot, out var syncL)) syncL((byte)_player.GetAttr(Attr.LeftFoot));
            if (footSyncCallbacks.TryGetValue(Attr.RightFoot, out var syncR)) syncR((byte)_player.GetAttr(Attr.RightFoot));
            refreshFootIndicators?.Invoke();
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            refreshStudioIndicators?.Invoke();
            _state.NotifyToast(Loc.T(toastEn, toastVi));
        }

        var bothFeetBtn = new Button { Content = Loc.T("Both Feet (20/20)", "Thuận 2 chân (20/20)"), Classes = { "chip" }, Height = 25 };
        bothFeetBtn.Click += (_, _) => ApplyFootPreset(20, 20, "Set both feet to 20/20 (Either).", "Đã đặt cả hai chân lên mức 20/20.");

        var leftPrefBtn = new Button { Content = Loc.T("Left (20/12)", "Chân trái (20/12)"), Classes = { "chip" }, Height = 25 };
        leftPrefBtn.Click += (_, _) => ApplyFootPreset(20, 12, "Set preferred foot to Left (20/12).", "Đã đặt thuận chân trái (20/12).");

        var rightPrefBtn = new Button { Content = Loc.T("Right (12/20)", "Chân phải (12/20)"), Classes = { "chip" }, Height = 25 };
        rightPrefBtn.Click += (_, _) => ApplyFootPreset(12, 20, "Set preferred foot to Right (12/20).", "Đã đặt thuận chân phải (12/20).");

        var swapFeetBtn = new Button { Content = Loc.T("Swap L ↔ R", "Đổi L ↔ R"), Classes = { "chip" }, Height = 25 };
        swapFeetBtn.Click += (_, _) =>
        {
            byte curL = (byte)Math.Clamp(_player.GetAttr(Attr.LeftFoot), 1, 20);
            byte curR = (byte)Math.Clamp(_player.GetAttr(Attr.RightFoot), 1, 20);
            ApplyFootPreset(curR, curL, $"Swapped Left ({curL}) ↔ Right ({curR}).", $"Đã hoán đổi Chân trái ({curL}) ↔ Chân phải ({curR}).");
        };

        var feetHeader = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
            ColumnSpacing = 8,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("PREFERRED FEET (1–20)", "ĐỘ THUẬN CHÂN TRÁI / PHẢI (1–20)"),
                    FontSize = 10.5,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.6,
                    Foreground = OriginTheme.AccentCyan,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };
        Grid.SetColumn(footSummaryPillHost, 1);
        feetHeader.Children.Add(footSummaryPillHost);
        var feetPresetWrap = new WrapPanel
        {
            ItemSpacing = 6,
            LineSpacing = 4,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { bothFeetBtn, leftPrefBtn, rightPrefBtn, swapFeetBtn },
        };
        Grid.SetColumn(feetPresetWrap, 2);
        feetHeader.Children.Add(feetPresetWrap);

        var feetRowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
        feetRowGrid.Children.Add(BuildFootRow(Attr.LeftFoot, "L", Loc.T("Left Foot", "Chân trái")));
        var rightFootCtrl = BuildFootRow(Attr.RightFoot, "R", Loc.T("Right Foot", "Chân phải"));
        Grid.SetColumn(rightFootCtrl, 1);
        feetRowGrid.Children.Add(rightFootCtrl);

        var posSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 14, Margin = new Thickness(0, 8, 0, 0) };
        posSplit.Children.Add(OriginTheme.Card(Loc.T("2D Position Familiarity Pitch", "Bản đồ 14 vị trí trên sân"), posMap));
        var posRightCard = OriginTheme.Card(Loc.T("Edit Positional Familiarity & Preferred Feet (1–20)", "Chỉnh độ quen 14 vị trí & Độ thuận chân (1–20)"), new StackPanel
        {
            Spacing = 9,
            Children =
            {
                feetHeader,
                feetRowGrid,
                OriginTheme.SectionDivider(),
                posPresetBar,
                zoneGrid,
            },
        }, allNaturalBtn);
        Grid.SetColumn(posRightCard, 1);
        posSplit.Children.Add(posRightCard);

        string clubShort = _player.ClubName.Length >= 3 ? _player.ClubName[..3].ToUpperInvariant() : _player.ClubName.ToUpperInvariant();

        // Bio, Full FM27 Contract & Personality (Hidden 8 + Determination + Leadership) tab
        var persCardHeaderHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var kpiPersHost = new ContentControl();
        var archBadgeHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };

        void RefreshAllPersonalityIndicators()
        {
            var arch = PersonalityClassifier.Classify(_player);
            var tierBrush = new SolidColorBrush(Color.Parse(arch.TierColorHex));
            string archLabel = vi ? arch.NameVi : arch.NameEn;
            persCardHeaderHost.Content = OriginTheme.Pill(archLabel, tierBrush, 11.5);
            archBadgeHost.Content = OriginTheme.Pill(archLabel, tierBrush, 12.5);
            kpiPersHost.Content = OriginTheme.KpiTile(Loc.T("Personality", "Tính cách"), archLabel, tierBrush);
        }
        refreshPersonalityUi = RefreshAllPersonalityIndicators;
        RefreshAllPersonalityIndicators();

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
        persPanel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = Loc.T("Calculated Personality:", "Tính cách tổng thể:"), FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextSecondary },
                archBadgeHost,
            },
        });
        persPanel.Children.Add(OriginTheme.SectionDivider());
        persPanel.Children.Add(new TextBlock
        {
            Text = Loc.T("MENTAL DRIVERS · SYNCED WITH CA/PA TAB", "CHỈ SỐ TÁC ĐỘNG · ĐỒNG BỘ 2 CHIỀU VỚI CA/PA"),
            FontSize = 10,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 0.7,
            Foreground = OriginTheme.AccentCyan,
        });
        persPanel.Children.Add(BuildAttrRow(Attr.Determination, 0, highlightAsDriver: true));
        persPanel.Children.Add(BuildAttrRow(Attr.Leadership, 1, highlightAsDriver: true));
        persPanel.Children.Add(new TextBlock
        {
            Text = Loc.T(
                "Determination & Leadership shape FM personalities (Leader / Born Leader / Driven) and sync bidirectionally with the Attributes tab.",
                "Quyết tâm & Thủ lĩnh ảnh hưởng trực tiếp tới tính cách (Thủ lĩnh / Bẩm sinh / Khát vọng) và đồng bộ hai chiều với tab Chỉ số & CA/PA."),
            FontSize = 11,
            Foreground = OriginTheme.TextMuted,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 0, 4, 2),
        });
        persPanel.Children.Add(OriginTheme.SectionDivider());
        persPanel.Children.Add(new TextBlock
        {
            Text = Loc.T("8 HIDDEN PERSONALITY TRAITS · ↓ LOWER = BETTER", "8 CHỈ SỐ TÍNH CÁCH ẨN · ↓ THẤP = TỐT"),
            FontSize = 10,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 0.7,
            Foreground = OriginTheme.TextMuted,
        });

        int ptRowIdx = 0;
        IReadOnlyList<MemoryPatch> GetPendingPatchesForPersonality(PersonalityTrait pt)
        {
            string summaryPrefix = $"{_player.DisplayName}: {pt} ";
            ulong sandboxKey = AttributeStudioEngine.SandboxPersonalityKey(_player.Id, pt);
            return _state.Ledger.PendingPatches
                .Where(p => (!p.IsRamBacked && p.Address == sandboxKey)
                    || p.Summary.StartsWith(summaryPrefix, StringComparison.Ordinal))
                .ToArray();
        }
        int ComputePendingPersonalityDelta(PersonalityTrait pt)
        {
            var patches = GetPendingPatchesForPersonality(pt);
            if (patches.Count == 0 || patches[0].Before.Length == 0) return 0;
            int orig = Math.Clamp((int)patches[0].Before[0], 1, 20);
            return _player.Personality[(int)pt] - orig;
        }
        foreach (PersonalityTrait pt in Enum.GetValues<PersonalityTrait>())
        {
            bool lowerIsBetter = pt == PersonalityTrait.Controversy;
            string lbl = PersonalityLabel(pt, vi) + (lowerIsBetter ? " ↓" : "");
            PersonalityTrait capturedPt = pt;
            var row = BuildCompactRatingRow(
                lbl,
                _player.Personality[(int)pt],
                lowerIsBetter,
                ptRowIdx++,
                isPrimary: pt == PersonalityTrait.Professionalism,
                isSecondary: pt is PersonalityTrait.Ambition or PersonalityTrait.Loyalty or PersonalityTrait.Pressure,
                val =>
                {
                    if (GuardDisconnectedLive()) return;
                    if (!AttributeStudioEngine.WritePersonality(_player, capturedPt, val, _state.LiveSession, _state.Ledger)
                        && _state.LiveSession is not null)
                    {
                        WarnLiveWriteFailed();
                        return;
                    }
                    _state.NotifyLedgerMutated();
                    RefreshAllPersonalityIndicators();
                    refreshStudioIndicators?.Invoke();
                },
                out _,
                () => _player.Personality[(int)capturedPt],
                () => ComputePendingPersonalityDelta(capturedPt),
                () =>
                {
                    if (_state.IsLedgerBusy)
                    {
                        _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before reverting.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi khôi phục."), isWarning: true);
                        return;
                    }
                    var patches = GetPendingPatchesForPersonality(capturedPt);
                    for (int pi = patches.Count - 1; pi >= 0; pi--)
                        _state.Ledger.DiscardPending(patches[pi]);
                    _state.NotifyLedgerMutated();
                    _state.NotifyTacticsChanged();
                    BuildUi();
                });
            persPanel.Children.Add(row);
        }

        // Contract Left Panel: Full FM27 Contract + Clauses + Condition & Morale
        var expiryHeaderPillHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var wageWeeklySummary = new TextBlock { FontSize = 14, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentAmber, HorizontalAlignment = HorizontalAlignment.Right };
        var wageAnnualSummary = new TextBlock { FontSize = 11, Foreground = OriginTheme.TextMuted, HorizontalAlignment = HorizontalAlignment.Right };
        var squadBannerBadgeHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };

        void RefreshContractSummaryBanner()
        {
            bool freeAgent = _player.ClubId == 0;
            wageWeeklySummary.Text = _player.WageWeeklyEur > 0
                ? Loc.T($"€{_player.WageWeeklyEur:N0} / wk", $"€{_player.WageWeeklyEur:N0} / tuần")
                : Loc.T("No active wage", "Chưa có lương");
            double annualM = _player.WageWeeklyEur * 52.0 / 1_000_000.0;
            wageAnnualSummary.Text = _player.WageWeeklyEur > 0
                ? Loc.T($"≈ €{annualM:0.00}M / year", $"≈ €{annualM:0.00}M / năm")
                : "—";
            squadBannerBadgeHost.Content = _player.SquadNumber is >= 1 and <= 99
                ? OriginTheme.Pill($"#{_player.SquadNumber}", OriginTheme.AccentCyan, 11)
                : OriginTheme.Pill(Loc.T("Unnumbered", "Chưa cấp số"), OriginTheme.TextMuted, 10.5);

            if (freeAgent)
            {
                expiryHeaderPillHost.Content = OriginTheme.Pill(Loc.T("Free Agent", "Cầu thủ tự do"), OriginTheme.AccentAmber, 11);
                return;
            }
            int monthsLeft = Math.Max(0, (_player.ContractExpiry.Year - _state.World.GameDate.Year) * 12 + (_player.ContractExpiry.Month - _state.World.GameDate.Month));
            int yrs = monthsLeft / 12;
            int remM = monthsLeft % 12;
            string leftTxt = monthsLeft <= 0
                ? Loc.T($"Expired ({_player.ContractExpiry:MM/yyyy})", $"Hết hạn ({_player.ContractExpiry:MM/yyyy})")
                : Loc.T($"{yrs}y {remM}m left · {_player.ContractExpiry:MM/yyyy}", $"Còn {yrs} năm {remM} tháng · {_player.ContractExpiry:MM/yyyy}");
            IBrush expBrush = monthsLeft <= 6 ? OriginTheme.AccentRed : monthsLeft <= 12 ? OriginTheme.AccentAmber : OriginTheme.AccentEmerald;
            expiryHeaderPillHost.Content = OriginTheme.Pill(leftTxt, expBrush, 11);
        }
        RefreshContractSummaryBanner();

        var contractBanner = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 10,
                Children =
                {
                    new ClubCrestControl(_player.ClubId, _player.ClubName, clubShort, 28),
                },
            },
        };
        var bannerClubStack = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = _player.ClubName, FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                        squadBannerBadgeHost,
                    },
                },
                new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(_player.CompetitionName)
                        ? ContractCatalog.ContractTypeLabel(_player.ContractTypeCode, vi, _player.ClubId == 0)
                        : $"{_player.CompetitionName} · {ContractCatalog.ContractTypeLabel(_player.ContractTypeCode, vi, _player.ClubId == 0)}",
                    FontSize = 11.5,
                    Foreground = OriginTheme.TextMuted,
                },
            },
        };
        Grid.SetColumn(bannerClubStack, 1);
        ((Grid)contractBanner.Child).Children.Add(bannerClubStack);
        var bannerWageStack = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { wageWeeklySummary, wageAnnualSummary } };
        Grid.SetColumn(bannerWageStack, 2);
        ((Grid)contractBanner.Child).Children.Add(bannerWageStack);

        void RecordSandboxContract(ulong key, byte[] before, byte[] after, string summary, Action onUndo, Action onRedo)
        {
            if (!_state.CanEditSandbox) return;
            _state.Ledger.Record(key, before, after, summary, onUndo: onUndo, onRedo: onRedo, isRamBacked: false);
        }

        ulong ContractSynthKey(uint tag) => ((ulong)(uint)_player.Id << 16) | tag;

        var wageNud = new NumericUpDown
        {
            Minimum = 0, Maximum = 5_000_000, Increment = 5000, Value = _player.WageWeeklyEur, FormatString = "N0",
            HorizontalAlignment = HorizontalAlignment.Stretch, ShowButtonSpinner = false, Height = 32,
        };
        wageNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !wageNud.IsAttachedToVisualTree()) return;
            if (wageNud.Value is decimal d)
            {
                int v = Math.Max(0, (int)d);
                if (v == _player.WageWeeklyEur) return;
                if (GuardDisconnectedLive()) { _rebuilding = true; wageNud.Value = _player.WageWeeklyEur; _rebuilding = false; return; }
                if (_state.LiveSession is not null)
                {
                    if (!_state.LiveSession.WritePlayerContract(_player, _state.Ledger, wageWeeklyEur: v))
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; wageNud.Value = _player.WageWeeklyEur; _rebuilding = false;
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    int oldW = _player.WageWeeklyEur;
                    _player.WageWeeklyEur = v;
                    RecordSandboxContract(ContractSynthKey(0x601), TransactionLedger.Int32Bytes(oldW), TransactionLedger.Int32Bytes(v),
                        $"{_player.DisplayName}: Wage €{v:N0}", () => _player.WageWeeklyEur = oldW, () => _player.WageWeeklyEur = v);
                }
                else { _rebuilding = true; wageNud.Value = _player.WageWeeklyEur; _rebuilding = false; return; }
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
                RefreshContractSummaryBanner();
            }
        };

        var squadNumNud = new NumericUpDown
        {
            Minimum = 0, Maximum = 99, Increment = 1, Value = _player.SquadNumber, FormatString = "0",
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, ShowButtonSpinner = false, Height = 32,
        };
        squadNumNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !squadNumNud.IsAttachedToVisualTree()) return;
            if (squadNumNud.Value is decimal d)
            {
                byte v = (byte)Math.Clamp((int)d, 0, 99);
                if (v == _player.SquadNumber) return;
                if (GuardDisconnectedLive()) { _rebuilding = true; squadNumNud.Value = _player.SquadNumber; _rebuilding = false; return; }
                if (_state.LiveSession is not null)
                {
                    if (!_state.LiveSession.WritePlayerContract(_player, _state.Ledger, squadNumber: v))
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; squadNumNud.Value = _player.SquadNumber; _rebuilding = false;
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    byte oldN = _player.SquadNumber;
                    _player.SquadNumber = v;
                    RecordSandboxContract(ContractSynthKey(0x602), [oldN], [v],
                        $"{_player.DisplayName}: Squad #{v}", () => _player.SquadNumber = oldN, () => _player.SquadNumber = v);
                }
                else { _rebuilding = true; squadNumNud.Value = _player.SquadNumber; _rebuilding = false; return; }
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
                RefreshContractSummaryBanner();
            }
        };

        var contractTypes = ContractCatalog.ContractTypeOptions.ToList();
        if (!contractTypes.Any(x => x.Code == _player.ContractTypeCode))
            contractTypes.Add((_player.ContractTypeCode, ContractCatalog.ContractTypeLabel(_player.ContractTypeCode, false), ContractCatalog.ContractTypeLabel(_player.ContractTypeCode, true)));
        var contractTypeCombo = new ComboBox
        {
            ItemsSource = contractTypes,
            SelectedItem = contractTypes.First(x => x.Code == _player.ContractTypeCode),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(byte Code, string En, string Vi)>((item, _) =>
                new TextBlock { Text = vi ? item.Vi : item.En, FontSize = 12.5 }),
        };
        contractTypeCombo.SelectionChanged += (_, _) =>
        {
            if (_rebuilding || !contractTypeCombo.IsAttachedToVisualTree()) return;
            if (contractTypeCombo.SelectedItem is ValueTuple<byte, string, string> sel)
            {
                if (sel.Item1 == _player.ContractTypeCode) return;
                if (GuardDisconnectedLive()) { _rebuilding = true; contractTypeCombo.SelectedItem = contractTypes.First(x => x.Code == _player.ContractTypeCode); _rebuilding = false; return; }
                if (_state.LiveSession is not null)
                {
                    if (!_state.LiveSession.WritePlayerContract(_player, _state.Ledger, contractTypeCode: sel.Item1))
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; contractTypeCombo.SelectedItem = contractTypes.First(x => x.Code == _player.ContractTypeCode); _rebuilding = false;
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    byte oldT = _player.ContractTypeCode;
                    _player.ContractTypeCode = sel.Item1;
                    RecordSandboxContract(ContractSynthKey(0x603), [oldT], [sel.Item1],
                        $"{_player.DisplayName}: Contract Type", () => _player.ContractTypeCode = oldT, () => _player.ContractTypeCode = sel.Item1);
                }
                else { _rebuilding = true; contractTypeCombo.SelectedItem = contractTypes.First(x => x.Code == _player.ContractTypeCode); _rebuilding = false; return; }
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }
        };

        var playingTimeOpts = ContractCatalog.PlayingTimeOptions.ToList();
        if (!playingTimeOpts.Any(x => x.Code == _player.PlayingTimeCode))
            playingTimeOpts.Add((_player.PlayingTimeCode, ContractCatalog.PlayingTimeLabel(_player.PlayingTimeCode, false), ContractCatalog.PlayingTimeLabel(_player.PlayingTimeCode, true)));
        var playingTimeCombo = new ComboBox
        {
            ItemsSource = playingTimeOpts,
            SelectedItem = playingTimeOpts.First(x => x.Code == _player.PlayingTimeCode),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<(ushort Code, string En, string Vi)>((item, _) =>
                new TextBlock { Text = vi ? item.Vi : item.En, FontSize = 12.5 }),
        };
        playingTimeCombo.SelectionChanged += (_, _) =>
        {
            if (_rebuilding || !playingTimeCombo.IsAttachedToVisualTree()) return;
            if (playingTimeCombo.SelectedItem is ValueTuple<ushort, string, string> sel)
            {
                if (sel.Item1 == _player.PlayingTimeCode) return;
                if (GuardDisconnectedLive()) { _rebuilding = true; playingTimeCombo.SelectedItem = playingTimeOpts.First(x => x.Code == _player.PlayingTimeCode); _rebuilding = false; return; }
                if (_state.LiveSession is not null)
                {
                    if (!_state.LiveSession.WritePlayerContract(_player, _state.Ledger, playingTimeCode: sel.Item1))
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; playingTimeCombo.SelectedItem = playingTimeOpts.First(x => x.Code == _player.PlayingTimeCode); _rebuilding = false;
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    ushort oldPt = _player.PlayingTimeCode;
                    _player.PlayingTimeCode = sel.Item1;
                    RecordSandboxContract(ContractSynthKey(0x604), TransactionLedger.Int16Bytes((short)oldPt), TransactionLedger.Int16Bytes((short)sel.Item1),
                        $"{_player.DisplayName}: Playing Time", () => _player.PlayingTimeCode = oldPt, () => _player.PlayingTimeCode = sel.Item1);
                }
                else { _rebuilding = true; playingTimeCombo.SelectedItem = playingTimeOpts.First(x => x.Code == _player.PlayingTimeCode); _rebuilding = false; return; }
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }
        };

        var priceNud = new NumericUpDown
        {
            Minimum = 0, Maximum = 350_000_000, Increment = 1_000_000, Value = _player.AskingPriceEur, FormatString = "N0",
            HorizontalAlignment = HorizontalAlignment.Stretch, ShowButtonSpinner = false, Height = 32,
        };
        priceNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !priceNud.IsAttachedToVisualTree()) return;
            if (priceNud.Value is decimal d)
            {
                int v = Math.Max(0, (int)d);
                if (v == _player.AskingPriceEur) return;
                if (GuardDisconnectedLive()) { _rebuilding = true; priceNud.Value = _player.AskingPriceEur; _rebuilding = false; return; }
                if (_state.LiveSession is { } sess)
                {
                    if (!sess.WritePlayerStatus(_player, _state.Ledger, askingPriceEur: v))
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; priceNud.Value = _player.AskingPriceEur; _rebuilding = false;
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    AttributeStudioEngine.WriteStatus(_player, null, _state.Ledger, askingPriceEur: v);
                }
                else { _rebuilding = true; priceNud.Value = _player.AskingPriceEur; _rebuilding = false; return; }
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }
        };

        Control ReadOnlyDateChip(string text) => new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Height = 32,
            Padding = new Thickness(10, 0),
            Child = new TextBlock { Text = text, FontSize = 12.5, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center },
        };

        var expYearNud = new NumericUpDown
        {
            Minimum = 2025, Maximum = 2099, Increment = 1, Value = Math.Clamp(_player.ContractExpiry.Year, 2025, 2099), FormatString = "0",
            Width = 76, Height = 32, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        expYearNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !expYearNud.IsAttachedToVisualTree()) return;
            if (expYearNud.Value is decimal d)
            {
                int yr = Math.Clamp((int)d, 2025, 2099);
                int day = Math.Min(_player.ContractExpiry.Day, DateTime.DaysInMonth(yr, _player.ContractExpiry.Month));
                var nextExp = new DateOnly(yr, _player.ContractExpiry.Month, day);
                if (nextExp == _player.ContractExpiry) return;
                if (GuardDisconnectedLive())
                {
                    _rebuilding = true; expYearNud.Value = Math.Clamp(_player.ContractExpiry.Year, 2025, 2099); _rebuilding = false;
                    return;
                }
                if (_state.LiveSession is not null)
                {
                    if (!_state.LiveSession.WritePlayerContract(_player, _state.Ledger, expiryDate: nextExp))
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; expYearNud.Value = Math.Clamp(_player.ContractExpiry.Year, 2025, 2099); _rebuilding = false;
                        return;
                    }
                }
                else if (_state.CanEditSandbox)
                {
                    var oldExp = _player.ContractExpiry;
                    _player.ContractExpiry = nextExp;
                    RecordSandboxContract(ContractSynthKey(0x605), TransactionLedger.UInt32Bytes((uint)oldExp.DayNumber), TransactionLedger.UInt32Bytes((uint)nextExp.DayNumber),
                        $"{_player.DisplayName}: Expiry {nextExp:dd/MM/yyyy}", () => _player.ContractExpiry = oldExp, () => _player.ContractExpiry = nextExp);
                }
                else
                {
                    _rebuilding = true; expYearNud.Value = Math.Clamp(_player.ContractExpiry.Year, 2025, 2099); _rebuilding = false;
                    return;
                }
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
                RefreshContractSummaryBanner();
            }
        };
        var expEditorRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 6 };
        expEditorRow.Children.Add(new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Height = 32,
            Padding = new Thickness(8, 0),
            Child = new TextBlock { Text = $"{_player.ContractExpiry:dd/MM}/", FontSize = 12.5, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
        });
        Grid.SetColumn(expYearNud, 1);
        expYearNud.HorizontalAlignment = HorizontalAlignment.Stretch;
        expEditorRow.Children.Add(expYearNud);

        var contractTermsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1.2*,0.8*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = 10,
            RowSpacing = 8,
        };
        var cWage = LabeledBox(Loc.T("Weekly Wage (€)", "Lương tuần (€)"), wageNud);
        var cNum = LabeledBox(Loc.T("Squad # (1–99)", "Số áo (1–99)"), squadNumNud);
        Grid.SetColumn(cNum, 1);
        var cType = LabeledBox(Loc.T("Contract Type", "Loại hợp đồng"), contractTypeCombo);
        Grid.SetColumn(cType, 2);

        var cPt = LabeledBox(Loc.T("Agreed Playing Time", "Vai trò thi đấu cam kết"), playingTimeCombo);
        Grid.SetRow(cPt, 1);
        Grid.SetColumnSpan(cPt, 2);
        var cPrice = LabeledBox(Loc.T("Asking Price (€)", "Giá yêu cầu (€)"), priceNud);
        Grid.SetRow(cPrice, 1);
        Grid.SetColumn(cPrice, 2);

        var cJoined = LabeledBox(Loc.T("Date Joined Club", "Ngày gia nhập CLB"), ReadOnlyDateChip(_player.DateJoinedClub?.ToString("dd/MM/yyyy") ?? "—"));
        Grid.SetRow(cJoined, 2);
        var cStarted = LabeledBox(Loc.T("Contract Started", "Ngày ký / Bắt đầu HĐ"), ReadOnlyDateChip(_player.ContractStarted?.ToString("dd/MM/yyyy") ?? "—"));
        Grid.SetRow(cStarted, 2);
        Grid.SetColumn(cStarted, 1);
        var cExpiry = LabeledBox(Loc.T("Contract Expiry", "Hết hạn hợp đồng"), expEditorRow);
        Grid.SetRow(cExpiry, 2);
        Grid.SetColumn(cExpiry, 2);

        contractTermsGrid.Children.Add(cWage);
        contractTermsGrid.Children.Add(cNum);
        contractTermsGrid.Children.Add(cType);
        contractTermsGrid.Children.Add(cPt);
        contractTermsGrid.Children.Add(cPrice);
        contractTermsGrid.Children.Add(cJoined);
        contractTermsGrid.Children.Add(cStarted);
        contractTermsGrid.Children.Add(cExpiry);

        void ApplyExpiryQuick(DateOnly next, string toastEn, string toastVi)
        {
            if (next == _player.ContractExpiry || GuardDisconnectedLive()) return;
            if (_state.LiveSession is { } sess && !sess.WritePlayerContract(_player, _state.Ledger, expiryDate: next))
            {
                _state.NotifyToast(Loc.T("No active Contract RAM address on this player.", "Cầu thủ chưa có hợp đồng trên RAM để sửa."), isWarning: true);
                return;
            }
            if (_state.LiveSession is null && _state.CanEditSandbox)
            {
                var oldExp = _player.ContractExpiry;
                _player.ContractExpiry = next;
                RecordSandboxContract(ContractSynthKey(0x605), TransactionLedger.UInt32Bytes((uint)oldExp.DayNumber), TransactionLedger.UInt32Bytes((uint)next.DayNumber),
                    $"{_player.DisplayName}: Expiry {next:dd/MM/yyyy}", () => _player.ContractExpiry = oldExp, () => _player.ContractExpiry = next);
            }
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T(toastEn, toastVi));
            BuildUi();
        }

        var ext1YrBtn = new Button { Content = Loc.T("+1 Year", "+1 năm HĐ"), Classes = { "chip" }, Height = 26 };
        ext1YrBtn.Click += (_, _) =>
        {
            var next = _player.ContractExpiry.AddYears(1);
            ApplyExpiryQuick(next, $"Contract extended to {next:dd/MM/yyyy}.", $"Đã gia hạn hợp đồng tới {next:dd/MM/yyyy}.");
        };
        var ext3YrBtn = new Button { Content = Loc.T("+3 Years", "+3 năm HĐ"), Classes = { "chip" }, Height = 26 };
        ext3YrBtn.Click += (_, _) =>
        {
            var next = _player.ContractExpiry.AddYears(3);
            ApplyExpiryQuick(next, $"Contract extended to {next:dd/MM/yyyy}.", $"Đã gia hạn hợp đồng tới {next:dd/MM/yyyy}.");
        };
        var ext2035Btn = new Button { Content = Loc.T("Extend to 2035", "Gia hạn tới 2035"), Classes = { "chip" }, Height = 26 };
        ext2035Btn.Click += (_, _) => ApplyExpiryQuick(new DateOnly(2035, 6, 30), "Contract set to 30/06/2035.", "Đã đặt thời hạn hợp đồng tới 30/06/2035.");
        var halveWageBtn = new Button { Content = Loc.T("Halve Wage (-50%)", "Giảm 50% lương"), Classes = { "chip" }, Height = 26 };
        halveWageBtn.Click += (_, _) =>
        {
            int nextWage = Math.Max(0, _player.WageWeeklyEur / 2);
            if (nextWage == _player.WageWeeklyEur || GuardDisconnectedLive()) return;
            if (_state.LiveSession is { } sess && !sess.WritePlayerContract(_player, _state.Ledger, wageWeeklyEur: nextWage))
            {
                _state.NotifyToast(Loc.T("No active Contract RAM address on this player.", "Cầu thủ chưa có hợp đồng trên RAM để sửa."), isWarning: true);
                return;
            }
            if (_state.LiveSession is null && _state.CanEditSandbox)
            {
                int oldW = _player.WageWeeklyEur;
                _player.WageWeeklyEur = nextWage;
                RecordSandboxContract(ContractSynthKey(0x601), TransactionLedger.Int32Bytes(oldW), TransactionLedger.Int32Bytes(nextWage),
                    $"{_player.DisplayName}: Wage €{nextWage:N0}", () => _player.WageWeeklyEur = oldW, () => _player.WageWeeklyEur = nextWage);
            }
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Weekly wage halved.", "Đã giảm 50% lương tuần."));
            BuildUi();
        };

        bool contractWritable = !_state.IsDisconnectedLiveWorld && (!_state.World.IsLiveProcess || _player.ContractAddress >= 0x10000);
        if (!contractWritable)
        {
            string tip = _state.IsDisconnectedLiveWorld
                ? Loc.T("FM27 disconnected — reconnect before editing.", "Đã mất kết nối FM27 — kết nối lại trước khi sửa.")
                : Loc.T("Read-only: player has no active contract RAM pointer in FM27.", "Chỉ đọc: cầu thủ này chưa có hợp đồng hợp lệ trên RAM FM27.");
            wageNud.IsEnabled = false; ToolTip.SetTip(wageNud, tip);
            squadNumNud.IsEnabled = false; ToolTip.SetTip(squadNumNud, tip);
            contractTypeCombo.IsEnabled = false; ToolTip.SetTip(contractTypeCombo, tip);
            playingTimeCombo.IsEnabled = false; ToolTip.SetTip(playingTimeCombo, tip);
            expYearNud.IsEnabled = false; ToolTip.SetTip(expYearNud, tip);
            ext1YrBtn.IsEnabled = false;
            ext3YrBtn.IsEnabled = false;
            ext2035Btn.IsEnabled = false;
            halveWageBtn.IsEnabled = false;
        }
        bool askingPriceWritable = !_state.IsDisconnectedLiveWorld && (!_state.World.IsLiveProcess || (_player.Address >= 0x10000 && (_state.LiveSession?.Abi.PlayerAskingPrice ?? 0) > 0));
        if (!askingPriceWritable)
        {
            priceNud.IsEnabled = false;
            ToolTip.SetTip(priceNud, _state.IsDisconnectedLiveWorld
                ? Loc.T("FM27 disconnected — reconnect before editing.", "Đã mất kết nối FM27 — kết nối lại trước khi sửa.")
                : Loc.T("Read-only: askingPrice offset is unmapped (0x0) in this FM27 profile.", "Chỉ đọc: chưa có offset giá rao bán (0x0) cho bản FM27 này."));
        }

        // Contract Bonuses & Clauses list
        var clausesList = new StackPanel { Spacing = 6 };
        if (_player.ContractClauses.Count == 0)
        {
            clausesList.Children.Add(new TextBlock
            {
                Text = Loc.T("No individual bonuses or clauses recorded on this contract.", "Hợp đồng này hiện chưa có điều khoản thưởng riêng."),
                FontSize = 11.5,
                Foreground = OriginTheme.TextMuted,
                Margin = new Thickness(2, 2, 0, 2),
            });
        }
        else
        {
            int clauseIdx = 0;
            foreach (ContractClause clause in _player.ContractClauses)
            {
                uint capturedClauseTag = (uint)(0x620 + clauseIdx++);
                ContractClause capturedClause = clause;
                string cTitle = ContractCatalog.ClauseTypeLabel(clause.TypeCode, vi);
                string cSub = clause.Param > 0
                    ? (clause.TypeCode == 0x03
                        ? Loc.T($"Annual salary escalator: +{clause.Param}%", $"Mức tăng lương định kỳ: +{clause.Param}%")
                        : Loc.T($"Trigger milestone: {clause.Param}", $"Cột mốc kích hoạt: {clause.Param}"))
                    : (clause.TypeCode is 0x20 or 0x26
                        ? Loc.T("Paid per matchday squad", "Trả theo mỗi trận đăng ký/ra sân")
                        : clause.TypeCode is 0x21 or 0x22 or 0x27
                            ? Loc.T("Performance bonus per occurrence", "Thưởng thành tích theo lần đạt")
                            : Loc.T("Contractual bonus", "Điều khoản hợp đồng"));

                Control rightValCtrl;
                if (clause.TypeCode == 0x03 && clause.AmountEur == 0 && clause.Param > 0)
                {
                    rightValCtrl = OriginTheme.Pill($"+{clause.Param}% / {(vi ? "năm" : "yr")}", OriginTheme.AccentEmerald, 11.5);
                }
                else
                {
                    var amtNud = new NumericUpDown
                    {
                        Minimum = 0, Maximum = 2_000_000_000, Increment = 500, Value = Math.Clamp(clause.AmountEur, 0, 2_000_000_000), FormatString = "N0",
                        Width = 122, Height = 32, MinHeight = 32, MinWidth = 0, ShowButtonSpinner = false,
                        HorizontalContentAlignment = HorizontalAlignment.Right, Padding = new Thickness(8, 4),
                        IsEnabled = contractWritable,
                    };
                    if (!contractWritable)
                    {
                        ToolTip.SetTip(amtNud, _state.IsDisconnectedLiveWorld
                            ? Loc.T("FM27 disconnected — reconnect before editing.", "Đã mất kết nối FM27 — kết nối lại trước khi sửa.")
                            : Loc.T("Read-only: player has no active contract RAM pointer in FM27.", "Chỉ đọc: cầu thủ này chưa có hợp đồng hợp lệ trên RAM FM27."));
                    }
                    amtNud.ValueChanged += (_, _) =>
                    {
                        if (_rebuilding || !amtNud.IsAttachedToVisualTree()) return;
                        if (amtNud.Value is decimal d)
                        {
                            int nextAmt = Math.Max(0, (int)d);
                            if (nextAmt == capturedClause.AmountEur) return;
                            if (GuardDisconnectedLive()) { _rebuilding = true; amtNud.Value = capturedClause.AmountEur; _rebuilding = false; return; }
                            if (_state.LiveSession is not null)
                            {
                                if (!_state.LiveSession.WriteContractClauseAmount(_player, _state.Ledger, capturedClause, nextAmt))
                                {
                                    WarnLiveWriteFailed();
                                    _rebuilding = true; amtNud.Value = capturedClause.AmountEur; _rebuilding = false;
                                    return;
                                }
                            }
                            else if (_state.CanEditSandbox)
                            {
                                int oldAmt = capturedClause.AmountEur;
                                capturedClause.AmountEur = nextAmt;
                                RecordSandboxContract(ContractSynthKey(capturedClauseTag), TransactionLedger.Int32Bytes(oldAmt), TransactionLedger.Int32Bytes(nextAmt),
                                    $"{_player.DisplayName}: {cTitle} €{nextAmt:N0}", () => capturedClause.AmountEur = oldAmt, () => capturedClause.AmountEur = nextAmt);
                            }
                            else { _rebuilding = true; amtNud.Value = capturedClause.AmountEur; _rebuilding = false; return; }
                            _state.NotifyLedgerMutated();
                            refreshStudioIndicators?.Invoke();
                        }
                    };
                    rightValCtrl = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 5,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            amtNud,
                            new TextBlock { Text = "€", FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.AccentAmber, VerticalAlignment = VerticalAlignment.Center },
                        },
                    };
                }

                var clauseRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
                clauseRow.Children.Add(new StackPanel
                {
                    Spacing = 1,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = cTitle, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                        new TextBlock { Text = cSub, FontSize = 10.5, Foreground = OriginTheme.TextMuted },
                    },
                });
                Grid.SetColumn(rightValCtrl, 1);
                clauseRow.Children.Add(rightValCtrl);

                clausesList.Children.Add(new Border
                {
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6),
                    Child = clauseRow,
                });
            }
        }

        bool hasClauses = _player.ContractClauses.Count > 0;
        clausesList.IsVisible = false;
        var toggleClausesBtn = new Button
        {
            Content = hasClauses
                ? Loc.T($"▸ {_player.ContractClauses.Count} clauses · Show", $"▸ {_player.ContractClauses.Count} điều khoản · Xem")
                : Loc.T("No clauses", "Chưa có điều khoản"),
            Classes = { "chip" },
            Height = 24,
            FontSize = 10.5,
            IsEnabled = hasClauses,
            Foreground = hasClauses ? OriginTheme.AccentCyan : OriginTheme.TextMuted,
        };
        toggleClausesBtn.Click += (_, _) =>
        {
            clausesList.IsVisible = !clausesList.IsVisible;
            toggleClausesBtn.Content = clausesList.IsVisible
                ? Loc.T($"▾ {_player.ContractClauses.Count} clauses · Hide", $"▾ {_player.ContractClauses.Count} điều khoản · Ẩn")
                : Loc.T($"▸ {_player.ContractClauses.Count} clauses · Show", $"▸ {_player.ContractClauses.Count} điều khoản · Xem");
        };

        var clauseHeaderRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        clauseHeaderRow.Children.Add(new TextBlock
        {
            Text = Loc.T("BONUSES & CLAUSES", "ĐIỀU KHOẢN & TIỀN THƯỞNG HỢP ĐỒNG"),
            FontSize = 10,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 0.7,
            Foreground = OriginTheme.AccentEmerald,
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(toggleClausesBtn, 1);
        clauseHeaderRow.Children.Add(toggleClausesBtn);

        var contractCardBody = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                contractBanner,
                contractTermsGrid,
                new WrapPanel { ItemSpacing = 6, LineSpacing = 6, Children = { ext1YrBtn, ext3YrBtn, ext2035Btn, halveWageBtn } },
                OriginTheme.SectionDivider(),
                clauseHeaderRow,
                clausesList,
            },
        };

        // Condition, Sharpness & Morale Card
        var condNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.Condition, FormatString = "0", Width = 92, Height = 30, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = !_state.IsDisconnectedLiveWorld };
        condNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !condNud.IsAttachedToVisualTree()) return;
            if (condNud.Value is decimal d)
            {
                if (GuardDisconnectedLive()) { _rebuilding = true; condNud.Value = _player.Condition; _rebuilding = false; return; }
                if (!AttributeStudioEngine.WriteStatus(_player, _state.LiveSession, _state.Ledger, condition: (short)d) && _state.LiveSession is not null)
                    WarnLiveWriteFailed();
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }
        };
        var sharpNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.MatchSharpness, FormatString = "0", Width = 92, Height = 30, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = !_state.IsDisconnectedLiveWorld };
        sharpNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !sharpNud.IsAttachedToVisualTree()) return;
            if (sharpNud.Value is decimal d)
            {
                if (GuardDisconnectedLive()) { _rebuilding = true; sharpNud.Value = _player.MatchSharpness; _rebuilding = false; return; }
                if (!AttributeStudioEngine.WriteStatus(_player, _state.LiveSession, _state.Ledger, sharpness: (short)d) && _state.LiveSession is not null)
                    WarnLiveWriteFailed();
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }
        };
        var moraleNud = new NumericUpDown { Minimum = 1, Maximum = 20, Value = _player.Morale, FormatString = "0", Width = 64, Height = 30, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = !_state.IsDisconnectedLiveWorld };
        moraleNud.ValueChanged += (_, _) =>
        {
            if (_rebuilding || !moraleNud.IsAttachedToVisualTree()) return;
            if (moraleNud.Value is decimal d)
            {
                if (GuardDisconnectedLive()) { _rebuilding = true; moraleNud.Value = _player.Morale; _rebuilding = false; return; }
                if (!AttributeStudioEngine.WriteStatus(_player, _state.LiveSession, _state.Ledger, morale: (byte)d) && _state.LiveSession is not null)
                    WarnLiveWriteFailed();
                _state.NotifyLedgerMutated();
                refreshStudioIndicators?.Invoke();
            }
        };

        var bioQuickFitBtn = new Button { Content = Loc.T("100% Condition & Sharpness", "100% Thể lực & Cảm giác"), Classes = { "chip" }, Height = 26, IsEnabled = !_state.IsDisconnectedLiveWorld };
        bioQuickFitBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            bool ok = AttributeStudioEngine.WriteStatus(_player, _state.LiveSession, _state.Ledger, condition: 10000, sharpness: 10000);
            if (!ok && _state.LiveSession is not null) { WarnLiveWriteFailed(); return; }
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Condition & Match Sharpness maximized.", "Đã đưa thể lực & cảm giác bóng lên 100%."));
            BuildUi();
        };
        var bioMaxMoraleBtn = new Button { Content = Loc.T("Max Morale (20)", "Tinh thần tối đa (20)"), Classes = { "chip" }, Height = 26, IsEnabled = !_state.IsDisconnectedLiveWorld };
        bioMaxMoraleBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            bool ok = AttributeStudioEngine.WriteStatus(_player, _state.LiveSession, _state.Ledger, morale: 20);
            if (!ok && _state.LiveSession is not null) { WarnLiveWriteFailed(); return; }
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Morale set to 20/20.", "Đã đặt tinh thần tối đa 20/20."));
            BuildUi();
        };
        var bioHalvePriceBtn = new Button { Content = Loc.T("Halve Asking Price (-50%)", "Giảm 50% giá chuyển nhượng"), Classes = { "chip" }, Height = 26, IsEnabled = askingPriceWritable };
        bioHalvePriceBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            int nextPrice = Math.Max(0, _player.AskingPriceEur / 2);
            if (_state.LiveSession is { } sess && !sess.WritePlayerStatus(_player, _state.Ledger, askingPriceEur: nextPrice))
            {
                _state.NotifyToast(Loc.T("Asking price offset is unmapped in this FM27 build.", "Offset giá bán chưa ánh xạ cho bản FM27 này."), isWarning: true);
                return;
            }
            if (_state.LiveSession is null && _state.CanEditSandbox) AttributeStudioEngine.WriteStatus(_player, null, _state.Ledger, askingPriceEur: nextPrice);
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Asking price halved.", "Đã giảm 50% giá bán cầu thủ."));
            BuildUi();
        };

        double repStars = Math.Clamp(Math.Max(_player.HomeRep, _player.CurrentRep) / 2000.0, 0.5, 5.0);
        bool repWritable = !_state.IsDisconnectedLiveWorld && (_state.LiveSession is not { } lsRep || (lsRep.Abi.PlayerHomeRep > 0 && lsRep.Abi.PlayerCurRep > 0 && lsRep.Abi.PlayerWorldRep > 0));
        var homeRepNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.HomeRep, FormatString = "0", Width = 86, Height = 30, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = repWritable };
        var curRepNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.CurrentRep, FormatString = "0", Width = 86, Height = 30, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = repWritable };
        var worldRepNud = new NumericUpDown { Minimum = 0, Maximum = 10000, Increment = 250, Value = _player.WorldRep, FormatString = "0", Width = 86, Height = 30, ShowButtonSpinner = false, HorizontalContentAlignment = HorizontalAlignment.Center, IsEnabled = repWritable };

        void BindRepBox(NumericUpDown nud, Func<short> getter, Func<short, bool> writer)
        {
            nud.ValueChanged += (_, _) =>
            {
                if (_rebuilding || !nud.IsAttachedToVisualTree()) return;
                if (nud.Value is decimal d)
                {
                    if (GuardDisconnectedLive()) { _rebuilding = true; nud.Value = getter(); _rebuilding = false; return; }
                    short nextVal = (short)d;
                    if (nextVal != getter() && !writer(nextVal) && _state.LiveSession is not null)
                    {
                        WarnLiveWriteFailed();
                        _rebuilding = true; nud.Value = getter(); _rebuilding = false;
                        return;
                    }
                    _state.NotifyLedgerMutated();
                    refreshStudioIndicators?.Invoke();
                }
            };
        }
        BindRepBox(homeRepNud, () => _player.HomeRep, v => AttributeStudioEngine.WriteReputation(_player, _state.LiveSession, _state.Ledger, homeRep: v));
        BindRepBox(curRepNud, () => _player.CurrentRep, v => AttributeStudioEngine.WriteReputation(_player, _state.LiveSession, _state.Ledger, currentRep: v));
        BindRepBox(worldRepNud, () => _player.WorldRep, v => AttributeStudioEngine.WriteReputation(_player, _state.LiveSession, _state.Ledger, worldRep: v));

        var syncRepBtn = new Button
        {
            Content = Loc.T($"Sync Rep to CA (~{repStars:0.0}★)", $"Khớp Danh tiếng theo CA (~{repStars:0.0}★)"),
            Classes = { "chip" },
            Height = 26,
            IsEnabled = repWritable,
        };
        syncRepBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            short h = (short)Math.Clamp(_player.Ca * 46, 1500, 9500);
            short c = (short)Math.Clamp(_player.Ca * 44, 1400, 9300);
            short w = (short)Math.Clamp(_player.Ca * 38, 1000, 9000);
            if (h == _player.HomeRep && c == _player.CurrentRep && w == _player.WorldRep) return;
            bool ok = AttributeStudioEngine.WriteReputation(_player, _state.LiveSession, _state.Ledger, h, c, w);
            if (!ok && _state.LiveSession is not null) { WarnLiveWriteFailed(); return; }
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T($"Reputation synced to CA ({h}/{c}/{w}).", $"Đã khớp Danh tiếng FM27 theo CA ({h}/{c}/{w})."));
            BuildUi();
        };

        var fitnessCardBody = new StackPanel
        {
            Spacing = 9,
            Children =
            {
                MetricBar.Row(Loc.T("Condition", "Thể lực thi đấu"), _player.Condition / 100.0, $"{_player.Condition / 100.0:0.0}%", 100, OriginTheme.ScoreBrush(_player.Condition / 100.0), 145),
                MetricBar.Row(Loc.T("Match Sharpness", "Cảm giác bóng"), _player.MatchSharpness / 100.0, $"{_player.MatchSharpness / 100.0:0.0}%", 100, OriginTheme.ScoreBrush(_player.MatchSharpness / 100.0), 145),
                MetricBar.Row(Loc.T("Morale", "Tinh thần"), _player.Morale, $"{_player.Morale}/20", 20, OriginTheme.AttrBrush(_player.Morale), 145),
                OriginTheme.SectionDivider(),
                new WrapPanel
                {
                    ItemSpacing = 12,
                    LineSpacing = 8,
                    Children =
                    {
                        LabeledBox(Loc.T("Condition (0–10000)", "Thể lực"), condNud),
                        LabeledBox(Loc.T("Sharpness (0–10000)", "Cảm giác bóng"), sharpNud),
                        LabeledBox(Loc.T("Morale (1–20)", "Tinh thần"), moraleNud),
                    },
                },
                new WrapPanel { ItemSpacing = 8, LineSpacing = 6, Children = { bioQuickFitBtn, bioMaxMoraleBtn, bioHalvePriceBtn } },
                OriginTheme.SectionDivider(),
                new WrapPanel
                {
                    ItemSpacing = 10,
                    LineSpacing = 8,
                    Children =
                    {
                        LabeledBox(Loc.T("Home Rep (0–10000)", "Danh tiếng trong nước"), homeRepNud),
                        LabeledBox(Loc.T("Current Rep", "Danh tiếng hiện tại"), curRepNud),
                        LabeledBox(Loc.T("World Rep", "Danh tiếng thế giới"), worldRepNud),
                    },
                },
                syncRepBtn,
            },
        };

        var bioLeftColumn = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                OriginTheme.Card(Loc.T("Club Contract (FM27)", "Hợp đồng CLB (FM27)"), contractCardBody, expiryHeaderPillHost),
                OriginTheme.Card(Loc.T("Fitness & Morale", "Thể trạng & Tinh thần"), fitnessCardBody),
            },
        };

        var currentArchetype = PersonalityClassifier.Classify(_player);
        var presetCombo = new ComboBox
        {
            ItemsSource = PersonalityPresetCatalog.All,
            SelectedItem = PersonalityPresetCatalog.FindByNameEn(currentArchetype.NameEn) ?? PersonalityPresetCatalog.All[0],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Height = 32,
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PersonalityPreset>((pr, _) =>
            {
                if (pr is null) return new TextBlock();
                string title = Loc.IsVi ? $"{pr.NameVi} ({pr.NameEn})" : pr.NameEn;
                return new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        OriginTheme.Pill(pr.TierBadge, new SolidColorBrush(Color.Parse(pr.ColorHex)), 10),
                        new TextBlock { Text = title, FontSize = OriginTheme.TypeBody, VerticalAlignment = VerticalAlignment.Center },
                    },
                };
            }),
        };

        var applyPresetBtn = new Button
        {
            Content = Loc.T("Apply Preset", "Áp dụng tính cách"),
            Height = 32,
            Classes = { "accent" },
        };

        var presetGuideCard = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderThickness = new Thickness(3, 1, 1, 1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 10),
        };

        void RefreshPresetGuide()
        {
            if (presetCombo.SelectedItem is not PersonalityPreset pr) return;
            var col = Color.Parse(pr.ColorHex);
            presetGuideCard.BorderBrush = new SolidColorBrush(col, 0.72);

            var statPill = OriginTheme.Pill(
                Loc.T($"Pro {pr.Professionalism} · Det {pr.Determination} · Ldr {pr.Leadership} · Press {pr.Pressure}",
                      $"CN {pr.Professionalism} · QT {pr.Determination} · LĐ {pr.Leadership} · Áp lực {pr.Pressure}"),
                OriginTheme.AccentCyan, 10);
            Grid.SetColumn(statPill, 1);

            var guideBody = new StackPanel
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
                            new TextBlock
                            {
                                Text = Loc.T($"{pr.NameEn} — In-Game Impact", $"{pr.NameVi} — Tác dụng trong game"),
                                FontSize = OriginTheme.TypeBody,
                                FontWeight = FontWeight.Bold,
                                Foreground = new SolidColorBrush(col),
                                VerticalAlignment = VerticalAlignment.Center,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                            },
                            statPill,
                        },
                    },
                    new TextBlock
                    {
                        Text = $"• {Loc.T("Training & Growth:", "Tập luyện & Phát triển:")} {(Loc.IsVi ? pr.TrainingImpactVi : pr.TrainingImpactEn)}",
                        FontSize = OriginTheme.TypeSm,
                        Foreground = OriginTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new TextBlock
                    {
                        Text = $"• {Loc.T("Match & Pressure:", "Thi đấu & Áp lực:")} {(Loc.IsVi ? pr.MatchImpactVi : pr.MatchImpactEn)}",
                        FontSize = OriginTheme.TypeSm,
                        Foreground = OriginTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new TextBlock
                    {
                        Text = $"• {Loc.T("Dressing Room & Loyalty:", "Phòng thay đồ & Hợp đồng:")} {(Loc.IsVi ? pr.DressingRoomImpactVi : pr.DressingRoomImpactEn)}",
                        FontSize = OriginTheme.TypeSm,
                        Foreground = OriginTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
            };

            string? caution = Loc.IsVi ? pr.CautionVi : pr.CautionEn;
            if (!string.IsNullOrWhiteSpace(caution))
            {
                guideBody.Children.Add(new TextBlock
                {
                    Text = $"! {Loc.T("Note:", "Lưu ý:")} {caution}",
                    FontSize = OriginTheme.TypeSm,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.AccentAmber,
                    TextWrapping = TextWrapping.Wrap,
                });
            }

            presetGuideCard.Child = guideBody;
        }

        presetCombo.SelectionChanged += (_, _) => RefreshPresetGuide();
        RefreshPresetGuide();

        applyPresetBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            if (presetCombo.SelectedItem is not PersonalityPreset pr) return;
            _state.Ledger.BeginBatch();
            try
            {
                PersonalityPresetCatalog.Apply(
                    _player,
                    pr,
                    (a, v) => AttributeStudioEngine.WriteAttr(_player, a, v, _state.LiveSession, _state.Ledger),
                    (pt, v) => AttributeStudioEngine.WritePersonality(_player, pt, v, _state.LiveSession, _state.Ledger));
            }
            finally
            {
                _state.Ledger.EndBatch();
            }
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T($"Applied {pr.NameEn} personality.", $"Đã áp dụng tính cách {pr.NameVi}."));
            BuildUi();
        };

        presetGuideCard.IsVisible = false;
        var toggleGuideBtn = new Button
        {
            Content = Loc.T("▸ In-Game Effects", "▸ Xem tác dụng"),
            Classes = { "chip" },
            Height = 24,
            FontSize = 10.5,
            Foreground = OriginTheme.AccentCyan,
        };
        toggleGuideBtn.Click += (_, _) =>
        {
            presetGuideCard.IsVisible = !presetGuideCard.IsVisible;
            toggleGuideBtn.Content = presetGuideCard.IsVisible
                ? Loc.T("▾ Hide Effects", "▾ Ẩn tác dụng")
                : Loc.T("▸ In-Game Effects", "▸ Xem tác dụng");
        };

        var presetSelectorRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8 };
        presetSelectorRow.Children.Add(presetCombo);
        Grid.SetColumn(toggleGuideBtn, 1);
        presetSelectorRow.Children.Add(toggleGuideBtn);
        Grid.SetColumn(applyPresetBtn, 2);
        presetSelectorRow.Children.Add(applyPresetBtn);

        var presetContainer = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("QUICK PERSONALITY PRESET", "CHỌN MẪU TÍNH CÁCH NHANH"),
                    FontSize = 10,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.6,
                    Foreground = OriginTheme.AccentCyan,
                },
                presetSelectorRow,
                presetGuideCard,
                OriginTheme.SectionDivider(),
            },
        };
        persPanel.Children.Insert(1, presetContainer);

        var bioLeftHost = new Border
        {
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(1),
            Child = bioLeftColumn,
        };
        var bioGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("1.18*,0.95*"), ColumnSpacing = 14, Margin = new Thickness(0, 8, 0, 0) };
        bioGrid.Children.Add(bioLeftHost);
        var persCard = OriginTheme.Card(Loc.T("Hidden Personality & Leadership (10)", "Tính cách ẩn & Lãnh đạo (10 chỉ số)"), persPanel, persCardHeaderHost);
        Grid.SetColumn(persCard, 1);
        bioGrid.Children.Add(persCard);
        OriginTheme.WireSoftFocusColumns(bioLeftHost, persCard);

        double techAvg = (isGk
            ? EnumCatalog.GoalkeeperAttrs
            : EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Technical)).Average(a => _player.GetAttr(a));
        double mentAvg = EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Mental).Average(a => _player.GetAttr(a));
        double physAvg = EnumCatalog.StandardPlayerAttrs.Where(a => EnumCatalog.CategoryOf(a) == AttrCategory.Physical).Average(a => _player.GetAttr(a));

        var kpiGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 10 };
        kpiGrid.Children.Add(OriginTheme.KpiTile(isGk ? Loc.T("Goalkeeping Avg", "TB Thủ môn") : Loc.T("Technical Avg", "TB Kỹ thuật"), $"{techAvg:0.0}", OriginTheme.ScoreBrush(techAvg * 5.0)));
        var kpi2 = OriginTheme.KpiTile(Loc.T("Mental Avg", "TB Tinh thần"), $"{mentAvg:0.0}", OriginTheme.ScoreBrush(mentAvg * 5.0));
        Grid.SetColumn(kpi2, 1); kpiGrid.Children.Add(kpi2);
        var kpi3 = OriginTheme.KpiTile(Loc.T("Physical Avg", "TB Thể chất"), $"{physAvg:0.0}", OriginTheme.ScoreBrush(physAvg * 5.0));
        Grid.SetColumn(kpi3, 2); kpiGrid.Children.Add(kpi3);
        Grid.SetColumn(kpiPersHost, 3); kpiGrid.Children.Add(kpiPersHost);

        var profileRadar = new HexRadarChart
        {
            Axes = isGk
                ? [Loc.T("Reflexes", "Phản xạ"), Loc.T("Handling", "Bắt bóng"), Loc.T("Aerial", "Không chiến"), Loc.T("1v1", "1 đối 1"), Loc.T("Kicking", "Phát bóng"), Loc.T("Command", "Chỉ huy")]
                : [Loc.T("Pace", "Tốc độ"), Loc.T("Shooting", "Dứt điểm"), Loc.T("Passing", "Chuyền"), Loc.T("Dribbling", "Rê bóng"), Loc.T("Mental", "Tinh thần"), Loc.T("Physical", "Thể chất")],
            PrimaryValues = isGk
                ? [_player.GetAttr(Attr.Reflexes), _player.GetAttr(Attr.Handling), _player.GetAttr(Attr.AerialReach), _player.GetAttr(Attr.OneOnOnes), _player.GetAttr(Attr.Kicking), _player.GetAttr(Attr.CommandOfArea)]
                : [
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

        var traitActionRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Bottom,
            Children = { suggestTopBtn, removeConflictsBtn, clearTraitsBtn },
        };
        var traitTopRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        traitTopRow.Children.Add(traitContextRow);
        Grid.SetColumn(traitActionRow, 1);
        traitTopRow.Children.Add(traitActionRow);

        var traitSearchRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { traitCatCombo, traitsSearch },
        };
        var traitFilterRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        traitFilterRow.Children.Add(filterChipsWrap);
        Grid.SetColumn(traitSearchRow, 1);
        traitFilterRow.Children.Add(traitSearchRow);

        var traitsTabBody = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                traitSyncBannerHost,
                traitTopRow,
                traitFilterRow,
                ownedStripHost,
                traitsClustersHost,
            },
        };

        var quickBoostAllBtn = new Button { Content = Loc.T("+2 All Attributes", "+2 Toàn bộ chỉ số"), Classes = { "chip" }, Height = 26 };
        quickBoostAllBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            int count = MassEditEngine.ApplyBatch([_player], MassEditActionKind.BoostAllAttributes, 2, _state.LiveSession?.Abi, _state.Ledger, allowSandboxFallback: _state.CanEditSandbox);
            if (count == 0) { WarnLiveWriteFailed(); return; }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Boosted all attributes by +2.", "Đã tăng +2 toàn bộ chỉ số."));
            BuildUi();
        };
        var quickMentalBtn = new Button { Content = Loc.T("Peak Mentals (18+)", "Tinh thần 18+"), Classes = { "chip" }, Height = 26 };
        quickMentalBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            var targets = EnumCatalog.StandardPlayerAttrs.Where(x => EnumCatalog.CategoryOf(x) == AttrCategory.Mental && _player.GetAttr(x) < 18).ToArray();
            int written = 0;
            _state.Ledger.BeginBatch();
            try
            {
                foreach (Attr a in targets)
                {
                    if (AttributeStudioEngine.WriteAttr(_player, a, 18, _state.LiveSession, _state.Ledger))
                        written++;
                }
            }
            finally { _state.Ledger.EndBatch(); }
            if (targets.Length > 0 && written == 0 && _state.LiveSession is not null) { WarnLiveWriteFailed(); return; }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Mental attributes boosted to 18+.", "Đã nâng các chỉ số Tinh thần lên 18+."));
            BuildUi();
        };
        var quickPhysicalBtn = new Button { Content = Loc.T("Peak Physicals (18+)", "Thể chất 18+"), Classes = { "chip" }, Height = 26 };
        quickPhysicalBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            var targets = EnumCatalog.StandardPlayerAttrs.Where(x => EnumCatalog.CategoryOf(x) == AttrCategory.Physical && _player.GetAttr(x) < 18).ToArray();
            int written = 0;
            _state.Ledger.BeginBatch();
            try
            {
                foreach (Attr a in targets)
                {
                    if (AttributeStudioEngine.WriteAttr(_player, a, 18, _state.LiveSession, _state.Ledger))
                        written++;
                }
            }
            finally { _state.Ledger.EndBatch(); }
            if (targets.Length > 0 && written == 0 && _state.LiveSession is not null) { WarnLiveWriteFailed(); return; }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T("Physical attributes boosted to 18+.", "Đã nâng các chỉ số Thể chất lên 18+."));
            BuildUi();
        };
        var focusRole = topRoles.Count > 0 ? topRoles[0].Role : RoleCatalog.All[0];
        var focusRoleBtn = new Button
        {
            Content = Loc.T($"Focus Role Budget ({focusRole.ShortLabel})", $"Dồn điểm {focusRole.ShortLabel}"),
            Classes = { "chip" },
            Height = 26,
            Foreground = OriginTheme.AccentCyan,
        };
        focusRoleBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            var res = AttributeStudioEngine.RebalanceForRole(_player, focusRole, _state.LiveSession, _state.Ledger);
            if (res.AttrsRaised == 0 && res.AttrsLowered == 0 && res.PointsShifted > 0 && _state.LiveSession is not null)
            {
                WarnLiveWriteFailed();
                return;
            }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            string msg = (res.AttrsRaised > 0 || res.AttrsLowered > 0)
                ? Loc.T(
                    $"Shifted {res.PointsShifted} pts into {focusRole.ShortLabel} (Rec CA {res.RecommendedCaBefore}→{res.RecommendedCaAfter}).",
                    $"Đã dồn {res.PointsShifted} điểm vào {focusRole.ShortLabel} (CA gợi ý {res.RecommendedCaBefore}→{res.RecommendedCaAfter}).")
                : Loc.T($"{focusRole.ShortLabel} key attributes are already optimized.", $"Chỉ số {focusRole.ShortLabel} đã được tối ưu sẵn.");
            _state.NotifyToast(msg);
            BuildUi();
        };

        var attrPresetBar = new WrapPanel
        {
            ItemSpacing = 8,
            LineSpacing = 6,
            Children =
            {
                new TextBlock { Text = Loc.T("Quick Presets:", "Tăng nhanh:"), FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                focusRoleBtn, quickBoostAllBtn, quickMentalBtn, quickPhysicalBtn,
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

        var attrTab = new TabItem { Content = new StackPanel { Spacing = 10, Margin = new Thickness(0, 8, 0, 0), Children = { kpiGrid, topOverviewSplit, attrToolbar, attrGrid } } };
        var posTab = new TabItem { Content = posSplit };
        var bioTab = new TabItem { Content = bioGrid };
        var traitsTab = new TabItem { Content = new ScrollViewer { Margin = new Thickness(0, 8, 0, 0), Content = OriginTheme.Card(Loc.T("Toggle Player Traits", "Bật/tắt Traits sở hữu"), traitsTabBody, traitCountBadge) } };
        var notesTab = new TabItem
        {
            Header = Loc.T("Bio & Notes", "Tiểu sử & Ghi chú"),
            Content = new StackPanel
            {
                Margin = new Thickness(0, 8, 0, 0),
                Children =
                {
                    OriginTheme.Card(Loc.T("Origin Biography, Mentors & Scouting Notes", "Tiểu sử, Hình mẫu liên quan & Ghi chú tuyển trạch"), new StackPanel
                    {
                        Spacing = 10,
                        Children = { notesTagBar, notesBox, notesStatus },
                    }),
                },
            },
        };

        var recCaHost = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var syncRecCaBtn = new Button
        {
            Content = Loc.T("Sync CA → Rec", "Khớp CA → Gợi ý"),
            Classes = { "chip" },
            Height = 24,
            FontSize = 11,
            Foreground = OriginTheme.AccentCyan,
        };
        syncRecCaBtn.Click += (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            short targetCa = (short)AttributeStudioEngine.EstimateRecommendedCa(_player);
            short targetPa = Math.Max(_player.Pa, targetCa);
            if (targetCa == _player.Ca && targetPa == _player.Pa) return;
            bool ok;
            _state.Ledger.BeginBatch();
            try { ok = AttributeStudioEngine.WriteAbilities(_player, targetCa, targetPa, _state.LiveSession, _state.Ledger); }
            finally { _state.Ledger.EndBatch(); }
            if (!ok && _state.LiveSession is not null) { WarnLiveWriteFailed(); return; }
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            _state.NotifyToast(Loc.T($"Synced CA to {targetCa} (PA {targetPa}).", $"Đã khớp CA = {targetCa} (PA {targetPa})."));
            BuildUi();
        };

        void RefreshStudioAndTabBadges()
        {
            int rca = AttributeStudioEngine.EstimateRecommendedCa(_player);
            int diff = rca - _player.Ca;
            IBrush rcaBrush = Math.Abs(diff) <= 5
                ? OriginTheme.AccentEmerald
                : (diff > 5 ? OriginTheme.AccentCyan : OriginTheme.AccentAmber);
            recCaHost.Content = OriginTheme.Pill(Loc.T($"Rec CA: {rca}", $"CA gợi ý: {rca}"), rcaBrush, 11);
            syncRecCaBtn.IsVisible = rca != _player.Ca;

            string prefix = _player.DisplayName + ":";
            var playerPatches = _state.Ledger.PendingPatches
                .Where(p => p.Summary.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();

            int attrDirty = 0, posDirty = 0, bioDirty = 0, traitDirty = 0;
            foreach (var p in playerPatches)
            {
                if (p.Summary.Contains("Trait", StringComparison.OrdinalIgnoreCase))
                    traitDirty++;
                else if (p.Summary.Contains("Pos Preset", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains($": {Attr.LeftFoot} ", StringComparison.Ordinal)
                    || p.Summary.Contains($": {Attr.RightFoot} ", StringComparison.Ordinal)
                    || Enum.GetValues<PositionSlot>().Any(sl => p.Summary.Contains($": {sl} ", StringComparison.Ordinal)))
                    posDirty++;
                else if (p.Summary.Contains("Wage", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains("Contract", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains("Price", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains("Morale", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains("Condition", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains("Sharpness", StringComparison.OrdinalIgnoreCase)
                    || p.Summary.Contains("Personality", StringComparison.OrdinalIgnoreCase)
                    || Enum.GetValues<PersonalityTrait>().Any(pt => p.Summary.Contains($": {pt} ", StringComparison.Ordinal)))
                    bioDirty++;
                else
                    attrDirty++;
            }

            string Dot(int n) => n > 0 ? $" •{n}" : "";
            attrTab.Header = Loc.T("Attributes & Abilities", "Chỉ số & CA/PA") + Dot(attrDirty);
            posTab.Header = Loc.T("Positions & Feet", "Vị trí & Chân thuận") + Dot(posDirty);
            bioTab.Header = Loc.T("Bio & Personality", "Hợp đồng & Tính cách") + Dot(bioDirty);
            traitsTab.Header = Loc.T($"Player Traits ({EnumCatalog.AllTraits.Count})", $"Tuyệt kỹ / Traits ({EnumCatalog.AllTraits.Count})") + Dot(traitDirty);
        }
        refreshStudioIndicators = RefreshStudioAndTabBadges;
        RefreshStudioAndTabBadges();

        var tabs = new TabControl();
        tabs.Items.Add(attrTab);
        tabs.Items.Add(posTab);
        tabs.Items.Add(bioTab);
        tabs.Items.Add(traitsTab);
        tabs.Items.Add(notesTab);
        tabs.SelectedIndex = Math.Clamp(_selectedTabIndex, 0, tabs.Items.Count - 1);
        tabs.SelectionChanged += (_, e) =>
        {
            if (!ReferenceEquals(e.Source, tabs)) return;
            if (tabs.SelectedIndex >= 0) _selectedTabIndex = tabs.SelectedIndex;
            if (tabs.SelectedIndex == 3 && !_rebuilding)
                _syncAndRefreshTraits?.Invoke();
        };

        IBrush playerAccent = OriginTheme.ScoreBrush(_player.Ca / 2.0);
        var heroGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 14 };
        heroGrid.Children.Add(new PlayerPortraitControl(_player, playerAccent, 68, showPositionBadge: true));

        var heroTitleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = _player.DisplayName, FontSize = 19, FontWeight = FontWeight.Black, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                OriginTheme.Pill(_player.PrimaryPositionCode(), OriginTheme.AccentCyan, 11.5),
            },
        };
        if (_player.SquadNumber is >= 1 and <= 99)
            heroTitleRow.Children.Add(OriginTheme.Pill($"#{_player.SquadNumber}", OriginTheme.AccentEmerald, 11.5));

        string heroContractSummary = _player.AskingPriceEur > 0
            ? $"€{_player.AskingPriceEur / 1_000_000.0:0.0}M · €{_player.WageWeeklyEur:N0}/w · {Loc.T("Exp", "HĐ")} {_player.ContractExpiry.Year}"
            : $"€{_player.WageWeeklyEur:N0}/w · {Loc.T("Exp", "HĐ")} {_player.ContractExpiry.Year}";

        var heroMiddle = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                heroTitleRow,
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
                        heroFootHost,
                        OriginTheme.Pill(heroContractSummary, OriginTheme.AccentAmber, 11),
                    },
                },
                new WrapPanel
                {
                    ItemSpacing = 8,
                    LineSpacing = 4,
                    Children =
                    {
                        new TextBlock { Text = "CA:", FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextMuted },
                        caBox,
                        new TextBlock { Text = "PA:", FontSize = 12, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Foreground = OriginTheme.TextMuted, Margin = new Thickness(4, 0, 0, 0) },
                        paBox,
                        recCaHost,
                        syncRecCaBtn,
                        _statusLabel,
                    },
                },
            },
        };
        Grid.SetColumn(heroMiddle, 1);
        heroGrid.Children.Add(heroMiddle);

        var cloneDnaBtn = new Button { Content = Loc.T("Clone DNA…", "Chép DNA…"), Height = 30 };
        cloneDnaBtn.Click += async (_, _) =>
        {
            if (GuardDisconnectedLive()) return;
            try { await OpenCloneDnaDialogAsync(); }
            catch (Exception ex) { _state.NotifyToast(Loc.T($"Clone DNA dialog error: {ex.Message}", $"Lỗi chép DNA: {ex.Message}"), isWarning: true); }
        };

        var pinCompareBtn = new Button { Content = Loc.T("Pin A/B", "Ghim A/B"), Height = 30 };
        pinCompareBtn.Click += (_, _) =>
        {
            _state.PinForCompare(_player);
            _state.NotifyToast(Loc.T($"Pinned {_player.DisplayName} to Compare Tray.", $"Đã ghim {_player.DisplayName} vào khay so sánh A/B."));
            _statusLabel.Text = Loc.T("Pinned to global Compare Tray.", "Đã ghim vào khay so sánh A/B.");
        };

        var heroActions = new WrapPanel
        {
            MaxWidth = 445,
            ItemSpacing = 6,
            LineSpacing = 6,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { healBtn, maxPotBtn, makeWkBtn, cloneDnaBtn, freezeBtn, compareVsBtn, pinCompareBtn, addShortlistBtn },
        };
        if (_onTestInXi is { } testInXiCb)
        {
            var testXiBtn = new Button { Content = Loc.T("Test in XI", "Thử vào XI"), Height = 30 };
            testXiBtn.Click += (_, _) => testInXiCb(_player);
            heroActions.Children.Insert(4, testXiBtn);
        }
        Grid.SetColumn(heroActions, 2);
        heroGrid.Children.Add(heroActions);

        var scrollViewer = new ScrollViewer
        {
            Offset = savedOffset,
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
        Content = scrollViewer;
    }

    async Task CompareWithRivalAsync()
    {
        var topRole = RoleEvaluator.TopRoles(_player, 1).FirstOrDefault()?.Role ?? RoleCatalog.All[0];
        PositionSlot primarySlot = RoleEvaluator.BestSlotForRole(_player, topRole);
        var rivals = _state.World.Players
            .Where(p => p.Id != _player.Id && p.GetPos(primarySlot) >= 13)
            .OrderByDescending(p => p.Ca)
            .Take(25)
            .ToArray();
        if (rivals.Length == 0)
        {
            _state.NotifyToast(Loc.T("No suitable positional rival found in database.", "Không tìm thấy cầu thủ cùng vị trí phù hợp để so sánh."), isWarning: true);
            return;
        }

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

    async Task OpenCloneDnaDialogAsync()
    {
        if (TopLevel.GetTopLevel(this) is not Window owner) return;
        bool vi = Loc.IsVi;

        var searchBox = new TextBox
        {
            Watermark = Loc.T("Search source idol / template player…", "Tìm cầu thủ mẫu để chép DNA…"),
            Height = 32,
        };
        var list = new ListBox { MaxHeight = 210 };
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
        {
            if (p is null) return new TextBlock();
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
            row.Children.Add(new PlayerPortraitControl(p, OriginTheme.ScoreBrush(p.Ca / 2.0), 24, showPositionBadge: false));
            var txt = new TextBlock
            {
                Text = $"{p.DisplayName} · {p.ClubName} · {p.PrimaryPositionCode()}",
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = OriginTheme.TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetColumn(txt, 1);
            row.Children.Add(txt);
            var stats = new TextBlock
            {
                Text = $"CA {p.Ca}/PA {p.Pa}",
                FontSize = 11.5,
                FontWeight = FontWeight.SemiBold,
                Foreground = OriginTheme.AccentCyan,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(stats, 2);
            row.Children.Add(stats);
            return row;
        });

        void RefreshList(string q)
        {
            var items = _state.World.Players
                .Where(p => p.Id != _player.Id
                    && (string.IsNullOrWhiteSpace(q)
                        || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || p.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(p => p.Ca)
                .Take(30)
                .ToArray();
            list.ItemsSource = items;
            if (items.Length > 0) list.SelectedIndex = 0;
        }
        OriginTheme.BindDebouncedTextChanged(searchBox, () => RefreshList(searchBox.Text ?? ""));
        RefreshList("");

        var chkRole = new CheckBox { IsChecked = true, Content = Loc.T("Role Key Attributes (scaled to Target PA)", "Chỉ số chủ chốt theo Vai trò (tỉ lệ theo PA)") };
        var chkHidden = new CheckBox { IsChecked = true, Content = Loc.T("Hidden Mentals (Consistency, Imp. Matches, Versatility…)", "Chỉ số ẩn (Ổn định, Trận lớn, Đa năng…)") };
        var chkPers = new CheckBox { IsChecked = true, Content = Loc.T("Personality (8 Hidden Traits + Determination)", "Tính cách (8 chỉ số ẩn + Quyết tâm)") };
        var chkTraits = new CheckBox { IsChecked = true, Content = Loc.T("Non-Conflicting Player Traits (skip clashes)", "Tuyệt kỹ tương thích (tự bỏ qua trait xung đột)") };

        var previewLabel = new TextBlock
        {
            FontSize = 11.5,
            Foreground = OriginTheme.TextSecondary,
            TextWrapping = TextWrapping.Wrap,
        };
        void RefreshPreview()
        {
            if (list.SelectedItem is not PlayerEntity src)
            {
                previewLabel.Text = Loc.T("Select a source player above.", "Hãy chọn cầu thủ mẫu ở danh sách trên.");
                return;
            }
            var topRole = RoleEvaluator.TopRoles(src, 1).FirstOrDefault()?.Role;
            double scale = Math.Clamp((double)Math.Max(_player.Pa, _player.Ca) / Math.Max((int)src.Pa, 100), 0.72, 1.05);
            int owned = src.OwnedTraits().Count;
            previewLabel.Text = Loc.T(
                $"Source: {src.DisplayName} ({topRole?.ShortLabel ?? src.PrimaryPositionCode()}, CA {src.Ca}/PA {src.Pa}) · Scale {scale:0.00}x · {owned} trait(s). Atomic Undo/Redo supported.",
                $"Nguồn: {src.DisplayName} ({topRole?.ShortLabel ?? src.PrimaryPositionCode()}, CA {src.Ca}/PA {src.Pa}) · Hệ số {scale:0.00}x · {owned} trait. Hỗ trợ Undo/Redo 1 bước.");
        }
        list.SelectionChanged += (_, _) => RefreshPreview();
        RefreshPreview();

        var cancelBtn = new Button { Content = Loc.T("Cancel", "Hủy"), Height = 30 };
        var applyBtn = new Button { Content = Loc.T("Clone DNA", "Áp dụng Chép DNA"), Classes = { "accent" }, Height = 30, IsEnabled = list.SelectedItem is PlayerEntity };
        list.SelectionChanged += (_, _) => applyBtn.IsEnabled = list.SelectedItem is PlayerEntity;
        var dlg = new Window
        {
            Title = Loc.T($"Surgical DNA Clone -> {_player.DisplayName}", $"Chép DNA chọn lọc -> {_player.DisplayName}"),
            Width = 560,
            SizeToContent = SizeToContent.Height,
            Background = OriginTheme.CanvasBg,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 10,
                Children =
                {
                    searchBox,
                    list,
                    OriginTheme.Card(Loc.T("DNA Layers to Transfer", "Các lớp DNA muốn sao chép"), new StackPanel
                    {
                        Spacing = 6,
                        Children = { chkRole, chkHidden, chkPers, chkTraits, previewLabel },
                    }),
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children = { cancelBtn, applyBtn },
                    },
                },
            },
        };
        cancelBtn.Click += (_, _) => dlg.Close();
        applyBtn.Click += (_, _) =>
        {
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before editing.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi chỉnh sửa."), isWarning: true);
                return;
            }
            if (_state.IsDisconnectedLiveWorld)
            {
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T($"{gameName} disconnected — reconnect before editing.", $"Đã mất kết nối {gameName} — kết nối lại trước khi sửa."), isWarning: true);
                return;
            }
            if (list.SelectedItem is not PlayerEntity src) return;
            var opts = new CloneDnaOptions(
                RoleKeyAttrsScaledToPa: chkRole.IsChecked == true,
                HiddenMentals: chkHidden.IsChecked == true,
                Personality: chkPers.IsChecked == true,
                NonConflictingTraits: chkTraits.IsChecked == true);
            var res = AttributeStudioEngine.ClonePlayerDna(_player, src, opts, _state.LiveSession, _state.Ledger);
            _state.NotifyTacticsChanged();
            _state.NotifyLedgerMutated();
            dlg.Close();
            _state.NotifyToast(Loc.T(
                $"Cloned DNA from {src.DisplayName}: {res.AttrsChanged} attr · {res.HiddenChanged} hidden · {res.PersonalityChanged} pers · +{res.TraitsAdded} trait(s) ({res.TraitsSkippedForConflict} skipped).",
                $"Đã chép DNA từ {src.DisplayName}: {res.AttrsChanged} chỉ số · {res.HiddenChanged} ẩn · {res.PersonalityChanged} tính cách · +{res.TraitsAdded} trait ({res.TraitsSkippedForConflict} bỏ qua do xung đột)."));
            BuildUi();
        };
        dlg.KeyDown += (_, ke) => { if (ke.Key == Key.Escape) { dlg.Close(); ke.Handled = true; } };
        await dlg.ShowDialog(owner);
    }

    static Control LabeledBox(string lbl, Control c) => new StackPanel
    {
        Spacing = 3,
        Children = { new TextBlock { Text = lbl, FontSize = 11.5, Foreground = OriginTheme.TextMuted }, c },
    };
}
