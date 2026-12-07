using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Controls;

/// <summary>Custom vector emerald football pitch with clickable player/slot tactical tokens.</summary>
public sealed class TacticalPitchControl : Border
{
    readonly Canvas _overlay = new();
    readonly PitchLinesBackground _bg = new();
    readonly Border _innerPitch = new() { CornerRadius = new CornerRadius(8), ClipToBounds = true };
    IReadOnlyList<SlotAssignment> _lastPicks = [];
    int _selectedSlotIndex = -1;
    Action<int>? _onSelectSlot;
    Action<PlayerEntity>? _onOpenPlayer;
    bool _showPlayerNames = true;
    int _lastClickSlot = -1;
    long _lastClickTickMs;

    public TacticalPitchControl(double pitchHeight = 500, double pitchWidth = 456)
    {
        CornerRadius = new CornerRadius(12);
        BorderThickness = new Thickness(1);
        Width = pitchWidth;
        Height = pitchHeight;
        MinHeight = pitchHeight;
        MaxWidth = pitchWidth;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;

        var host = new Grid { Children = { _bg, _overlay } };
        _innerPitch.Child = host;
        Child = _innerPitch;
        ApplyThemeChrome();
        AttachedToVisualTree += (_, _) => OriginTheme.ThemeChanged += ApplyThemeChrome;
        DetachedFromVisualTree += (_, _) => OriginTheme.ThemeChanged -= ApplyThemeChrome;
        host.SizeChanged += (_, e) => LayoutNodes(e.NewSize.Width, e.NewSize.Height);
    }

    void ApplyThemeChrome()
    {
        if (OriginTheme.IsDark)
        {
            Background = new SolidColorBrush(Color.Parse("#0E3B23"));
            BorderBrush = new SolidColorBrush(Color.Parse("#1D4F35"));
            Padding = new Thickness(0);
            CornerRadius = new CornerRadius(8);
            _innerPitch.Background = Brushes.Transparent;
        }
        else
        {
            Background = new SolidColorBrush(Color.Parse("#E6EFEA"));
            BorderBrush = new SolidColorBrush(Color.Parse("#C2D6CC"));
            Padding = new Thickness(7);
            CornerRadius = new CornerRadius(12);
            _innerPitch.Background = new SolidColorBrush(Color.Parse("#165332"));
        }
        _bg.InvalidateVisual();
    }

    public void RenderAssignments(
        IReadOnlyList<SlotAssignment> picks,
        int selectedSlotIndex = -1,
        Action<int>? onSelectSlot = null,
        bool showPlayerNames = true,
        Action<PlayerEntity>? onOpenPlayer = null)
    {
        _lastPicks = picks;
        _selectedSlotIndex = selectedSlotIndex;
        _onSelectSlot = onSelectSlot;
        _onOpenPlayer = onOpenPlayer;
        _showPlayerNames = showPlayerNames;
        double w = _overlay.Bounds.Width > 10 ? _overlay.Bounds.Width : Bounds.Width;
        double h = _overlay.Bounds.Height > 10 ? _overlay.Bounds.Height : Bounds.Height;
        LayoutNodes(w, h);
    }

