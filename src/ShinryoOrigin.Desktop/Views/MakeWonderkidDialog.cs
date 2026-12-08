using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Regen;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Wonderkid Forge modal dialog supporting Tier presets (C-SS) and
/// 64 Football Legend DNA + exact signature Traits templates.
/// </summary>
public sealed class MakeWonderkidDialog : Window
{
    readonly WorkspaceState _state;
    readonly PlayerEntity _player;
    WonderkidTier _selectedTier = WonderkidTier.S;
    bool _useLegendTemplate = true;
    string _posFilter = "MATCH";
    LegendTemplate _selectedLegend = LegendCatalog.All[0];

    public MakeWonderkidResult? AppliedResult { get; private set; }

    public MakeWonderkidDialog(WorkspaceState state, PlayerEntity player)
    {
        _state = state;
        _player = player;
        bool vi = Loc.IsVi;

        Title = Loc.T($"Make Wonderkid — {player.DisplayName}", $"Biến thành Wonderkid — {player.DisplayName}");
        Width = 840;
        Height = 760;
        MinWidth = 760;
        MinHeight = 680;
        Background = OriginTheme.CanvasBg;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // Pre-pick matching Legend for player's position
        var bestPos = WonderkidForge.DeterminePrimarySlot(player);
        _selectedLegend = LegendCatalog.RecommendForPlayer(player, strictPositionOnly: true).FirstOrDefault() ?? LegendCatalog.All[0];

        var modePanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var tierChipsWrap = new WrapPanel { ItemSpacing = 8, LineSpacing = 6 };
        var tierDescText = new TextBlock { FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap };
        var posFilterWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };

