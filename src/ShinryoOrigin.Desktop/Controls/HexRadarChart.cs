using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Custom polygon radar chart supporting 5 or 6 axes and dual comparison series.</summary>
public sealed class HexRadarChart : Control
{
    public IReadOnlyList<string> Axes { get; set; } = [];
    public IReadOnlyList<double> PrimaryValues { get; set; } = [];
    public IReadOnlyList<double>? SecondaryValues { get; set; }
    public string? PrimaryLegend { get; set; }
    public string? SecondaryLegend { get; set; }
    public double MaxScale { get; set; } = 100.0;
    public Color PrimaryColor { get; set; } = Color.Parse("#38BDF8");
    public Color SecondaryColor { get; set; } = Color.Parse("#F59E0B");

    public HexRadarChart()
    {
        MinHeight = 200;
        MinWidth = 210;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        int n = Math.Min(Axes.Count, PrimaryValues.Count);
        if (n < 3 || Bounds.Width < 80 || Bounds.Height < 80) return;

        double w = Bounds.Width;
        double h = Bounds.Height;
        bool hasLegend = !string.IsNullOrWhiteSpace(PrimaryLegend);
        var center = new Point(w / 2.0, h / 2.0 + (hasLegend ? 10 : 2));
        double radius = Math.Max(30, Math.Min(w, h - (hasLegend ? 18 : 0)) * 0.305);

        var gridPen = new Pen(OriginTheme.BorderSubtle, 1);
        var spokePen = new Pen(new SolidColorBrush(Color.FromArgb(90, 148, 163, 184)), 1);

        Point Vertex(int idx, double frac)
        {
            double angle = -Math.PI / 2.0 + idx * (2.0 * Math.PI / n);
            return new Point(center.X + Math.Cos(angle) * radius * frac, center.Y + Math.Sin(angle) * radius * frac);
        }

        // Draw 4 concentric rings
        for (int ring = 1; ring <= 4; ring++)
        {
            double frac = ring / 4.0;
            var poly = new StreamGeometry();
            using (var ctx = poly.Open())
            {
                ctx.BeginFigure(Vertex(0, frac), true);
                for (int i = 1; i < n; i++) ctx.LineTo(Vertex(i, frac));
                ctx.EndFigure(true);
            }
            context.DrawGeometry(null, gridPen, poly);
        }

        for (int i = 0; i < n; i++)
            context.DrawLine(spokePen, center, Vertex(i, 1.0));

        // Secondary series (League Avg / Starter)
        if (SecondaryValues is { Count: > 0 } sec && sec.Count >= n)
            DrawSeries(context, sec, n, Vertex, SecondaryColor, 0.14);

        // Primary series (Team / Candidate)
        DrawSeries(context, PrimaryValues, n, Vertex, PrimaryColor, 0.28);

        // Crisp 3px vertex dots on Primary series
        var dotFill = new SolidColorBrush(PrimaryColor);
        var dotRing = new Pen(OriginTheme.CardBg, 1.2);
        for (int i = 0; i < n; i++)
        {
            double frac = Math.Clamp(PrimaryValues[i] / MaxScale, 0.05, 1.0);
            context.DrawEllipse(dotFill, dotRing, Vertex(i, frac), 3.0, 3.0);
        }

        // Draw crisp axis labels + primary numeric values
        var typeface = new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.SemiBold);
        var valTypeface = new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.Bold);
        for (int i = 0; i < n; i++)
        {
            double angle = -Math.PI / 2.0 + i * (2.0 * Math.PI / n);
            double lx = center.X + Math.Cos(angle) * (radius + 22);
            double ly = center.Y + Math.Sin(angle) * (radius + 17);

            var lbl = new FormattedText(Axes[i], System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 11, OriginTheme.TextSecondary);
            var valText = new FormattedText($"{PrimaryValues[i]:0.#}", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, valTypeface, 11, new SolidColorBrush(PrimaryColor));

            double tx = Math.Clamp(lx - lbl.Width / 2.0, 2, w - lbl.Width - 2);
            double ty = Math.Clamp(ly - (lbl.Height + valText.Height) / 2.0, 2, h - lbl.Height - valText.Height - 2);
            context.DrawText(lbl, new Point(tx, ty));
            context.DrawText(valText, new Point(Math.Clamp(tx + (lbl.Width - valText.Width) / 2.0, 2, w - valText.Width - 2), ty + lbl.Height - 1));
        }

        if (!string.IsNullOrWhiteSpace(PrimaryLegend))
        {
            double lx = 6;
            double ly = 4;
            context.DrawEllipse(new SolidColorBrush(PrimaryColor), null, new Point(lx + 4, ly + 6), 4, 4);
            var pTxt = new FormattedText(PrimaryLegend, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 10.5, OriginTheme.TextSecondary);
            context.DrawText(pTxt, new Point(lx + 12, ly));
            if (!string.IsNullOrWhiteSpace(SecondaryLegend) && SecondaryValues is { Count: > 0 })
            {
                double sx = lx + 18 + pTxt.Width;
                context.DrawEllipse(new SolidColorBrush(SecondaryColor), null, new Point(sx + 4, ly + 6), 4, 4);
                var sTxt = new FormattedText(SecondaryLegend, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 10.5, OriginTheme.TextMuted);
                context.DrawText(sTxt, new Point(sx + 12, ly));
            }
        }
    }

    void DrawSeries(DrawingContext context, IReadOnlyList<double> values, int n, Func<int, double, Point> vertex, Color color, double fillOpacity)
    {
        var poly = new StreamGeometry();
        using (var ctx = poly.Open())
        {
            double f0 = Math.Clamp(values[0] / MaxScale, 0.05, 1.0);
            ctx.BeginFigure(vertex(0, f0), true);
            for (int i = 1; i < n; i++)
                ctx.LineTo(vertex(i, Math.Clamp(values[i] / MaxScale, 0.05, 1.0)));
            ctx.EndFigure(true);
        }
        context.DrawGeometry(new SolidColorBrush(color, fillOpacity), new Pen(new SolidColorBrush(color), 2.0), poly);
    }
}
