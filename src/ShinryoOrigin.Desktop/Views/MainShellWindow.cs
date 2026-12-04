using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>Main application shell with live/sandbox loader, unified Ctrl+K search, Undo/Redo, Save, VI/EN, and workspace tabs.</summary>
public sealed class MainShellWindow : Window
{
    public WorkspaceState State { get; }
    readonly Dictionary<int, (Button TabBtn, PlayerProfileEditorView View)> _playerTabs = [];
    readonly StackPanel _railPanel = new() { Spacing = 4, Margin = new Thickness(8, 10) };
    readonly WrapPanel _playerTabStrip = new() { ItemSpacing = 6, LineSpacing = 6, IsVisible = false, Margin = new Thickness(12, 6, 12, 0) };
    readonly ContentControl _sectionHost = new();
    readonly TextBlock _statusText = new() { FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _dirtyBadge = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.AccentAmber, VerticalAlignment = VerticalAlignment.Center };

    int _activeSectionIdx = 3; // Tactics & Data Hub default
    int? _activePlayerId;

    PlayersBrowserView? _playersView;
    ClubsAndWorldView? _clubsView;
    SquadBuilderView? _squadBuilderView;
    TacticsRatingView? _tacticsView;
    ScoutingHubView? _scoutingView;
    LiveToolsView? _liveToolsView;

    public MainShellWindow() : this(new WorkspaceState()) { }