        var legendFilterBox = new TextBox
        {
            Watermark = Loc.T($"Filter {LegendCatalog.All.Count} legends by name, role, club or nation…", $"Tìm {LegendCatalog.All.Count} huyền thoại theo tên, vai trò, CLB hoặc quốc gia…"),
            Height = 32,
        };
        var legendList = new ListBox { Height = 136 };
        var legendSection = new StackPanel { Spacing = 8 };
        var previewCard = new Border
        {
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12),
        };

        var keepPosCheck = new CheckBox { Content = Loc.T("Keep original positions", "Giữ vị trí thi đấu gốc"), IsChecked = false };
        var applyTraitsCheck = new CheckBox { Content = Loc.T("Apply signature FM27 Traits", "Gán bộ Traits chuẩn huyền thoại"), IsChecked = true };
        var optPersCheck = new CheckBox { Content = Loc.T("Optimize Hidden Personality", "Tối ưu Tính cách & chỉ số ẩn"), IsChecked = true };
        var twoFootedCheck = new CheckBox { Content = Loc.T("Both Feet 20/20", "Thuận 2 chân (20/20)"), IsChecked = false };
        var starterCaCheck = new CheckBox { Content = Loc.T("Immediate 1st-Team CA", "Đá chính ngay (tăng CA)"), IsChecked = false };
        var gradualCheck = new CheckBox
        {
            Content = Loc.T("Natural gradual progression (raise PA & lore, keep CA gradual)", "Phát triển tự nhiên (nâng PA & tiểu sử, không nhảy lực quá sốc)"),
            IsChecked = false,
        };
        starterCaCheck.IsCheckedChanged += (_, _) =>
        {
            if (starterCaCheck.IsChecked == true) gradualCheck.IsChecked = false;
        };
        gradualCheck.IsCheckedChanged += (_, _) =>
        {
            if (gradualCheck.IsChecked == true) starterCaCheck.IsChecked = false;
        };

        void RefreshTierUi()
        {
            tierChipsWrap.Children.Clear();
            foreach (var spec in WonderkidTierCatalog.All)
            {
                bool active = spec.Tier == _selectedTier;
                var c = Color.Parse(spec.AccentHex);
                var b = new Button
                {
                    Content = spec.Code,
                    MinWidth = 64,
                    Height = 32,
                    Classes = { "chip" },
                    FontWeight = active ? FontWeight.Bold : FontWeight.SemiBold,
                    Foreground = active ? new SolidColorBrush(c) : OriginTheme.TextSecondary,
                    BorderBrush = active ? new SolidColorBrush(c) : OriginTheme.BorderSubtle,
                    Background = active ? new SolidColorBrush(c, 0.16) : OriginTheme.SurfaceBg,
                };
                var captured = spec.Tier;
                b.Click += (_, _) =>
                {
                    _selectedTier = captured;
                    RefreshTierUi();
                    RefreshPreview();
                };
                tierChipsWrap.Children.Add(b);
            }
            var cur = WonderkidTierCatalog.Get(_selectedTier);
            tierDescText.Text = $"{(vi ? cur.LabelVi : cur.LabelEn)} — {(vi ? cur.SubtitleVi : cur.SubtitleEn)}";
        }

        void RefreshLegendList(bool preferBestMatch = false)
        {
            string q = legendFilterBox.Text?.Trim() ?? "";
            IReadOnlyList<LegendTemplate> basePool = _posFilter == "MATCH"
                ? LegendCatalog.RecommendForPlayer(_player, strictPositionOnly: true)
                : LegendCatalog.RecommendForPlayer(_player, strictPositionOnly: false)
                    .Where(l => _posFilter == "ALL" || LegendCatalog.LineCodeOf(l.PrimaryPosition) == _posFilter)
                    .ToArray();

            bool MatchesQuery(LegendTemplate l) =>
                string.IsNullOrWhiteSpace(q)
                || l.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || l.RoleCode.Contains(q, StringComparison.OrdinalIgnoreCase)
                || l.FavouredClub.Contains(q, StringComparison.OrdinalIgnoreCase)
                || l.NationalityName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || EnumCatalog.ShortPosCode(l.PrimaryPosition).Contains(q, StringComparison.OrdinalIgnoreCase)
                || l.SecondaryPositions.Any(sp => EnumCatalog.ShortPosCode(sp).Contains(q, StringComparison.OrdinalIgnoreCase))
                || l.ArchetypeVi.Contains(q, StringComparison.OrdinalIgnoreCase)
                || l.ArchetypeEn.Contains(q, StringComparison.OrdinalIgnoreCase);

            var filtered = basePool.Where(MatchesQuery).ToArray();
            if (filtered.Length == 0 && !string.IsNullOrWhiteSpace(q))
                filtered = LegendCatalog.RecommendForPlayer(_player, strictPositionOnly: false).Where(MatchesQuery).ToArray();
            if (filtered.Length == 0)
                filtered = [.. LegendCatalog.RecommendForPlayer(_player, strictPositionOnly: false)];

            legendList.ItemsSource = filtered;
            if (filtered.Length > 0)
            {
                int idx = preferBestMatch ? 0 : Array.FindIndex(filtered, x => x.Key == _selectedLegend.Key);
                legendList.SelectedIndex = idx >= 0 ? idx : 0;
            }
        }

        void RefreshPosFilterChips()
        {
            posFilterWrap.Children.Clear();
            string posTag = _player.PrimaryPositionCode();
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
                bool active = _posFilter == code;
                var b = new Button
                {
                    Content = label,
                    Classes = { "chip" },
                    Height = 26,
                    Padding = new Thickness(9, 0),
                    FontSize = 11.5,
                    FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                    BorderBrush = active ? OriginTheme.AccentViolet : OriginTheme.BorderSubtle,
                    Foreground = active ? OriginTheme.AccentViolet : OriginTheme.TextSecondary,
                };
                string cap = code;
                b.Click += (_, _) =>
                {
                    _posFilter = cap;
                    RefreshPosFilterChips();
                    RefreshLegendList(preferBestMatch: cap == "MATCH");
                    RefreshPreview();
                };
                posFilterWrap.Children.Add(b);
            }
        }

        legendList.ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<LegendTemplate>((l, _) =>
        {
            if (l is null) return new TextBlock();
            string star = LegendCatalog.PositionMatchTier(l, _player) <= 1 ? "★ " : "";
            return new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                ColumnSpacing = 10,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"{star}{l.Name} · {EnumCatalog.ShortPosCode(l.PrimaryPosition)} · {l.RoleCode}",
                        FontSize = OriginTheme.TypeBody,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = OriginTheme.TextPrimary,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    SetCol(new TextBlock
                    {
                        Text = $"{l.FavouredClub} ({l.NationalityName})",
                        FontSize = OriginTheme.TypeSm,
                        Foreground = OriginTheme.TextMuted,
                        VerticalAlignment = VerticalAlignment.Center,
                    }, 1),
                    SetCol(OriginTheme.Pill(l.Era.Split('·')[0].Trim(), OriginTheme.AccentCyan, 10.5), 2),
                },
            };
        });

        void RefreshPreview()
        {
            var spec = WonderkidTierCatalog.Get(_selectedTier);
            if (!_useLegendTemplate)
            {
                string posCode = EnumCatalog.ShortPosCode(bestPos);
                previewCard.Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = Loc.T(
                                $"Pure Tier {spec.Code} Upgrade ({posCode}) · PA {spec.PaMin}–{spec.PaMax}",
                                $"Nâng cấp theo Cấp độ {spec.Code} ({posCode}) · Tiềm năng PA {spec.PaMin}–{spec.PaMax}"),
                            FontSize = OriginTheme.TypeSubhead,
                            FontWeight = FontWeight.Bold,
                            Foreground = new SolidColorBrush(Color.Parse(spec.AccentHex)),
                        },
                        new TextBlock
                        {
                            Text = Loc.T(
                                $"Boosts key attributes of {player.DisplayName}'s best role ({spec.KeyAttrMin}–{spec.KeyAttrMax}), sets Determination/Professionalism to {spec.ProDetMin}–{spec.ProDetMax}, Consistency/Big Matches ≥ {spec.ConsImpMin}, and keeps Injury Proneness ≤ {spec.InjMax}.",
                                $"Đẩy mạnh các chỉ số cốt lõi cho vai trò sở trường của {player.DisplayName} ({spec.KeyAttrMin}–{spec.KeyAttrMax}), Quyết tâm/Chuyên nghiệp {spec.ProDetMin}–{spec.ProDetMax}, Ổn định/Trận lớn ≥ {spec.ConsImpMin}, Dễ chấn thương ≤ {spec.InjMax}."),
                            FontSize = OriginTheme.TypeSm,
                            Foreground = OriginTheme.TextSecondary,
                            TextWrapping = TextWrapping.Wrap,
                        },
                    },
                };
                return;
            }

            var lg = _selectedLegend;
            var traitWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
            foreach (TraitFlag tf in EnumCatalog.AllTraits)
            {
                if ((lg.SignatureTraits & tf) == tf)
                    traitWrap.Children.Add(OriginTheme.Pill(vi ? EnumCatalog.TraitName(tf).Vi : EnumCatalog.TraitName(tf).En, OriginTheme.AccentViolet, 10.5));
            }
            var topAttrs = lg.PrimeAttributes
                .Where(kv => kv.Key != Attr.InjuryProneness && kv.Key != Attr.Dirtiness)
                .OrderByDescending(kv => kv.Value)
                .Take(7)
                .Select(kv => $"{(vi ? EnumCatalog.AttrName(kv.Key).Vi : EnumCatalog.AttrName(kv.Key).En)} {kv.Value}");

            previewCard.Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                        ColumnSpacing = 10,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = $"{lg.Name} · {(vi ? lg.ArchetypeVi : lg.ArchetypeEn)}",
                                FontSize = OriginTheme.TypeSubhead,
                                FontWeight = FontWeight.Bold,
                                Foreground = OriginTheme.AccentCyan,
                                TextTrimming = TextTrimming.CharacterEllipsis,
                            },
                            SetCol(OriginTheme.Pill($"{lg.RoleCode} · Tier {spec.Code}", new SolidColorBrush(Color.Parse(spec.AccentHex)), 11), 1),
                        },
                    },
                    new TextBlock
                    {
                        Text = vi ? lg.BackstoryVi : lg.BackstoryEn,
                        FontSize = OriginTheme.TypeSm,
                        Foreground = OriginTheme.TextSecondary,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new TextBlock
                    {
                        Text = Loc.T($"Key DNA: {string.Join(" · ", topAttrs)}", $"Chỉ số DNA nổi bật: {string.Join(" · ", topAttrs)}"),
                        FontSize = OriginTheme.TypeSm,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = OriginTheme.AccentEmerald,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            new TextBlock { Text = Loc.T("EXACT HISTORICAL TRAITS:", "TUYỆT KỸ (TRAITS) ĐÚNG BẢN GỐC HUYỀN THOẠI:"), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted },
                            traitWrap,
                        },
                    },
                },
            };
        }

        void RefreshModeUi()
        {
            modePanel.Children.Clear();
            var mTier = new Button
            {
                Content = Loc.T("By Tier (C → SS)", "Theo Cấp độ (C → SS)"),
                Classes = { "chip" },
                Height = 30,
                FontWeight = !_useLegendTemplate ? FontWeight.Bold : FontWeight.Medium,
                BorderBrush = !_useLegendTemplate ? OriginTheme.AccentCyan : OriginTheme.BorderSubtle,
                Foreground = !_useLegendTemplate ? OriginTheme.AccentCyan : OriginTheme.TextSecondary,
            };
            var mLeg = new Button
            {
                Content = Loc.T($"By Football Legend DNA & Traits ({LegendCatalog.All.Count})", $"Theo DNA & Traits Huyền thoại ({LegendCatalog.All.Count} mẫu)"),
                Classes = { "chip" },
                Height = 30,
                FontWeight = _useLegendTemplate ? FontWeight.Bold : FontWeight.Medium,
                BorderBrush = _useLegendTemplate ? OriginTheme.AccentCyan : OriginTheme.BorderSubtle,
                Foreground = _useLegendTemplate ? OriginTheme.AccentCyan : OriginTheme.TextSecondary,
            };
            mTier.Click += (_, _) => { _useLegendTemplate = false; RefreshModeUi(); RefreshPreview(); };
            mLeg.Click += (_, _) => { _useLegendTemplate = true; RefreshModeUi(); RefreshPreview(); };
            modePanel.Children.Add(mTier);
            modePanel.Children.Add(mLeg);
            legendSection.IsVisible = _useLegendTemplate;
        }

        legendFilterBox.TextChanged += (_, _) => RefreshLegendList();
        legendList.SelectionChanged += (_, _) =>
        {
            if (legendList.SelectedItem is LegendTemplate lt)
            {
                _selectedLegend = lt;
                RefreshPreview();
            }
        };

        legendSection.Children.Add(posFilterWrap);
        legendSection.Children.Add(legendFilterBox);
        legendSection.Children.Add(legendList);

        RefreshTierUi();
        RefreshPosFilterChips();
        RefreshLegendList();
        RefreshModeUi();
        RefreshPreview();

        var header = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    new PlayerPortraitControl(player, OriginTheme.AccentCyan, 46, showPositionBadge: true),
                    SetCol(new StackPanel
                    {
                        Spacing = 2,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = player.DisplayName, FontSize = OriginTheme.TypeSubhead, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary },
                            new TextBlock { Text = $"{player.ClubName} · {player.PrimaryPositionCode()} · {player.AgeAt(_state.World.GameDate)}{Loc.T("y", "t")} · CA {player.Ca} / PA {player.Pa}", FontSize = OriginTheme.TypeSm, Foreground = OriginTheme.TextSecondary },
                        },
                    }, 1),
                    SetCol(OriginTheme.Pill("WONDERKID FORGE", OriginTheme.AccentCyan, 11), 2),
                },
            },
        };

        var applyBtn = new Button
        {
            Content = Loc.T("Apply Make Wonderkid", "Áp dụng Make Wonderkid"),
            Classes = { "accent" },
            Height = 34,
        };
        applyBtn.Click += (_, _) =>
        {
            if (_state.IsLedgerBusy)
            {
                _state.NotifyToast(Loc.T("USB save/undo in progress — wait a moment before forging Wonderkid.", "Đang ghi/hoàn tác qua USB — hãy đợi xong trước khi nâng cấp Wonderkid."), isWarning: true);
                return;
            }
            if (_state.IsDisconnectedLiveWorld)
            {
                string gameName = _state.IsTouchMode ? "FM Touch USB" : "FM27";
                _state.NotifyToast(Loc.T(
                    $"{gameName} live connection lost — click Reload before forging Wonderkid.",
                    $"Mất kết nối RAM {gameName} — hãy bấm Tải lại trước khi nâng cấp Wonderkid."), isWarning: true);
                return;
            }
            bool gradualOnly = gradualCheck.IsChecked == true;
            var usedLegend = _useLegendTemplate ? _selectedLegend : null;
            AppliedResult = WonderkidForge.ApplyToPlayer(
                _player,
                new MakeWonderkidOptions(
                    Tier: _selectedTier,
                    LegendKey: usedLegend?.Key,
                    KeepOriginalPositions: keepPosCheck.IsChecked == true,
                    ApplyTraits: applyTraitsCheck.IsChecked == true,
                    OptimizePersonality: optPersCheck.IsChecked == true,
                    TwoFooted: twoFootedCheck.IsChecked == true,
                    ImmediateStarterCa: starterCaCheck.IsChecked == true,
                    GradualPotentialOnly: gradualOnly),
                _state.LiveSession,
                _state.Ledger);
            WonderkidForge.AppendOriginLoreToNotes(_player, AppliedResult.Tier, usedLegend, _state.World.GameDate, gradualOnly);
            _state.NotifyToast(Loc.T(
                $"Made {player.DisplayName} a Tier {AppliedResult.Tier} Wonderkid (PA {AppliedResult.PaAfter}, Reputation synced).",
                $"Đã nâng cấp {player.DisplayName} thành Wonderkid Hạng {AppliedResult.Tier} (PA {AppliedResult.PaAfter}, đã đồng bộ Danh tiếng & Tiểu sử)."));
            Close();
        };

        var cancelBtn = new Button { Content = Loc.T("Cancel", "Hủy"), Height = 34 };
        cancelBtn.Click += (_, _) => Close();

        Content = new Grid
        {
            Margin = new Thickness(18),
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            RowSpacing = 12,
            Children =
            {
                header,
                SetRow(new ScrollViewer
                {
                    Content = new StackPanel
                    {
                        Spacing = 10,
                        Children =
                        {
                            modePanel,
                            new StackPanel { Spacing = 6, Children = { tierChipsWrap, tierDescText } },
                            legendSection,
                            previewCard,
                            new Grid
                            {
                                ColumnDefinitions = new ColumnDefinitions("*,*"),
                                RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto"),
                                ColumnSpacing = 12,
                                RowSpacing = 6,
                                Children =
                                {
                                    applyTraitsCheck,
                                    SetCol(twoFootedCheck, 1),
                                    SetRow(optPersCheck, 1),
                                    SetRow(SetCol(starterCaCheck, 1), 1),
                                    SetRow(keepPosCheck, 2),
                                    SetRow(gradualCheck, 3),
                                },
                            },
                        },
                    },
                }, 1),
                SetRow(new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { cancelBtn, applyBtn },
                }, 2),
            },
        };
    }

    static Control SetRow(Control c, int r) { Grid.SetRow(c, r); return c; }
    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
}
