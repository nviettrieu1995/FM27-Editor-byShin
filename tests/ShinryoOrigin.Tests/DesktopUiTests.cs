using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop;
using ShinryoOrigin.Desktop.Controls;
using ShinryoOrigin.Desktop.Theme;
using ShinryoOrigin.Desktop.Views;

namespace ShinryoOrigin.Tests;

static class HeadlessDispatcher
{
    static readonly object Gate = new();
    static readonly BlockingCollection<(Action Work, TaskCompletionSource Done)> Queue = new();
    static Thread? _uiThread;

    static void EnsureStarted()
    {
        lock (Gate)
        {
            if (_uiThread is not null) return;
            using var ready = new ManualResetEventSlim();
            _uiThread = new Thread(() =>
            {
                AppBuilder.Configure<OriginApp>()
                    .UseSkia()
                    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                    .SetupWithoutStarting();
                ready.Set();
                while (Queue.TryTake(out var item, Timeout.Infinite))
                {
                    try
                    {
                        item.Work();
                        Pump();
                        item.Done.SetResult();
                    }
                    catch (Exception ex)
                    {
                        item.Done.SetException(ex);
                    }
                }
            })
            {
                IsBackground = true,
                Name = "OriginHeadlessUiThread",
            };
            if (OperatingSystem.IsWindows())
                _uiThread.SetApartmentState(ApartmentState.STA);
            _uiThread.Start();
            ready.Wait();
        }
    }

    public static void Pump() => Dispatcher.UIThread.RunJobs(null);

    public static void Run(Action action)
    {
        EnsureStarted();
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Queue.Add((action, tcs));
        tcs.Task.GetAwaiter().GetResult();
    }
}

public class DesktopUiTests
{
    [Fact]
    public void RendersShellSquadBuilderCandidateReviewAndDataHubWithoutOverlaps()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");

        HeadlessDispatcher.Run(() =>
        {
            var shell = new MainShellWindow();
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);

            // Verify Tactics & Data Hub tab (default tab 3)
            var tactics = shell.GetVisualDescendants().OfType<TacticsRatingView>().First();
            AssertZeroMetricBarOverlap(tactics);

            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "01-tactics-overview.png"));

            // Switch Tactics View inner TabControl to tab 4 (FM27 Deep Analysis & Data Hub), toggle Data Hub visual mode
            var innerTabs = tactics.GetVisualDescendants().OfType<TabControl>().First();
            innerTabs.SelectedIndex = 4;
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "02-tactics-fm27-deep.png"));

            var dataHubBtn = tactics.GetVisualDescendants().OfType<Button>()
                .First(b => (b.Content?.ToString() ?? "").Contains("Data Hub"));
            dataHubBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.NotEmpty(tactics.GetVisualDescendants().OfType<HexRadarChart>());
            Assert.NotEmpty(tactics.GetVisualDescendants().OfType<LeagueScatterChart>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "03-tactics-datahub.png"));

            // Switch to Squad Builder (section 2)
            shell.SelectSection(2);
            ForceLayout(shell);
            var sb = shell.GetVisualDescendants().OfType<SquadBuilderView>().First();
            Assert.NotEmpty(sb.GetVisualDescendants().OfType<TacticalPitchControl>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "04-squad-builder.png"));

            // Render Candidate Review Dialog (Pulisic vs Mbappé)
            var pulisic = shell.State.World.Players.First(p => p.DisplayName == "Christian Pulisic");
            var mbappe = shell.State.World.Players.First(p => p.DisplayName == "Kylian Mbappé");
            var slot = FormationCatalog.FindOrDefault("3-4-3").Slots.First(s => s.Label == "ST");
            var report = TacticsEngine.BuildCandidateComparison(slot, slot.DefaultRole, TacticalPresetKind.Gegenpress, pulisic, mbappe, vi: true);
            var dlg = new CandidateReviewDialog(report, shell.State.World.GameDate);
            dlg.Show();
            ForceLayout(dlg);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(dlg, Path.Combine(previewDir, "05-candidate-review.png"));
            dlg.Close();

            // Render Live Tools & Calibration Wizard (section 5)
            shell.SelectSection(5);
            ForceLayout(shell);
            Assert.NotEmpty(shell.GetVisualDescendants().OfType<LiveToolsView>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "06-live-tools.png"));

            // Render Player Profile Editor (open Pulisic)
            shell.OpenPlayerProfile(pulisic);
            ForceLayout(shell);
            Assert.NotEmpty(shell.GetVisualDescendants().OfType<PlayerProfileEditorView>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "07-player-editor.png"));

            // Render Scouting Hub (section 4)
            shell.SelectSection(4);
            ForceLayout(shell);
            Assert.NotEmpty(shell.GetVisualDescendants().OfType<ScoutingHubView>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "08-scouting-hub.png"));

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void SwitchingLanguageAndThemeUpdatesWithoutErrors()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.English);
            OriginTheme.SetMode(UiThemeMode.Light);
            Assert.False(Loc.IsVi);
            Assert.False(OriginTheme.IsDark);

            var shell = new MainShellWindow();
            shell.Width = 1280;
            shell.Height = 800;
            shell.Show();
            ForceLayout(shell);
            shell.Close();

            // Restore defaults
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            HeadlessDispatcher.Pump();
        });
    }

    static void ForceLayout(Window win)
    {
        HeadlessDispatcher.Pump();
        win.ApplyTemplate();
        win.Measure(new Size(win.Width, win.Height));
        win.Arrange(new Rect(0, 0, win.Width, win.Height));
        win.UpdateLayout();
        HeadlessDispatcher.Pump();
    }

    static void AssertZeroMetricBarOverlap(Visual root)
    {
        foreach (var bar in root.GetVisualDescendants().OfType<MetricBar>())
        {
            if (bar.Parent is not Grid g || g.ColumnDefinitions.Count < 3) continue;
            var lbl = g.Children[0];
            var barRect = bar.TranslatePoint(new Point(0, 0), g);
            var lblRect = lbl.TranslatePoint(new Point(0, 0), g);
            if (barRect is { } bp && lblRect is { } lp && lbl.Bounds.Width > 0 && bar.Bounds.Width > 0)
                Assert.True(lp.X + lbl.Bounds.Width <= bp.X + 1.0, "Label and MetricBar should never overlap.");
        }
    }

    static void SavePng(Window win, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        int w = Math.Max(800, (int)win.ClientSize.Width);
        int h = Math.Max(600, (int)win.ClientSize.Height);
        using var bmp = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        bmp.Render(win);
        bmp.Save(path);
    }
}
