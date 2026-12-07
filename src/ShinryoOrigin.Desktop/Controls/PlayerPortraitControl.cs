using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>
/// Studio player portrait card that renders a local FM facepack photo when present,
/// or a clean-room illustrated footballer bust seeded deterministically by player &amp; club kit.
/// </summary>
public sealed class PlayerPortraitControl : Control
{
    public int PlayerId { get; }
    public string DisplayName { get; }
    public string ClubName { get; }
    public string PosCode { get; }
    public IBrush AccentBrush { get; }
    public double PortraitSize { get; }
    public bool ShowPositionBadge { get; }

    static readonly Color[] SkinTones =
    [
        Color.Parse("#F6D0B1"),
        Color.Parse("#E6B081"),
        Color.Parse("#C98A54"),
        Color.Parse("#8D5524"),
        Color.Parse("#F1D7C4"),
    ];

    static readonly Color[] HairTones =
    [
        Color.Parse("#18181B"),
        Color.Parse("#292524"),
        Color.Parse("#451A03"),
        Color.Parse("#78350F"),
        Color.Parse("#B45309"),
        Color.Parse("#D97706"),
    ];

    public PlayerPortraitControl(
        PlayerEntity player,
        IBrush accentBrush,
        double size = 56,
        bool showPositionBadge = true)
        : this(player.Id, player.DisplayName, player.ClubName, player.PrimaryPositionCode(), accentBrush, size, showPositionBadge)
    {
    }

    public PlayerPortraitControl(
        int playerId,
        string displayName,
        string clubName,
        string posCode,
        IBrush accentBrush,
        double size = 56,
        bool showPositionBadge = true)
    {
        PlayerId = playerId;
        DisplayName = displayName;
        ClubName = clubName;
        PosCode = posCode;
        AccentBrush = accentBrush;
        PortraitSize = size;
        ShowPositionBadge = showPositionBadge;

        Width = size;
        Height = size;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        ClipToBounds = true;

        AttachedToVisualTree += (_, _) =>
        {
            MediaAssetResolver.AssetsIndexed += OnAssetsIndexed;
            InvalidateVisual();
        };
        DetachedFromVisualTree += (_, _) => MediaAssetResolver.AssetsIndexed -= OnAssetsIndexed;
    }

    void OnAssetsIndexed() => InvalidateVisual();

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        double s = Math.Min(Bounds.Width > 0 ? Bounds.Width : PortraitSize, Bounds.Height > 0 ? Bounds.Height : PortraitSize);
        if (s < 16) return;

        var rect = new Rect(0, 0, s, s);
        double radius = Math.Clamp(s * 0.16, 6, 12);
        var rounded = new RoundedRect(rect, radius);
        Color accentColor = AccentBrush is SolidColorBrush sc ? sc.Color : Color.Parse("#38BDF8");

        using (context.PushClip(rounded))
        {
            var bmp = MediaAssetResolver.TryLoadFace(PlayerId);
            if (bmp is not null && bmp.PixelSize.Width > 0 && bmp.PixelSize.Height > 0)
            {
                double bw = bmp.PixelSize.Width;
                double bh = bmp.PixelSize.Height;
                double cropSize = Math.Min(bw, bh);
                double sx = (bw - cropSize) * 0.5;
                double sy = Math.Max(0, (bh - cropSize) * 0.18);
                context.DrawImage(bmp, new Rect(sx, sy, cropSize, cropSize), rect);
            }
            else
            {
                DrawIllustratedBust(context, s, accentColor);
            }

            if (ShowPositionBadge && s >= 42 && !string.IsNullOrWhiteSpace(PosCode))
            {
                var scrimBrush = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0.58, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                    GradientStops =
                    {
                        new GradientStop(Color.FromArgb(0, 8, 13, 23), 0),
                        new GradientStop(Color.FromArgb(200, 8, 13, 23), 1),
                    },
                };
                context.FillRectangle(scrimBrush, rect);

                var ft = new FormattedText(
                    PosCode.ToUpperInvariant(),
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.Bold),
                    Math.Clamp(s * 0.17, 8.5, 11.5),
                    Brushes.White);

