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

    public static SolidColorBrush CanvasBg { get; } = new(Color.Parse("#080D17"));
    public static SolidColorBrush RailBg { get; } = new(Color.Parse("#0C1322"));
    public static SolidColorBrush SurfaceBg { get; } = new(Color.Parse("#111A2C"));
    public static SolidColorBrush CardBg { get; } = new(Color.Parse("#152035"));
    public static SolidColorBrush CardElevatedBg { get; } = new(Color.Parse("#1B2A44"));
    public static SolidColorBrush HoverBg { get; } = new(Color.Parse("#233554"));
    public static SolidColorBrush NavActiveBg { get; } = new(Color.Parse("#132F4C"));
    public static SolidColorBrush BorderSubtle { get; } = new(Color.Parse("#23334F"));
    public static SolidColorBrush BorderFocus { get; } = new(Color.Parse("#38BDF8"));

    public static SolidColorBrush TextPrimary { get; } = new(Color.Parse("#F1F5F9"));
    public static SolidColorBrush TextSecondary { get; } = new(Color.Parse("#CBD5E1"));
    public static SolidColorBrush TextMuted { get; } = new(Color.Parse("#8B9BB4"));

    public static SolidColorBrush AccentCyan { get; } = new(Color.Parse("#38BDF8"));
    public static SolidColorBrush AccentEmerald { get; } = new(Color.Parse("#22C55E"));
    public static SolidColorBrush AccentAmber { get; } = new(Color.Parse("#F59E0B"));
    public static SolidColorBrush AccentRed { get; } = new(Color.Parse("#EF4444"));
    public static SolidColorBrush AccentViolet { get; } = new(Color.Parse("#818CF8"));

    public static event Action? ThemeChanged;

    public static void SetMode(UiThemeMode mode)
    {
        Mode = mode;
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = mode == UiThemeMode.Light ? ThemeVariant.Light : ThemeVariant.Dark;

        if (mode == UiThemeMode.Dark)
        {
            CanvasBg.Color = Color.Parse("#080D17");
            RailBg.Color = Color.Parse("#0C1322");
            SurfaceBg.Color = Color.Parse("#111A2C");
            CardBg.Color = Color.Parse("#152035");
            CardElevatedBg.Color = Color.Parse("#1B2A44");
            HoverBg.Color = Color.Parse("#233554");
            NavActiveBg.Color = Color.Parse("#132F4C");
            BorderSubtle.Color = Color.Parse("#23334F");
            TextPrimary.Color = Color.Parse("#F1F5F9");
            TextSecondary.Color = Color.Parse("#CBD5E1");
            TextMuted.Color = Color.Parse("#8B9BB4");
            AccentCyan.Color = Color.Parse("#38BDF8");
            AccentEmerald.Color = Color.Parse("#22C55E");
            AccentAmber.Color = Color.Parse("#F59E0B");
            AccentRed.Color = Color.Parse("#EF4444");
            AccentViolet.Color = Color.Parse("#818CF8");
        }
        else
        {
            CanvasBg.Color = Color.Parse("#EEF2F6");
            RailBg.Color = Color.Parse("#E2E8F0");
            SurfaceBg.Color = Color.Parse("#FFFFFF");
            CardBg.Color = Color.Parse("#FFFFFF");
            CardElevatedBg.Color = Color.Parse("#F1F5F9");
            HoverBg.Color = Color.Parse("#E2E8F0");
            NavActiveBg.Color = Color.Parse("#DBEAFE");
            BorderSubtle.Color = Color.Parse("#CBD5E1");
            TextPrimary.Color = Color.Parse("#0F172A");
            TextSecondary.Color = Color.Parse("#334155");
            TextMuted.Color = Color.Parse("#475569");
            AccentCyan.Color = Color.Parse("#0284C7");
            AccentEmerald.Color = Color.Parse("#15803D");
            AccentAmber.Color = Color.Parse("#B45309");
            AccentRed.Color = Color.Parse("#DC2626");
            AccentViolet.Color = Color.Parse("#4F46E5");
        }

        ThemeChanged?.Invoke();
    }

    public static void ApplyGlobalStyles(Styles styles)
    {
        var btn = new Style(x => x.OfType<Button>());
        btn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        btn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, CardElevatedBg));
        btn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        btn.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        btn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        btn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 5)));
        btn.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 12.5));
        styles.Add(btn);

        var btnHover = new Style(x => x.OfType<Button>().Class(":pointerover"));
        btnHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, HoverBg));
        btnHover.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderFocus));
        styles.Add(btnHover);

        var accentBtn = new Style(x => x.OfType<Button>().Class("accent"));
        accentBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#0284C7"))));
        accentBtn.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, new SolidColorBrush(Color.Parse("#38BDF8"))));
        accentBtn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, Brushes.White));
        accentBtn.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        styles.Add(accentBtn);

        var accentHover = new Style(x => x.OfType<Button>().Class("accent").Class(":pointerover"));
        accentHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, new SolidColorBrush(Color.Parse("#0EA5E9"))));
        styles.Add(accentHover);

        var navBtn = new Style(x => x.OfType<Button>().Class("nav-btn"));
        navBtn.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        navBtn.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        navBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        navBtn.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextSecondary));
        navBtn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 7)));
        styles.Add(navBtn);

        var navHover = new Style(x => x.OfType<Button>().Class("nav-btn").Class(":pointerover"));
        navHover.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, CardElevatedBg));
        navHover.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        styles.Add(navHover);

        var navActive = new Style(x => x.OfType<Button>().Class("nav-active"));
        navActive.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, NavActiveBg));
        navActive.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderFocus));
        navActive.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        navActive.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextPrimary));
        navActive.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        styles.Add(navActive);

        var chipBtn = new Style(x => x.OfType<Button>().Class("chip"));
        chipBtn.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(14)));
        chipBtn.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(10, 4)));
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
        tabItem.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 13.0));
        tabItem.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        tabItem.Setters.Add(new Setter(Layoutable.MinHeightProperty, 32.0));
        tabItem.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(12, 6)));
        styles.Add(tabItem);

        var listBox = new Style(x => x.OfType<ListBox>());
        listBox.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        listBox.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        listBox.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        listBox.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        listBox.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(4)));
        styles.Add(listBox);

        var dg = new Style(x => x.OfType<DataGrid>());
        dg.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, SurfaceBg));
        dg.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        dg.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)));
        dg.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        dg.Setters.Add(new Setter(DataGrid.GridLinesVisibilityProperty, DataGridGridLinesVisibility.Horizontal));
        dg.Setters.Add(new Setter(DataGrid.HorizontalGridLinesBrushProperty, BorderSubtle));
        dg.Setters.Add(new Setter(DataGrid.RowBackgroundProperty, SurfaceBg));
        styles.Add(dg);

        var dgHdr = new Style(x => x.OfType<DataGridColumnHeader>());
        dgHdr.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, RailBg));
        dgHdr.Setters.Add(new Setter(TemplatedControl.ForegroundProperty, TextMuted));
        dgHdr.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 12.0));
        dgHdr.Setters.Add(new Setter(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
        dgHdr.Setters.Add(new Setter(Layoutable.MinHeightProperty, 32.0));
        styles.Add(dgHdr);

        var textBox = new Style(x => x.OfType<TextBox>());
        textBox.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        textBox.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        textBox.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, RailBg));
        styles.Add(textBox);

        var combo = new Style(x => x.OfType<ComboBox>());
        combo.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        combo.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        combo.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, RailBg));
        styles.Add(combo);

        var nud = new Style(x => x.OfType<NumericUpDown>());
        nud.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(6)));
        nud.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, BorderSubtle));
        nud.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, RailBg));
        styles.Add(nud);
    }

    public static IBrush ScoreBrush(double score) => score switch
    {
        >= 80 => AccentEmerald,
        >= 68 => AccentCyan,
        >= 56 => AccentAmber,
        _ => AccentRed,
    };

    public static IBrush AttrBrush(int val) => val switch
    {
        >= 16 => AccentEmerald,
        >= 12 => AccentCyan,
        >= 8 => AccentAmber,
        _ => TextMuted,
    };

    public static Border Card(string title, Control body, Control? headerRight = null, IBrush? accentBorder = null)
    {
        var headGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
        headGrid.Children.Add(new Border
        {
            Width = 3,
            Height = 14,
            CornerRadius = new CornerRadius(2),
            Background = accentBorder ?? AccentCyan,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var titleBlock = new TextBlock
        {
            Text = title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = TextPrimary,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        Grid.SetColumn(titleBlock, 1);
        headGrid.Children.Add(titleBlock);
        if (headerRight is not null)
        {
            Grid.SetColumn(headerRight, 2);
            headGrid.Children.Add(headerRight);
        }

        return new Border
        {
            Background = CardBg,
            BorderBrush = accentBorder ?? BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(13, 11),
            Child = new StackPanel
            {
                Spacing = 9,
                Children = { headGrid, body },
            },
        };
    }

    public static Border HeroCard(string eyebrow, Control body, IBrush accent, Control? headerRight = null)
    {
        var c = ((SolidColorBrush)accent).Color;
        var headGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8 };
        headGrid.Children.Add(new Border
        {
            Width = 3,
            Height = 13,
            CornerRadius = new CornerRadius(2),
            Background = accent,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var eyebrowBlock = new TextBlock
        {
            Text = eyebrow.ToUpperInvariant(),
            FontSize = 10.5,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 0.7,
            Foreground = accent,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        Grid.SetColumn(eyebrowBlock, 1);
        headGrid.Children.Add(eyebrowBlock);
        if (headerRight is not null)
        {
            Grid.SetColumn(headerRight, 2);
            headGrid.Children.Add(headerRight);
        }

        return new Border
        {
            Background = CardElevatedBg,
            BorderBrush = new SolidColorBrush(c, 0.55),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12),
            Child = new StackPanel
            {
                Spacing = 9,
                Children = { headGrid, body },
            },
        };
    }

    public static Border SectionDivider() => new()
    {
        Height = 1,
        Background = BorderSubtle,
        Margin = new Thickness(0, 2),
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
            Padding = new Thickness(6, 2),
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
            Padding = new Thickness(7, 3),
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
        var c = ((SolidColorBrush)accent).Color;
        var sp = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = label.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = TextMuted, LetterSpacing = 0.5 },
                new TextBlock { Text = value, FontSize = 20, FontWeight = FontWeight.Bold, Foreground = accent, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
        if (!string.IsNullOrWhiteSpace(subtext))
            sp.Children.Add(new TextBlock { Text = subtext, FontSize = 11, Foreground = TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis });

        return new Border
        {
            Background = SurfaceBg,
            BorderBrush = new SolidColorBrush(c, 0.45),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(12, 8),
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
