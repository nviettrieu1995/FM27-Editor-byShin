using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Custom vector emerald football pitch with clickable player/slot tactical tokens.</summary>
public sealed class TacticalPitchControl : Border
{
    readonly Canvas _overlay = new();
    readonly PitchLinesBackground _bg = new();
    IReadOnlyList<SlotAssignment> _lastPicks = [];
    int _selectedSlotIndex = -1;
    Action<int>? _onSelectSlot;
    bool _showPlayerNames = true;

    public TacticalPitchControl(double minHeight = 360)
    {
        Background = new SolidColorBrush(Color.Parse("#0E3B23"));
        BorderBrush = new SolidColorBrush(Color.Parse("#1E6B42"));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(8);
        ClipToBounds = true;
        MinHeight = minHeight;
        HorizontalAlignment = HorizontalAlignment.Stretch;

        var host = new Grid { Children = { _bg, _overlay } };
        Child = host;
        SizeChanged += (_, e) => LayoutNodes(e.NewSize.Width, e.NewSize.Height);
    }

    public void RenderAssignments(
        IReadOnlyList<SlotAssignment> picks,
        int selectedSlotIndex = -1,
        Action<int>? onSelectSlot = null,
        bool showPlayerNames = true)
    {
        _lastPicks = picks;
        _selectedSlotIndex = selectedSlotIndex;
        _onSelectSlot = onSelectSlot;
        _showPlayerNames = showPlayerNames;
        LayoutNodes(Bounds.Width, Bounds.Height);
    }

    void LayoutNodes(double w, double h)
    {
        _overlay.Children.Clear();
        if (_lastPicks.Count == 0 || w < 80 || h < 80) return;

        foreach (var pick in _lastPicks)
        {
            bool selected = pick.Slot.Index == _selectedSlotIndex;
            double cx = Math.Clamp(pick.Slot.PitchX, 0.08, 0.92) * w;
            double cy = Math.Clamp(pick.Slot.PitchY, 0.08, 0.91) * h;

            var badgeBg = pick.Starter is null
                ? new SolidColorBrush(Color.Parse("#1E293B"))
                : new SolidColorBrush(((SolidColorBrush)OriginTheme.ScoreBrush(pick.StarterScore)).Color);

            var scoreCircle = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Background = badgeBg,
                BorderBrush = selected ? Brushes.White : new SolidColorBrush(Color.Parse("#081C11")),
                BorderThickness = new Thickness(selected ? 2.5 : 1.5),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = new TextBlock
                {
                    Text = pick.Starter is null ? pick.Slot.Label : $"{pick.StarterScore:0}",
                    FontSize = pick.Starter is null ? 10 : 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = pick.Starter is null ? Brushes.White : new SolidColorBrush(Color.Parse("#06130B")),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };

            var labelStack = new StackPanel
            {
                Spacing = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { scoreCircle },
            };

            if (_showPlayerNames && pick.Starter is not null)
            {
                labelStack.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(205, 8, 15, 28)),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(5, 1),
                    Child = new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(pick.Starter.CommonName) ? pick.Starter.LastName : pick.Starter.CommonName,
                        FontSize = 11,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                });
            }

            labelStack.Children.Add(new TextBlock
            {
                Text = pick.Role.ShortLabel,
                FontSize = 10,
                FontWeight = FontWeight.Medium,
                Foreground = new SolidColorBrush(Color.Parse("#BBF7D0")),
                HorizontalAlignment = HorizontalAlignment.Center,
            });

            var btn = new Button
            {
                Content = labelStack,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2),
                MinWidth = 0,
                MinHeight = 0,
                Cursor = _onSelectSlot is not null ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) : null,
            };
            if (_onSelectSlot is { } handler)
            {
                int idx = pick.Slot.Index;
                btn.Click += (_, _) => handler(idx);
            }

            double estWidth = 90;
            Canvas.SetLeft(btn, Math.Clamp(cx - estWidth / 2, 2, w - estWidth - 2));
            Canvas.SetTop(btn, Math.Clamp(cy - 24, 4, h - 62));
            btn.Width = estWidth;
            _overlay.Children.Add(btn);
        }
    }

    sealed class PitchLinesBackground : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            double w = Bounds.Width;
            double h = Bounds.Height;
            if (w <= 10 || h <= 10) return;

            int bands = 8;
            double bandH = h / bands;
            var stripeA = new SolidColorBrush(Color.Parse("#11472A"));
            var stripeB = new SolidColorBrush(Color.Parse("#0D3B22"));
            for (int i = 0; i < bands; i++)
                context.DrawRectangle(i % 2 == 0 ? stripeA : stripeB, null, new Rect(0, i * bandH, w, bandH + 1));

            var linePen = new Pen(new SolidColorBrush(Color.FromArgb(120, 220, 252, 231)), 1.3);
            double m = 12;
            var pitch = new Rect(m, m, w - 2 * m, h - 2 * m);
            context.DrawRectangle(null, linePen, pitch);

            // Half-way line + center circle
            double midY = h / 2.0;
            context.DrawLine(linePen, new Point(pitch.Left, midY), new Point(pitch.Right, midY));
            double cr = Math.Min(w, h) * 0.14;
            context.DrawEllipse(null, linePen, new Point(w / 2.0, midY), cr, cr);

            // Top & bottom penalty boxes
            double boxW = pitch.Width * 0.46;
            double boxH = pitch.Height * 0.16;
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Top, boxW, boxH));
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Bottom - boxH, boxW, boxH));
        }
    }
}
