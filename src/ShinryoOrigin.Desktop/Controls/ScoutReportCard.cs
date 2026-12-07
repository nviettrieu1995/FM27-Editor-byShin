using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>
/// Dedicated right-pane FM27 Scout Report inspector showing Grade (A+..E), club-relative CA/PA star ratings,
/// hidden-attribute reliability strip, green Pros & red/amber Cons, and pinned 3-button scout actions.
/// </summary>
public sealed class ScoutReportCard : Border
{
    public ScoutReportCard()
    {
        Width = 348;
        Background = OriginTheme.CardElevatedBg;
        BorderBrush = OriginTheme.BorderSubtle;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(14, 12);
        BoxShadow = OriginTheme.CardShadow();
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    public static IBrush GradeBrush(string grade) => grade switch
    {
        "A+" or "A" => OriginTheme.AccentEmerald,
        "B" => OriginTheme.AccentCyan,
        "C" => OriginTheme.AccentAmber,
        _ => OriginTheme.AccentRed,
    };

    public void SetReport(
        ScoutReport? report,
        DateOnly refDate,
        Action<PlayerEntity> onCompareVs,
        Action<PlayerEntity> onAddShortlist,
        Action<PlayerEntity> onOpenEditor,
        Action<PlayerEntity>? onTestInXi = null,
        Action<PlayerEntity, bool>? onPinCompare = null,
        IReadOnlyList<(string Id, string Name)>? shortlistBuckets = null,
        Action<PlayerEntity, string>? onAddToBucket = null)
    {
        if (report is null)
        {
            BorderBrush = OriginTheme.BorderSubtle;
            Child = new TextBlock
            {
                Text = Loc.T("Select a player to view their FM27 Scout Report.", "Chọn một cầu thủ bên trái để xem Phiếu Báo Cáo Tuyển Trạch FM27."),
                FontSize = 12.5,
                Foreground = OriginTheme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            };
            return;
        }

        bool vi = Loc.IsVi;
        var p = report.Player;
        IBrush gradeBrush = GradeBrush(report.Grade);
        Color gradeColor = ((SolidColorBrush)gradeBrush).Color;
        BorderBrush = new SolidColorBrush(gradeColor, 0.36);

        string clubShort = p.ClubName.Length >= 3
            ? p.ClubName[..3].ToUpperInvariant()
            : p.ClubName.ToUpperInvariant();

        // 1. Header with Portrait + Name + Club + Large Grade Box
        var gradeTile = new Border
        {
            Width = 46,
            Height = 46,
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(gradeColor, 0.16),
            BorderBrush = gradeBrush,
            BorderThickness = new Thickness(1.5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = -2,
                Children =
                {
                    new TextBlock { Text = report.Grade, FontSize = 18, FontWeight = FontWeight.Black, Foreground = gradeBrush, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{report.GradeScore}/100", FontSize = 9, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center },
                },
            },
        };

        var idStack = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = p.DisplayName,
                    FontSize = 14.5,
                    FontWeight = FontWeight.Black,
                    Foreground = OriginTheme.TextPrimary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 5,
                    Children =
                    {
                        new ClubCrestControl(p.ClubId, p.ClubName, clubShort, 15),
                        new TextBlock
                        {
                            Text = $"{p.ClubName} · {p.AgeAt(refDate)}{(vi ? "t" : "y")}",
                            FontSize = 11,
                            Foreground = OriginTheme.TextSecondary,
                            VerticalAlignment = VerticalAlignment.Center,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                        },
                    },
                },
                new TextBlock
                {
                    Text = $"{p.NationalityName} · {EnumCatalog.ShortPosCode(report.BestSlot)} · {report.BestRole.ShortLabel}",
                    FontSize = 11,
                    Foreground = OriginTheme.AccentCyan,
                    FontWeight = FontWeight.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
            },
        };

        var headerRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 10 };
        headerRow.Children.Add(new PlayerPortraitControl(p, gradeBrush, 52, showPositionBadge: false));
        Grid.SetColumn(idStack, 1);
        headerRow.Children.Add(idStack);
        Grid.SetColumn(gradeTile, 2);
        headerRow.Children.Add(gradeTile);

