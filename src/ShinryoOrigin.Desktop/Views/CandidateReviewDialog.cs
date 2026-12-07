using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Clean-room 2-cluster Candidate Review & Comparison popup with synced 6-axis radar,
/// role/style attribute diff bars, and full owned Traits fit evaluation.
/// </summary>
public sealed class CandidateReviewDialog : Window
{
    public bool Accepted { get; private set; }

    public CandidateReviewDialog(
        CandidateComparisonReport report,
        DateOnly referenceDate,
        Action<PlayerEntity>? openProfile = null)
    {
        bool vi = Loc.IsVi;
        Title = Loc.T("Candidate Review · Player Comparison", "Đánh giá ứng viên · So sánh cầu thủ");
        Width = 980;
        Height = 760;
        MinWidth = 820;
        MinHeight = 600;
        Background = OriginTheme.CanvasBg;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // Top 2-cluster comparison banner (Starter left [blue], VS + Delta pill center, Candidate right [emerald])
        var topClusterGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,*"),
            ColumnSpacing = 12,
        };

        topClusterGrid.Children.Add(PlayerHeaderCluster(
            Loc.T("CURRENT STARTER", "ĐANG ĐÁ CHÍNH"),
            report.Starter,
            report.StarterScore,
            OriginTheme.AccentCyan,
            referenceDate,
            openProfile is not null && report.Starter is not null
                ? () => { openProfile(report.Starter); Close(); }
                : null));

