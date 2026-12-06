using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Interactive Data Hub Scatter Plot displaying scout targets across 4 FM27 analytical quadrants with click-to-select dots.</summary>
public sealed class PlayerScoutScatterChart : Control
{
    public IReadOnlyList<ScoutScatterPoint> Points { get; set; } = [];
    public string XAxisLabel { get; set; } = "X";
    public string YAxisLabel { get; set; } = "Y";
    public string GoldenCornerLabel { get; set; } = "Golden Zone";
    public double AvgX { get; set; }
    public double AvgY { get; set; }
    public bool LowerXIsBetter { get; set; }
    public int? SelectedPlayerId { get; set; }

    public event Action<PlayerEntity>? PlayerSelected;

    readonly List<(Point Center, double Radius, PlayerEntity Player)> _hitBoxes = [];

    public PlayerScoutScatterChart()
    {
        MinHeight = 330;
        MinWidth = 380;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    public void UpdateFromSummary(ScoutScatterSummary summary, int? selectedPlayerId = null)
    {
        Points = summary.Points;
        XAxisLabel = Loc.IsVi ? summary.XAxisVi : summary.XAxisEn;
        YAxisLabel = Loc.IsVi ? summary.YAxisVi : summary.YAxisEn;
        GoldenCornerLabel = Loc.IsVi ? summary.GoldenCornerVi : summary.GoldenCornerEn;
        AvgX = summary.AvgX;
        AvgY = summary.AvgY;
        LowerXIsBetter = summary.LowerXIsBetter;
        SelectedPlayerId = selectedPlayerId;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_hitBoxes.Count == 0) return;

        var pos = e.GetPosition(this);
        PlayerEntity? best = null;
        double bestDist = 16.0;
        foreach (var (center, _, player) in _hitBoxes)
        {
            double dx = pos.X - center.X;
            double dy = pos.Y - center.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist <= bestDist)
            {
                bestDist = dist;
                best = player;
            }
        }
        if (best is not null)
        {
            SelectedPlayerId = best.Id;
            InvalidateVisual();
            PlayerSelected?.Invoke(best);
            e.Handled = true;
        }
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _hitBoxes.Clear();

        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w < 160 || h < 160) return;

        var plot = new Rect(46, 24, w - 64, h - 52);
        context.DrawRectangle(OriginTheme.SurfaceBg, new Pen(OriginTheme.BorderSubtle, 1), plot, 8, 8);

        var axisTf = new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.SemiBold);
        var smallTf = new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.Medium);

        if (Points.Count == 0)
        {
            var emptyFt = new FormattedText(
                Loc.T("No matching players for scatter plot.", "Chưa có dữ liệu cầu thủ khớp bộ lọc để vẽ biểu đồ."),
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                smallTf,
                12,
                OriginTheme.TextMuted);
            context.DrawText(emptyFt, new Point(plot.Center.X - emptyFt.Width / 2.0, plot.Center.Y - emptyFt.Height / 2.0));
            return;
        }

        double rawMinX = Math.Min(AvgX, Points.Min(p => p.X));
        double rawMaxX = Math.Max(AvgX, Points.Max(p => p.X));
        double rawMinY = Math.Min(AvgY, Points.Min(p => p.Y));
        double rawMaxY = Math.Max(AvgY, Points.Max(p => p.Y));

        double padX = Math.Max(1.0, (rawMaxX - rawMinX) * 0.08);
        double padY = Math.Max(1.0, (rawMaxY - rawMinY) * 0.08);
        double minX = rawMinX - padX;
        double maxX = rawMaxX + padX;
        double minY = rawMinY - padY;
        double maxY = rawMaxY + padY;

        double MapX(double x) => plot.Left + (x - minX) / Math.Max(1e-6, maxX - minX) * plot.Width;
        double MapY(double y) => plot.Bottom - (y - minY) / Math.Max(1e-6, maxY - minY) * plot.Height;

        double avgPx = Math.Clamp(MapX(AvgX), plot.Left + 8, plot.Right - 8);
        double avgPy = Math.Clamp(MapY(AvgY), plot.Top + 8, plot.Bottom - 8);

        // Highlight the Golden Quadrant in emerald tint
        var goldenRect = LowerXIsBetter
            ? new Rect(plot.Left, plot.Top, Math.Max(0, avgPx - plot.Left), Math.Max(0, avgPy - plot.Top))
            : new Rect(avgPx, plot.Top, Math.Max(0, plot.Right - avgPx), Math.Max(0, avgPy - plot.Top));
        context.DrawRectangle(new SolidColorBrush(Color.FromArgb(18, 34, 176, 125)), null, goldenRect);

        // Dashed average crosshairs
        var dashPen = new Pen(new SolidColorBrush(Color.FromArgb(145, 148, 163, 184)), 1, new DashStyle([4, 4], 0));
        context.DrawLine(dashPen, new Point(avgPx, plot.Top), new Point(avgPx, plot.Bottom));
        context.DrawLine(dashPen, new Point(plot.Left, avgPy), new Point(plot.Right, avgPy));

        // Golden quadrant label + Axis labels
        var goldFt = new FormattedText(GoldenCornerLabel, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, axisTf, 10.5, OriginTheme.AccentEmerald);
        double goldX = LowerXIsBetter ? plot.Left + 10 : Math.Max(plot.Left + 10, plot.Right - goldFt.Width - 10);
        context.DrawText(goldFt, new Point(goldX, plot.Top + 8));

        var xFt = new FormattedText($"{XAxisLabel}  [{rawMinX:0.#}..{rawMaxX:0.#}]", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, axisTf, 10.5, OriginTheme.TextMuted);
        var yFt = new FormattedText($"{YAxisLabel}  ({rawMaxY:0.#})", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, axisTf, 10.5, OriginTheme.TextMuted);
        context.DrawText(xFt, new Point(plot.Right - xFt.Width, plot.Bottom + 6));
        context.DrawText(yFt, new Point(plot.Left, 4));

        // Grade legend pills at bottom-left under plot
        var placedLabels = new List<Rect>();
        var orderedPoints = Points
            .OrderBy(p => p.Player.Id == SelectedPlayerId ? 2 : p.IsHighlight ? 1 : 0)
            .ToArray();

        int labeledCount = 0;

        foreach (var pt in orderedPoints)
        {
            double px = MapX(pt.X);
            double py = MapY(pt.Y);
            bool isSel = SelectedPlayerId.HasValue && pt.Player.Id == SelectedPlayerId.Value;
            double r = isSel ? 7.0 : pt.Grade is "A+" or "A" ? 5.2 : 4.2;

            IBrush dotBrush = pt.Grade switch
            {
                "A+" or "A" => OriginTheme.AccentEmerald,
                "B" => OriginTheme.AccentCyan,
                "C" => OriginTheme.AccentAmber,
                _ => new SolidColorBrush(Color.Parse("#64748B")),
            };

            if (isSel)
                context.DrawEllipse(new SolidColorBrush(Color.FromArgb(64, 56, 189, 248)), new Pen(OriginTheme.TextPrimary, 1.5), new Point(px, py), r + 5.0, r + 5.0);

            context.DrawEllipse(dotBrush, new Pen(OriginTheme.CanvasBg, 1.1), new Point(px, py), r, r);
            _hitBoxes.Add((new Point(px, py), r, pt.Player));

            bool wantLabel = isSel || (pt.IsHighlight && labeledCount < 11);
            if (wantLabel)
            {
                string shortName = pt.Player.LastName.Length > 0 ? pt.Player.LastName : pt.Player.DisplayName;
                var lbl = new FormattedText(
                    isSel ? $"{shortName} ({pt.Grade})" : shortName,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    axisTf,
                    isSel ? 11 : 10,
                    isSel ? OriginTheme.TextPrimary : OriginTheme.TextSecondary);

                double tx = Math.Clamp(px + 8, plot.Left + 4, plot.Right - lbl.Width - 4);
                double ty = Math.Clamp(py - lbl.Height / 2.0, plot.Top + 20, plot.Bottom - lbl.Height - 4);
                var rect = new Rect(tx, ty, lbl.Width, lbl.Height);
                if (isSel || !placedLabels.Any(r0 => r0.Intersects(rect)))
                {
                    placedLabels.Add(rect);
                    context.DrawText(lbl, new Point(tx, ty));
                    labeledCount++;
                }
            }
        }
    }
}
