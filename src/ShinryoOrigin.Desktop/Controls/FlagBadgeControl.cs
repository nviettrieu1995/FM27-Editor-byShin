using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Vector-drawn national flags so Windows emoji font limitations never degrade flag graphics into plain text.</summary>
public static class FlagBadgeControl
{
    public static Control CreateVietnamFlag(double width = 168, double height = 112, double cornerRadius = 10, bool withShadow = true)
    {
        var canvas = new Canvas
        {
            Width = width,
            Height = height,
            Background = new SolidColorBrush(Color.Parse("#DA251D")),
        };

        canvas.Children.Add(CreateFivePointStar(
            cx: width * 0.5,
            cy: height * 0.5,
            outerRadius: height * 0.30,
            innerRadius: height * 0.30 * 0.381966,
            fill: new SolidColorBrush(Color.Parse("#FFCD00"))));

        return WrapFlag(canvas, width, height, cornerRadius, withShadow);
    }

    public static Control CreateUsaFlag(double width = 168, double height = 112, double cornerRadius = 10, bool withShadow = true)
    {
        var canvas = new Canvas
        {
            Width = width,
            Height = height,
            Background = Brushes.White,
        };

        double stripeH = height / 13.0;
        var crimson = new SolidColorBrush(Color.Parse("#B22234"));
        for (int row = 0; row < 13; row += 2)
        {
            var stripe = new Rectangle
            {
                Width = width,
                Height = stripeH + 0.45,
                Fill = crimson,
            };
            Canvas.SetLeft(stripe, 0);
            Canvas.SetTop(stripe, row * stripeH);
            canvas.Children.Add(stripe);
        }

        double cantonW = width * 0.42;
        double cantonH = stripeH * 7.0;
        var canton = new Rectangle
        {
            Width = cantonW,
            Height = cantonH,
            Fill = new SolidColorBrush(Color.Parse("#3C3B6E")),
        };
        Canvas.SetLeft(canton, 0);
        Canvas.SetTop(canton, 0);
        canvas.Children.Add(canton);

        if (height < 30)
        {
            // Clean 3x2 mini-star cluster so small 18x12 / 20x14 flags stay sharp instead of sub-pixel noise
            double dxMini = cantonW / 4.0;
            double dyMini = cantonH / 3.0;
            double dotSize = Math.Max(1.3, height * 0.11);
            for (int row = 1; row <= 2; row++)
            {
                for (int col = 1; col <= 3; col++)
                {
                    var dot = new Ellipse
                    {
                        Width = dotSize,
                        Height = dotSize,
                        Fill = Brushes.White,
                    };
                    Canvas.SetLeft(dot, col * dxMini - dotSize * 0.5);
                    Canvas.SetTop(dot, row * dyMini - dotSize * 0.5);
                    canvas.Children.Add(dot);
                }
            }
        }
        else
        {
            // Authentic 50 stars arranged in 9 staggered rows (5 rows of 6 + 4 rows of 5)
            double outerR = height * 0.024;
            double innerR = outerR * 0.40;
            double dx = cantonW / 12.0;
            double dy = cantonH / 10.0;

            for (int row = 0; row < 9; row++)
            {
                bool sixCol = row % 2 == 0;
                int count = sixCol ? 6 : 5;
                double cy = dy * (row + 1);
                for (int col = 0; col < count; col++)
                {
                    double cx = dx * (sixCol ? (col * 2 + 1) : (col * 2 + 2));
                    canvas.Children.Add(CreateFivePointStar(cx, cy, outerR, innerR, Brushes.White));
                }
            }
        }

        return WrapFlag(canvas, width, height, cornerRadius, withShadow);
    }

    static Polygon CreateFivePointStar(double cx, double cy, double outerRadius, double innerRadius, IBrush fill)
    {
        var pts = new Points();
        for (int i = 0; i < 10; i++)
        {
            double angle = -Math.PI / 2.0 + i * Math.PI / 5.0;
            double radius = i % 2 == 0 ? outerRadius : innerRadius;
            pts.Add(new Point(cx + radius * Math.Cos(angle), cy + radius * Math.Sin(angle)));
        }

        return new Polygon
        {
            Points = pts,
            Fill = fill,
        };
    }

    static Border WrapFlag(Canvas canvas, double width, double height, double cornerRadius, bool withShadow)
    {
        var border = new Border
        {
            Width = width,
            Height = height,
            CornerRadius = new CornerRadius(cornerRadius),
            ClipToBounds = true,
            BorderBrush = OriginTheme.IsDark
                ? new SolidColorBrush(Color.FromArgb(80, 255, 255, 255))
                : new SolidColorBrush(Color.FromArgb(75, 15, 23, 42)),
            BorderThickness = new Thickness(width < 32 ? 0.75 : 1),
            Child = canvas,
        };
        if (withShadow)
            border.BoxShadow = OriginTheme.CardShadow();
        return border;
    }
}