    public MainShellWindow(WorkspaceState state)
    {
        State = state;
        Loc.SetLanguage(state.Preferences.Language);
        OriginTheme.SetMode(state.Preferences.Theme);

        Title = "ShinryoFM27-Origin";
        Width = 1480;
        Height = 920;
        MinWidth = 1080;
        MinHeight = 680;
        Background = OriginTheme.CanvasBg;

        BuildLayout();
        RefreshStatusBar();

        State.WorldReloaded += RefreshStatusBar;
        State.Ledger.Changed += RefreshStatusBar;

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.K && e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                _ = OpenQuickJumpAsync();
                e.Handled = true;
            }
        };
    }

    void BuildLayout()
    {
        // Top Header Bar
        var brandBadge = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#0F2942")),
            BorderBrush = OriginTheme.AccentCyan,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 4),
            Child = new TextBlock
            {
                Text = "SHINRYO FM27 · ORIGIN",
                FontSize = 14,
                FontWeight = FontWeight.Black,
                Foreground = OriginTheme.AccentCyan,
                LetterSpacing = 0.6,
            },
        };

        var searchBtn = new Button { Content = Loc.T("Quick Jump (Ctrl+K)…", "Tìm nhanh cầu thủ / CLB (Ctrl+K)…"), MinWidth = 260, Height = 30 };
        searchBtn.Click += async (_, _) => await OpenQuickJumpAsync();

        var loadLiveBtn = new Button { Content = Loc.T("Attach Live FM27", "Kết nối FM27 đang chạy"), Height = 30, Classes = { "accent" } };
        loadLiveBtn.Click += (_, _) =>
        {
            try
            {
                State.LoadLiveWindows();
                _statusText.Text = State.World.SourceLabel;
            }
            catch (Exception ex)
            {
                _statusText.Text = ex.Message;
            }
        };

        var loadSandboxBtn = new Button { Content = Loc.T("Sandbox Demo", "Dữ liệu Demo"), Height = 30 };
        loadSandboxBtn.Click += (_, _) =>
        {
            State.LoadSandbox();
            _statusText.Text = State.World.SourceLabel;
        };

        var undoBtn = new Button { Content = Loc.T("Undo", "Hoàn tác"), Height = 30 };
        undoBtn.Click += (_, _) => State.Ledger.Undo(State.LiveSession?.Memory);

        var redoBtn = new Button { Content = Loc.T("Redo", "Làm lại"), Height = 30 };
        redoBtn.Click += (_, _) => State.Ledger.Redo(State.LiveSession?.Memory);

        var saveBtn = new Button { Content = Loc.T("Save Edits", "Lưu vào Game"), Height = 30, Classes = { "accent" } };
        saveBtn.Click += (_, _) =>
        {
            int count = State.Ledger.CommitAll(State.LiveSession?.Memory);
            _statusText.Text = Loc.T($"Committed {count} change(s).", $"Đã ghi {count} thay đổi.");
        };

        var langBtn = new Button { Content = Loc.IsVi ? "VI" : "EN", Height = 30, MinWidth = 44 };
        langBtn.Click += (_, _) =>
        {
            var next = Loc.IsVi ? UiLanguage.English : UiLanguage.Vietnamese;
            Loc.SetLanguage(next);
            langBtn.Content = Loc.IsVi ? "VI" : "EN";
            State.Preferences.Language = next;
            State.Preferences.Save();
            RebuildWorkspaceTabs();
        };

        var themeBtn = new Button { Content = OriginTheme.IsDark ? "Dark" : "Light", Height = 30, MinWidth = 56 };
        themeBtn.Click += (_, _) =>
        {
            var next = OriginTheme.IsDark ? UiThemeMode.Light : UiThemeMode.Dark;
            OriginTheme.SetMode(next);
            themeBtn.Content = OriginTheme.IsDark ? "Dark" : "Light";
            State.Preferences.Theme = next;
            State.Preferences.Save();
        };

        var topBar = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(12, 8),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { brandBadge, loadLiveBtn, loadSandboxBtn } },
                    SetCol(searchBtn, 1),
                    SetCol(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { undoBtn, redoBtn, saveBtn, langBtn, themeBtn } }, 2),
                },
            },
        };

        RebuildWorkspaceTabs();

        var rail = new Border
        {
            Width = 200,
            Background = OriginTheme.RailBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = _railPanel,
        };

        var contentArea = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        contentArea.Children.Add(_playerTabStrip);
        Grid.SetRow(_sectionHost, 1);
        contentArea.Children.Add(_sectionHost);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        body.Children.Add(rail);
        Grid.SetColumn(contentArea, 1);
        body.Children.Add(contentArea);

        var statusBar = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(12, 5),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children = { _statusText, SetCol(_dirtyBadge, 1) },
            },
        };

        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Children = { topBar, SetRow(body, 1), SetRow(statusBar, 2) },
        };
    }

    void RebuildWorkspaceTabs()
    {
        _playersView = new PlayersBrowserView(State, OpenPlayerProfile);
        _clubsView = new ClubsAndWorldView(State);
        _squadBuilderView = new SquadBuilderView(State, OpenPlayerProfile, () => SelectSection(3));
        _tacticsView = new TacticsRatingView(State);
        _scoutingView = new ScoutingHubView(State, OpenPlayerProfile);
        _liveToolsView = new LiveToolsView(State);

        _railPanel.Children.Clear();
        (string En, string Vi, int Idx)[] nav =
        [
            ("Players", "Cầu thủ", 0),
            ("Clubs & World", "CLB & Thế giới", 1),
            ("Squad Builder", "Xếp đội hình", 2),
            ("Tactics & Data Hub", "Đánh giá chiến thuật", 3),
            ("Scouting Hub", "Tuyển trạch", 4),
            ("Live Tools", "Công cụ Live", 5),
        ];
        foreach (var (en, vi, idx) in nav)
        {
            var btn = new Button
            {
                Content = Loc.T(en, vi),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Height = 36,
                Padding = new Thickness(12, 6),
                Tag = idx,
            };
            int target = idx;
            btn.Click += (_, _) => SelectSection(target);
            _railPanel.Children.Add(btn);
        }

        if (_activePlayerId is { } pid && _playerTabs.TryGetValue(pid, out var pEntry))
            _sectionHost.Content = pEntry.View;
        else
            SelectSection(_activeSectionIdx);

        RebuildPlayerTabStrip();
    }

    public void SelectSection(int index)
    {
        _activePlayerId = null;
        _activeSectionIdx = Math.Clamp(index, 0, 5);
        _sectionHost.Content = _activeSectionIdx switch
        {
            0 => _playersView,
            1 => _clubsView,
            2 => _squadBuilderView,
            3 => _tacticsView,
            4 => _scoutingView,
            _ => _liveToolsView,
        };
        foreach (var btn in _railPanel.Children.OfType<Button>())
        {
            btn.Classes.Clear();
            if (btn.Tag is int idx && idx == _activeSectionIdx)
                btn.Classes.Add("accent");
        }
    }

    public void OpenPlayerProfile(PlayerEntity player)
    {
        if (!_playerTabs.TryGetValue(player.Id, out var entry))
        {
            var view = new PlayerProfileEditorView(State, player);
            var tabBtn = new Button { Height = 28 };
            entry = (tabBtn, view);
            _playerTabs[player.Id] = entry;
        }
        _activePlayerId = player.Id;
        _sectionHost.Content = entry.View;
        RebuildPlayerTabStrip();
    }

    void RebuildPlayerTabStrip()
    {
        _playerTabStrip.Children.Clear();
        _playerTabStrip.IsVisible = _playerTabs.Count > 0;
        foreach (var kv in _playerTabs.ToArray())
        {
            int pid = kv.Key;
            var view = kv.Value.View;
            var player = State.World.Players.FirstOrDefault(p => p.Id == pid);
            string label = player?.DisplayName ?? $"#{pid}";
            var openBtn = new Button
            {
                Content = label,
                Height = 26,
                Padding = new Thickness(10, 2),
                Classes = { _activePlayerId == pid ? "accent" : "secondary" },
            };
            openBtn.Click += (_, _) =>
            {
                _activePlayerId = pid;
                _sectionHost.Content = view;
                RebuildPlayerTabStrip();
            };
            var closeBtn = new Button { Content = "×", Width = 24, Height = 26, Padding = new Thickness(0) };
            closeBtn.Click += (_, _) =>
            {
                _playerTabs.Remove(pid);
                if (_activePlayerId == pid) SelectSection(_activeSectionIdx);
                RebuildPlayerTabStrip();
            };
            _playerTabStrip.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { openBtn, closeBtn } });
        }
    }

    async Task OpenQuickJumpAsync()
    {
        var input = new TextBox { Watermark = Loc.T("Type player or club name…", "Nhập tên cầu thủ hoặc CLB…"), Height = 34 };
        var list = new ListBox { MaxHeight = 320 };
        void Refresh(string q)
        {
            var matches = State.World.Players
                .Where(p => string.IsNullOrWhiteSpace(q) || p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) || p.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Ca)
                .Take(25)
                .ToArray();
            list.ItemsSource = matches;
        }
        list.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PlayerEntity>((p, _) =>
            p is null ? new TextBlock() : new TextBlock { Text = $"{p.DisplayName} · {p.PrimaryPositionCode()} · {p.ClubName} (CA {p.Ca})" });
        input.TextChanged += (_, _) => Refresh(input.Text ?? "");
        Refresh("");

        var dlg = new Window
        {
            Title = Loc.T("Quick Jump", "Tìm nhanh"),
            Width = 520,
            SizeToContent = SizeToContent.Height,
            Background = OriginTheme.CardBg,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(14),
                Spacing = 10,
                Children = { input, list },
            },
        };
        list.DoubleTapped += (_, _) =>
        {
            if (list.SelectedItem is PlayerEntity p) { OpenPlayerProfile(p); dlg.Close(); }
        };
        await dlg.ShowDialog(this);
    }

    void RefreshStatusBar()
    {
        _statusText.Text = $"{State.World.SourceLabel} · {State.World.GameDate:dd-MM-yyyy} · {State.World.Players.Count:N0} players · {State.World.Clubs.Count} clubs";
        int pending = State.Ledger.PendingCount;
        _dirtyBadge.Text = pending > 0 ? Loc.T($"{pending} unsaved patch(es)", $"{pending} thay đổi chưa lưu") : Loc.T("Ready", "Sẵn sàng");
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
    static Control SetRow(Control c, int row) { Grid.SetRow(c, row); return c; }
}