        var vsPill = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                OriginTheme.Pill("VS", OriginTheme.TextSecondary, 11),
                OriginTheme.Pill(
                    $"{(report.DeltaScore >= 0 ? "+" : "")}{report.DeltaScore:0.0} {(report.DeltaScore >= 0 ? "↑" : "↓")}",
                    report.DeltaScore >= 0 ? OriginTheme.AccentEmerald : OriginTheme.AccentRed,
                    12.5),
                new TextBlock
                {
                    Text = report.Role.ShortLabel,
                    FontSize = 11.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
            },
        };
        Grid.SetColumn(vsPill, 1);
        topClusterGrid.Children.Add(vsPill);

        var candCluster = PlayerHeaderCluster(
            Loc.T("CANDIDATE", "ỨNG VIÊN"),
            report.Candidate,
            report.CandidateScore,
            OriginTheme.AccentEmerald,
            referenceDate,
            openProfile is not null
                ? () => { openProfile(report.Candidate); Close(); }
                : null);
        Grid.SetColumn(candCluster, 2);
        topClusterGrid.Children.Add(candCluster);

        // Tab 1: Attribute diff + Synced 6-axis Radar + Quick summary cards
        var attrList = new StackPanel { Spacing = 6 };
        foreach (var row in report.Rows.DistinctBy(r => r.Attribute).Take(12))
        {
            var rg = new Grid { ColumnDefinitions = new ColumnDefinitions("38,*,38"), ColumnSpacing = 8 };
            var leftVal = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = row.StarterValue > row.CandidateValue ? OriginTheme.AccentCyan : OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 2),
                Child = new TextBlock
                {
                    Text = row.StarterValue > 0 ? row.StarterValue.ToString() : "-",
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = row.StarterValue > row.CandidateValue ? OriginTheme.AccentCyan : OriginTheme.TextSecondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
            };
            var mid = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock
                    {
                        Text = vi ? row.LabelVi : row.LabelEn,
                        FontSize = 12,
                        Foreground = row.IsPrimaryRoleAttr ? OriginTheme.TextPrimary : OriginTheme.TextSecondary,
                        FontWeight = row.IsPrimaryRoleAttr ? FontWeight.SemiBold : FontWeight.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                    new DuelBar(row.StarterValue, row.CandidateValue, 10, OriginTheme.AccentEmerald),
                },
            };
            var rightVal = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = row.CandidateValue > row.StarterValue ? OriginTheme.AccentEmerald : OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 2),
                Child = new TextBlock
                {
                    Text = row.CandidateValue.ToString(),
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = row.CandidateValue > row.StarterValue ? OriginTheme.AccentEmerald : OriginTheme.TextPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
            };
            rg.Children.Add(leftVal);
            Grid.SetColumn(mid, 1);
            rg.Children.Add(mid);
            Grid.SetColumn(rightVal, 2);
            rg.Children.Add(rightVal);
            attrList.Children.Add(rg);
        }

        var radar = new HexRadarChart
        {
            Axes = report.RadarLabels,
            PrimaryValues = report.CandidateRadarValues,
            SecondaryValues = report.Starter is null ? null : report.StarterRadarValues,
            PrimaryLegend = report.Candidate.LastName,
            SecondaryLegend = report.Starter?.LastName,
            MaxScale = 20.0,
            PrimaryColor = Color.Parse("#22C55E"),
            SecondaryColor = Color.Parse("#38BDF8"),
            MinHeight = 235,
        };

        var tab1Split = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,*"), ColumnSpacing = 14 };
        tab1Split.Children.Add(OriginTheme.Card(Loc.T("Role attribute comparison", "So sánh chỉ số theo vai trò"), new ScrollViewer { MaxHeight = 250, Padding = new Thickness(0, 0, 14, 0), Content = attrList }));
        var radarCard = OriginTheme.Card(Loc.T("6-axis role radar", "Radar 6 chỉ số vai trò"), radar);
        Grid.SetColumn(radarCard, 1);
        tab1Split.Children.Add(radarCard);

        // Tab 2: Role Fit & Owned Traits Analysis (clear visual separation of Starter vs Candidate Traits!)
        var traitsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
        traitsGrid.Children.Add(TraitPanel(
            Loc.T("Starter Traits vs Slot", "Traits của cầu thủ đá chính"),
            report.Starter?.DisplayName ?? Loc.T("Empty slot", "Chưa xếp"),
            report.StarterTraits,
            OriginTheme.AccentCyan,
            vi));
        var candTraitPanel = TraitPanel(
            Loc.T("Candidate Traits vs Slot", "Traits của ứng viên"),
            report.Candidate.DisplayName,
            report.CandidateTraits,
            OriginTheme.AccentEmerald,
            vi);
        Grid.SetColumn(candTraitPanel, 1);
        traitsGrid.Children.Add(candTraitPanel);

        var topRolesGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        var top3Roles = report.CandidateTopRoles.Take(3).ToArray();
        for (int ri = 0; ri < top3Roles.Length; ri++)
        {
            var tr = top3Roles[ri];
            IBrush rColor = OriginTheme.ScoreBrush(tr.Score);
            var roleCard = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = ri == 0 ? rColor : OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 8),
                Child = new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new TextBlock { Text = tr.Role.DisplayName(vi), FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                            ColumnSpacing = 8,
                            Children =
                            {
                                new TextBlock { Text = $"{tr.Score:0.0}", FontSize = 16, FontWeight = FontWeight.Black, Foreground = rColor, VerticalAlignment = VerticalAlignment.Center },
                                new Border(),
                                SetColSimple(OriginTheme.GradeBadge(tr.Grade, 11), 2),
                            },
                        },
                        new MetricBar(tr.Score, 100, rColor) { Height = 6 },
                    },
                },
            };
            Grid.SetColumn(roleCard, ri);
            topRolesGrid.Children.Add(roleCard);
        }

        var tab2Content = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                traitsGrid,
                OriginTheme.Card(Loc.T("Top 3 FM27 Roles for Candidate", "Top 3 vai trò FM27 hợp nhất cho ứng viên"), topRolesGrid),
            },
        };

        // Tab 3 & 4: Strengths / Warnings & Verdict
        var bottomCards = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,1.1*"), ColumnSpacing = 10 };
        var strList = new StackPanel { Spacing = 4 };
        foreach (var s in report.CandidateStrengths.DefaultIfEmpty(Loc.T("Balanced profile", "Chỉ số đồng đều")))
            strList.Children.Add(new TextBlock { Text = $"✓ {s}", FontSize = 12, Foreground = OriginTheme.AccentEmerald, TextWrapping = TextWrapping.Wrap });
        var warnList = new StackPanel { Spacing = 4 };
        foreach (var w in report.CandidateWarnings.DefaultIfEmpty(Loc.T("No major weakness for this role.", "Không có điểm yếu đáng kể ở vai trò này.")))
            warnList.Children.Add(new TextBlock { Text = $"• {w}", FontSize = 12, Foreground = report.CandidateWarnings.Count > 0 ? OriginTheme.AccentAmber : OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap });
        var verdictPanel = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                OriginTheme.Pill(report.DeltaScore >= 0.5 ? Loc.T("Recommend upgrade", "Ưu tiên thay thế") : Loc.T("Keep starter", "Giữ người cũ"),
                    report.DeltaScore >= 0.5 ? OriginTheme.AccentEmerald : OriginTheme.TextMuted, 11.5),
                new TextBlock
                {
                    Text = vi ? report.VerdictVi : report.VerdictEn,
                    FontSize = 12.5,
                    Foreground = OriginTheme.TextPrimary,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
        bottomCards.Children.Add(OriginTheme.Card(Loc.T("Strengths", "Điểm mạnh"), strList));
        var wCard = OriginTheme.Card(Loc.T("Notes / Risks", "Cần lưu ý"), warnList);
        Grid.SetColumn(wCard, 1);
        bottomCards.Children.Add(wCard);
        var vCard = OriginTheme.Card(Loc.T("Verdict", "Kết luận & Gợi ý"), verdictPanel);
        Grid.SetColumn(vCard, 2);
        bottomCards.Children.Add(vCard);

        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = Loc.T("Attribute Comparison", "So sánh chỉ số"), Content = new ScrollViewer { Margin = new Thickness(0, 8, 0, 0), Content = new StackPanel { Spacing = 10, Children = { tab1Split, bottomCards } } } });
        tabs.Items.Add(new TabItem { Header = Loc.T("Roles & Traits Fit", "Vai trò & Phân tích Traits"), Content = new ScrollViewer { Margin = new Thickness(0, 8, 0, 0), Content = tab2Content } });
        tabs.SelectedIndex = 0;

        var openProfBtn = new Button { Content = Loc.T("Open Profile", "Mở hồ sơ"), Height = 32 };
        openProfBtn.Click += (_, _) => { openProfile?.Invoke(report.Candidate); Close(); };

        var cancelBtn = new Button { Content = Loc.T("Decline", "Không đồng ý"), Height = 32 };
        cancelBtn.Click += (_, _) => { Accepted = false; Close(); };

        var acceptBtn = new Button { Content = Loc.T("Accept · Place in Slot", "Đồng ý · Xếp vào vị trí"), Height = 32, Classes = { "accent" } };
        acceptBtn.Click += (_, _) => { Accepted = true; Close(); };

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8 };
        footer.Children.Add(openProfBtn);
        Grid.SetColumn(cancelBtn, 2);
        footer.Children.Add(cancelBtn);
        Grid.SetColumn(acceptBtn, 3);
        footer.Children.Add(acceptBtn);

        Content = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            RowSpacing = 12,
            Children =
            {
                topClusterGrid,
                SetRow(tabs, 1),
                SetRow(footer, 2),
            },
        };
    }

    static Control SetRow(Control c, int row) { Grid.SetRow(c, row); return c; }
    static Control SetColSimple(Control c, int col) { Grid.SetColumn(c, col); return c; }

    static Border PlayerHeaderCluster(string tag, PlayerEntity? p, double roleScore, IBrush accent, DateOnly refDate, Action? onClickHeader = null)
    {
        if (p is null)
        {
            return new Border
            {
                Background = OriginTheme.CardBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12),
                Child = new TextBlock { Text = Loc.T("Empty Slot", "Vị trí còn trống"), Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
            };
        }

        string clubName = p.ClubName ?? "";
        var crestShort = clubName.Length >= 3 ? clubName[..3].ToUpperInvariant() : clubName.ToUpperInvariant();
        var info = new StackPanel
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                OriginTheme.Pill(tag, accent, 10.5),
                new TextBlock { Text = p.DisplayName, FontSize = 17, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 5,
                    Children =
                    {
                        new ClubCrestControl(p.ClubId, clubName, crestShort, 16),
                        new TextBlock { Text = $"{p.PrimaryPositionCode()} · {clubName} · {p.AgeAt(refDate)} {(Loc.IsVi ? "tuổi" : "yrs")}", FontSize = 12, Foreground = OriginTheme.TextMuted, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        OriginTheme.Pill($"CA {p.Ca}", OriginTheme.TextSecondary, 11),
                        OriginTheme.Pill($"PA {p.Pa}", OriginTheme.TextSecondary, 11),
                    },
                },
            },
        };

        var scoreBox = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = $"{roleScore:0.0}", FontSize = 24, FontWeight = FontWeight.Black, Foreground = accent, HorizontalAlignment = HorizontalAlignment.Right },
                OriginTheme.GradeBadge(ShinryoOrigin.Analytics.Roles.RoleEvaluator.GradeOf(roleScore), 12),
            },
        };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        var portrait = new PlayerPortraitControl(p, accent, 62, showPositionBadge: true);
        grid.Children.Add(portrait);
        Grid.SetColumn(info, 1);
        grid.Children.Add(info);
        Grid.SetColumn(scoreBox, 2);
        grid.Children.Add(scoreBox);

        var card = new Border
        {
            Background = OriginTheme.CardElevatedBg,
            BorderBrush = accent,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10),
            Child = grid,
        };
        if (onClickHeader is not null)
        {
            card.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
            ToolTip.SetTip(card, Loc.T($"Click to open {p.DisplayName}'s profile", $"Bấm để mở hồ sơ của {p.DisplayName}"));
            card.PointerPressed += (_, _) => onClickHeader();
        }
        return card;
    }

    static Border TraitPanel(string title, string playerName, TraitAuditReport report, IBrush accent, bool vi)
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(new TextBlock
        {
            Text = $"{playerName} · {report.SummaryText(vi)}",
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = accent,
        });

        if (report.Evaluations.Count == 0)
        {
            stack.Children.Add(new TextBlock
            {
                Text = Loc.T("No special Player Traits recorded.", "Cầu thủ chưa có Trait đặc biệt nào."),
                FontSize = 12,
                Foreground = OriginTheme.TextMuted,
            });
        }
        else
        {
            foreach (var ev in report.Evaluations)
            {
                IBrush badgeColor = ev.Fit switch
                {
                    TraitFitLevel.Synergistic => OriginTheme.AccentEmerald,
                    TraitFitLevel.Conflict => OriginTheme.AccentRed,
                    _ => OriginTheme.TextMuted,
                };
                string tag = ev.Fit switch
                {
                    TraitFitLevel.Synergistic => vi ? "Hợp vai" : "Fit",
                    TraitFitLevel.Conflict => vi ? "Xung đột" : "Conflict",
                    _ => vi ? "Trung tính" : "Neutral",
                };
                stack.Children.Add(new Border
                {
                    Background = OriginTheme.SurfaceBg,
                    BorderBrush = OriginTheme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 6),
                    Child = new StackPanel
                    {
                        Spacing = 2,
                        Children =
                        {
                            new StackPanel
                            {
                                Orientation = Orientation.Horizontal,
                                Spacing = 6,
                                Children =
                                {
                                    OriginTheme.Pill(tag, badgeColor, 10.5),
                                    new TextBlock { Text = vi ? ev.NameVi : ev.NameEn, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary, VerticalAlignment = VerticalAlignment.Center },
                                },
                            },
                            new TextBlock { Text = vi ? ev.ReasonVi : ev.ReasonEn, FontSize = 11.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                        },
                    },
                });
            }
        }
        return OriginTheme.Card(title, stack, accentBorder: accent);
    }
}
