using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>
/// Live elevated right-hand Player Spotlight inspector showing studio portrait, club crest,
/// CA/PA/headroom strip, 6-axis DNA radar, Top 3 FM27 Roles, personality pill, and quick actions.
/// </summary>
public sealed class PlayerSpotlightCard : Border
{
    public PlayerSpotlightCard()
    {
        Width = 332;
        Background = OriginTheme.CardElevatedBg;
        BorderBrush = OriginTheme.BorderSubtle;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);
        Padding = new Thickness(16, 12);
        BoxShadow = OriginTheme.CardShadow();
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    public void SetPlayer(
        PlayerEntity? player,
        DateOnly gameDate,
        Action<PlayerEntity> onOpenProfile,
        Action<PlayerEntity>? onAddShortlist = null,
        Action<PlayerEntity>? onCompareVs = null,
        Action<PlayerEntity>? onTestInXi = null,
        Action<PlayerEntity, bool>? onPinCompare = null)
    {
        if (player is null)
        {
            BorderBrush = OriginTheme.BorderSubtle;
            Child = new TextBlock
            {
                Text = Loc.T("Select a player to inspect", "Chọn cầu thủ để xem chi tiết"),
                FontSize = 12.5,
                Foreground = OriginTheme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
            };
            return;
        }

        bool vi = Loc.IsVi;
        IBrush tierBrush = OriginTheme.ScoreBrush(player.Ca / 2.0);
        Color tierColor = ((SolidColorBrush)tierBrush).Color;
        BorderBrush = new SolidColorBrush(tierColor, 0.35);

        string clubShort = player.ClubName.Length >= 3
            ? player.ClubName[..3].ToUpperInvariant()
            : player.ClubName.ToUpperInvariant();

        // 1. Header Identity Cluster
        var headGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
        headGrid.Children.Add(new PlayerPortraitControl(player, tierBrush, 62, showPositionBadge: true));

        var idMeta = new StackPanel
        {
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = player.DisplayName,
                    FontSize = 15.5,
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
                        new ClubCrestControl(player.ClubId, player.ClubName, clubShort, 16),
                        new TextBlock
                        {
                            Text = $"{player.ClubName} · {player.AgeAt(gameDate)}{(vi ? "t" : "y")}",
                            FontSize = 11.5,
                            Foreground = OriginTheme.TextSecondary,
                            VerticalAlignment = VerticalAlignment.Center,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                        },
                    },
                },
                new WrapPanel
                {
                    ItemSpacing = 5,
                    LineSpacing = 4,
                    Children =
                    {
                        OriginTheme.Pill(player.NationalityName, OriginTheme.TextSecondary, 10.5),
                        OriginTheme.Pill($"€{player.AskingPriceEur / 1_000_000.0:0.0}M", OriginTheme.AccentAmber, 10.5),
                    },
                },
            },
        };
        Grid.SetColumn(idMeta, 1);
        headGrid.Children.Add(idMeta);

        // 2. 3-Column Ability KPI Strip
        int headroom = Math.Max(0, player.Pa - player.Ca);
        var kpiStrip = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 6 };
        Border MiniKpi(string lbl, string val, IBrush accent) => new()
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 5),
            Child = new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock { Text = lbl, FontSize = 9.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, LetterSpacing = 0.5 },
                    new TextBlock { Text = val, FontSize = 16, FontWeight = FontWeight.Bold, Foreground = accent },
                },
            },
        };

        kpiStrip.Children.Add(MiniKpi("CA", player.Ca.ToString(), tierBrush));
        var paTile = MiniKpi("PA", player.Pa.ToString(), OriginTheme.AccentCyan);
        Grid.SetColumn(paTile, 1);
        kpiStrip.Children.Add(paTile);
        var potTile = MiniKpi(vi ? "TIỀM NĂNG" : "POT +", $"+{headroom}", headroom >= 15 ? OriginTheme.AccentEmerald : OriginTheme.TextSecondary);
        Grid.SetColumn(potTile, 2);
        kpiStrip.Children.Add(potTile);

        // 3. 6-Axis Compact DNA Radar (GK-aware!)
        double AvgGrp(AttrCategory cat) => EnumCatalog.StandardPlayerAttrs
            .Where(a => EnumCatalog.CategoryOf(a) == cat)
            .Average(a => player.GetAttr(a));

        bool isGk = player.GetPos(PositionSlot.Goalkeeper) >= 15;
        var radar = new HexRadarChart
        {
            Axes = isGk
                ? [Loc.T("Reflexes", "Phản xạ"), Loc.T("Handling", "Bắt bóng"), Loc.T("Aerial", "Không chiến"), Loc.T("1v1", "1 đối 1"), Loc.T("Kicking", "Phát bóng"), Loc.T("Command", "Chỉ huy")]
                : [Loc.T("Pace", "Tốc độ"), Loc.T("Shoot", "Dứt điểm"), Loc.T("Pass", "Chuyền"), Loc.T("Dribble", "Rê bóng"), Loc.T("Mental", "Tinh thần"), Loc.T("Phys", "Thể chất")],
            PrimaryValues = isGk
                ? [player.GetAttr(Attr.Reflexes), player.GetAttr(Attr.Handling), player.GetAttr(Attr.AerialReach), player.GetAttr(Attr.OneOnOnes), player.GetAttr(Attr.Kicking), player.GetAttr(Attr.CommandOfArea)]
                : [
                    (player.GetAttr(Attr.Pace) + player.GetAttr(Attr.Acceleration)) / 2.0,
                    (player.GetAttr(Attr.Finishing) + player.GetAttr(Attr.LongShots)) / 2.0,
                    (player.GetAttr(Attr.Passing) + player.GetAttr(Attr.Vision)) / 2.0,
                    (player.GetAttr(Attr.Dribbling) + player.GetAttr(Attr.FirstTouch)) / 2.0,
                    AvgGrp(AttrCategory.Mental),
                    AvgGrp(AttrCategory.Physical),
                ],
            MaxScale = 20.0,
            PrimaryColor = tierColor,
            Height = 138,
            MinHeight = 132,
            MaxHeight = 142,
        };

        // 4. Top 3 FM27 Role Suitability
        var rolesStack = new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock
                {
                    Text = Loc.T("TOP 3 FM27 ROLES", "TOP 3 VAI TRÒ FM27"),
                    FontSize = OriginTheme.TypeXs,
                    FontWeight = FontWeight.Bold,
                    Foreground = OriginTheme.TextMuted,
                    LetterSpacing = 0.6,
                },
            },
        };
        foreach (var r in RoleEvaluator.TopRoles(player, 3))
        {
            rolesStack.Children.Add(MetricBar.Row(
                r.Role.ShortLabel,
                r.Score,
                $"{r.Score:0.0} {r.Grade}",
                100,
                OriginTheme.ScoreBrush(r.Score),
                80,
                rowMinHeight: 21));
        }

        // 5. Personality & Quick Actions Footer
        var arch = PersonalityClassifier.Classify(player);
        var personalityRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
        personalityRow.Children.Add(OriginTheme.Pill(vi ? arch.NameVi : arch.NameEn, new SolidColorBrush(Color.Parse(arch.TierColorHex)), 10.5));
        var wageTxt = new TextBlock
        {
            Text = $"€{player.WageWeeklyEur:N0}/w",
            FontSize = OriginTheme.TypeXs,
            FontWeight = FontWeight.SemiBold,
            Foreground = OriginTheme.TextMuted,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(wageTxt, 1);
        personalityRow.Children.Add(wageTxt);

        var actions = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        var openBtn = new Button { Content = Loc.T("Open Profile", "Mở hồ sơ"), Height = 28, Padding = new Thickness(10, 4), Classes = { "accent" } };
        openBtn.Click += (_, _) => onOpenProfile(player);
        actions.Children.Add(openBtn);

        if (onAddShortlist is not null)
        {
            var slBtn = new Button { Content = Loc.T("+ Shortlist", "+ Shortlist"), Height = 28, Padding = new Thickness(10, 4) };
            slBtn.Click += (_, _) => onAddShortlist(player);
            actions.Children.Add(slBtn);
        }
        if (onCompareVs is not null)
        {
            var cmpBtn = new Button { Content = Loc.T("Compare", "So sánh"), Height = 28, Padding = new Thickness(10, 4) };
            cmpBtn.Click += (_, _) => onCompareVs(player);
            actions.Children.Add(cmpBtn);
        }
        if (onTestInXi is not null)
        {
            var xiBtn = new Button { Content = Loc.T("Test in XI", "Thử vào XI"), Height = 28, Padding = new Thickness(10, 4) };
            xiBtn.Click += (_, _) => onTestInXi(player);
            actions.Children.Add(xiBtn);
        }
        if (onPinCompare is not null)
        {
            var pinBtn = new Button { Content = Loc.T("Pin A/B", "Ghim A/B"), Height = 28, Padding = new Thickness(10, 4), Classes = { "ghost" } };
            pinBtn.Click += (_, _) => onPinCompare(player, false);
            actions.Children.Add(pinBtn);
        }

        static Border CompactDivider() => new() { Height = 1, Background = OriginTheme.BorderSubtle, Margin = new Thickness(0, 1) };

        Child = new ScrollViewer
        {
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = Loc.T("PLAYER SPOTLIGHT", "CHI TIẾT CẦU THỦ"),
                        FontSize = OriginTheme.TypeXs,
                        FontWeight = FontWeight.Bold,
                        LetterSpacing = 0.7,
                        Foreground = OriginTheme.AccentCyan,
                    },
                    headGrid,
                    kpiStrip,
                    CompactDivider(),
                    radar,
                    CompactDivider(),
                    rolesStack,
                    CompactDivider(),
                    personalityRow,
                    actions,
                },
            },
        };
    }
}
