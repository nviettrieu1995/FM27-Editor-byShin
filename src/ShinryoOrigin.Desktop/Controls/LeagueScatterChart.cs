using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ShinryoOrigin.Analytics.DataHub;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Custom Attack-vs-Defence FM27 Data Hub scatter plot comparing all league clubs against league averages.</summary>
public sealed class LeagueScatterChart : Control
{
    public IReadOnlyList<LeagueClubScatterPoint> Clubs { get; set; } = [];
    public double AvgAttack { get; set; } = 70;
    public double AvgDefence { get; set; } = 70;

    public LeagueScatterChart()
    {
        MinHeight = 250;
        MinWidth = 300;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double w = Bounds.Width;
        double h = Bounds.Height;
        if (w < 140 || h < 140) return;

        var plot = new Rect(38, 16, w - 56, h - 42);
        context.DrawRectangle(OriginTheme.SurfaceBg, new Pen(OriginTheme.BorderSubtle, 1), plot, 6, 6);

        if (Clubs.Count == 0) return;

        double minX = Math.Floor(Math.Min(AvgAttack - 8, Clubs.Min(c => c.AttackScore)) - 2);
        double maxX = Math.Ceiling(Math.Max(AvgAttack + 8, Clubs.Max(c => c.AttackScore)) + 2);
        double minY = Math.Floor(Math.Min(AvgDefence - 8, Clubs.Min(c => c.DefenceScore)) - 2);
        double maxY = Math.Ceiling(Math.Max(AvgDefence + 8, Clubs.Max(c => c.DefenceScore)) + 2);

        double MapX(double atk) => plot.Left + (atk - minX) / Math.Max(1, maxX - minX) * plot.Width;
        double MapY(double def) => plot.Bottom - (def - minY) / Math.Max(1, maxY - minY) * plot.Height;

        // 4 subtle Data Hub quadrant washes
        double avgPx = MapX(AvgAttack);
        double avgPy = MapY(AvgDefence);
        context.DrawRectangle(new SolidColorBrush(Color.FromArgb(16, 34, 197, 94)), null, new Rect(avgPx, plot.Top, Math.Max(0, plot.Right - avgPx), Math.Max(0, avgPy - plot.Top)));
        context.DrawRectangle(new SolidColorBrush(Color.FromArgb(11, 239, 68, 68)), null, new Rect(plot.Left, avgPy, Math.Max(0, avgPx - plot.Left), Math.Max(0, plot.Bottom - avgPy)));

        // League average crosshairs
        var dashPen = new Pen(new SolidColorBrush(Color.FromArgb(145, 148, 163, 184)), 1, new DashStyle([4, 4], 0));
        context.DrawLine(dashPen, new Point(avgPx, plot.Top), new Point(avgPx, plot.Bottom));
        context.DrawLine(dashPen, new Point(plot.Left, avgPy), new Point(plot.Right, avgPy));

        var axisTf = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
        var qTf = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Medium);

        void DrawCornerNote(string txt, IBrush brush, double x, double y, bool rightAlign)
        {
            var ft = new FormattedText(txt, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, qTf, 10, brush);
            context.DrawText(ft, new Point(rightAlign ? x - ft.Width : x, y));
        }
        DrawCornerNote(Loc.T("Balanced", "Công thủ tốt"), OriginTheme.AccentEmerald, plot.Right - 8, plot.Top + 6, true);
        DrawCornerNote(Loc.T("Solid Def", "Chắc chắn"), OriginTheme.TextMuted, plot.Left + 8, plot.Top + 6, false);
        DrawCornerNote(Loc.T("Leaky", "Cần cải thiện"), OriginTheme.TextMuted, plot.Left + 8, plot.Bottom - 18, false);
        DrawCornerNote(Loc.T("Attack Heavy", "Tấn công mạnh"), OriginTheme.TextMuted, plot.Right - 8, plot.Bottom - 18, true);

        var atkLabel = new FormattedText(Loc.T($"Attack ({minX:0}-{maxX:0}) ->", $"Tấn công ({minX:0}-{maxX:0}) ->"), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, axisTf, 10.5, OriginTheme.TextMuted);
        var defLabel = new FormattedText(Loc.T($"Def ({maxY:0})", $"Thủ ({maxY:0})"), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, axisTf, 10.5, OriginTheme.TextMuted);
        context.DrawText(atkLabel, new Point(plot.Right - atkLabel.Width, plot.Bottom + 6));
        context.DrawText(defLabel, new Point(4, plot.Top));

        // Draw ordinary clubs first, then opponent, then target club so highlights stay crisp on top
        var placedLabels = new List<Rect>();
        foreach (var club in Clubs.OrderBy(c => c.IsTargetClub ? 2 : c.IsOpponentClub ? 1 : 0))
        {
            double px = MapX(club.AttackScore);
            double py = MapY(club.DefenceScore);
            double r = club.IsTargetClub ? 6.5 : club.IsOpponentClub ? 5.5 : 4.0;
            IBrush fill = club.IsTargetClub
                ? OriginTheme.AccentEmerald
                : club.IsOpponentClub
                    ? OriginTheme.AccentAmber
                    : new SolidColorBrush(Color.Parse("#64748B"));

            context.DrawEllipse(fill, new Pen(OriginTheme.CanvasBg, 1.2), new Point(px, py), r, r);

            if (club.IsTargetClub || club.IsOpponentClub || club.OverallScore >= Clubs.Max(x => x.OverallScore) - 2.0)
            {
                var lbl = new FormattedText(club.ShortName.Length > 0 ? club.ShortName : club.ClubName, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, axisTf, 10.5, club.IsTargetClub ? OriginTheme.AccentEmerald : OriginTheme.TextPrimary);
                double tx = Math.Clamp(px + 8, plot.Left + 2, plot.Right - lbl.Width - 2);
                double ty = Math.Clamp(py - lbl.Height / 2.0, plot.Top + 2, plot.Bottom - lbl.Height - 2);
                var rect = new Rect(tx, ty, lbl.Width, lbl.Height);
                if (placedLabels.Any(p => p.Intersects(rect)))
                    ty = Math.Clamp(ty - (lbl.Height + 4), plot.Top + 2, plot.Bottom - lbl.Height - 2);
                placedLabels.Add(new Rect(tx, ty, lbl.Width, lbl.Height));
                context.DrawText(lbl, new Point(tx, ty));
            }
        }
    }
}
