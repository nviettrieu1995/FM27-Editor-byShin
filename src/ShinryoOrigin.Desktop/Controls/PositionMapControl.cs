using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Custom 2D football pitch rendering all 14 FM27 position familiarity ratings live.</summary>
public sealed class PositionMapControl : Border
{
    readonly PositionPitchCanvas _canvas = new();
    readonly Border _innerPitch = new() { CornerRadius = new CornerRadius(8), ClipToBounds = true };

    public PositionMapControl(double width = 376, double height = 458)
    {
        Width = width;
        Height = height;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Top;
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(12);

        var legend = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(220, 9, 20, 32)),
            BorderBrush = new SolidColorBrush(Color.Parse("#1E6B42")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(8, 7),
            Child = new WrapPanel
            {
                ItemSpacing = 10,
                LineSpacing = 4,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    LegendDot("Natural 18–20", "Tự nhiên 18–20", Color.Parse("#22C55E")),
                    LegendDot("Accomplished 15–17", "Thành thạo 15–17", Color.Parse("#38BDF8")),
                    LegendDot("Competent 11–14", "Đá ổn 11–14", Color.Parse("#F59E0B")),
                    LegendDot("Unfamiliar 1–10", "Chưa quen 1–10", Color.Parse("#64748B")),
                },
            },
        };

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        root.Children.Add(_canvas);
        Grid.SetRow(legend, 1);
        root.Children.Add(legend);
        _innerPitch.Child = root;
        Child = _innerPitch;
        ApplyThemeChrome();
        AttachedToVisualTree += (_, _) =>
        {
            ApplyThemeChrome();
            OriginTheme.ThemeChanged += ApplyThemeChrome;
        };
        DetachedFromVisualTree += (_, _) => OriginTheme.ThemeChanged -= ApplyThemeChrome;
    }

    void ApplyThemeChrome()
    {
        if (OriginTheme.IsDark)
        {
            Background = new SolidColorBrush(Color.Parse("#0E3B23"));
            BorderBrush = new SolidColorBrush(Color.Parse("#1D4F35"));
            Padding = new Thickness(0);
            CornerRadius = new CornerRadius(10);
            _innerPitch.Background = Brushes.Transparent;
        }
        else
        {
            Background = new SolidColorBrush(Color.Parse("#E6EFEA"));
            BorderBrush = new SolidColorBrush(Color.Parse("#C2D6CC"));
            Padding = new Thickness(6);
            CornerRadius = new CornerRadius(12);
            _innerPitch.Background = new SolidColorBrush(Color.Parse("#165332"));
        }
        _canvas.InvalidateVisual();
    }

    public void SetPlayer(PlayerEntity player)
    {
        var map = new Dictionary<PositionSlot, int>();
        foreach (PositionSlot s in Enum.GetValues<PositionSlot>())
            map[s] = player.GetPos(s);
        _canvas.UpdatePositions(map);
    }

    public void SetPositions(IReadOnlyDictionary<PositionSlot, int> positions) => _canvas.UpdatePositions(positions);

    static Control LegendDot(string en, string vi, Color color) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 5,
        Children =
        {
            new Avalonia.Controls.Shapes.Ellipse { Width = 8, Height = 8, Fill = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = Loc.T(en, vi), FontSize = 10, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center },
        },
    };

    sealed class PositionPitchCanvas : Control
    {
        static readonly (PositionSlot Slot, string Code, double X, double Y)[] Anchors =
        [
            (PositionSlot.Striker, "ST", 0.50, 0.10),
            (PositionSlot.AttackingMidLeft, "AML", 0.21, 0.25),
            (PositionSlot.AttackingMidCentral, "AMC", 0.50, 0.26),
            (PositionSlot.AttackingMidRight, "AMR", 0.79, 0.25),
            (PositionSlot.MidfielderLeft, "ML", 0.19, 0.42),
            (PositionSlot.MidfielderCentral, "MC", 0.50, 0.42),
            (PositionSlot.MidfielderRight, "MR", 0.81, 0.42),
            (PositionSlot.WingBackLeft, "WBL", 0.19, 0.58),
            (PositionSlot.DefensiveMidfielder, "DM", 0.50, 0.58),
            (PositionSlot.WingBackRight, "WBR", 0.81, 0.58),
            (PositionSlot.DefenderLeft, "DL", 0.21, 0.74),
            (PositionSlot.DefenderCentral, "DC", 0.50, 0.74),
            (PositionSlot.DefenderRight, "DR", 0.79, 0.74),
            (PositionSlot.Goalkeeper, "GK", 0.50, 0.89),
        ];

        readonly Dictionary<PositionSlot, int> _values = [];

        public void UpdatePositions(IReadOnlyDictionary<PositionSlot, int> values)
        {
            _values.Clear();
            foreach (var kv in values) _values[kv.Key] = kv.Value;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            double w = Bounds.Width;
            double h = Bounds.Height;
            if (w < 80 || h < 80) return;

            int bands = 10;
            double bandH = h / bands;
            var stripeA = new SolidColorBrush(Color.Parse(OriginTheme.IsDark ? "#11472A" : "#1B613C"));
            var stripeB = new SolidColorBrush(Color.Parse(OriginTheme.IsDark ? "#0D3B22" : "#165332"));
            for (int i = 0; i < bands; i++)
                context.DrawRectangle(i % 2 == 0 ? stripeA : stripeB, null, new Rect(0, i * bandH, w, bandH + 1));

            var lineBrush = new SolidColorBrush(Color.FromArgb(115, 220, 252, 231));
            var linePen = new Pen(lineBrush, 1.2);
            double m = 14;
            var pitch = new Rect(m, m, w - 2 * m, h - 2 * m);
            context.DrawRectangle(null, linePen, pitch);

            double midY = h / 2.0;
            context.DrawLine(linePen, new Point(pitch.Left, midY), new Point(pitch.Right, midY));
            double cr = Math.Min(w, h) * 0.13;
            context.DrawEllipse(null, linePen, new Point(w / 2.0, midY), cr, cr);
            context.DrawEllipse(lineBrush, null, new Point(w / 2.0, midY), 2.2, 2.2);

            double boxW = pitch.Width * 0.52;
            double boxH = pitch.Height * 0.145;
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Top, boxW, boxH));
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Bottom - boxH, boxW, boxH));

            double sixW = pitch.Width * 0.24;
            double sixH = pitch.Height * 0.055;
            context.DrawRectangle(null, linePen, new Rect((w - sixW) / 2.0, pitch.Top, sixW, sixH));
            context.DrawRectangle(null, linePen, new Rect((w - sixW) / 2.0, pitch.Bottom - sixH, sixW, sixH));

            context.DrawEllipse(lineBrush, null, new Point(w / 2.0, pitch.Top + pitch.Height * 0.105), 1.8, 1.8);
            context.DrawEllipse(lineBrush, null, new Point(w / 2.0, pitch.Bottom - pitch.Height * 0.105), 1.8, 1.8);

            var numTf = new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.Bold);
            var lblTf = new Typeface(OriginTheme.UiFont, FontStyle.Normal, FontWeight.SemiBold);

            foreach (var (slot, code, nx, ny) in Anchors)
            {
                int val = _values.TryGetValue(slot, out int v) ? v : 1;
                double cx = Math.Clamp(nx, 0.12, 0.88) * w;
                double cy = 22 + ny * Math.Max(0, h - 54);

                if (val >= 11)
                {
                    Color nodeCol;
                    double r;
                    double strokeW;
                    double valFontSize;
                    if (val >= 18)
                    {
                        nodeCol = Color.Parse("#22C55E");
                        r = 15.0;
                        strokeW = 2.0;
                        valFontSize = 12.0;
                        context.DrawEllipse(new SolidColorBrush(nodeCol, 0.26), null, new Point(cx, cy), r + 4.5, r + 4.5);
                    }
                    else if (val >= 15)
                    {
                        nodeCol = Color.Parse("#38BDF8");
                        r = 13.5;
                        strokeW = 1.5;
                        valFontSize = 11.5;
                    }
                    else
                    {
                        nodeCol = Color.Parse("#F59E0B");
                        r = 12.5;
                        strokeW = 1.2;
                        valFontSize = 11.0;
                    }

                    context.DrawEllipse(
                        new SolidColorBrush(nodeCol),
                        new Pen(val >= 15 ? Brushes.White : new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)), strokeW),
                        new Point(cx, cy), r, r);

                    var valTxt = new FormattedText(val.ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, numTf, valFontSize, new SolidColorBrush(Color.Parse("#06130B")));
                    context.DrawText(valTxt, new Point(cx - valTxt.Width / 2.0, cy - valTxt.Height / 2.0));

                    var codeTxt = new FormattedText(code, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, lblTf, 10, val >= 15 ? Brushes.White : new SolidColorBrush(Color.Parse("#E2E8F0")));
                    var pillRect = new Rect(cx - codeTxt.Width / 2.0 - 4, cy + r + 2, codeTxt.Width + 8, codeTxt.Height + 1);
                    context.DrawRectangle(new SolidColorBrush(Color.FromArgb(205, 8, 15, 28)), null, pillRect, 3, 3);
                    context.DrawText(codeTxt, new Point(cx - codeTxt.Width / 2.0, cy + r + 2.5));
                }
                else
                {
                    double r = 9.5;
                    context.DrawEllipse(
                        new SolidColorBrush(Color.FromArgb(185, 15, 23, 42)),
                        new Pen(new SolidColorBrush(Color.FromArgb(110, 148, 163, 184)), 1.0),
                        new Point(cx, cy), r, r);

                    var valTxt = new FormattedText(val.ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, numTf, 9.5, new SolidColorBrush(Color.Parse("#94A3B8")));
                    context.DrawText(valTxt, new Point(cx - valTxt.Width / 2.0, cy - valTxt.Height / 2.0));

                    var codeTxt = new FormattedText(code, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, lblTf, 9.5, new SolidColorBrush(Color.Parse("#94A3B8")));
                    var pillRect = new Rect(cx - codeTxt.Width / 2.0 - 3, cy + r + 2, codeTxt.Width + 6, codeTxt.Height + 1);
                    context.DrawRectangle(new SolidColorBrush(Color.FromArgb(135, 8, 15, 28)), null, pillRect, 3, 3);
                    context.DrawText(codeTxt, new Point(cx - codeTxt.Width / 2.0, cy + r + 2.5));
                }
            }
        }
    }
}