    void LayoutNodes(double w, double h)
    {
        _overlay.Children.Clear();
        if (_lastPicks.Count == 0 || w < 80 || h < 80) return;

        bool compact = h < 345 || w < 340;
        double circleSize = compact ? 22 : 28;
        double tokenW = compact ? Math.Clamp(w * 0.24, 62, 74) : 88;
        double tokenH = compact ? 58 : 70;

        var placed = new List<(SlotAssignment Pick, double Left, double Top)>(_lastPicks.Count);
        foreach (var pick in _lastPicks)
        {
            double cx = Math.Clamp(pick.Slot.PitchX, 0.13, 0.87) * w;
            double normY = Math.Clamp((pick.Slot.PitchY - 0.12) / 0.80, 0.0, 1.0);
            double top = 12 + normY * Math.Max(0, h - tokenH - 24);
            double left = Math.Clamp(cx - tokenW / 2.0, 4, w - tokenW - 4);
            placed.Add((pick, left, top));
        }

        // Pairwise vertical collision avoidance: sort top-to-bottom then bottom-to-top squeeze so no two tokens overlap
        placed.Sort((a, b) => a.Top.CompareTo(b.Top));
        double minYGap = tokenH + 2;
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = placed.Count - 2; i >= 0; i--)
            {
                for (int j = i + 1; j < placed.Count; j++)
                {
                    if (Math.Abs(placed[i].Left - placed[j].Left) < tokenW)
                    {
                        double overlap = (placed[i].Top + minYGap) - placed[j].Top;
                        if (overlap > 0)
                            placed[i] = (placed[i].Pick, placed[i].Left, Math.Max(4, placed[i].Top - overlap));
                    }
                }
            }
            for (int i = 1; i < placed.Count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (Math.Abs(placed[i].Left - placed[j].Left) < tokenW)
                    {
                        double overlap = (placed[j].Top + minYGap) - placed[i].Top;
                        if (overlap > 0)
                            placed[i] = (placed[i].Pick, placed[i].Left, Math.Min(h - tokenH - 4, placed[i].Top + overlap));
                    }
                }
            }
        }

        foreach (var (pick, left, top) in placed)
        {
            bool selected = pick.Slot.Index == _selectedSlotIndex;
            var badgeBg = pick.Starter is null
                ? new SolidColorBrush(Color.Parse("#1E293B"))
                : new SolidColorBrush(((SolidColorBrush)OriginTheme.ScoreBrush(pick.StarterScore)).Color);

            Control tokenHead;
            if (!compact && pick.Starter is { } starter)
            {
                var pGrid = new Grid { Width = 44, Height = 30, HorizontalAlignment = HorizontalAlignment.Center };
                pGrid.Children.Add(new PlayerPortraitControl(starter, selected ? Brushes.White : badgeBg, 30, showPositionBadge: false));
                pGrid.Children.Add(new Border
                {
                    Background = badgeBg,
                    BorderBrush = new SolidColorBrush(Color.Parse("#081C11")),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(4, 0),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = new TextBlock
                    {
                        Text = $"{pick.StarterScore:0}",
                        FontSize = 9.5,
                        FontWeight = FontWeight.Black,
                        Foreground = new SolidColorBrush(Color.Parse("#06130B")),
                    },
                });
                tokenHead = selected
                    ? new Border
                    {
                        CornerRadius = new CornerRadius(7),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)),
                        BorderThickness = new Thickness(2),
                        Padding = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Child = pGrid,
                    }
                    : pGrid;
            }
            else
            {
                var scoreCircle = new Border
                {
                    Width = circleSize,
                    Height = circleSize,
                    CornerRadius = new CornerRadius(circleSize / 2.0),
                    Background = badgeBg,
                    BorderBrush = selected ? Brushes.White : new SolidColorBrush(Color.Parse("#081C11")),
                    BorderThickness = new Thickness(selected ? 2.5 : 1.5),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Child = new TextBlock
                    {
                        Text = pick.Starter is null ? pick.Slot.Label : $"{pick.StarterScore:0}",
                        FontSize = compact ? (pick.Starter is null ? 9.5 : 11) : (pick.Starter is null ? 10 : 12),
                        FontWeight = FontWeight.Bold,
                        Foreground = pick.Starter is null ? Brushes.White : new SolidColorBrush(Color.Parse("#06130B")),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                };

                tokenHead = selected
                    ? new Border
                    {
                        CornerRadius = new CornerRadius(circleSize / 2.0 + 3),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)),
                        BorderThickness = new Thickness(2),
                        Padding = new Thickness(1),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Child = scoreCircle,
                    }
                    : scoreCircle;
            }

            var labelStack = new StackPanel
            {
                Spacing = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children = { tokenHead },
            };

            if (_showPlayerNames && pick.Starter is not null)
            {
                labelStack.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(215, 8, 15, 28)),
                    CornerRadius = new CornerRadius(3),
                    Padding = new Thickness(compact ? 4 : 5, 0.5),
                    Child = new TextBlock
                    {
                        Text = string.IsNullOrWhiteSpace(pick.Starter.CommonName) ? pick.Starter.LastName : pick.Starter.CommonName,
                        FontSize = compact ? 10 : 11,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                });
            }

            labelStack.Children.Add(new TextBlock
            {
                Text = pick.Role.ShortLabel,
                FontSize = compact ? 9 : 10,
                FontWeight = FontWeight.Medium,
                Foreground = new SolidColorBrush(Color.Parse("#BBF7D0")),
                HorizontalAlignment = HorizontalAlignment.Center,
            });

            bool canInteract = _onSelectSlot is not null || (_onOpenPlayer is not null && pick.Starter is not null);
            var btn = new Button
            {
                Content = labelStack,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(1),
                MinWidth = 0,
                MinHeight = 0,
                Width = tokenW,
                Height = tokenH,
                ClipToBounds = false,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = canInteract ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) : null,
            };

            int idx = pick.Slot.Index;
            PlayerEntity? tokenPlayer = pick.Starter;
            if (canInteract)
            {
                btn.Click += (_, _) =>
                {
                    long now = Environment.TickCount64;
                    if (_onOpenPlayer is { } openFn && tokenPlayer is not null && _lastClickSlot == idx && (now - _lastClickTickMs) <= 550)
                    {
                        _lastClickSlot = -1;
                        _lastClickTickMs = 0;
                        openFn(tokenPlayer);
                        return;
                    }
                    _lastClickSlot = idx;
                    _lastClickTickMs = now;
                    _onSelectSlot?.Invoke(idx);
                };
            }

            if (_onOpenPlayer is { } menuOpen && tokenPlayer is not null)
            {
                var openItem = new MenuItem { Header = Loc.T($"Open Profile · {tokenPlayer.DisplayName}", $"Mở hồ sơ · {tokenPlayer.DisplayName}") };
                openItem.Click += (_, _) => menuOpen(tokenPlayer);
                var menu = new ContextMenu();
                menu.Items.Add(openItem);
                if (_onSelectSlot is { } selSlot)
                {
                    var selectItem = new MenuItem { Header = Loc.T($"Select Slot ({pick.Slot.Label})", $"Chọn vị trí ({pick.Slot.Label})") };
                    selectItem.Click += (_, _) => selSlot(idx);
                    menu.Items.Add(selectItem);
                }
                btn.ContextMenu = menu;
                ToolTip.SetTip(btn, Loc.T(
                    $"{tokenPlayer.DisplayName} · Click: select slot · Double-click / Right-click: open Profile",
                    $"{tokenPlayer.DisplayName} · Bấm: chọn vị trí · Nhấp đúp / Chuột phải: mở hồ sơ"));
            }
            else if (_onOpenPlayer is null && _onSelectSlot is not null && tokenPlayer is not null)
            {
                ToolTip.SetTip(btn, Loc.T(
                    $"{tokenPlayer.DisplayName} · Click to open profile",
                    $"{tokenPlayer.DisplayName} · Bấm để mở hồ sơ"));
            }

            Canvas.SetLeft(btn, left);
            Canvas.SetTop(btn, top);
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

            int bands = 10;
            double bandH = h / bands;
            var stripeA = new SolidColorBrush(Color.Parse(OriginTheme.IsDark ? "#11472A" : "#1B613C"));
            var stripeB = new SolidColorBrush(Color.Parse(OriginTheme.IsDark ? "#0D3B22" : "#165332"));
            for (int i = 0; i < bands; i++)
                context.DrawRectangle(i % 2 == 0 ? stripeA : stripeB, null, new Rect(0, i * bandH, w, bandH + 1));

            var lineColor = Color.FromArgb(125, 220, 252, 231);
            var lineBrush = new SolidColorBrush(lineColor);
            var linePen = new Pen(lineBrush, 1.3);
            double m = 12;
            var pitch = new Rect(m, m, w - 2 * m, h - 2 * m);
            context.DrawRectangle(null, linePen, pitch);

            // Half-way line + center circle + center spot
            double midY = h / 2.0;
            context.DrawLine(linePen, new Point(pitch.Left, midY), new Point(pitch.Right, midY));
            double cr = Math.Min(w, h) * 0.14;
            context.DrawEllipse(null, linePen, new Point(w / 2.0, midY), cr, cr);
            context.DrawEllipse(lineBrush, null, new Point(w / 2.0, midY), 2.5, 2.5);

            // Top & bottom penalty boxes + 6-yard boxes + penalty spots
            double boxW = pitch.Width * 0.48;
            double boxH = pitch.Height * 0.15;
            double sixW = pitch.Width * 0.22;
            double sixH = pitch.Height * 0.055;
            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Top, boxW, boxH));
            context.DrawRectangle(null, linePen, new Rect((w - sixW) / 2.0, pitch.Top, sixW, sixH));
            context.DrawEllipse(lineBrush, null, new Point(w / 2.0, pitch.Top + pitch.Height * 0.105), 2.0, 2.0);

            context.DrawRectangle(null, linePen, new Rect((w - boxW) / 2.0, pitch.Bottom - boxH, boxW, boxH));
            context.DrawRectangle(null, linePen, new Rect((w - sixW) / 2.0, pitch.Bottom - sixH, sixW, sixH));
            context.DrawEllipse(lineBrush, null, new Point(w / 2.0, pitch.Bottom - pitch.Height * 0.105), 2.0, 2.0);
        }
    }
}
