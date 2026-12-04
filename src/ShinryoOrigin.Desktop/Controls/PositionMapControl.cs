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

    public PositionMapControl(double minHeight = 380)
    {
        Background = new SolidColorBrush(Color.Parse("#0E3B23"));
        BorderBrush = new SolidColorBrush(Color.Parse("#1E6B42"));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(8);
        ClipToBounds = true;
        MinHeight = minHeight;

        var legend = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(215, 9, 20, 32)),
            BorderBrush = new SolidColorBrush(Color.Parse("#1E6B42")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 6),
            Child = new WrapPanel
            {
                ItemSpacing = 12,
                LineSpacing = 4,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    LegendDot("Natural 18–20", "Tự nhiên 18–20", Color.Parse("#22C55E")),
                    LegendDot("Accomplished 15–17", "Thành thạo 15–17", Color.Parse("#38BDF8")),
                    LegendDot("Competent 11–14", "Đá ổn 11–14", Color.Parse("#F59E0B")),
                    LegendDot("Unfamiliar 1–10", "Chưa quen 1–10", Color.Parse("#475569")),
                },
            },
        };

        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        root.Children.Add(_canvas);
        Grid.SetRow(legend, 1);
        root.Children.Add(legend);
        Child = root;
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
            new Avalonia.Controls.Shapes.Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center },
            new TextBlock { Text = Loc.T(en, vi), FontSize = 10.5, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center },
        },
    };

    sealed class PositionPitchCanvas : Control
    {
        static readonly (PositionSlot Slot, string Code, double X, double Y)[] Anchors =
        [
            (PositionSlot.Striker, "ST", 0.50, 0.12),
            (PositionSlot.AttackingMidLeft, "AML", 0.20, 0.25),
            (PositionSlot.AttackingMidCentral, "AMC", 0.50, 0.26),
            (PositionSlot.AttackingMidRight, "AMR", 0.80, 0.25),
            (PositionSlot.MidfielderLeft, "ML", 0.16, 0.43),
            (PositionSlot.MidfielderCentral, "MC", 0.50, 0.43),
            (PositionSlot.MidfielderRight, "MR", 0.84, 0.43),
            (PositionSlot.WingBackLeft, "WBL", 0.16, 0.59),
            (PositionSlot.DefensiveMidfielder, "DM", 0.50, 0.59),
            (PositionSlot.WingBackRight, "WBR", 0.84, 0.59),
            (PositionSlot.DefenderLeft, "DL", 0.20, 0.75),
            (PositionSlot.DefenderCentral, "DC", 0.50, 0.75),
            (PositionSlot.DefenderRight, "DR", 0.80, 0.75),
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
            var stripeA = new SolidColorBrush(Color.Parse("#11472A"));
            var stripeB = new SolidColorBrush(Color.Parse("#0D3B22"));
            for (int i = 0; i < bands; i++)
                context.DrawRectangle(i % 2 == 0 ? stripeA : stripeB, null, new Rect(0, i * bandH, w, bandH + 1));

            var lineBrush = new SolidColorBrush(Color.FromArgb(115, 220, 252, 231));
            var linePen = new Pen(lineBrush, 1.2);
            double m = 12;
            var pitch = new Rect(m, m, w - 2 * m, h - 2 * m);
            context.DrawRectangle(null, linePen, pitch);

            double midY = h / 2.0;
            context.DrawLine(linePen, new Point(pitch.Left, midY), new Point(pitch.Right, midY));
            double cr = Math.Min(w, h) * 0.14;
            context.DrawEllipse(null, linePen, new Point(w / 2.0, midY), cr, cr);

            double boxW = pitch.Width * 0.48;
            double boxH = pitch.Height * 0.14;
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Top, boxW, boxH));
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Bottom - boxH, boxW, boxH));

            var numTf = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);
            var lblTf = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

            foreach (var (slot, code, nx, ny) in Anchors)
            {
                int val = _values.TryGetValue(slot, out int v) ? v : 1;
                Color nodeCol = val switch
                {
                    >= 18 => Color.Parse("#22C55E"),
                    >= 15 => Color.Parse("#38BDF8"),
                    >= 11 => Color.Parse("#F59E0B"),
                    _ => Color.Parse("#334155"),
                };
                bool bright = val >= 11;

                double cx = Math.Clamp(nx, 0.10, 0.90) * w;
                double cy = 22 + ny * Math.Max(0, h - 50);
                double r = bright ? 15.0 : 12.0;

                if (val >= 18)
                    context.DrawEllipse(new SolidColorBrush(nodeCol, 0.25), null, new Point(cx, cy), r + 4, r + 4);

                context.DrawEllipse(
                    new SolidColorBrush(nodeCol),
                    new Pen(bright ? Brushes.White : new SolidColorBrush(Color.Parse("#64748B")), bright ? 1.8 : 1.0),
                    new Point(cx, cy), r, r);

                var valTxt = new FormattedText(val.ToString(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, numTf, bright ? 12 : 10.5, bright ? new SolidColorBrush(Color.Parse("#06130B")) : Brushes.White);
                context.DrawText(valTxt, new Point(cx - valTxt.Width / 2.0, cy - valTxt.Height / 2.0));

                var codeTxt = new FormattedText(code, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, lblTf, 10, bright ? Brushes.White : new SolidColorBrush(Color.Parse("#CBD5E1")));
                var pillRect = new Rect(cx - codeTxt.Width / 2.0 - 4, cy + r + 2, codeTxt.Width + 8, codeTxt.Height + 1);
                context.DrawRectangle(new SolidColorBrush(Color.FromArgb(200, 8, 15, 28)), null, pillRect, 3, 3);
                context.DrawText(codeTxt, new Point(cx - codeTxt.Width / 2.0, cy + r + 2.5));
            }
        }
    }
}
