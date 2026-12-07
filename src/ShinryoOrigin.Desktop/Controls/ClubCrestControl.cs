using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>
/// Heraldic club crest control that loads local FM logopack PNGs when present,
/// or renders a tailored clean-room geometric shield with club colors, pattern, and monogram.
/// </summary>
public sealed class ClubCrestControl : Control
{
    public int ClubId { get; }
    public string ClubName { get; }
    public string Monogram { get; }
    public double CrestSize { get; }

    public ClubCrestControl(ClubEntity club, double size = 32)
        : this(club.Id, club.Name, club.ShortName, size)
    {
    }

    public ClubCrestControl(int clubId, string clubName, string shortName, double size = 32)
    {
        ClubId = clubId;
        ClubName = clubName;
        Monogram = BuildMonogram(clubName, shortName);
        CrestSize = size;

        Width = size;
        Height = size;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;

        AttachedToVisualTree += (_, _) =>
        {
            MediaAssetResolver.AssetsIndexed += OnAssetsIndexed;
            InvalidateVisual();
        };
        DetachedFromVisualTree += (_, _) => MediaAssetResolver.AssetsIndexed -= OnAssetsIndexed;
    }

    void OnAssetsIndexed() => InvalidateVisual();

    static string BuildMonogram(string clubName, string shortName)
    {
        if (!string.IsNullOrWhiteSpace(shortName))
            return shortName.Trim()[..Math.Min(3, shortName.Trim().Length)].ToUpperInvariant();
        var words = (clubName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
            return $"{char.ToUpperInvariant(words[0][0])}{char.ToUpperInvariant(words[1][0])}";
        if (words.Length == 1 && words[0].Length > 0)
            return words[0][..Math.Min(3, words[0].Length)].ToUpperInvariant();
        return "FC";
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double s = Math.Min(Bounds.Width > 0 ? Bounds.Width : CrestSize, Bounds.Height > 0 ? Bounds.Height : CrestSize);
        if (s < 12) return;

        var logo = MediaAssetResolver.TryLoadClubLogo(ClubId);
        if (logo is not null && logo.PixelSize.Width > 0 && logo.PixelSize.Height > 0)
        {
            double aspect = (double)logo.PixelSize.Width / logo.PixelSize.Height;
            double dw = aspect >= 1 ? s - 2 : (s - 2) * aspect;
            double dh = aspect >= 1 ? (s - 2) / aspect : s - 2;
            context.DrawImage(logo, new Rect((s - dw) * 0.5, (s - dh) * 0.5, dw, dh));
            return;
        }

        var kit = MediaAssetResolver.GetClubPalette(ClubName);
        double pad = Math.Max(1.0, s * 0.06);
        double left = pad;
        double right = s - pad;
        double top = pad;
        double bot = s - pad;
        double midX = s * 0.5;

        var shield = new StreamGeometry();
        using (var g = shield.Open())
        {
            g.BeginFigure(new Point(left + (right - left) * 0.08, top + (bot - top) * 0.06), true);
            g.QuadraticBezierTo(new Point(midX, top), new Point(right - (right - left) * 0.08, top + (bot - top) * 0.06));
            g.LineTo(new Point(right, top + (bot - top) * 0.50));
            g.QuadraticBezierTo(new Point(right, top + (bot - top) * 0.80), new Point(midX, bot));
            g.QuadraticBezierTo(new Point(left, top + (bot - top) * 0.80), new Point(left, top + (bot - top) * 0.50));
            g.EndFigure(true);
        }

        using (context.PushGeometryClip(shield))
        {
            context.FillRectangle(new SolidColorBrush(kit.Primary), new Rect(0, 0, s, s));
            var secBrush = new SolidColorBrush(kit.Secondary);
            switch (kit.Pattern)
            {
                case CrestPattern.VerticalStripes:
                    context.FillRectangle(secBrush, new Rect(s * 0.22, 0, s * 0.14, s));
                    context.FillRectangle(secBrush, new Rect(s * 0.44, 0, s * 0.12, s));
                    context.FillRectangle(secBrush, new Rect(s * 0.64, 0, s * 0.14, s));
                    break;
                case CrestPattern.CenterStripe:
                    context.FillRectangle(secBrush, new Rect(s * 0.37, 0, s * 0.26, s));
                    break;
                case CrestPattern.DiagonalSash:
                    var sash = new StreamGeometry();
                    using (var sg = sash.Open())
                    {
                        sg.BeginFigure(new Point(0, s * 0.18), true);
                        sg.LineTo(new Point(s * 0.24, 0));
                        sg.LineTo(new Point(s, s * 0.78));
                        sg.LineTo(new Point(s * 0.76, s));
                        sg.EndFigure(true);
                    }
                    context.DrawGeometry(secBrush, null, sash);
                    break;
                case CrestPattern.Chevron:
                    var chev = new StreamGeometry();
                    using (var cg = chev.Open())
                    {
                        cg.BeginFigure(new Point(0, s * 0.32), true);
                        cg.LineTo(new Point(midX, s * 0.60));
                        cg.LineTo(new Point(s, s * 0.32));
                        cg.LineTo(new Point(s, s * 0.52));
                        cg.LineTo(new Point(midX, s * 0.78));
                        cg.LineTo(new Point(0, s * 0.52));
                        cg.EndFigure(true);
                    }
                    context.DrawGeometry(secBrush, null, chev);
                    break;
                case CrestPattern.Quarters:
                    context.FillRectangle(secBrush, new Rect(0, 0, midX, s * 0.5));
                    context.FillRectangle(secBrush, new Rect(midX, s * 0.5, midX, s * 0.5));
                    break;
                default:
                    context.FillRectangle(secBrush, new Rect(midX, 0, midX, s));
                    break;
            }

            // Upper crest gloss
            context.FillRectangle(new SolidColorBrush(Color.FromArgb(42, 255, 255, 255)), new Rect(0, 0, s, s * 0.38));

            // Center ribbon + monogram for legibility at >= 20px
            if (s >= 20 && Monogram.Length > 0)
            {
                double bandH = Math.Clamp(s * 0.34, 9, 15);
                double bandY = (s - bandH) * 0.5;
                context.FillRectangle(new SolidColorBrush(Color.FromArgb(205, 9, 14, 26)), new Rect(0, bandY, s, bandH));
                context.DrawLine(new Pen(new SolidColorBrush(kit.Trim, 0.75), 0.8), new Point(0, bandY), new Point(s, bandY));
                context.DrawLine(new Pen(new SolidColorBrush(kit.Trim, 0.75), 0.8), new Point(0, bandY + bandH), new Point(s, bandY + bandH));

                var ft = new FormattedText(
                    Monogram,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.Black),
                    Math.Clamp(s * 0.25, 7.5, 11.5),
                    Brushes.White);
                context.DrawText(ft, new Point((s - ft.Width) * 0.5, (s - ft.Height) * 0.5 - 0.5));
            }
        }

        context.DrawGeometry(null, new Pen(new SolidColorBrush(kit.Trim), Math.Max(1.2, s * 0.05)), shield);
    }
}
