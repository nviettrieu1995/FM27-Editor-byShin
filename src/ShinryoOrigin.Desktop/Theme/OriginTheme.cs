using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop.Theme;

public static class OriginTheme
{
    public static UiThemeMode Mode { get; private set; } = UiThemeMode.Dark;
    public static bool IsDark => Mode == UiThemeMode.Dark;

    // Spacing & typography scale tokens (8px structural grid)
    public static Thickness PageMargin { get; } = new(24, 20, 24, 24);
    public static Thickness CardPadding { get; } = new(18, 16);
    public const double SectionSpacing = 18.0;
    public const double GridGutter = 16.0;

    public static SolidColorBrush CanvasBg { get; } = new(Color.Parse("#0B0F17"));
    public static SolidColorBrush RailBg { get; } = new(Color.Parse("#0F141F"));
    public static SolidColorBrush SurfaceBg { get; } = new(Color.Parse("#121826"));
    public static SolidColorBrush CardBg { get; } = new(Color.Parse("#161E2E"));
    public static SolidColorBrush CardElevatedBg { get; } = new(Color.Parse("#1B2538"));
    public static SolidColorBrush HoverBg { get; } = new(Color.Parse("#222F47"));
    public static SolidColorBrush NavActiveBg { get; } = new(Color.Parse("#172B44"));
    public static SolidColorBrush BorderSubtle { get; } = new(Color.Parse("#222E44"));
    public static SolidColorBrush BorderFocus { get; } = new(Color.Parse("#38BDF8"));

    public static SolidColorBrush TextPrimary { get; } = new(Color.Parse("#F8FAFC"));
    public static SolidColorBrush TextSecondary { get; } = new(Color.Parse("#CBD5E1"));
    public static SolidColorBrush TextMuted { get; } = new(Color.Parse("#94A3B8"));

    public static SolidColorBrush AccentCyan { get; } = new(Color.Parse("#38BDF8"));
    public static SolidColorBrush AccentEmerald { get; } = new(Color.Parse("#10B981"));
    public static SolidColorBrush AccentAmber { get; } = new(Color.Parse("#F59E0B"));
    public static SolidColorBrush AccentRed { get; } = new(Color.Parse("#EF4444"));
    public static SolidColorBrush AccentViolet { get; } = new(Color.Parse("#818CF8"));

    public static event Action? ThemeChanged;

    public static BoxShadows CardShadow() => new(new BoxShadow
    {
        OffsetY = 4,
        Blur = 14,
        Color = IsDark ? Color.FromArgb(56, 0, 0, 0) : Color.FromArgb(16, 15, 23, 42),
    });

    public static void SetMode(UiThemeMode mode)
    {
        Mode = mode;
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = mode == UiThemeMode.Light ? ThemeVariant.Light : ThemeVariant.Dark;

        if (mode == UiThemeMode.Dark)
        {
            CanvasBg.Color = Color.Parse("#0B0F17");
            RailBg.Color = Color.Parse("#0F141F");
            SurfaceBg.Color = Color.Parse("#121826");
            CardBg.Color = Color.Parse("#161E2E");
            CardElevatedBg.Color = Color.Parse("#1B2538");
            HoverBg.Color = Color.Parse("#222F47");
            NavActiveBg.Color = Color.Parse("#172B44");
            BorderSubtle.Color = Color.Parse("#222E44");
            TextPrimary.Color = Color.Parse("#F8FAFC");
            TextSecondary.Color = Color.Parse("#CBD5E1");
            TextMuted.Color = Color.Parse("#94A3B8");
            AccentCyan.Color = Color.Parse("#38BDF8");
            AccentEmerald.Color = Color.Parse("#10B981");
            AccentAmber.Color = Color.Parse("#F59E0B");
            AccentRed.Color = Color.Parse("#EF4444");
            AccentViolet.Color = Color.Parse("#818CF8");
        }
        else
        {
            CanvasBg.Color = Color.Parse("#F1F5F9");
            RailBg.Color = Color.Parse("#E2E8F0");
            SurfaceBg.Color = Color.Parse("#F8FAFC");
            CardBg.Color = Color.Parse("#FFFFFF");
            CardElevatedBg.Color = Color.Parse("#FFFFFF");
            HoverBg.Color = Color.Parse("#E2E8F0");
            NavActiveBg.Color = Color.Parse("#DBEAFE");
            BorderSubtle.Color = Color.Parse("#CBD5E1");
            TextPrimary.Color = Color.Parse("#0F172A");
            TextSecondary.Color = Color.Parse("#334155");
            TextMuted.Color = Color.Parse("#475569");
            AccentCyan.Color = Color.Parse("#0284C7");
            AccentEmerald.Color = Color.Parse("#059669");
            AccentAmber.Color = Color.Parse("#B45309");
            AccentRed.Color = Color.Parse("#DC2626");
            AccentViolet.Color = Color.Parse("#4F46E5");
        }

        ThemeChanged?.Invoke();
    }

