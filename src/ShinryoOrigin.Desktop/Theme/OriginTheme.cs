using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Desktop.Theme;

public static class OriginTheme
{
    public static UiThemeMode Mode { get; private set; } = UiThemeMode.Dark;
    public static bool IsDark => Mode == UiThemeMode.Dark;

    public static SolidColorBrush CanvasBg { get; } = new(Color.Parse("#0B101B"));
    public static SolidColorBrush RailBg { get; } = new(Color.Parse("#0F1624"));
    public static SolidColorBrush SurfaceBg { get; } = new(Color.Parse("#131C2E"));
    public static SolidColorBrush CardBg { get; } = new(Color.Parse("#162136"));
    public static SolidColorBrush CardElevatedBg { get; } = new(Color.Parse("#1B2840"));
    public static SolidColorBrush BorderSubtle { get; } = new(Color.Parse("#24324B"));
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
            CanvasBg.Color = Color.Parse("#0B101B");
            RailBg.Color = Color.Parse("#0F1624");
            SurfaceBg.Color = Color.Parse("#131C2E");
            CardBg.Color = Color.Parse("#162136");
            CardElevatedBg.Color = Color.Parse("#1B2840");
            BorderSubtle.Color = Color.Parse("#24324B");
            TextPrimary.Color = Color.Parse("#F1F5F9");
            TextSecondary.Color = Color.Parse("#CBD5E1");
            TextMuted.Color = Color.Parse("#8B9BB4");
        }
        else
        {
            CanvasBg.Color = Color.Parse("#F1F5F9");
            RailBg.Color = Color.Parse("#E2E8F0");
            SurfaceBg.Color = Color.Parse("#FFFFFF");
            CardBg.Color = Color.Parse("#FFFFFF");
            CardElevatedBg.Color = Color.Parse("#F8FAFC");
            BorderSubtle.Color = Color.Parse("#CBD5E1");
            TextPrimary.Color = Color.Parse("#0F172A");
            TextSecondary.Color = Color.Parse("#334155");
            TextMuted.Color = Color.Parse("#64748B");
        }

        ThemeChanged?.Invoke();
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
            FontSize = 13.5,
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
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 12),
            Child = new StackPanel
            {
                Spacing = 10,
                Children = { headGrid, body },
            },
        };
    }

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
}
