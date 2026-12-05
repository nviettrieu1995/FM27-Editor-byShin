using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>
/// Clean-room progress bar with explicit Grid layout and zero Avalonia FluentTheme MinWidth(200) collision bugs.
/// </summary>
public sealed class MetricBar : Control
{
    public double Value { get; }
    public double MaxValue { get; }
    public IBrush FillBrush { get; }

    public MetricBar(double value, double maxValue = 100, IBrush? fillBrush = null)
    {
        Value = Math.Clamp(value, 0, maxValue);
        MaxValue = Math.Max(1, maxValue);
        FillBrush = fillBrush ?? OriginTheme.ScoreBrush(Value / MaxValue * 100.0);
        MinWidth = 0;
        Height = 8;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var bounds = new Rect(0, 0, Bounds.Width, Bounds.Height);
        if (bounds.Width <= 1 || bounds.Height <= 1) return;

        var trackColor = OriginTheme.IsDark ? Color.Parse("#252B36") : Color.Parse("#E2E8F0");
        context.DrawRectangle(new SolidColorBrush(trackColor), null, bounds, 4, 4);

        double ratio = Math.Clamp(Value / MaxValue, 0, 1);
        double fillW = Math.Max(ratio > 0 ? 4 : 0, bounds.Width * ratio);
        if (fillW > 0)
            context.DrawRectangle(FillBrush, null, new Rect(0, 0, fillW, bounds.Height), 4, 4);
    }

    public static Grid Row(string label, double value, string? rightText = null, double maxValue = 100, IBrush? barBrush = null, double labelWidth = 175, double rowMinHeight = 26)
    {
        var g = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"{labelWidth},*,Auto"),
            ColumnSpacing = 12,
            MinHeight = rowMinHeight,
        };
        var lbl = new TextBlock
        {
            Text = label,
            FontSize = OriginTheme.TypeSm,
            Foreground = OriginTheme.TextSecondary,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var bar = new MetricBar(value, maxValue, barBrush);
        var valTxt = new TextBlock
        {
            Text = rightText ?? $"{value:0.0}",
            FontSize = OriginTheme.TypeBody,
            FontWeight = FontWeight.SemiBold,
            Foreground = barBrush ?? OriginTheme.TextPrimary,
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 46,
            TextAlignment = TextAlignment.Right,
        };
        g.Children.Add(lbl);
        Grid.SetColumn(bar, 1);
        g.Children.Add(bar);
        Grid.SetColumn(valTxt, 2);
        g.Children.Add(valTxt);
        return g;
    }
}

/// <summary>Center-zero head-to-head comparison bar showing which team/player leads an axis.</summary>
public sealed class DuelBar : Control
{
    public double LeftValue { get; }
    public double RightValue { get; }
    public double ScaleMax { get; }
    public IBrush RightBrush { get; }

    public DuelBar(double leftValue, double rightValue, double scaleMax = 25, IBrush? rightBrush = null)
    {
        LeftValue = leftValue;
        RightValue = rightValue;
        ScaleMax = Math.Max(1, scaleMax);
        RightBrush = rightBrush ?? OriginTheme.AccentAmber;
        MinWidth = 0;
        Height = 9;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w <= 2) return;

        var trackColor = OriginTheme.IsDark ? Color.Parse("#1F2A3E") : Color.Parse("#E2E8F0");
        context.DrawRectangle(new SolidColorBrush(trackColor), null, new Rect(0, 0, w, h), 4, 4);

        double mid = w / 2.0;
        context.DrawLine(new Pen(OriginTheme.BorderSubtle, 1), new Point(mid, 0), new Point(mid, h));

        double diff = LeftValue - RightValue;
        double frac = Math.Clamp(Math.Abs(diff) / ScaleMax, 0, 1);
        double barW = frac * (mid - 2);
        if (barW < 2) return;

        if (diff > 0)
            context.DrawRectangle(OriginTheme.AccentCyan, null, new Rect(mid - barW, 1, barW, h - 2), 3, 3);
        else
            context.DrawRectangle(RightBrush, null, new Rect(mid, 1, barW, h - 2), 3, 3);
    }
}