                double pw = ft.Width + 8;
                double ph = ft.Height + 2;
                var pillRect = new Rect(s - pw - 4, s - ph - 4, pw, ph);
                context.DrawRectangle(
                    new SolidColorBrush(Color.FromArgb(225, 10, 17, 32)),
                    new Pen(new SolidColorBrush(accentColor, 0.85), 1),
                    new RoundedRect(pillRect, 4));
                context.DrawText(ft, new Point(pillRect.X + 4, pillRect.Y + 1));
            }

            // Subtle top inner sheen
            context.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 1), new Point(radius * 0.6, 1), new Point(s - radius * 0.6, 1));
        }

        // Studio ring border
        double stroke = s >= 44 ? 1.8 : 1.3;
        var ringRect = new Rect(stroke * 0.5, stroke * 0.5, s - stroke, s - stroke);
        context.DrawRectangle(null, new Pen(AccentBrush, stroke), new RoundedRect(ringRect, radius));
    }

    void DrawIllustratedBust(DrawingContext context, double s, Color accentColor)
    {
        var kit = MediaAssetResolver.GetClubPalette(ClubName);
        int seed = Math.Abs(PlayerId * 37 + DisplayName.GetHashCode() * 13);
        Color skin = SkinTones[seed % SkinTones.Length];
        Color skinShadow = Color.FromRgb(
            (byte)Math.Max(0, skin.R - 28),
            (byte)Math.Max(0, skin.G - 26),
            (byte)Math.Max(0, skin.B - 24));
        Color hair = HairTones[(seed / 5) % HairTones.Length];
        int hairStyle = (seed / 11) % 6;
        bool hasBeard = (seed % 4) == 0;

        // 1. Studio dark radial-tinted backdrop
        var bgGrad = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.2, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.8, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#0B1324"), 0),
                new GradientStop(Color.FromArgb(255, (byte)(14 + kit.Primary.R / 10), (byte)(22 + kit.Primary.G / 10), (byte)(40 + kit.Primary.B / 10)), 0.65),
                new GradientStop(Color.Parse("#090F1D"), 1),
            },
        };
        context.FillRectangle(bgGrad, new Rect(0, 0, s, s));

        // Soft studio halo behind head
        context.DrawEllipse(new SolidColorBrush(accentColor, 0.14), null, new Point(s * 0.5, s * 0.42), s * 0.36, s * 0.34);
        context.DrawEllipse(new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)), null, new Point(s * 0.44, s * 0.33), s * 0.22, s * 0.20);

        // 2. Athletic kit torso silhouette
        var torso = new StreamGeometry();
        using (var tg = torso.Open())
        {
            tg.BeginFigure(new Point(s * 0.08, s * 1.02), true);
            tg.QuadraticBezierTo(new Point(s * 0.12, s * 0.68), new Point(s * 0.36, s * 0.64));
            tg.LineTo(new Point(s * 0.64, s * 0.64));
            tg.QuadraticBezierTo(new Point(s * 0.88, s * 0.68), new Point(s * 0.92, s * 1.02));
            tg.EndFigure(true);
        }

        using (context.PushGeometryClip(torso))
        {
            context.FillRectangle(new SolidColorBrush(kit.Primary), new Rect(0, s * 0.62, s, s * 0.42));
            if (kit.Pattern == CrestPattern.VerticalStripes)
            {
                var stripeBrush = new SolidColorBrush(kit.Secondary, 0.92);
                context.FillRectangle(stripeBrush, new Rect(s * 0.24, s * 0.62, s * 0.11, s * 0.42));
                context.FillRectangle(stripeBrush, new Rect(s * 0.445, s * 0.62, s * 0.11, s * 0.42));
                context.FillRectangle(stripeBrush, new Rect(s * 0.65, s * 0.62, s * 0.11, s * 0.42));
            }
            else if (kit.Pattern == CrestPattern.CenterStripe)
            {
                context.FillRectangle(new SolidColorBrush(kit.Secondary, 0.92), new Rect(s * 0.42, s * 0.62, s * 0.16, s * 0.42));
            }
            else if (kit.Pattern == CrestPattern.DiagonalSash)
            {
                var sash = new StreamGeometry();
                using var sg = sash.Open();
                sg.BeginFigure(new Point(s * 0.14, s * 0.62), true);
                sg.LineTo(new Point(s * 0.30, s * 0.62));
                sg.LineTo(new Point(s * 0.84, s * 1.02));
                sg.LineTo(new Point(s * 0.68, s * 1.02));
                sg.EndFigure(true);
                context.DrawGeometry(new SolidColorBrush(kit.Secondary, 0.9), null, sash);
            }
            else
            {
                context.FillRectangle(new SolidColorBrush(kit.Secondary, 0.88), new Rect(s * 0.50, s * 0.62, s * 0.44, s * 0.42));
            }
            // Subtle kit torso shading on right edge
            context.FillRectangle(new SolidColorBrush(Color.FromArgb(42, 0, 0, 0)), new Rect(s * 0.56, s * 0.62, s * 0.40, s * 0.42));
        }

        // Collar V-neck trim
        var collar = new StreamGeometry();
        using (var cg = collar.Open())
        {
            cg.BeginFigure(new Point(s * 0.38, s * 0.64), false);
            cg.LineTo(new Point(s * 0.50, s * 0.74));
            cg.LineTo(new Point(s * 0.62, s * 0.64));
        }
        context.DrawGeometry(null, new Pen(new SolidColorBrush(kit.Trim), Math.Max(1.4, s * 0.032)), collar);

        // Micro jersey club badge on chest for hero portraits
        if (s >= 42)
        {
            var badgeCenter = new Point(s * 0.62, s * 0.77);
            double br = s * 0.048;
            context.DrawEllipse(new SolidColorBrush(kit.Primary), new Pen(new SolidColorBrush(kit.Trim), 1.1), badgeCenter, br, br * 1.12);
            context.DrawEllipse(new SolidColorBrush(kit.Secondary), null, badgeCenter, br * 0.48, br * 0.55);
        }

        // 3. Neck, chin cast shadow & Ears
        context.DrawRectangle(new SolidColorBrush(skinShadow), null, new RoundedRect(new Rect(s * 0.425, s * 0.52, s * 0.15, s * 0.16), s * 0.04));
        context.DrawEllipse(new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)), null, new Point(s * 0.50, s * 0.57), s * 0.085, s * 0.036);
        context.DrawEllipse(new SolidColorBrush(skinShadow), null, new Point(s * 0.325, s * 0.41), s * 0.035, s * 0.055);
        context.DrawEllipse(new SolidColorBrush(skinShadow), null, new Point(s * 0.675, s * 0.41), s * 0.035, s * 0.055);

        // 4. Sculpted Face
        var faceRect = new Rect(s * 0.33, s * 0.22, s * 0.34, s * 0.36);
        var headBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0.2, 0.1, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0.9, 0.9, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(skin, 0),
                new GradientStop(skin, 0.6),
                new GradientStop(skinShadow, 1),
            },
        };
        context.DrawEllipse(headBrush, null, faceRect.Center, faceRect.Width * 0.5, faceRect.Height * 0.5);

        // Optional clean beard shadow
        if (hasBeard)
        {
            var beard = new StreamGeometry();
            using (var bg = beard.Open())
            {
                bg.BeginFigure(new Point(s * 0.35, s * 0.44), true);
                bg.QuadraticBezierTo(new Point(s * 0.50, s * 0.62), new Point(s * 0.65, s * 0.44));
                bg.QuadraticBezierTo(new Point(s * 0.50, s * 0.53), new Point(s * 0.35, s * 0.44));
                bg.EndFigure(true);
            }
            context.DrawGeometry(new SolidColorBrush(hair, 0.45), null, beard);
        }

        // Minimalist crisp eyes, iris & eyebrows (when size >= 28)
        if (s >= 28)
        {
            var featureBrush = new SolidColorBrush(Color.FromArgb(220, 24, 24, 27));
            double eyeR = Math.Max(1.1, s * 0.022);
            var leftEye = new Point(s * 0.435, s * 0.395);
            var rightEye = new Point(s * 0.565, s * 0.395);
            if (s >= 44)
            {
                var sclera = new SolidColorBrush(Color.FromArgb(225, 248, 250, 252));
                context.DrawEllipse(sclera, null, leftEye, eyeR * 1.45, eyeR * 0.95);
                context.DrawEllipse(sclera, null, rightEye, eyeR * 1.45, eyeR * 0.95);
                context.DrawEllipse(featureBrush, null, leftEye, eyeR * 0.95, eyeR * 0.95);
                context.DrawEllipse(featureBrush, null, rightEye, eyeR * 0.95, eyeR * 0.95);
                context.DrawEllipse(Brushes.White, null, new Point(leftEye.X - eyeR * 0.3, leftEye.Y - eyeR * 0.28), Math.Max(0.5, eyeR * 0.32), Math.Max(0.5, eyeR * 0.32));
                context.DrawEllipse(Brushes.White, null, new Point(rightEye.X - eyeR * 0.3, rightEye.Y - eyeR * 0.28), Math.Max(0.5, eyeR * 0.32), Math.Max(0.5, eyeR * 0.32));
            }
            else
            {
                context.DrawEllipse(featureBrush, null, leftEye, eyeR, eyeR * 0.85);
                context.DrawEllipse(featureBrush, null, rightEye, eyeR, eyeR * 0.85);
            }
            var browPen = new Pen(new SolidColorBrush(hair, 0.88), Math.Max(1.0, s * 0.022));
            context.DrawLine(browPen, new Point(s * 0.40, s * 0.355), new Point(s * 0.465, s * 0.35));
            context.DrawLine(browPen, new Point(s * 0.535, s * 0.35), new Point(s * 0.60, s * 0.355));
            var mouthPen = new Pen(new SolidColorBrush(skinShadow, 0.9), Math.Max(1.0, s * 0.02));
            context.DrawLine(mouthPen, new Point(s * 0.46, s * 0.495), new Point(s * 0.54, s * 0.495));
        }

        // 5. Hair silhouette (6 distinct clean-room styles)
        var hairBrush = new SolidColorBrush(hair);
        switch (hairStyle)
        {
            case 0: // Textured fade
                context.DrawEllipse(hairBrush, null, new Point(s * 0.50, s * 0.22), s * 0.185, s * 0.095);
                context.DrawEllipse(hairBrush, null, new Point(s * 0.44, s * 0.185), s * 0.11, s * 0.055);
                break;
            case 1: // Swept wave
                var wave = new StreamGeometry();
                using (var wg = wave.Open())
                {
                    wg.BeginFigure(new Point(s * 0.32, s * 0.33), true);
                    wg.QuadraticBezierTo(new Point(s * 0.31, s * 0.14), new Point(s * 0.55, s * 0.16));
                    wg.QuadraticBezierTo(new Point(s * 0.70, s * 0.19), new Point(s * 0.67, s * 0.33));
                    wg.QuadraticBezierTo(new Point(s * 0.50, s * 0.23), new Point(s * 0.32, s * 0.33));
                    wg.EndFigure(true);
                }
                context.DrawGeometry(hairBrush, null, wave);
                break;
            case 2: // Curly crown
                for (int i = 0; i < 5; i++)
                {
                    double cx = s * (0.35 + i * 0.075);
                    double cy = s * (0.22 - (i % 2 == 0 ? 0.02 : 0.04));
                    context.DrawEllipse(hairBrush, null, new Point(cx, cy), s * 0.075, s * 0.068);
                }
                break;
            case 3: // Short crop
                var crop = new StreamGeometry();
                using (var cg2 = crop.Open())
                {
                    cg2.BeginFigure(new Point(s * 0.33, s * 0.32), true);
                    cg2.QuadraticBezierTo(new Point(s * 0.34, s * 0.18), new Point(s * 0.50, s * 0.18));
                    cg2.QuadraticBezierTo(new Point(s * 0.66, s * 0.18), new Point(s * 0.67, s * 0.32));
                    cg2.QuadraticBezierTo(new Point(s * 0.50, s * 0.25), new Point(s * 0.33, s * 0.32));
                    cg2.EndFigure(true);
                }
                context.DrawGeometry(hairBrush, null, crop);
                break;
            case 4: // Side part
                context.DrawEllipse(hairBrush, null, new Point(s * 0.48, s * 0.215), s * 0.18, s * 0.082);
                context.DrawEllipse(hairBrush, null, new Point(s * 0.61, s * 0.245), s * 0.08, s * 0.065);
                break;
            default: // Clean buzz
                var buzz = new StreamGeometry();
                using (var bzg = buzz.Open())
                {
                    bzg.BeginFigure(new Point(s * 0.34, s * 0.30), true);
                    bzg.QuadraticBezierTo(new Point(s * 0.37, s * 0.20), new Point(s * 0.50, s * 0.20));
                    bzg.QuadraticBezierTo(new Point(s * 0.63, s * 0.20), new Point(s * 0.66, s * 0.30));
                    bzg.QuadraticBezierTo(new Point(s * 0.50, s * 0.25), new Point(s * 0.34, s * 0.30));
                    bzg.EndFigure(true);
                }
                context.DrawGeometry(new SolidColorBrush(hair, 0.72), null, buzz);
                break;
        }
    }
}