        // 2. Club-relative Stars + Scout Recommendation Meter
        Border StarBox(string label, double stars, string subline, IBrush starColor) => new()
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(9, 6),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = label, FontSize = 9.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, LetterSpacing = 0.5 },
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 5,
                        Children =
                        {
                            new TextBlock { Text = ScoutingWorkbenchEngine.FormatStars(stars), FontSize = 13, FontWeight = FontWeight.Bold, Foreground = starColor },
                            new TextBlock { Text = $"{stars:0.0}★", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextSecondary, VerticalAlignment = VerticalAlignment.Center },
                        },
                    },
                    new TextBlock { Text = subline, FontSize = 11, Foreground = OriginTheme.TextPrimary, FontWeight = FontWeight.SemiBold },
                },
            },
        };

        var starsGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8 };
        starsGrid.Children.Add(StarBox(
            vi ? "HIỆN TẠI (CA)" : "CURRENT ABILITY",
            report.CurrentStars,
            $"CA {p.Ca} · {report.CurrentRatingPct:0.0}%",
            OriginTheme.AccentAmber));
        var potBox = StarBox(
            vi ? "TIỀM NĂNG (PA)" : "POTENTIAL ABILITY",
            report.PotentialStars,
            $"PA {p.Pa} · {report.PotentialRatingPct:0.0}%",
            OriginTheme.AccentEmerald);
        Grid.SetColumn(potBox, 1);
        starsGrid.Children.Add(potBox);

        // 3. Upgrade vs Club Starter Banner + Contract Summary
        var pillsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 4 };
        if (report.ClubStarter is not null && report.ClubStarter.Id != p.Id)
        {
            string sign = report.StarterScoreDelta >= 0 ? "+" : "";
            IBrush dBrush = report.StarterScoreDelta >= 2.0 ? OriginTheme.AccentEmerald : (report.StarterScoreDelta >= -1.0 ? OriginTheme.AccentCyan : OriginTheme.AccentAmber);
            pillsWrap.Children.Add(OriginTheme.Pill($"{sign}{report.StarterScoreDelta:0.0}đ vs {report.ClubStarter.LastName} ({report.MatchedSlotLabel})", dBrush, 10.5));
        }
        pillsWrap.Children.Add(OriginTheme.Pill(vi ? report.ContractSummaryVi : report.ContractSummaryEn, OriginTheme.TextSecondary, 10.5));
        pillsWrap.Children.Add(OriginTheme.Pill(vi ? report.PersonalityVi : report.PersonalityEn, OriginTheme.AccentViolet, 10.5));

        // 4. Hidden Attributes 4-Tile Micro Strip
        var hiddenGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 5 };
        Border HiddenTile(string label, int val, bool lowerBetter = false)
        {
            IBrush fg = lowerBetter
                ? (val <= 6 ? OriginTheme.AccentEmerald : val >= 13 ? OriginTheme.AccentRed : OriginTheme.AccentAmber)
                : (val >= 15 ? OriginTheme.AccentEmerald : val <= 8 ? OriginTheme.AccentRed : OriginTheme.TextPrimary);
            return new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(6, 5),
                Child = new StackPanel
                {
                    Spacing = 1,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = label, FontSize = 9.5, Foreground = OriginTheme.TextMuted, HorizontalAlignment = HorizontalAlignment.Center },
                        new TextBlock { Text = $"{val}/20", FontSize = 12, FontWeight = FontWeight.Bold, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center },
                    },
                },
            };
        }
        hiddenGrid.Children.Add(HiddenTile(vi ? "Ổn định" : "Consist.", p.GetAttr(Attr.Consistency)));
        var h1 = HiddenTile(vi ? "Trận lớn" : "Big Match", p.GetAttr(Attr.ImportantMatches)); Grid.SetColumn(h1, 1); hiddenGrid.Children.Add(h1);
        var h2 = HiddenTile(vi ? "Chấn thg↓" : "Injury↓", p.GetAttr(Attr.InjuryProneness), lowerBetter: true); Grid.SetColumn(h2, 2); hiddenGrid.Children.Add(h2);
        var h3 = HiddenTile(vi ? "Chuyên ngh." : "Pro", p.Personality[(int)PersonalityTrait.Professionalism]); Grid.SetColumn(h3, 3); hiddenGrid.Children.Add(h3);

        // 5. Pros & Cons FM27 Scout Verdict Boxes
        Border BuildBulletBox(string title, IReadOnlyList<ScoutBullet> bullets, IBrush accent, string glyph)
        {
            var c = ((SolidColorBrush)accent).Color;
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 10,
                FontWeight = FontWeight.Bold,
                LetterSpacing = 0.6,
                Foreground = accent,
            });
            foreach (var b in bullets)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = $"{glyph} {(vi ? b.TextVi : b.TextEn)}",
                    FontSize = 11.5,
                    FontWeight = b.IsMajor ? FontWeight.SemiBold : FontWeight.Normal,
                    Foreground = b.IsMajor ? OriginTheme.TextPrimary : OriginTheme.TextSecondary,
                    TextWrapping = TextWrapping.Wrap,
                });
            }
            return new Border
            {
                Background = new SolidColorBrush(c, 0.07),
                BorderBrush = new SolidColorBrush(c, 0.28),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 7),
                Child = stack,
            };
        }

        var prosBox = BuildBulletBox(vi ? "ƯU ĐIỂM NỔI BẬT (PROS)" : "SCOUT PROS", report.Pros, OriginTheme.AccentEmerald, "✓");
        bool hasRealCons = report.Cons.Any(c => c.IsMajor || (!c.TextEn.StartsWith("No major", StringComparison.OrdinalIgnoreCase) && !c.TextVi.StartsWith("Không có", StringComparison.OrdinalIgnoreCase)));
        var consBox = hasRealCons
            ? BuildBulletBox(vi ? "CẢNH BÁO & RỦI RO (CONS)" : "SCOUT CONS / RISKS", report.Cons, OriginTheme.AccentRed, "✕")
            : BuildBulletBox(vi ? "ĐÁNH GIÁ RỦI RO" : "RISK CHECK", report.Cons, OriginTheme.AccentEmerald, "✓");

        string traitsLine = p.OwnedTraits().Count > 0
            ? $"{p.OwnedTraits().Count} {Loc.T("traits", "tuyệt kỹ")}: " + string.Join(" · ", p.OwnedTraits().Take(3).Select(t => vi ? EnumCatalog.TraitName(t).Vi : EnumCatalog.TraitName(t).En))
            : Loc.T("No special Player Traits", "Chưa có tuyệt kỹ đặc biệt");

        var scrollContent = new StackPanel
        {
            Spacing = 9,
            Children =
            {
                new TextBlock
                {
                    Text = vi ? "PHIẾU BÁO CÁO TUYỂN TRẠCH · FM27" : "FM27 SCOUT REPORT",
                    FontSize = 10,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = 0.7,
                    Foreground = OriginTheme.AccentCyan,
                },
                headerRow,
                starsGrid,
                pillsWrap,
                hiddenGrid,
                prosBox,
                consBox,
                new TextBlock
                {
                    Text = traitsLine,
                    FontSize = 11,
                    Foreground = OriginTheme.TextMuted,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };

        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = scrollContent,
        };

        // 6. Pinned 3-button Action Bar (never clips)
        var compareBtn = new Button
        {
            Content = Loc.T("Compare 1v1", "So sánh 1v1"),
            Classes = { "accent" },
            Height = 30,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        compareBtn.Click += (_, _) => onCompareVs(p);

        var slBtn = new Button
        {
            Content = "+ Shortlist",
            Height = 30,
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        slBtn.Click += (_, _) => onAddShortlist(p);

        Control slActionCtrl = slBtn;
        if (shortlistBuckets is { Count: > 1 } && onAddToBucket is not null)
        {
            var menu = new MenuFlyout();
            foreach (var b in shortlistBuckets)
            {
                string capturedId = b.Id;
                var mi = new MenuItem { Header = b.Name };
                mi.Click += (_, _) => onAddToBucket(p, capturedId);
                menu.Items.Add(mi);
            }
            var bucketPickBtn = new Button
            {
                Content = "▾",
                Width = 28,
                Height = 30,
                Padding = new Thickness(0),
                FontSize = 11,
                Flyout = menu,
            };
            ToolTip.SetTip(bucketPickBtn, Loc.T("Choose Shortlist folder", "Chọn thư mục Shortlist muốn lưu"));
            var slSplit = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 4 };
            slSplit.Children.Add(slBtn);
            Grid.SetColumn(bucketPickBtn, 1);
            slSplit.Children.Add(bucketPickBtn);
            slActionCtrl = slSplit;
        }

        var openBtn = new Button
        {
            Content = Loc.T("Open in RAM Editor →", "Mở sửa chỉ số RAM →"),
            Classes = { "ghost" },
            Height = 28,
            FontSize = 11.5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        openBtn.Click += (_, _) => onOpenEditor(p);

        var topBtnRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8 };
        topBtnRow.Children.Add(compareBtn);
        Grid.SetColumn(slActionCtrl, 1);
        topBtnRow.Children.Add(slActionCtrl);

        var actionChildren = new List<Control> { OriginTheme.SectionDivider(), topBtnRow };
        if (onTestInXi is not null || onPinCompare is not null)
        {
            var midBtnRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8 };
            if (onTestInXi is not null)
            {
                var xiBtn = new Button
                {
                    Content = Loc.T("Test in XI", "Thử vào XI"),
                    Height = 28,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                xiBtn.Click += (_, _) => onTestInXi(p);
                midBtnRow.Children.Add(xiBtn);
            }
            if (onPinCompare is not null)
            {
                var pinBtn = new Button
                {
                    Content = Loc.T("Pin A/B", "Ghim A/B"),
                    Height = 28,
                    FontSize = 11.5,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                pinBtn.Click += (_, _) => onPinCompare(p, false);
                Grid.SetColumn(pinBtn, onTestInXi is not null ? 1 : 0);
                midBtnRow.Children.Add(pinBtn);
            }
            actionChildren.Add(midBtnRow);
        }
        actionChildren.Add(openBtn);

        var actionBar = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(0, 8, 0, 0),
        };
        foreach (var child in actionChildren)
            actionBar.Children.Add(child);

        var outerGrid = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        outerGrid.Children.Add(scroller);
        Grid.SetRow(actionBar, 1);
        outerGrid.Children.Add(actionBar);

        Child = outerGrid;
    }
}