    public static void ApplyGlobalStyles(Styles styles)
    {
        if (Application.Current is { } app)
        {
            var sky = Color.Parse("#0EA5E9");
            var skyHover = Color.Parse("#38BDF8");
            var skyPressed = Color.Parse("#0284C7");
            app.Resources["SystemAccentColor"] = sky;
            app.Resources["AccentButtonBackground"] = new SolidColorBrush(skyPressed);
            app.Resources["AccentButtonBackgroundPointerOver"] = new SolidColorBrush(sky);
            app.Resources["AccentButtonBackgroundPressed"] = new SolidColorBrush(skyHover);
        }
        var btn = new Style(x => x.OfType<Button>());
        btn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        btn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, CardElevatedBg));
        btn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        btn.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        btn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        btn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 6)));
        btn.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 12.5));
        btn.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.Medium));
        styles.Add(btn);

        var btnHover = new Style(x => x.OfType<Button>().Class(":pointerover"));
        btnHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, HoverBg));
        btnHover.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderFocus));
        styles.Add(btnHover);

        var ghostBtn = new Style(x => x.OfType<Button>().Class("ghost"));
        ghostBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        ghostBtn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent));
        ghostBtn.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        ghostBtn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextSecondary));
        ghostBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        ghostBtn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 6)));
        styles.Add(ghostBtn);

        var ghostHover = new Style(x => x.OfType<Button>().Class("ghost").Class(":pointerover"));
        ghostHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, HoverBg));
        ghostHover.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        ghostHover.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        styles.Add(ghostHover);

        var accentBtn = new Style(x => x.OfType<Button>().Class("accent"));
        accentBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#0284C7"))));
        accentBtn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse("#38BDF8"))));
        accentBtn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, Brushes.White));
        accentBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        accentBtn.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        styles.Add(accentBtn);

        var accentHover = new Style(x => x.OfType<Button>().Class("accent").Class(":pointerover"));
        accentHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#0EA5E9"))));
        styles.Add(accentHover);

        var emeraldBtn = new Style(x => x.OfType<Button>().Class("primary-emerald"));
        emeraldBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#059669"))));
        emeraldBtn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse("#10B981"))));
        emeraldBtn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, Brushes.White));
        emeraldBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        emeraldBtn.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        styles.Add(emeraldBtn);

        var emeraldHover = new Style(x => x.OfType<Button>().Class("primary-emerald").Class(":pointerover"));
        emeraldHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#10B981"))));
        styles.Add(emeraldHover);

        var navBtn = new Style(x => x.OfType<Button>().Class("nav-btn"));
        navBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        navBtn.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        navBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        navBtn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextSecondary));
        navBtn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 8)));
        navBtn.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 13.0));
        styles.Add(navBtn);

        var navHover = new Style(x => x.OfType<Button>().Class("nav-btn").Class(":pointerover"));
        navHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, HoverBg));
        navHover.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        styles.Add(navHover);

        var navActive = new Style(x => x.OfType<Button>().Class("nav-active"));
        navActive.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, NavActiveBg));
        navActive.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        navActive.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        navActive.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        styles.Add(navActive);

        var chipBtn = new Style(x => x.OfType<Button>().Class("chip"));
        chipBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(14)));
        chipBtn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(11, 4)));
        chipBtn.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 11.5));
        chipBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        chipBtn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        styles.Add(chipBtn);

        var chipActive = new Style(x => x.OfType<Button>().Class("chip-active"));
        chipActive.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, NavActiveBg));
        chipActive.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderFocus));
        chipActive.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, AccentCyan));
        chipActive.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        styles.Add(chipActive);

        var tabItem = new Style(x => x.OfType<TabItem>());
        tabItem.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 13.5));
        tabItem.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        tabItem.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextMuted));
        tabItem.Setters.Add(new Setter(Layoutable.MinHeightProperty, 38.0));
        tabItem.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(16, 8)));
        styles.Add(tabItem);

        var tabItemSelected = new Style(x => x.OfType<TabItem>().Class(":selected"));
        tabItemSelected.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        styles.Add(tabItemSelected);

        var listBox = new Style(x => x.OfType<ListBox>());
        listBox.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        listBox.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        listBox.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        listBox.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        listBox.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(6)));
        styles.Add(listBox);

        var listItem = new Style(x => x.OfType<ListBoxItem>());
        listItem.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(7)));
        listItem.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(8, 6)));
        listItem.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        styles.Add(listItem);

        var listItemHover = new Style(x => x.OfType<ListBoxItem>().Class(":pointerover"));
        listItemHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, HoverBg));
        styles.Add(listItemHover);

        var listItemSel = new Style(x => x.OfType<ListBoxItem>().Class(":selected"));
        listItemSel.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, NavActiveBg));
        styles.Add(listItemSel);

        var dg = new Style(x => x.OfType<DataGrid>());
        dg.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, CardBg));
        dg.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        dg.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        dg.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        dg.Setters.Add(new Setter(DataGrid.GridLinesVisibilityProperty, DataGridGridLinesVisibility.Horizontal));
        dg.Setters.Add(new Setter(DataGrid.HorizontalGridLinesBrushProperty, BorderSubtle));
        dg.Setters.Add(new Setter(DataGrid.RowBackgroundProperty, CardBg));
        dg.Setters.Add(new Setter(DataGrid.RowHeightProperty, 36.0));
        styles.Add(dg);

        var dgRow = new Style(x => x.OfType<DataGridRow>());
        dgRow.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, CardBg));
        dgRow.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        dgRow.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 12.5));
        styles.Add(dgRow);

        var dgRowHover = new Style(x => x.OfType<DataGridRow>().Class(":pointerover"));
        dgRowHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, HoverBg));
        styles.Add(dgRowHover);

        var dgRowSel = new Style(x => x.OfType<DataGridRow>().Class(":selected"));
        dgRowSel.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, NavActiveBg));
        styles.Add(dgRowSel);

        var dgHdr = new Style(x => x.OfType<DataGridColumnHeader>());
        dgHdr.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, RailBg));
        dgHdr.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextMuted));
        dgHdr.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 11.5));
        dgHdr.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        dgHdr.Setters.Add(new Setter(Layoutable.MinHeightProperty, 36.0));
        dgHdr.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(8, 0)));
        styles.Add(dgHdr);

        var textBox = new Style(x => x.OfType<TextBox>());
        textBox.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        textBox.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        textBox.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        textBox.Setters.Add(new Setter(Layoutable.MinHeightProperty, 34.0));
        styles.Add(textBox);

        foreach (var sel in new[]
        {
            new Style(x => x.OfType<TextBox>().Class("attr-num")),
            new Style(x => x.OfType<TextBox>().Class("attr-num").Class(":pointerover")),
            new Style(x => x.OfType<TextBox>().Class("attr-num").Class(":focus")),
        })
        {
            sel.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
            sel.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent));
            sel.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
            sel.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
            sel.Setters.Add(new Setter(Layoutable.MinHeightProperty, 0.0));
            sel.Setters.Add(new Setter(Layoutable.MinWidthProperty, 0.0));
            styles.Add(sel);
        }

        var combo = new Style(x => x.OfType<ComboBox>());
        combo.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        combo.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        combo.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        combo.Setters.Add(new Setter(Layoutable.MinHeightProperty, 34.0));
        styles.Add(combo);

        var nud = new Style(x => x.OfType<NumericUpDown>());
        nud.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(8)));
        nud.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        nud.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        nud.Setters.Add(new Setter(Layoutable.MinHeightProperty, 34.0));
        styles.Add(nud);
    }

    public static Grid PageHeader(string title, string? subtitle = null, Control? rightActions = null)
    {
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Foreground = TextPrimary,
            LetterSpacing = -0.2,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var leftStack = new StackPanel
        {
            Spacing = 3,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { titleBlock },
        };
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            leftStack.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 13,
                Foreground = TextMuted,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }

        var g = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 16,
            Margin = new Thickness(0, 0, 0, 4),
        };
        g.Children.Add(leftStack);
        if (rightActions is not null)
        {
            Grid.SetColumn(rightActions, 1);
            rightActions.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(rightActions);
        }
        return g;
    }

    public static IBrush ScoreBrush(double score) => score switch
    {
        >= 80 => AccentEmerald,
        >= 68 => AccentCyan,
        >= 56 => AccentAmber,
        _ => AccentRed,
    };

    public readonly record struct AttrVisualStyle(IBrush Text, IBrush Fill, IBrush Border, FontWeight Weight);

    public static AttrVisualStyle AttrStyle(int val, bool lowerIsBetter = false)
    {
        int eff = lowerIsBetter ? Math.Clamp(21 - val, 1, 20) : Math.Clamp(val, 1, 20);
        if (eff <= 5)
        {
            var c = Color.Parse(IsDark ? "#F87171" : "#DC2626");
            return new(new SolidColorBrush(c), new SolidColorBrush(c, 0.12), new SolidColorBrush(c, 0.38), FontWeight.SemiBold);
        }
        if (eff <= 9)
        {
            return new(TextMuted, SurfaceBg, BorderSubtle, FontWeight.Medium);
        }
        if (eff <= 13)
        {
            var c = Color.Parse(IsDark ? "#FBBF24" : "#B45309");
            return new(new SolidColorBrush(c), new SolidColorBrush(c, 0.10), new SolidColorBrush(c, 0.35), FontWeight.SemiBold);
        }
        if (eff <= 16)
        {
            var c = AccentCyan.Color;
            return new(new SolidColorBrush(c), new SolidColorBrush(c, 0.15), new SolidColorBrush(c, 0.45), FontWeight.Bold);
        }
        var em = AccentEmerald.Color;
        return new(new SolidColorBrush(em), new SolidColorBrush(em, 0.24), new SolidColorBrush(em, 0.72), FontWeight.Black);
    }

    public static IBrush AttrBrush(int val) => AttrStyle(val).Text;

    public static Border Card(string title, Control body, Control? headerRight = null, IBrush? accentBorder = null)
    {
        var headGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 14.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = TextPrimary,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        headGrid.Children.Add(titleBlock);
        if (headerRight is not null)
        {
            Grid.SetColumn(headerRight, 1);
            headGrid.Children.Add(headerRight);
        }

        IBrush border = accentBorder is SolidColorBrush sc
            ? new SolidColorBrush(sc.Color, 0.45)
            : BorderSubtle;

        return new Border
        {
            Background = CardBg,
            BorderBrush = border,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = CardPadding,
            BoxShadow = CardShadow(),
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { headGrid, body },
            },
        };
    }

    public static Border HeroCard(string eyebrow, Control body, IBrush accent, Control? headerRight = null)
    {
        var c = ((SolidColorBrush)accent).Color;
        var headGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        var eyebrowBlock = new TextBlock
        {
            Text = eyebrow.ToUpperInvariant(),
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 0.7,
            Foreground = accent,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        headGrid.Children.Add(eyebrowBlock);
        if (headerRight is not null)
        {
            Grid.SetColumn(headerRight, 1);
            headGrid.Children.Add(headerRight);
        }

        IBrush heroBg = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(CardElevatedBg.Color, 0),
                new GradientStop(CardBg.Color, 1),
            },
        };

        return new Border
        {
            Background = heroBg,
            BorderBrush = new SolidColorBrush(c, 0.45),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20, 18),
            BoxShadow = CardShadow(),
            Child = new StackPanel
            {
                Spacing = 12,
                Children = { headGrid, body },
            },
        };
    }

    public static Border SectionDivider() => new()
    {
        Height = 1,
        Background = BorderSubtle,
        Margin = new Thickness(0, 4),
    };

    public static Border GradeBadge(string grade, double fontSize = 13)
    {
        IBrush fill = grade switch
        {
            "S" or "A" => AccentEmerald,
            "B" => AccentCyan,
            "C" => AccentAmber,
            _ => AccentRed,
        };
        return new Border
        {
            Background = new SolidColorBrush(((SolidColorBrush)fill).Color, 0.18),
            BorderBrush = fill,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(7, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = grade,
                FontSize = fontSize,
                FontWeight = FontWeight.Bold,
                Foreground = fill,
            },
        };
    }

    public static Border Pill(string text, IBrush color, double fontSize = 11.5)
    {
        var c = ((SolidColorBrush)color).Color;
        return new Border
        {
            Background = new SolidColorBrush(c, 0.14),
            BorderBrush = new SolidColorBrush(c, 0.55),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                FontWeight = FontWeight.Medium,
                Foreground = color,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
    }

    public static Border KpiTile(string label, string value, IBrush accent, string? subtext = null)
    {
        var sp = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new Border
                {
                    Width = 24,
                    Height = 3,
                    CornerRadius = new CornerRadius(2),
                    Background = accent,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(0, 0, 0, 2),
                },
                new TextBlock { Text = label.ToUpperInvariant(), FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = TextMuted, LetterSpacing = 0.5 },
                new TextBlock { Text = value, FontSize = 23, FontWeight = FontWeight.Bold, Foreground = accent, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
        if (!string.IsNullOrWhiteSpace(subtext))
            sp.Children.Add(new TextBlock { Text = subtext, FontSize = 12, Foreground = TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis });

        return new Border
        {
            Background = CardBg,
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 13),
            BoxShadow = CardShadow(),
            Child = sp,
        };
    }

    public static Border AvatarMonogram(string name, string subBadge, IBrush ringBrush, double size = 44)
    {
        var c = ((SolidColorBrush)ringBrush).Color;
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string initials = parts.Length >= 2
            ? $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}"
            : (name.Length >= 2 ? name[..2].ToUpperInvariant() : name.ToUpperInvariant());

        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2.0),
            Background = new SolidColorBrush(c, 0.16),
            BorderBrush = ringBrush,
            BorderThickness = new Thickness(2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = -1,
                Children =
                {
                    new TextBlock { Text = initials, FontSize = size * 0.34, FontWeight = FontWeight.Bold, Foreground = ringBrush, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = subBadge, FontSize = 8.5, FontWeight = FontWeight.SemiBold, Foreground = TextSecondary, HorizontalAlignment = HorizontalAlignment.Center },
                },
            },
        };
    }

    public static Avalonia.Controls.Shapes.Path NavGlyph(string pathData, IBrush brush, double size = 15) => new()
    {
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        Fill = brush,
        Data = Geometry.Parse(pathData),
        VerticalAlignment = VerticalAlignment.Center,
    };
}
