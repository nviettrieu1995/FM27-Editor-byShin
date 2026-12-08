using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShinryoOrigin.Analytics.Regen;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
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
                    .WithInterFont()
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

[CollectionDefinition("DesktopGlobalState")]
public sealed class DesktopGlobalStateCollection : ICollectionFixture<DesktopGlobalStateFixture> { }

public sealed class DesktopGlobalStateFixture : IDisposable
{
    readonly string _tempRoot = Path.Combine(Path.GetTempPath(), $"shinryo-test-vault-{Guid.NewGuid():N}");
    readonly string? _prevOverride = OriginPaths.OverrideDataDirectory;

    public DesktopGlobalStateFixture()
    {
        Directory.CreateDirectory(_tempRoot);
        OriginPaths.OverrideDataDirectory = _tempRoot;
    }

    public void Dispose()
    {
        OriginPaths.OverrideDataDirectory = _prevOverride;
        try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); } catch { }
    }
}

[Collection("DesktopGlobalState")]
public class DesktopUiTests
{
    [Fact]
    public void RendersShellSquadBuilderCandidateReviewAndDataHubWithoutOverlaps()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");

        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            var shell = new MainShellWindow(new WorkspaceState(SandboxWorldGenerator.Create()), suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            if (!string.IsNullOrEmpty(previewDir))
                MediaAssetResolver.EnsureIndexedSynchronously();
            ForceLayout(shell);

            // Verify Tactics & Data Hub tab (default tab 3)
            var tactics = shell.GetVisualDescendants().OfType<TacticsRatingView>().First();
            AssertZeroMetricBarOverlap(tactics);
            Assert.NotEmpty(tactics.GetVisualDescendants().OfType<ClubCrestControl>());
            foreach (var pitchCtrl in tactics.GetVisualDescendants().OfType<TacticalPitchControl>())
                AssertZeroPitchTokenOverlap(pitchCtrl);

            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "01-tactics-overview.png"));

            // Switch Tactics View inner TabControl to tab 1 (Head to Head), verify overlay radar & save PNG
            var innerTabs = tactics.GetVisualDescendants().OfType<TabControl>().First();
            innerTabs.SelectedIndex = 1;
            ForceLayout(shell);
            Assert.NotEmpty(tactics.GetVisualDescendants().OfType<HexRadarChart>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "13-tactics-head-to-head.png"));

            // Tab 2 (Improvements) & Tab 3 (Full XI) with PlayerPortraitControl
            innerTabs.SelectedIndex = 2;
            ForceLayout(shell);
            Assert.NotEmpty(tactics.GetVisualDescendants().OfType<PlayerPortraitControl>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "20-tactics-improvements.png"));

            innerTabs.SelectedIndex = 3;
            ForceLayout(shell);
            Assert.NotEmpty(tactics.GetVisualDescendants().OfType<PlayerPortraitControl>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "19-tactics-full-xi.png"));

            // Switch Tactics View inner TabControl to tab 4 (FM27 Deep Analysis & Data Hub), click an instruction tile & toggle Data Hub
            innerTabs.SelectedIndex = 4;
            ForceLayout(shell);
            var instrTileBtn = tactics.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(b => b.Content is Grid g && g.Children.OfType<Border>().Any());
            instrTileBtn?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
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

            var dataHubPlayerBtn = tactics.GetVisualDescendants().OfType<Button>()
                .First(b => (b.Content?.ToString() ?? "").Contains("Phân tích cầu thủ") || (b.Content?.ToString() ?? "").Contains("Player Analysis"));
            dataHubPlayerBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.True(tactics.GetVisualDescendants().OfType<HexRadarChart>().Count() >= 2);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "18-datahub-player-analysis.png"));

            // Switch to Squad Builder (section 2)
            shell.SelectSection(2);
            ForceLayout(shell);
            var sb = shell.GetVisualDescendants().OfType<SquadBuilderView>().First();
            var sbPitch = sb.GetVisualDescendants().OfType<TacticalPitchControl>().First();
            AssertZeroPitchTokenOverlap(sbPitch);
            Assert.NotEmpty(sbPitch.GetVisualDescendants().OfType<PlayerPortraitControl>());
            Assert.NotEmpty(sb.GetVisualDescendants().OfType<PlayerPortraitControl>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "04-squad-builder.png"));

            var depthBtn = sb.GetVisualDescendants().OfType<Button>()
                .First(b => (b.Content?.ToString() ?? "").Contains("Chiều sâu đội hình") || (b.Content?.ToString() ?? "").Contains("Squad Depth Matrix"));
            depthBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "17-squad-depth-matrix.png"));

            // Render Candidate Review Dialog (Pulisic vs Mbappé)
            var pulisic = shell.State.World.Players.First(p => p.DisplayName == "Christian Pulisic");
            var mbappe = shell.State.World.Players.First(p => p.DisplayName == "Kylian Mbappé");
            var slot = FormationCatalog.FindOrDefault("3-4-3").Slots.First(s => s.Label == "ST");
            var report = TacticsEngine.BuildCandidateComparison(slot, slot.DefaultRole, TacticalPresetKind.Gegenpress, pulisic, mbappe, vi: true);
            var dlg = new CandidateReviewDialog(report, shell.State.World.GameDate);
            dlg.Show();
            ForceLayout(dlg);
            Assert.True(dlg.GetVisualDescendants().OfType<PlayerPortraitControl>().Count() >= 2);
            Assert.True(dlg.GetVisualDescendants().OfType<ClubCrestControl>().Count() >= 2);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(dlg, Path.Combine(previewDir, "05-candidate-review.png"));
            var dlgTabs = dlg.GetVisualDescendants().OfType<TabControl>().First();
            dlgTabs.SelectedIndex = 1;
            ForceLayout(dlg);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(dlg, Path.Combine(previewDir, "14-candidate-traits.png"));
            dlg.Close();

            // Render Live Tools & Calibration Wizard (section 5)
            shell.SelectSection(5);
            ForceLayout(shell);
            var liveTools = shell.GetVisualDescendants().OfType<LiveToolsView>().First();
            Assert.Contains(liveTools.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Chờ FM27");
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => t.Text is { } txt && txt.Contains("cầu thủ"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "06-live-tools.png"));

            // Render Player Profile Editor (open Pulisic) + Positions (14) 2D Map
            shell.OpenPlayerProfile(pulisic);
            ForceLayout(shell);
            var ped = shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().First();
            Assert.NotEmpty(ped.GetVisualDescendants().OfType<PlayerPortraitControl>());
            Assert.True(ped.GetVisualDescendants().OfType<MetricBar>().Count() >= 30);
            foreach (var b in ped.GetVisualDescendants().OfType<Border>())
            {
                if (b.CornerRadius == new CornerRadius(4) && b.Child is TextBlock && b.Bounds.Height > 0)
                    Assert.True(b.Bounds.Height <= 30, $"Pill stretched vertically: {b.Bounds.Height}");
            }
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "07-player-editor.png"));

            var pedTabs = ped.GetVisualDescendants().OfType<TabControl>().First();
            pedTabs.SelectedIndex = 1;
            ForceLayout(shell);
            Assert.NotEmpty(ped.GetVisualDescendants().OfType<PositionMapControl>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "12-player-positions-map.png"));

            pedTabs.SelectedIndex = 2;
            ForceLayout(shell);
            var bioText = ped.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(bioText, t => t.Contains("Hợp đồng CLB") || t.Contains("Club Contract"));
            Assert.Contains(bioText, t => t.Contains("Lãnh đạo") || t.Contains("Leadership"));
            Assert.Contains(bioText, t => t.Contains("Quyết tâm") || t.Contains("Determination"));
            Assert.Contains(bioText, t => t.Contains("Thưởng ra sân") || t.Contains("Appearance Fee"));
            Assert.Contains(bioText, t => t.Contains("Tác dụng trong game") || t.Contains("In-Game Impact"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "16-player-bio-personality.png"));

            pedTabs.SelectedIndex = 3;
            ForceLayout(shell);
            var traitText = ped.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(traitText, t => t.Contains("Vị trí lọc") || t.Contains("Target Position"));
            Assert.Contains(traitText, t => t.Contains("Vai trò cụ thể") || t.Contains("Specific Role"));
            Assert.Contains(traitText, t => t.Contains("Hợp vai trò") || t.Contains("Fitting"));
            Assert.Contains(traitText, t => t.Contains("Không hợp") || t.Contains("Not Fitting"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "21-player-traits.png"));

            // Render Scouting & Analytics Studio (section 4) with 4 tabs + FM27 ScoutReportCard
            shell.SelectSection(4);
            ForceLayout(shell);
            var scoutingView = shell.GetVisualDescendants().OfType<ScoutingHubView>().First();
            var scoutCard = scoutingView.GetVisualDescendants().OfType<ScoutReportCard>().First();
            Assert.NotEmpty(scoutCard.GetVisualDescendants().OfType<PlayerPortraitControl>());
            var scoutTexts = scoutingView.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(scoutTexts, t => t.Contains("Bộ lọc Tuyển trạch") || t.Contains("Scout Search"));
            Assert.Contains(scoutTexts, t => t.Contains("Kế hoạch Đội hình") || t.Contains("Squad Planner"));
            Assert.Contains(scoutTexts, t => t.Contains("Phân tích & So sánh") || t.Contains("Analytics & 1v1"));
            Assert.Contains(scoutTexts, t => t.Contains("PHIẾU BÁO CÁO TUYỂN TRẠCH") || t.Contains("FM27 SCOUT REPORT"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "08-scouting-hub.png"));

            var scoutTabs = scoutingView.GetVisualDescendants().OfType<TabControl>().First();
            scoutTabs.SelectedIndex = 1; // Squad Planner
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "25-scouting-planner.png"));

            scoutTabs.SelectedIndex = 2; // Data Hub Scatter Plot
            ForceLayout(shell);
            Assert.NotEmpty(scoutingView.GetVisualDescendants().OfType<PlayerScoutScatterChart>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "22-scouting-scatter.png"));

            // Switch Tab 2 to 1v1 Dual-Radar Comparison via button click
            var compareModeBtn = scoutingView.GetVisualDescendants().OfType<Button>()
                .First(b => (b.Content?.ToString() ?? "").Contains("1v1"));
            compareModeBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.NotEmpty(scoutingView.GetVisualDescendants().OfType<HexRadarChart>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "26-scouting-compare.png"));

            scoutTabs.SelectedIndex = 3; // Shortlists & Saved Focuses
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "27-scouting-shortlist.png"));

            // Render Players Browser (section 0) with Master-Detail PlayerSpotlightCard & Clubs & World (section 1)
            shell.SelectSection(0);
            ForceLayout(shell);
            var playersView = shell.GetVisualDescendants().OfType<PlayersBrowserView>().First();
            var playerSpotlight = playersView.GetVisualDescendants().OfType<PlayerSpotlightCard>().First();
            Assert.NotEmpty(playerSpotlight.GetVisualDescendants().OfType<PlayerPortraitControl>());
            Assert.NotEmpty(playerSpotlight.GetVisualDescendants().OfType<HexRadarChart>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "09-players-browser.png"));

            shell.SelectSection(1);
            ForceLayout(shell);
            var clubsView = shell.GetVisualDescendants().OfType<ClubsAndWorldView>().First();
            Assert.NotEmpty(clubsView.GetVisualDescendants().OfType<ClubCrestControl>());
            var clubViewTexts = clubsView.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(clubViewTexts, t => t.Contains("Ngân sách & Quỹ lương") || t.Contains("Budgets & Wage Payroll"));
            Assert.Contains(clubViewTexts, t => t.Contains("Giá vé, Khán giả & Sân vận động") || t.Contains("Tickets, Fans & Stadium"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "10-clubs-world.png"));

            var innerClubTabs = clubsView.GetVisualDescendants().OfType<TabControl>().ElementAt(1);
            innerClubTabs.SelectedIndex = 1;
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "24-clubs-facilities.png"));
            innerClubTabs.SelectedIndex = 0;

            var clubTabs = clubsView.GetVisualDescendants().OfType<TabControl>().First();
            clubTabs.SelectedIndex = 1;
            ForceLayout(shell);
            var staffGrid = clubsView.GetVisualDescendants().OfType<DataGrid>().First();
            Assert.False(staffGrid.AutoGenerateColumns);
            Assert.True(staffGrid.Columns.Count >= 6);
            Assert.NotEmpty(clubsView.GetVisualDescendants().OfType<PlayerPortraitControl>());
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "15-clubs-staff.png"));

            clubTabs.SelectedIndex = 3;
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "23-world-nations.png"));

            // Render Regen Lab (section 6): Golden Generation + Newgen Descendant DB
            shell.SelectSection(6);
            ForceLayout(shell);
            var regenView = shell.GetVisualDescendants().OfType<RegenLabView>().First();
            var forgeGgBtn = regenView.GetVisualDescendants().OfType<Button>().First(b => (b.Content?.ToString() ?? "").Contains("Thế hệ Vàng") || (b.Content?.ToString() ?? "").Contains("Golden Generation"));
            forgeGgBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "26-regen-golden-gen.png"));

            regenView.SelectTab(1);
            ForceLayout(shell);
            var wkCombo = regenView.GetVisualDescendants().OfType<ComboBox>().First(c => c.SelectedItem is PlayerEntity);
            Assert.IsType<PlayerEntity>(wkCombo.SelectedItem);
            Assert.False(string.IsNullOrWhiteSpace(((PlayerEntity)wkCombo.SelectedItem!).DisplayName));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "26b-regen-make-wonderkid.png"));

            regenView.SelectTab(2);
            ForceLayout(shell);
            var genNgBtn = regenView.GetVisualDescendants().OfType<Button>().First(b => (b.Content?.ToString() ?? "").Contains("Tạo Database Newgen") || (b.Content?.ToString() ?? "").Contains("Generate Newgen"));
            genNgBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "27-regen-newgen-db.png"));

            // Render MakeWonderkidDialog (Tier C-SS + 64 Legends)
            var wkDlg = new MakeWonderkidDialog(shell.State, pulisic);
            wkDlg.Show();
            ForceLayout(wkDlg);
            Assert.Contains(wkDlg.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Pirlo") || (t.Text ?? "").Contains("Traits"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(wkDlg, Path.Combine(previewDir, "28-make-wonderkid-dialog.png"));
            wkDlg.Close();

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void SwitchingLanguageAndThemeUpdatesWithoutErrors()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");
        HeadlessDispatcher.Run(() =>
        {
            try
            {
                var lightState = new WorkspaceState(SandboxWorldGenerator.Create());
                lightState.Preferences.Language = UiLanguage.English;
                lightState.Preferences.Theme = UiThemeMode.Light;

                var shell = new MainShellWindow(lightState, suppressAutoOnboarding: true, autoConnectLive: false);
                Assert.False(Loc.IsVi);
                Assert.False(OriginTheme.IsDark);
                Assert.Equal(Avalonia.Media.Color.Parse("#0284C7"), OriginTheme.AccentCyan.Color);

                shell.Width = 1480;
                shell.Height = 920;
                shell.Show();
                ForceLayout(shell);
                if (!string.IsNullOrEmpty(previewDir))
                    SavePng(shell, Path.Combine(previewDir, "11-light-theme.png"));
                shell.Close();
            }
            finally
            {
                Loc.SetLanguage(UiLanguage.Vietnamese);
                OriginTheme.SetMode(UiThemeMode.Dark);
                Assert.Equal(Avalonia.Media.Color.Parse("#38BDF8"), OriginTheme.AccentCyan.Color);
                HeadlessDispatcher.Pump();
            }
        });
    }

    [Fact]
    public void MediaAssetResolverLoadsLocalFaceAndLogoWhenPresent()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"shinryo-si-{Guid.NewGuid():N}");
        string fm27Gfx = Path.Combine(tempRoot, "Football Manager 27", "graphics");
        string df11Dir = Path.Combine(fm27Gfx, "faces", "DF11 Pack");
        string tcmDir = Path.Combine(fm27Gfx, "Megapack TCM27", "Men", "Europe", "Italy", "Clubs");
        Directory.CreateDirectory(df11Dir);
        Directory.CreateDirectory(tcmDir);
        try
        {
            MediaAssetResolver.AutoDetectSystemRoots = false;
            HeadlessDispatcher.Run(() =>
            {
                using (var bmp = new RenderTargetBitmap(new PixelSize(16, 16), new Vector(96, 96)))
                {
                    bmp.Save(Path.Combine(df11Dir, "500123.png"));
                    bmp.Save(Path.Combine(df11Dir, "custom_r.png"));
                    bmp.Save(Path.Combine(tcmDir, "TCM1_1099.png"));
                }

                File.WriteAllText(Path.Combine(df11Dir, "config.xml"), """
                    <record>
                      <list id="maps">
                        <record from="500123" to="graphics/pictures/person/500123/portrait"/>
                        <record from="custom_r" to="graphics/pictures/person/r-85139014/portrait"/>
                      </list>
                    </record>
                    """);
                File.WriteAllText(Path.Combine(tcmDir, "config.xml"), """
                    <record>
                      <list id="maps">
                        <record from="TCM1_1099" to="graphics/pictures/club/1099/logo"/>
                      </list>
                    </record>
                    """);

                MediaAssetResolver.SetCustomDirectory(tempRoot);
                MediaAssetResolver.EnsureIndexedSynchronously();
                var faceDirect = MediaAssetResolver.TryLoadFace(500123);
                var faceRegen = MediaAssetResolver.TryLoadFace(85139014);
                var logo = MediaAssetResolver.TryLoadClubLogo(1099);
                Assert.NotNull(faceDirect);
                Assert.NotNull(faceRegen);
                Assert.NotNull(logo);
                Assert.Equal(16, faceDirect!.PixelSize.Width);
                Assert.Equal(16, faceRegen!.PixelSize.Width);
                Assert.Equal(16, logo!.PixelSize.Width);
                Assert.Null(MediaAssetResolver.TryLoadFace(99999999));
            });
        }
        finally
        {
            MediaAssetResolver.AutoDetectSystemRoots = true;
            MediaAssetResolver.SetCustomDirectory(null);
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void OnboardingDialogRendersBothStepsCleanly()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            var state = new WorkspaceState(SandboxWorldGenerator.Create());
            int jumpedSection = -1;
            var dlg = new OnboardingDialog(state, idx => jumpedSection = idx, initialStep: 0);
            dlg.Show();
            ForceLayout(dlg);
            Assert.Contains(dlg.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Football Manager 27"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(dlg, Path.Combine(previewDir, "24-onboarding-step1.png"));

            dlg.SelectStep(1);
            ForceLayout(dlg);
            Assert.Contains(dlg.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Đánh giá chiến thuật"));
            Assert.Contains(dlg.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Công cụ Live"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(dlg, Path.Combine(previewDir, "25-onboarding-step2.png"));

            dlg.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void EmptyLiveReadyShellRendersWaitingStateWithoutErrors()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            var emptyState = new WorkspaceState();
            emptyState.Preferences.PersistToDisk = false;
            emptyState.Preferences.OnboardingCompleted = true; // Returning user -> compact waiting card, NO onboarding
            emptyState.SetEditionMode(FmEditionMode.Desktop, savePreference: false);
            Assert.Empty(emptyState.World.Players);
            Assert.Empty(emptyState.World.Clubs);
            Assert.False(emptyState.World.IsLiveProcess);

            var shell = new MainShellWindow(emptyState, suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);

            for (int sec = 0; sec <= 5; sec++)
            {
                shell.SelectSection(sec);
                ForceLayout(shell);
            }
            shell.SelectSection(3);
            ForceLayout(shell);

            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Football Manager 27"));
            Assert.DoesNotContain(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("HƯỚNG DẪN LẦN ĐẦU"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "26-live-waiting-state.png"));

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void FirstTimeOnboardingDimsWorkspaceAndEntersPlayersPageOnStart()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            var state = new WorkspaceState(SandboxWorldGenerator.Create());
            state.Preferences.LanguageChosen = true;
            state.Preferences.OnboardingCompleted = false;
            state.Preferences.PersistToDisk = false;

            var shell = new MainShellWindow(state, suppressAutoOnboarding: false, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);

            // Dimmed full-window spotlight overlay must be visible for first-time user
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("HƯỚNG DẪN LẦN ĐẦU"));
            var startBtn = shell.GetVisualDescendants().OfType<Button>().First(b => (b.Content?.ToString() ?? "").Contains("Bắt đầu"));
            Assert.True(startBtn.IsEnabled);
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "26-onboarding-spotlight.png"));

            // Clicking Start completes onboarding permanently and lands directly on PlayersBrowserView
            startBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);

            Assert.True(state.Preferences.OnboardingCompleted);
            Assert.DoesNotContain(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("HƯỚNG DẪN LẦN ĐẦU"));
            Assert.NotEmpty(shell.GetVisualDescendants().OfType<PlayersBrowserView>());

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void ClassifyFormationFromMasksIdentifiesAllKeyFormations()
    {
        Assert.Equal("4-2-3-1", Fm27LiveSession.ClassifyFormationFromMasks([0x0001, 0x0004, 0x0010, 0x0010, 0x0008, 0x0080, 0x2000, 0x0080, 0x0800, 0x1000, 0x4000]));
        Assert.Equal("3-4-3", Fm27LiveSession.ClassifyFormationFromMasks([0x0001, 0x0010, 0x0010, 0x0010, 0x0020, 0x0400, 0x0400, 0x0040, 0x0800, 0x4000, 0x1000]));
        Assert.Equal("4-3-3", Fm27LiveSession.ClassifyFormationFromMasks([0x0001, 0x0004, 0x0010, 0x0010, 0x0008, 0x0080, 0x0400, 0x0400, 0x0800, 0x1000, 0x4000]));
        Assert.Equal("4-4-2", Fm27LiveSession.ClassifyFormationFromMasks([0x0001, 0x0004, 0x0010, 0x0010, 0x0008, 0x0100, 0x0400, 0x0400, 0x0200, 0x4000, 0x4000]));
        Assert.Equal("5-3-2", Fm27LiveSession.ClassifyFormationFromMasks([0x0001, 0x0004, 0x0010, 0x0010, 0x0010, 0x0008, 0x0080, 0x0400, 0x0400, 0x4000, 0x4000]));
        Assert.Equal("4-1-2-1-2 Narrow", Fm27LiveSession.ClassifyFormationFromMasks([0x0001, 0x0004, 0x0010, 0x0010, 0x0008, 0x0080, 0x0400, 0x0400, 0x2000, 0x4000, 0x4000]));
    }

    [Fact]
    public void WorkspaceStateSyncsLiveTacticAndNextOpponent()
    {
        var world = SandboxWorldGenerator.Create();
        var userClub = world.Clubs.First(c => c.IsUserControlled);
        var nextOpp = world.Clubs.Where(c => c.Id != userClub.Id).OrderBy(c => c.Reputation).First();

        world.UserActiveFormation = "4-2-3-1";
        world.UserActiveTacticName = "GYR - BEAST 4231 FM27";
        world.UserActivePresetFourCc = "EGEG";
        world.UserActiveMentalityIndex = 5;
        world.NextOpponentClubId = nextOpp.Id;
        world.NextMatchIsHome = true;

        using var state = new WorkspaceState(world);
        Assert.Equal("4-2-3-1", state.SelectedFormationName);
        Assert.Equal(TacticalPresetKind.Gegenpress, state.SelectedPreset);
        Assert.Equal(TeamMentality.Attacking, state.SelectedMentality);
        Assert.Equal(nextOpp.Id, state.OpponentClubId);
    }

    [Fact]
    public void AttributeTierStylingAndGoalkeeperProfileRenderCleanly()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);

            var sLow = OriginTheme.AttrStyle(3);
            var sWeak = OriginTheme.AttrStyle(7);
            var sAvg = OriginTheme.AttrStyle(11);
            var sGood = OriginTheme.AttrStyle(15);
            var sElite = OriginTheme.AttrStyle(18);
            Assert.NotEqual(((Avalonia.Media.SolidColorBrush)sLow.Text).Color, ((Avalonia.Media.SolidColorBrush)sWeak.Text).Color);
            Assert.NotEqual(((Avalonia.Media.SolidColorBrush)sWeak.Text).Color, ((Avalonia.Media.SolidColorBrush)sAvg.Text).Color);
            Assert.NotEqual(((Avalonia.Media.SolidColorBrush)sAvg.Text).Color, ((Avalonia.Media.SolidColorBrush)sGood.Text).Color);
            Assert.NotEqual(((Avalonia.Media.SolidColorBrush)sGood.Text).Color, ((Avalonia.Media.SolidColorBrush)sElite.Text).Color);

            // Only Elite stats (17–20, or <=4 inverted) get a highlighted badge; small/average/good remain clean plain numbers
            Assert.Equal(Avalonia.Media.Brushes.Transparent, sLow.Fill);
            Assert.Equal(Avalonia.Media.Brushes.Transparent, sWeak.Fill);
            Assert.Equal(Avalonia.Media.Brushes.Transparent, sAvg.Fill);
            Assert.Equal(Avalonia.Media.Brushes.Transparent, sGood.Fill);
            Assert.NotEqual(Avalonia.Media.Brushes.Transparent, sElite.Fill);

            // Lower injury proneness must map to Elite emerald badge, high injury proneness to Very Low red without badge
            var invGood = OriginTheme.AttrStyle(3, lowerIsBetter: true);
            var invBad = OriginTheme.AttrStyle(18, lowerIsBetter: true);
            Assert.Equal(((Avalonia.Media.SolidColorBrush)sElite.Text).Color, ((Avalonia.Media.SolidColorBrush)invGood.Text).Color);
            Assert.NotEqual(Avalonia.Media.Brushes.Transparent, invGood.Fill);
            Assert.Equal(((Avalonia.Media.SolidColorBrush)sLow.Text).Color, ((Avalonia.Media.SolidColorBrush)invBad.Text).Color);
            Assert.Equal(Avalonia.Media.Brushes.Transparent, invBad.Fill);

            var world = SandboxWorldGenerator.Create();
            using var state = new WorkspaceState(world);
            var gk = world.Players.First(p => p.GetPos(PositionSlot.Goalkeeper) >= 15);
            var editor = new PlayerProfileEditorView(state, gk);
            var win = new Window { Width = 1280, Height = 860, Content = editor };
            win.Show();
            ForceLayout(win);

            var texts = win.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(texts, t => t == "Thủ môn");
            Assert.Contains(texts, t => t.Contains("CHỈ SỐ ẨN"));
            Assert.Contains(texts, t => t.Contains("Yếu quá"));

            if (!string.IsNullOrEmpty(previewDir))
                SavePng(win, Path.Combine(previewDir, "29-gk-attr-clean.png"));

            win.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void EmptyStartupThenLiveWorldReloadPopulatesRegenLabCleanly()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            using var state = new WorkspaceState();
            state.Preferences.OnboardingCompleted = true;

            var shell = new MainShellWindow(state, suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);

            state.ApplyLiveWorld(null, SandboxWorldGenerator.Create());
            shell.EnterSection(6);
            ForceLayout(shell);

            var regenView = shell.GetVisualDescendants().OfType<RegenLabView>().First();
            Assert.Contains(regenView.GetVisualDescendants().OfType<ComboBox>(), cb => cb.SelectedItem is ClubEntity);

            regenView.SelectTab(1);
            ForceLayout(shell);

            Assert.Contains(regenView.GetVisualDescendants().OfType<ComboBox>(), cb => cb.SelectedItem is PlayerEntity);
            Assert.DoesNotContain(regenView.GetVisualDescendants().OfType<TextBlock>(),
                t => (t.Text ?? "").Contains("Chưa tìm thấy cầu thủ phù hợp", StringComparison.Ordinal));

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void AuditedP0AndP1FixesBehaveSafely()
    {
        // P0-1: ApplyLiveWorld must clear stale Freezes
        var world1 = SandboxWorldGenerator.Create();
        using var state = new WorkspaceState(world1);
        state.Freezes.AddOrReplace(new FreezeEntry(1, "Test Player", 0x123456, TransactionLedger.Int16Bytes(10000), "Fitness"));
        Assert.NotEmpty(state.Freezes.Entries);
        state.ApplyLiveWorld(null, SandboxWorldGenerator.Create());
        Assert.Empty(state.Freezes.Entries);

        // P0-2: ExtendContractsTwoYears records RAM patch when ContractAddress + Abi.ContractExpiryDate are valid
        var p = world1.Players[0];
        p.ContractAddress = 0x200000;
        p.ContractExpiry = new DateOnly(2028, 6, 30);
        var abi = Fm27BuildCatalog.LoadDefault().Abi with { ContractExpiryDate = 0x48 };
        var ledger = new TransactionLedger();
        int changedCount = 0;
        ledger.Changed += () => changedCount++;
        MassEditEngine.ApplyBatch([p], MassEditActionKind.ExtendContractsTwoYears, 2, abi, ledger);
        Assert.Equal(new DateOnly(2030, 6, 30), p.ContractExpiry);
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal(1, changedCount);

        // P0-3: WonderkidForge.ApplyToPlayer handles player.Ca > target tier Pa without ArgumentException
        var anomalous = new PlayerEntity { Id = 999, FirstName = "Edge", LastName = "Case", Ca = 185, Pa = 150, DateOfBirth = new DateOnly(2005, 5, 1) };
        anomalous.Positions[(int)PositionSlot.Striker] = 20;
        var wkRes = WonderkidForge.ApplyToPlayer(anomalous, new MakeWonderkidOptions(Tier: WonderkidTier.C), null, null, new Random(42));
        Assert.True(wkRes.PaAfter >= wkRes.CaAfter);

        // P1: Squad Planner must never assign an outfield player as Backup Goalkeeper
        var gkOnly = new PlayerEntity { Id = 1, FirstName = "Lone", LastName = "Keeper", Ca = 150, Pa = 160, DateOfBirth = new DateOnly(2002, 1, 1) };
        gkOnly.Positions[(int)PositionSlot.Goalkeeper] = 20;
        gkOnly.SetAttr(Attr.Reflexes, 16);
        var mid = new PlayerEntity { Id = 2, FirstName = "Mid", LastName = "Fielder", Ca = 165, Pa = 170, DateOfBirth = new DateOnly(2000, 1, 1) };
        mid.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        mid.Positions[(int)PositionSlot.Goalkeeper] = 1;
        var planner = ScoutingWorkbenchEngine.BuildSquadPlanner([gkOnly, mid], FormationCatalog.FindOrDefault("4-2-3-1"), world1.GameDate);
        var gkSlot = planner.First(s => s.Slot.Position == PositionSlot.Goalkeeper);
        Assert.Null(gkSlot.Backup);
    }

    [Fact]
    public void Round2BugfixesVerifyCoalesceEntitySyncBackupAndLocDispose()
    {
        // 1. TransactionLedger coalesces consecutive pending edits on the same address & Undo/Redo syncs C# state
        var ledger = new TransactionLedger();
        short simCa = 150;
        ledger.Record(0x300000, TransactionLedger.Int16Bytes(150), TransactionLedger.Int16Bytes(1), "CA=1",
            onUndo: () => simCa = 150, onRedo: () => simCa = 1);
        simCa = 1;
        ledger.Record(0x300000, TransactionLedger.Int16Bytes(1), TransactionLedger.Int16Bytes(18), "CA=18",
            onUndo: () => simCa = 1, onRedo: () => simCa = 18);
        simCa = 18;
        ledger.Record(0x300000, TransactionLedger.Int16Bytes(18), TransactionLedger.Int16Bytes(185), "CA=185",
            onUndo: () => simCa = 18, onRedo: () => simCa = 185);
        simCa = 185;

        Assert.Equal(1, ledger.PendingCount);
        Assert.NotNull(ledger.Undo(null));
        Assert.Equal((short)150, simCa);
        Assert.Equal(0, ledger.PendingCount);
        Assert.NotNull(ledger.Redo(null));
        Assert.Equal((short)185, simCa);

        // 2. Corrupt ShortlistVault file is backed up (.bak) instead of silent permanent loss
        string tmpDir = Path.Combine(Path.GetTempPath(), $"shinryo-corrupt-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tmpDir);
        try
        {
            string badJson = Path.Combine(tmpDir, "shortlists.json");
            File.WriteAllText(badJson, "{ not valid json !!!");
            var vault = new ShortlistVault(badJson);
            var buckets = vault.LoadBuckets();
            Assert.NotEmpty(buckets);
            Assert.False(File.Exists(badJson));
            Assert.NotEmpty(Directory.GetFiles(tmpDir, "shortlists.json.corrupt.*.bak"));
        }
        finally
        {
            if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, recursive: true);
        }

        // 3. Loc.Bind token Dispose cleanly unsubscribes listener
        HeadlessDispatcher.Run(() =>
        {
            int hits = 0;
            var token = Loc.Bind(() => hits++);
            Assert.Equal(1, hits);
            token.Dispose();
            Loc.SetLanguage(UiLanguage.English);
            Loc.SetLanguage(UiLanguage.Vietnamese);
            Assert.Equal(1, hits);
        });
    }

    [Fact]
    public void V370CreativeFeaturesVerifyPresetBalanceDiffInspectorNationHubAndLiveDateSync()
    {
        // 1. TransactionLedger.DiscardPending & DiscardAllPending revert C# entities via OnUndo
        var ledger = new TransactionLedger();
        short ca = 140;
        byte pac = 13;
        ledger.Record(0x200010, TransactionLedger.Int16Bytes(140), TransactionLedger.Int16Bytes(175), "Test: CA -> 175",
            onUndo: () => ca = 140, onRedo: () => ca = 175);
        ca = 175;
        ledger.Record(0x200020, [13], [18], "Test: Pace -> 18",
            onUndo: () => pac = 13, onRedo: () => pac = 18);
        pac = 18;
        Assert.Equal(2, ledger.PendingCount);

        var firstPatch = ledger.PendingPatches[0];
        Assert.True(ledger.DiscardPending(firstPatch));
        Assert.Equal(140, ca);
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal(18, pac);

        int dropped = ledger.DiscardAllPending();
        Assert.Equal(1, dropped);
        Assert.Equal(13, pac);
        Assert.Equal(0, ledger.PendingCount);
        Assert.False(ledger.CanUndo);

        // 2. TacticalPresets.ScoreSquadForPreset avoids ranking ParkTheBus/Catenaccio #1 on high-CA attacking XI
        var world = SandboxWorldGenerator.Create();
        var topClub = world.Clubs.OrderByDescending(c => c.Reputation).First();
        var squad = world.Players.Where(p => p.ClubId == topClub.Id).ToArray();
        // Boost attacking technical & pressing attrs across the club XI to simulate an elite attacking side
        foreach (var p in squad)
        {
            p.Ca = Math.Max(p.Ca, (short)158);
            p.SetAttr(Attr.Passing, 16);
            p.SetAttr(Attr.FirstTouch, 16);
            p.SetAttr(Attr.Technique, 17);
            p.SetAttr(Attr.Vision, 16);
            p.SetAttr(Attr.Decisions, 16);
            p.SetAttr(Attr.WorkRate, 16);
            p.SetAttr(Attr.Stamina, 16);
            p.SetAttr(Attr.Pace, 16);
            p.SetAttr(Attr.Acceleration, 16);
            p.SetAttr(Attr.OffTheBall, 16);
        }
        var sum = TacticsEngine.EvaluateSquad(squad, FormationCatalog.FindOrDefault("4-2-3-1"), TacticalPresetKind.Gegenpress, TeamMentality.Attacking);
        var deep = TacticsEngine.AnalyzeDeep(sum);
        var parkScore = deep.BestPresetsRanked.First(x => x.Preset == TacticalPresetKind.ParkTheBus).Score;
        var catScore = deep.BestPresetsRanked.First(x => x.Preset == TacticalPresetKind.Catenaccio).Score;
        Assert.True(deep.BestPresetsRanked[0].Preset is not (TacticalPresetKind.ParkTheBus or TacticalPresetKind.Catenaccio));
        Assert.True(sum.StyleFitScore > parkScore && sum.StyleFitScore > catScore);

        // 3. MainShellWindow Live Diff Inspector + Safe New Day detection + Cross-view navigation
        HeadlessDispatcher.Run(() =>
        {
            var state = new WorkspaceState(world);
            var win = new MainShellWindow(state, suppressAutoOnboarding: true, autoConnectLive: false) { Width = 1480, Height = 920 };
            win.Show();
            ForceLayout(win);

            var targetP = world.Players[0];
            short oldCa = targetP.Ca;
            targetP.Ca = 192;
            state.Ledger.Record((ulong)targetP.Id, TransactionLedger.Int16Bytes(oldCa), TransactionLedger.Int16Bytes(192), $"{targetP.DisplayName}: CA -> 192",
                onUndo: () => targetP.Ca = oldCa, onRedo: () => targetP.Ca = 192);
            ForceLayout(win);

            win.TogglePendingDiffInspector(true);
            ForceLayout(win);
            Assert.Contains(win.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("CA -> 192") == true);

            // Detect newer FM27 save date without reloading world
            win.ApplyDetectedLiveDate(world.GameDate.AddDays(4), notifyToast: false);
            ForceLayout(win);
            Assert.Contains(win.GetVisualDescendants().OfType<TextBlock>(), t => t.Text is { } s && (s.Contains("Ngày mới") || s.Contains("New Day")));

            win.Close();
        });
    }

    [Fact]
    public void V372Round3FixesVerifyRedoPendingMassEditUndoContractExpiryAndFilters()
    {
        // 1. TransactionLedger.Redo on an uncommitted pending edit must re-stage without writing to RAM
        const ulong ModBase = 0x7FF6_0000_0000UL;
        using var ram = new SyntheticMemoryChannel(ModBase, 0x20000, 0x11223344u);
        ulong patchAddr = ModBase + 0x5000UL;
        ram.AllocateRegion(patchAddr, 0x100);
        ram.WriteInt16(patchAddr, 140);

        var ledger = new TransactionLedger();
        short caState = 140;
        ledger.Record(patchAddr, TransactionLedger.Int16Bytes(140), TransactionLedger.Int16Bytes(185), "Test CA -> 185",
            onUndo: () => caState = 140, onRedo: () => caState = 185);
        caState = 185;

        ledger.Undo(ram);
        Assert.Equal((short)140, caState);
        Assert.Equal(0, ledger.PendingCount);
        Assert.Equal((short)140, ram.ReadInt16(patchAddr));

        ledger.Redo(ram);
        Assert.Equal((short)185, caState);
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal((short)140, ram.ReadInt16(patchAddr)); // Still NOT written to RAM!

        ledger.CommitAll(ram);
        Assert.Equal((short)185, ram.ReadInt16(patchAddr));
        ledger.Undo(ram);
        Assert.Equal((short)140, ram.ReadInt16(patchAddr));
        ledger.Redo(ram);
        Assert.Equal((short)185, ram.ReadInt16(patchAddr));

        // 2. MassEditEngine reverts entities cleanly on Undo in Sandbox
        var p = new PlayerEntity
        {
            Id = 999,
            FirstName = "Test",
            LastName = "Player",
            Ca = 130,
            Pa = 170,
            Condition = 7200,
            MatchSharpness = 6800,
            Jadedness = 350,
            Morale = 11,
        };
        p.SetAttr(Attr.Passing, 13);
        MassEditEngine.ApplyBatch([p], MassEditActionKind.HealAndPeakCondition, 0, null, ledger);
        Assert.Equal((short)10000, p.Condition);
        ledger.Undo(null);
        Assert.Equal((short)7200, p.Condition);
        Assert.Equal((short)350, p.Jadedness);

        MassEditEngine.ApplyBatch([p], MassEditActionKind.MatchCaToPa, 0, null, ledger);
        Assert.Equal((short)170, p.Ca);
        ledger.Undo(null);
        Assert.Equal((short)130, p.Ca);

        MassEditEngine.ApplyBatch([p], MassEditActionKind.BoostAllAttributes, 2, null, ledger);
        Assert.Equal(15, p.GetAttr(Attr.Passing));
        ledger.Undo(null);
        Assert.Equal(13, p.GetAttr(Attr.Passing));

        // 3. RoleEvaluator.BestSlotForRole picks right flank for natural DR/AMR instead of left flank ValidSlots[0]
        var rb = new PlayerEntity { Id = 10 };
        rb.Positions[(int)PositionSlot.DefenderRight] = 20;
        rb.Positions[(int)PositionSlot.DefenderLeft] = 1;
        rb.SetAttr(Attr.Tackling, 17);
        rb.SetAttr(Attr.Marking, 16);
        rb.SetAttr(Attr.Pace, 16);
        rb.SetAttr(Attr.Stamina, 16);
        var fbRole = RoleCatalog.ForSlot(PositionSlot.DefenderRight).First();
        Assert.Equal(PositionSlot.DefenderRight, RoleEvaluator.BestSlotForRole(rb, fbRole));

        // 4. NationalityExact filter avoids "England" matching "New England" or "Mali" matching "Malick"
        var pEng = new PlayerEntity { Id = 1, FirstName = "Phil", LastName = "Foden", NationalityName = "England", ClubId = 1, Ca = 170, Pa = 175, DateOfBirth = new DateOnly(2000, 5, 28) };
        var pFalse = new PlayerEntity { Id = 2, FirstName = "Malick", LastName = "Diouf", NationalityName = "Senegal", ClubName = "New England", ClubId = 2, Ca = 170, Pa = 175, DateOfBirth = new DateOnly(2004, 12, 28) };
        var world = new WorldSnapshot { GameDate = new DateOnly(2029, 5, 1) };
        world.Players.AddRange([pEng, pFalse]);
        var engHits = ScoutingWorkbenchEngine.Search(
            world.Players,
            new ScoutFilterSpec { NationalityExact = "England", ExcludeUserClub = false },
            null, [], FormationCatalog.FindOrDefault("4-2-3-1"), world.GameDate);
        Assert.Single(engHits);
        Assert.Equal(1, engHits[0].Player.Id);

        // 5. EstimateIndicativePriceEur returns 0 for Free Agents even when stale AskingPriceEur is set
        var free = new PlayerEntity { Id = 3, ClubId = 0, AskingPriceEur = 5_000_000, Ca = 150, Pa = 160 };
        Assert.Equal(0L, ScoutingAnalytics.EstimateIndicativePriceEur(free, world.GameDate));

        // 6. WonderkidForge KeepOriginalPositions skips GK attrs on outfielders
        var outfielder = new PlayerEntity { Id = 4, FirstName = "Test", LastName = "Mid", Ca = 110, Pa = 120 };
        outfielder.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        outfielder.SetAttr(Attr.Reflexes, 2);
        var gkLegend = LegendCatalog.All.First(l => l.PrimaryPosition == PositionSlot.Goalkeeper);
        WonderkidForge.ApplyToPlayer(
            outfielder,
            new MakeWonderkidOptions(WonderkidTier.S, gkLegend.Key, KeepOriginalPositions: true, ApplyTraits: false, OptimizePersonality: false, TwoFooted: false, ImmediateStarterCa: false),
            null, ledger, new Random(42));
        Assert.Equal(2, outfielder.GetAttr(Attr.Reflexes));
    }

    [Fact]
    public void V380Round4FixesVerifyRamGuardsClubFinanceBaseBalancedPresetAndUnicode()
    {
        // 1. MemoryTargetGuard blocks stale pointer write & CommitAll retains failed patches
        using var ram = new SyntheticMemoryChannel(0x7FF7_0000_0000UL, 0x10000, 1);
        ulong baseAddr = 0x5000_0000UL;
        ram.AllocateRegion(baseAddr, 0x1000);
        ram.WriteInt32(baseAddr + 0x0C, 777); // Player Id at +0x0C
        ram.WriteInt16(baseAddr + 0x40, 135); // CA

        var ledger = new TransactionLedger();
        short caVal = 135;
        var guard = new MemoryTargetGuard(baseAddr, 0x0C, 777);
        ledger.Record(baseAddr + 0x40, TransactionLedger.Int16Bytes(135), TransactionLedger.Int16Bytes(180), "CA 135 -> 180",
            onUndo: () => caVal = 135, onRedo: () => caVal = 180, isRamBacked: true, guard: guard);
        caVal = 180;
        Assert.Equal((short)180, caVal);

        // Simulate FM27 reallocating object to a different player ID (999) before CommitAll
        ram.WriteInt32(baseAddr + 0x0C, 999);
        int applied = ledger.CommitAll(ram);
        Assert.Equal(0, applied);
        Assert.Equal(1, ledger.LastFailedCommitCount);
        Assert.Equal(1, ledger.PendingCount);
        Assert.Equal((short)135, ram.ReadInt16(baseAddr + 0x40));

        // 2. MassEditEngine never writes to p.Address + 0 (vtable) or fake playerId RAM addresses
        ulong vtableSentinel = 0x7FF7_0000_1234UL;
        ram.WriteUInt64(baseAddr, vtableSentinel);
        var defaultCatalog = Fm27BuildCatalog.LoadDefault();
        var abiZeroMorale = defaultCatalog.Abi with { PlayerId = 0x0C, PlayerMorale = 0, PlayerJadedness = 0x38, ContractExpiryDate = 0x50 };
        var ramPlayerMissingMorale = new PlayerEntity { Id = 2000557917, Address = baseAddr, Morale = 10, Jadedness = 200 };
        var batchLedger = new TransactionLedger();
        MassEditEngine.ApplyBatch([ramPlayerMissingMorale], MassEditActionKind.MaxMoraleAndFreshness, 0, abiZeroMorale, batchLedger);
        batchLedger.CommitAll(ram);
        Assert.Equal(vtableSentinel, ram.ReadUInt64(baseAddr)); // Vtable untouched!

        // Free Agent contract extension uses isRamBacked = false, never writing to (ulong)player.Id
        var freeAgent = new PlayerEntity { Id = 2000557918, ContractAddress = 0 };
        MassEditEngine.ApplyBatch([freeAgent], MassEditActionKind.ExtendContractsTwoYears, 0, abiZeroMorale, batchLedger);
        Assert.All(batchLedger.PendingPatches.Where(p => p.Summary.Contains("Contract")), p => Assert.False(p.IsRamBacked));

        // 3. DiscardPending rebases non-consecutive same-address edits & DiscardAllPending clears Redo stack
        var l2 = new TransactionLedger();
        ulong aX = 0x5000_0200UL;
        ulong aY = 0x5000_0210UL;
        int xState = 10, yState = 5;
        l2.Record(aX, TransactionLedger.Int32Bytes(10), TransactionLedger.Int32Bytes(15), "X1", onUndo: () => xState = 10, onRedo: () => xState = 15);
        xState = 15;
        l2.Record(aY, TransactionLedger.Int32Bytes(5), TransactionLedger.Int32Bytes(8), "Y1", onUndo: () => yState = 5, onRedo: () => yState = 8);
        yState = 8;
        Assert.Equal(8, yState);
        l2.Record(aX, TransactionLedger.Int32Bytes(15), TransactionLedger.Int32Bytes(19), "X2", onUndo: () => xState = 15, onRedo: () => xState = 19);
        xState = 19;

        var firstX = l2.PendingPatches[0];
        Assert.True(l2.DiscardPending(firstX));
        Assert.Equal(19, xState); // UI state stays at X2's value while X2 is rebased!
        var rebasedX2 = l2.PendingPatches[^1];
        Assert.Equal(10, BitConverter.ToInt32(rebasedX2.Before));
        l2.DiscardAllPending();
        Assert.False(l2.CanRedo);

        // 4. FreezeRegistry RebindToWorld updates stale pointers & Enforce prunes stale entries
        var freezes = new FreezeRegistry();
        freezes.AddOrReplace(new FreezeEntry(777, "Target", baseAddr + 0x36, TransactionLedger.Int16Bytes(10000), "100% Fit", "Condition", true, guard));
        Assert.Equal(0, freezes.Enforce(ram)); // Blocked because RAM ID is 999, not 777!
        Assert.Empty(freezes.Entries);

        // 5. SiBinaryCodec.ReadNullTerminatedUtf16 supports Vietnamese extended (>U+0500) & CJK
        ulong strAddr = baseAddr + 0x400;
        byte[] utf16 = System.Text.Encoding.Unicode.GetBytes("Ẩn Thế Ốc\0");
        ram.TryWriteBytes(strAddr, utf16);
        Assert.Equal("Ẩn Thế Ốc", SiBinaryCodec.ReadNullTerminatedUtf16(ram, strAddr));

        // 6. Analytics: Balanced preset != ControlPossession, CD conflict in TraitFitEngine, zero-backup BenchDepth == 0
        Assert.Equal(TacticalPresetKind.Balanced, TacticalPresets.ProfileOf(TacticalPresetKind.Balanced).Kind);
        var cdRole = RoleCatalog.ForSlot(PositionSlot.DefenderCentral).First(r => r.Code == "CD");
        var cdWithComesDeep = new PlayerEntity { Id = 88, Traits = TraitFlag.ComesDeepToGetBall };
        Assert.Equal(1, ShinryoOrigin.Analytics.Traits.TraitFitEngine.EvaluateForSlot(cdWithComesDeep, PositionSlot.DefenderCentral, cdRole).ConflictCount);

        var thinSquad = Enumerable.Range(1, 11).Select(i =>
        {
            var pl = new PlayerEntity { Id = i, FirstName = "P", LastName = i.ToString(), Ca = 140, Pa = 150, DateOfBirth = new DateOnly(2002, 1, 1) };
            foreach (PositionSlot sl in Enum.GetValues<PositionSlot>()) pl.Positions[(int)sl] = 20;
            return pl;
        }).ToArray();
        var review = TacticsEngine.EvaluateSquad(thinSquad, FormationCatalog.FindOrDefault("4-2-3-1"), TacticalPresetKind.Balanced);
        Assert.Equal(0, review.BenchDepthScore);

        // 7. WorkspaceState.SquadOf(null) empty & ApplyLiveWorld rejects 0-player live snapshot
        using var ws = new WorkspaceState(SandboxWorldGenerator.Create());
        Assert.Empty(ws.SquadOf(null));
        int beforeCount = ws.World.Players.Count;
        var dummyBuild = defaultCatalog.LatestSteamOrDefault()
            ?? new Fm27BuildProfile("test", "Steam", "fm", 0, 0, 0, 0, 0, 0, 0, Array.Empty<uint>(), 0, 0, 0, 0, 0, 0, 0, 0, 0);
        using var dummySess = new Fm27LiveSession(ram, defaultCatalog, dummyBuild);
        Assert.False(ws.ApplyLiveWorld(dummySess, new WorldSnapshot { IsLiveProcess = true }));
        Assert.Equal(beforeCount, ws.World.Players.Count);
    }

    [Fact]
    public void V390PureEditorFeaturesVerifyRcaRebalanceCloneDnaTestInXiMatchdayAndCompareTray()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");

        // 1. Recommended CA Estimator: monotonic & bounded 1..200 (Outfield & GK)
        var outPl = new PlayerEntity { Id = 9001, FirstName = "Sample", LastName = "Forward", Ca = 130, Pa = 185 };
        outPl.Positions[(int)PositionSlot.Striker] = 20;
        outPl.SetAttr(Attr.LeftFoot, 14);
        outPl.SetAttr(Attr.RightFoot, 18);
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) outPl.SetAttr(a, 11);
        int rcaMid = AttributeStudioEngine.EstimateRecommendedCa(outPl);
        Assert.InRange(rcaMid, 80, 150);

        outPl.SetAttr(Attr.Pace, 18);
        outPl.SetAttr(Attr.Finishing, 18);
        int rcaHigh = AttributeStudioEngine.EstimateRecommendedCa(outPl);
        Assert.True(rcaHigh > rcaMid, $"Expected RCA to rise monotonically ({rcaHigh} <= {rcaMid})");

        var gkPl = new PlayerEntity { Id = 9002, FirstName = "Keeper", LastName = "Test", Ca = 140, Pa = 160 };
        gkPl.Positions[(int)PositionSlot.Goalkeeper] = 20;
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) gkPl.SetAttr(a, 14);
        foreach (Attr a in EnumCatalog.GoalkeeperAttrs) gkPl.SetAttr(a, 15);
        int rcaGk = AttributeStudioEngine.EstimateRecommendedCa(gkPl);
        Assert.InRange(rcaGk, 100, 190);

        // 2. Role Budget Rebalancer + single-step Batch Undo/Redo
        outPl.SetAttr(Attr.LongThrows, 16);
        outPl.SetAttr(Attr.Corners, 15);
        outPl.SetAttr(Attr.FreeKicks, 14);
        outPl.SetAttr(Attr.OffTheBall, 10);
        outPl.SetAttr(Attr.Composure, 10);
        var stRole = RoleCatalog.ForSlot(PositionSlot.Striker).First();
        int prePrimarySum = stRole.Primary.Sum(a => outPl.GetAttr(a));
        int preCorners = outPl.GetAttr(Attr.Corners);
        int preLongThrows = outPl.GetAttr(Attr.LongThrows);
        var ledger = new TransactionLedger();
        var rebRes = AttributeStudioEngine.RebalanceForRole(outPl, stRole, null, ledger);
        Assert.True(rebRes.PointsShifted > 0);
        Assert.True(stRole.Primary.Sum(a => outPl.GetAttr(a)) > prePrimarySum);
        Assert.True(Math.Abs(rebRes.RecommendedCaAfter - rebRes.RecommendedCaBefore) <= 18);

        Assert.NotNull(ledger.Undo(null));
        Assert.Equal(prePrimarySum, stRole.Primary.Sum(a => outPl.GetAttr(a)));
        Assert.Equal(preCorners, outPl.GetAttr(Attr.Corners));
        Assert.Equal(preLongThrows, outPl.GetAttr(Attr.LongThrows));
        Assert.NotNull(ledger.Redo(null));
        Assert.True(stRole.Primary.Sum(a => outPl.GetAttr(a)) > prePrimarySum);

        // 3. Surgical Clone DNA (conflicting traits skipped + atomic 1-step Undo)
        var mentor = new PlayerEntity { Id = 9003, FirstName = "Model", LastName = "Midfielder", Ca = 178, Pa = 190 };
        mentor.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) mentor.SetAttr(a, 17);
        mentor.SetAttr(Attr.Consistency, 18);
        mentor.SetAttr(Attr.ImportantMatches, 17);
        mentor.Personality[(int)PersonalityTrait.Professionalism] = 20;
        mentor.Traits = TraitFlag.GetsForwardWheneverPossible | TraitFlag.DictatesTempo;

        var apprentice = new PlayerEntity
        {
            Id = 9004,
            FirstName = "Young",
            LastName = "Regen",
            Ca = 105,
            Pa = 160,
            Traits = TraitFlag.StaysBackAtAllTimes, // Mutually exclusive with GetsForwardWheneverPossible
        };
        apprentice.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) apprentice.SetAttr(a, 10);
        apprentice.Personality[(int)PersonalityTrait.Professionalism] = 9;
        int apprenticePassingBefore = apprentice.GetAttr(Attr.Passing);

        var dnaRes = AttributeStudioEngine.ClonePlayerDna(apprentice, mentor, new CloneDnaOptions(), null, ledger);
        Assert.True(dnaRes.AttrsChanged > 0);
        Assert.Equal(18, apprentice.GetAttr(Attr.Consistency));
        Assert.Equal((byte)20, apprentice.Personality[(int)PersonalityTrait.Professionalism]);
        Assert.True((apprentice.Traits & TraitFlag.DictatesTempo) == TraitFlag.DictatesTempo);
        Assert.False((apprentice.Traits & TraitFlag.GetsForwardWheneverPossible) == TraitFlag.GetsForwardWheneverPossible);
        Assert.Equal(1, dnaRes.TraitsSkippedForConflict);

        Assert.NotNull(ledger.Undo(null));
        Assert.Equal(apprenticePassingBefore, apprentice.GetAttr(Attr.Passing));
        Assert.Equal((byte)9, apprentice.Personality[(int)PersonalityTrait.Professionalism]);
        Assert.Equal(TraitFlag.StaysBackAtAllTimes, apprentice.Traits);

        // 4. WorkspaceState: Compare Tray, Test in XI Simulation, and Matchday Ready Top 18
        using var ws = new WorkspaceState(SandboxWorldGenerator.Create());
        var targetClub = ws.TargetClub!;
        var outsider = ws.World.Players.First(p => p.ClubId != targetClub.Id && p.Ca >= 145);
        var clubMember = ws.SquadOf(targetClub).First();
        var secondMember = ws.SquadOf(targetClub).Skip(1).First();

        ws.PinForCompare(outsider);
        Assert.Equal(outsider.Id, ws.PinnedCompareA?.Id);
        Assert.Null(ws.PinnedCompareB);
        ws.PinForCompare(clubMember);
        Assert.Equal(clubMember.Id, ws.PinnedCompareB?.Id);
        ws.PinForCompare(secondMember); // shifts B -> A, new -> B
        Assert.Equal(clubMember.Id, ws.PinnedCompareA?.Id);
        Assert.Equal(secondMember.Id, ws.PinnedCompareB?.Id);
        ws.ClearComparePins();
        Assert.Null(ws.PinnedCompareA);
        Assert.Null(ws.PinnedCompareB);

        // Pin both for UI screenshot below
        ws.PinForCompare(outsider);
        ws.PinForCompare(clubMember);

        var simRes = ws.StartSimulateInXi(outsider);
        Assert.True(simRes.Ok);
        Assert.Equal(outsider.Id, ws.SimulatedPlayer?.Id);
        Assert.Contains(ws.EffectiveSquadOf(targetClub), p => p.Id == outsider.Id);
        ws.ExitSimulateInXi();
        Assert.Null(ws.SimulatedPlayer);
        Assert.DoesNotContain(ws.EffectiveSquadOf(targetClub), p => p.Id == outsider.Id);

        clubMember.Condition = 6000;
        clubMember.Morale = 8;
        var (mod18, frz18) = ws.ApplyMatchdayReadyTop18(alsoFreeze: true);
        Assert.InRange(mod18, 11, 18);
        Assert.Equal(mod18, frz18);
        Assert.Equal((short)10000, clubMember.Condition);
        Assert.Equal((byte)20, clubMember.Morale);
        Assert.True(ws.AutoFreezeEnabled);
        Assert.NotEmpty(ws.Freezes.Entries);
        Assert.NotNull(ws.Ledger.Undo(null));
        Assert.Equal((short)6000, clubMember.Condition);
        Assert.Equal((byte)8, clubMember.Morale);

        // 5. Render MainShellWindow in Headless Avalonia with active Pending Delta + Compare Tray + Freeze Pill + Sim Banner
        var editorTarget = ws.SquadOf(targetClub).First(p => p.GetPos(PositionSlot.Goalkeeper) < 15);
        editorTarget.SetAttr(Attr.Finishing, 10);
        AttributeStudioEngine.WriteAttr(editorTarget, Attr.Finishing, 13, null, ws.Ledger);
        ws.StartSimulateInXi(outsider);

        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            var shell = new MainShellWindow(ws, suppressAutoOnboarding: true, autoConnectLive: false)
            {
                Width = 1480,
                Height = 920,
            };
            shell.Show();

            shell.EnterSection(2);
            ForceLayout(shell);
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains(outsider.DisplayName));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "30-v390-sim-squad.png"));

            shell.OpenPlayerProfile(editorTarget);
            ForceLayout(shell);
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("+3"));
            Assert.Contains(shell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("CA gợi ý") || (t.Text ?? "").Contains("Rec CA"));
            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "29-v390-studio-editor.png"));

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void UndoAndRedoButtonsWorkEndToEndAcrossPlayerEditsPresetsClubsAndLiveRam()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            using var ws = new WorkspaceState(SandboxWorldGenerator.Create());
            var shell = new MainShellWindow(ws, suppressAutoOnboarding: true, autoConnectLive: false)
            {
                Width = 1480,
                Height = 920,
            };
            shell.Show();
            ForceLayout(shell);

            Button FindTopBarBtn(string viPrefix, string enPrefix) =>
                shell.GetVisualDescendants().OfType<Button>().First(b =>
                {
                    string s = b.Content?.ToString() ?? "";
                    return s.StartsWith(viPrefix, StringComparison.Ordinal) || s.StartsWith(enPrefix, StringComparison.Ordinal);
                });

            var undoBtn = FindTopBarBtn("Hoàn tác", "Undo");
            var redoBtn = FindTopBarBtn("Làm lại", "Redo");
            Assert.False(undoBtn.IsEnabled);
            Assert.False(redoBtn.IsEnabled);

            var player = ws.SquadOf(ws.TargetClub!).First(p => p.GetPos(PositionSlot.Goalkeeper) < 15);
            player.SetAttr(Attr.Passing, 12);
            byte origStPos = (byte)player.GetPos(PositionSlot.Striker);
            byte origProf = player.Personality[(int)PersonalityTrait.Professionalism];
            TraitFlag origTraits = player.Traits;

            shell.OpenPlayerProfile(player);
            ForceLayout(shell);

            // 1. Direct attribute edit -> TopBar Undo(1) enabled -> click Undo -> reverted & disabled
            AttributeStudioEngine.WriteAttr(player, Attr.Passing, 18, null, ws.Ledger);
            ForceLayout(shell);
            Assert.True(undoBtn.IsEnabled);
            Assert.Contains("(1)", undoBtn.Content?.ToString() ?? "");

            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(12, player.GetAttr(Attr.Passing));
            Assert.False(undoBtn.IsEnabled);
            Assert.True(redoBtn.IsEnabled);

            redoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(18, player.GetAttr(Attr.Passing));
            Assert.True(undoBtn.IsEnabled);

            // Undo again back to clean baseline
            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(12, player.GetAttr(Attr.Passing));

            // 2. Position Preset ("All 14 = 20") in Sandbox -> 1 Undo click reverts ALL 14 positions!
            var editorView = shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().First();
            var tabCtrl = editorView.GetVisualDescendants().OfType<TabControl>().First();
            tabCtrl.SelectedIndex = 1;
            ForceLayout(shell);
            var allPosBtn = editorView.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "").Contains("20") && ((b.Content?.ToString() ?? "").Contains("tất cả") || (b.Content?.ToString() ?? "").Contains("All 14")));
            allPosBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(20, player.GetPos(PositionSlot.DefenderLeft));
            Assert.Equal(20, player.GetPos(PositionSlot.Striker));
            Assert.True(undoBtn.IsEnabled);

            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(origStPos, (byte)player.GetPos(PositionSlot.Striker));

            // 3. Personality Preset ("Áp dụng tính cách") in Sandbox -> 1 Undo click reverts Determination + Personality!
            tabCtrl = editorView.GetVisualDescendants().OfType<TabControl>().First();
            tabCtrl.SelectedIndex = 2;
            ForceLayout(shell);
            var applyPersBtn = editorView.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "") is "Áp dụng tính cách" or "Apply Preset");
            applyPersBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(origProf, player.Personality[(int)PersonalityTrait.Professionalism]);

            // 4. Trait Add Top 4 -> 1 Undo click reverts Traits cleanly!
            tabCtrl = editorView.GetVisualDescendants().OfType<TabControl>().First();
            tabCtrl.SelectedIndex = 3;
            ForceLayout(shell);
            var addFitTraitsBtn = editorView.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "").Contains("Top 4"));
            addFitTraitsBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(origTraits, player.Traits);

            // 5. Club "Max Facilities (20)" + "+€100M Finance" -> each reverts in 1 Undo click!
            shell.EnterSection(1);
            ForceLayout(shell);
            var club = ws.TargetClub!;
            long origBal = club.BalanceEur;
            byte origTrn = club.TrainingFacilities;
            var clubsView = shell.GetVisualDescendants().OfType<ClubsAndWorldView>().First();

            var maxFacBtn = clubsView.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "") is "Tối đa cơ sở (20)" or "Max Facilities (20)");
            maxFacBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal((byte)20, club.TrainingFacilities);

            var addFinBtn = clubsView.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "") is "+100M € Tài chính" or "+€100M Finance");
            addFinBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.True(club.BalanceEur > origBal);

            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(origBal, club.BalanceEur);

            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(origTrn, club.TrainingFacilities);

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void PreferredFeetEditingSupportsPresetsLiveRamScale5AndSingleStepUndo()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");

        // 1. Live synthetic RAM scale=5 verification for Attr.LeftFoot / Attr.RightFoot
        const string FootAbiJson = """
            {
              "schemaVersion": 1,
              "win64Abi": {
                "gameDateOffset": "0x40",
                "player": {
                  "attributeScale": 5, "id": "0x0C", "firstName": "0x20", "lastName": "0x28", "commonName": "0x30",
                  "dateOfBirth": "0x38", "height": "0x3C", "ca": "0x40", "pa": "0x42", "homeRep": "0x44", "curRep": "0x46",
                  "worldRep": "0x48", "condition": "0x4A", "sharpness": "0x4C", "jadedness": "0x4E", "morale": "0x50",
                  "askingPrice": "0x54", "preferredMoves": "0x58", "nationPtr": "0x60", "contractPtr": "0x68", "teamPtr": "0x70",
                  "attributes": { "LeftFoot": "0x177", "RightFoot": "0x178" },
                  "positions": { "Striker": "0xA0" },
                  "personality": { "Professionalism": "0xB0" }
                },
                "contract": { "owner": "0x8", "team": "0x10", "teamClub": "0x18", "wage": "0x20", "expiryDate": "0x24", "squadNumber": "0x28" },
                "team": { "reputation": "0x10" },
                "club": {
                  "id": "0x8", "name": "0x10", "shortName": "0x18", "nationPtr": "0x20", "yearFounded": "0x28",
                  "training": "0x2A", "youthFacilities": "0x2B", "youthCoaching": "0x2C", "youthRecruitment": "0x2D",
                  "morale": "0x2E", "corporateFacilities": "0x2F", "averageAttendance": "0x30", "financePtr": "0x38",
                  "balance": "0x8", "transferBudget": "0xC", "wageBudget": "0x10", "wageUsed": "0x14"
                },
                "nation": { "id": "0x8", "name": "0x10", "shortName": "0x18" },
                "competition": { "id": "0x8", "name": "0x10", "shortName": "0x18", "reputation": "0x20" },
                "stadium": { "id": "0x8", "name": "0x10", "capacity": "0x18" },
                "staff": { "id": "0x8", "firstName": "0x10", "lastName": "0x18", "commonName": "0x20", "ca": "0x28", "pa": "0x2A", "dateOfBirth": "0x2C" }
              },
              "builds": [{ "build": "foot-test", "store": "Steam", "moduleName": "game_plugin.dll", "peTimestamp": "0x1", "imageSize": "0x10000" }]
            }
            """;
        var footCatalog = Fm27BuildCatalog.Parse(FootAbiJson);
        using var ram = new SyntheticMemoryChannel(0x7FF7_0000_0000UL, 0x10000, 1);
        ulong pAddr = 0x5000_0000UL;
        ram.AllocateRegion(pAddr, 0x1000);
        ram.WriteInt32(pAddr + 0x0C, 555);
        ram.WriteByte(pAddr + 0x177, 50); // 10 * 5
        ram.WriteByte(pAddr + 0x178, 90); // 18 * 5
        var livePlayer = new PlayerEntity { Address = pAddr, Id = 555, FirstName = "Foot", LastName = "Test" };
        livePlayer.SetAttr(Attr.LeftFoot, 10);
        livePlayer.SetAttr(Attr.RightFoot, 18);

        using var sess = new Fm27LiveSession(ram, footCatalog, footCatalog.LatestSteamOrDefault()!);
        var liveLedger = new TransactionLedger();
        Assert.True(sess.WritePlayerField(livePlayer, liveLedger, Attr.LeftFoot, 20));
        Assert.True(sess.WritePlayerField(livePlayer, liveLedger, Attr.RightFoot, 14));
        Assert.Equal(2, liveLedger.CommitAll(ram));
        Assert.Equal((byte)100, ram.ReadByte(pAddr + 0x177));
        Assert.Equal((byte)70, ram.ReadByte(pAddr + 0x178));
        Assert.NotNull(liveLedger.Undo(ram));
        Assert.Equal((byte)90, ram.ReadByte(pAddr + 0x178));
        Assert.Equal(18, livePlayer.GetAttr(Attr.RightFoot));
        Assert.NotNull(liveLedger.Undo(ram));
        Assert.Equal((byte)50, ram.ReadByte(pAddr + 0x177));
        Assert.Equal(10, livePlayer.GetAttr(Attr.LeftFoot));
        Assert.NotNull(liveLedger.Redo(ram));
        Assert.Equal((byte)100, ram.ReadByte(pAddr + 0x177));

        // 2. Headless UI interaction on "Positions & Feet" tab + single-step atomic Undo
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            using var ws = new WorkspaceState(SandboxWorldGenerator.Create());
            var shell = new MainShellWindow(ws, suppressAutoOnboarding: true, autoConnectLive: false)
            {
                Width = 1480,
                Height = 920,
            };
            shell.Show();

            var player = ws.SquadOf(ws.TargetClub!).First(p => p.GetPos(PositionSlot.Goalkeeper) < 15);
            player.SetAttr(Attr.LeftFoot, 11);
            player.SetAttr(Attr.RightFoot, 19);

            shell.OpenPlayerProfile(player);
            ForceLayout(shell);

            var editor = shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().First();
            var tabCtrl = editor.GetVisualDescendants().OfType<TabControl>().First();
            tabCtrl.SelectedIndex = 1; // Vị trí & Chân thuận
            ForceLayout(shell);

            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Chân trái"));
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("Chân phải"));

            var undoBtn = shell.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "").StartsWith("Hoàn tác", StringComparison.Ordinal));

            var bothBtn = editor.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "") is "Thuận 2 chân (20/20)" or "Both Feet (20/20)");
            bothBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(20, player.GetAttr(Attr.LeftFoot));
            Assert.Equal(20, player.GetAttr(Attr.RightFoot));
            Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("+9"));

            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "31-v392-positions-feet.png"));

            // Single Undo restores BOTH feet atomically!
            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(11, player.GetAttr(Attr.LeftFoot));
            Assert.Equal(19, player.GetAttr(Attr.RightFoot));

            // Swap L <-> R preset -> single Undo restores!
            var swapBtn = editor.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "") is "Đổi L ↔ R" or "Swap L ↔ R");
            swapBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(19, player.GetAttr(Attr.LeftFoot));
            Assert.Equal(11, player.GetAttr(Attr.RightFoot));

            undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            Assert.Equal(11, player.GetAttr(Attr.LeftFoot));
            Assert.Equal(19, player.GetAttr(Attr.RightFoot));

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void V393TraitsWorkbenchAutoSyncsActiveTacticsAttributesAndMentality()
    {
        string? previewDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_PREVIEW_DIR");

        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            OriginTheme.SetMode(UiThemeMode.Dark);
            using var ws = new WorkspaceState(SandboxWorldGenerator.Create());
            ws.SelectedFormationName = "4-2-3-1";
            ws.SelectedPreset = TacticalPresetKind.Gegenpress;
            ws.SelectedMentality = TeamMentality.Positive;

            var formation = FormationCatalog.FindOrDefault("4-2-3-1");
            int drIdx = Enumerable.Range(0, formation.Slots.Count).First(i => formation.Slots[i].Position == PositionSlot.DefenderRight);
            var fbS = RoleCatalog.Find("FB_S")!;
            ws.CustomSlotRoles[drIdx] = fbS;

            var drPlayer = ws.SquadOf(ws.TargetClub!).First(p => p.GetPos(PositionSlot.Goalkeeper) < 15);
            drPlayer.Positions[(int)PositionSlot.DefenderRight] = 20;
            drPlayer.Positions[(int)PositionSlot.WingBackRight] = 17;
            drPlayer.SetAttr(Attr.Crossing, 17);
            drPlayer.SetAttr(Attr.Passing, 16);
            drPlayer.SetAttr(Attr.Vision, 15);
            drPlayer.SetAttr(Attr.LongThrows, 5);
            ws.PinnedStarters[drIdx] = drPlayer;

            var assign = ws.ResolveActiveTacticAssignment(drPlayer);
            Assert.NotNull(assign);
            Assert.Equal(TacticAssignmentStatus.Starter, assign!.Status);
            Assert.Equal(PositionSlot.DefenderRight, assign.Slot.Position);
            Assert.Equal("FB_S", assign.Role.UniqueKey);
            Assert.Equal(TacticalPresetKind.Gegenpress, assign.Preset);
            Assert.Equal(TeamMentality.Positive, assign.Mentality);

            var shell = new MainShellWindow(ws, suppressAutoOnboarding: true, autoConnectLive: false)
            {
                Width = 1480,
                Height = 920,
            };
            shell.Show();
            shell.OpenPlayerProfile(drPlayer);
            ForceLayout(shell);

            var editor = shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().First();
            var tabCtrl = editor.GetVisualDescendants().OfType<TabControl>().First();
            tabCtrl.SelectedIndex = 3; // Tuyệt kỹ / Traits (63)
            ForceLayout(shell);

            var allTexts = editor.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            Assert.Contains(allTexts, t => t.Contains("Theo Tactics (4-2-3-1)") && t.Contains("FB (S)"));
            Assert.Contains(allTexts, t => t.Contains("Tâm lý"));
            Assert.Contains(allTexts, t => t.EndsWith("đ", StringComparison.Ordinal) && t.Length <= 4);

            if (!string.IsNullOrEmpty(previewDir))
                SavePng(shell, Path.Combine(previewDir, "32-v393-traits-3axis.png"));

            // Cardon QA UX checks: toggling Neutral expander keeps it expanded, and offline Contract edit supports Undo/Redo
            var neuExp = editor.GetVisualDescendants().OfType<Expander>().First();
            neuExp.IsExpanded = true;
            ForceLayout(shell);
            var firstNeuCb = neuExp.GetVisualDescendants().OfType<CheckBox>().First();
            bool prevCheck = firstNeuCb.IsChecked == true;
            firstNeuCb.IsChecked = !prevCheck;
            ForceLayout(shell);
            Assert.True(editor.GetVisualDescendants().OfType<Expander>().First().IsExpanded);

            tabCtrl.SelectedIndex = 2; // Hợp đồng & Tính cách
            ForceLayout(shell);
            int wageBefore = drPlayer.WageWeeklyEur;
            var halveBtn = editor.GetVisualDescendants().OfType<Button>().First(b =>
                (b.Content?.ToString() ?? "") is "Giảm 50% lương" or "Halve Wage (-50%)");
            halveBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            ForceLayout(shell);
            if (wageBefore > 1)
            {
                Assert.NotEqual(wageBefore, drPlayer.WageWeeklyEur);
                var undoBtn = shell.GetVisualDescendants().OfType<Button>().First(b =>
                    (b.Content?.ToString() ?? "").StartsWith("Hoàn tác", StringComparison.Ordinal));
                undoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(wageBefore, drPlayer.WageWeeklyEur);
            }

            // Cardon QA WorkspaceState integrity: StartSimulateInXi never duplicates an already-pinned starter & SetFormation clears stale pins/roles
            ws.StartSimulateInXi(drPlayer);
            Assert.Single(ws.PinnedStarters.Values, p => p.Id == drPlayer.Id);
            ws.ExitSimulateInXi();
            ws.SetFormation("3-4-3");
            Assert.Empty(ws.PinnedStarters);
            Assert.Empty(ws.CustomSlotRoles);

            shell.Close();
            HeadlessDispatcher.Pump();
        });
    }

    [Fact]
    public void V395EnglishScreenshotsAndScreenByScreenOnboardingVerifyCleanly()
    {
        string? enOutDir = Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_README_EN_DIR");

        HeadlessDispatcher.Run(() =>
        {
            var prevLang = Loc.IsVi ? UiLanguage.Vietnamese : UiLanguage.English;
            var prevTheme = OriginTheme.IsDark ? UiThemeMode.Dark : UiThemeMode.Light;
            try
            {
                using var ws = new WorkspaceState(SandboxWorldGenerator.Create());
                var club = ws.TargetClub!;
                ws.SelectedFormationName = "4-2-3-1";
                ws.SelectedPreset = TacticalPresetKind.Gegenpress;
                ws.SelectedMentality = TeamMentality.Positive;

                // 1. Verify Step 2 (10 Screen Guides) in BOTH Vietnamese and English
                Loc.SetLanguage(UiLanguage.Vietnamese);
                OriginTheme.SetMode(UiThemeMode.Dark);
                var dlg = new OnboardingDialog(ws, _ => { }, initialStep: 2);
                dlg.Show();
                dlg.SelectScreenGuide(2); // Positions & Feet
                ForceLayout(dlg);
                var viTexts = dlg.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
                Assert.Contains(viTexts, t => t.Contains("20 ↔ 1"));
                Assert.Contains(viTexts, t => t.Contains("Chân Trái / Phải"));

                // Switch live via the bilingual EN/VI header toggle
                Loc.SetLanguage(UiLanguage.English);
                dlg.SelectStep(2);
                dlg.SelectScreenGuide(2);
                ForceLayout(dlg);
                var enTexts = dlg.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
                Assert.Contains(enTexts, t => t.Contains("20 ↔ 1"));
                Assert.Contains(enTexts, t => t.Contains("Left / Right Foot"));
                if (!string.IsNullOrEmpty(enOutDir))
                    SavePng(dlg, Path.Combine(enOutDir, "12-onboarding-screen-guide.png"));
                dlg.Close();
                HeadlessDispatcher.Pump();

                // 2. Render all English UI workspace screenshots cleanly when requested
                if (!string.IsNullOrEmpty(enOutDir))
                {
                    ws.Preferences.Language = UiLanguage.English;
                    ws.Preferences.Theme = UiThemeMode.Dark;
                    Loc.SetLanguage(UiLanguage.English);
                    OriginTheme.SetMode(UiThemeMode.Dark);

                    var formation = FormationCatalog.FindOrDefault("4-2-3-1");
                    int drIdx = Enumerable.Range(0, formation.Slots.Count).First(i => formation.Slots[i].Position == PositionSlot.DefenderRight);
                    ws.CustomSlotRoles[drIdx] = RoleCatalog.Find("FB_S")!;

                    var squad = ws.SquadOf(club);
                    var drStar = squad.First(p => p.GetPos(PositionSlot.Goalkeeper) < 15);
                    drStar.Positions[(int)PositionSlot.DefenderRight] = 20;
                    drStar.Positions[(int)PositionSlot.WingBackRight] = 17;
                    drStar.SetAttr(Attr.Crossing, 17);
                    drStar.SetAttr(Attr.Passing, 16);
                    drStar.SetAttr(Attr.Vision, 15);
                    drStar.SetAttr(Attr.LongThrows, 5);
                    drStar.SetAttr(Attr.LeftFoot, 11);
                    drStar.SetAttr(Attr.RightFoot, 19);
                    ws.PinnedStarters[drIdx] = drStar;

                    var outsider = ws.World.Players.First(p => p.ClubId != club.Id && p.Ca >= 170);
                    ws.PinForCompare(outsider);
                    ws.PinForCompare(drStar);

                    var shell = new MainShellWindow(ws, suppressAutoOnboarding: true, autoConnectLive: false)
                    {
                        Width = 1480,
                        Height = 920,
                    };
                    shell.Show();

                    // 01: Players Browser
                    shell.EnterSection(0);
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "01-players-browser.png"));

                    // 02: Pure-Editor Studio (Tab 0 with +3 delta & RCA)
                    AttributeStudioEngine.WriteAttr(drStar, Attr.Finishing, (byte)Math.Clamp(drStar.GetAttr(Attr.Finishing) + 3, 1, 20), null, ws.Ledger);
                    shell.OpenPlayerProfile(drStar);
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "02-player-studio-editor.png"));

                    var editor = shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().First();
                    var tabCtrl = editor.GetVisualDescendants().OfType<TabControl>().First();

                    // 03: Positions & Left/Right Feet (after clicking Both Feet 20/20)
                    tabCtrl.SelectedIndex = 1;
                    ForceLayout(shell);
                    var bothBtn = editor.GetVisualDescendants().OfType<Button>().First(b =>
                        (b.Content?.ToString() ?? "") == "Both Feet (20/20)");
                    bothBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "03-positions-and-feet.png"));

                    // 04: 3-Axis Traits Advisor synced to active tactics
                    tabCtrl.SelectedIndex = 3;
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "04-traits-3axis-advisor.png"));

                    // 05: Squad Builder + Test in XI Simulation Banner
                    ws.StartSimulateInXi(outsider);
                    shell.EnterSection(2);
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "05-squad-builder-sim.png"));
                    ws.ExitSimulateInXi(silent: true);

                    // 06 & 07: Deep FM27 Tactics & Data Hub
                    shell.EnterSection(3);
                    ForceLayout(shell);
                    var tactics = shell.GetVisualDescendants().OfType<TacticsRatingView>().First();
                    var tacTabs = tactics.GetVisualDescendants().OfType<TabControl>().First();
                    tacTabs.SelectedIndex = 4;
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "06-tactics-deep-analysis.png"));

                    var dataHubBtn = tactics.GetVisualDescendants().OfType<Button>()
                        .First(b => (b.Content?.ToString() ?? "").Contains("League Visuals"));
                    dataHubBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "07-datahub-league-visuals.png"));

                    // 08: Scouting Workbench
                    shell.EnterSection(4);
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "08-scouting-workbench.png"));

                    // 09: Clubs & Finances
                    shell.EnterSection(1);
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "09-clubs-and-world.png"));

                    // 10: Regen & Wonderkid Studio
                    shell.EnterSection(6);
                    ForceLayout(shell);
                    var regenView = shell.GetVisualDescendants().OfType<RegenLabView>().First();
                    var forgeBtn = regenView.GetVisualDescendants().OfType<Button>()
                        .First(b => (b.Content?.ToString() ?? "").Contains("Golden Generation"));
                    forgeBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "10-regen-wonderkid-studio.png"));

                    // 11: Light WCAG Theme (Tactics & Data Hub in English Light mode)
                    OriginTheme.SetMode(UiThemeMode.Light);
                    shell.EnterSection(3);
                    ForceLayout(shell);
                    SavePng(shell, Path.Combine(enOutDir, "11-light-theme.png"));

                    shell.Close();
                    HeadlessDispatcher.Pump();
                }
            }
            finally
            {
                Loc.SetLanguage(prevLang);
                OriginTheme.SetMode(prevTheme);
            }
        });
    }

    [Fact]
    public void V396FirstTimeLanguageFlagPickerSelectsVietnameseOrEnglishCleanly()
    {
        var prevLang = Loc.IsVi ? UiLanguage.Vietnamese : UiLanguage.English;
        var prevTheme = OriginTheme.IsDark ? UiThemeMode.Dark : UiThemeMode.Light;

        // Part A: JSON persistence round-trip & backwards compatibility with pre-v3.9.6 files
        string tempPrefs = Path.Combine(Path.GetTempPath(), $"shinryo-prefs-{Guid.NewGuid():N}.json");
        try
        {
            var freshPrefs = UserPreferences.Load(tempPrefs);
            Assert.False(freshPrefs.LanguageChosen);

            File.WriteAllText(tempPrefs, "{\"language\":\"Vietnamese\",\"onboardingCompleted\":true}");
            var legacyPrefs = UserPreferences.Load(tempPrefs);
            Assert.True(legacyPrefs.OnboardingCompleted);
            Assert.False(legacyPrefs.LanguageChosen);

            legacyPrefs.Language = UiLanguage.English;
            legacyPrefs.LanguageChosen = true;
            legacyPrefs.Save(tempPrefs);

            var reloaded = UserPreferences.Load(tempPrefs);
            Assert.Equal(UiLanguage.English, reloaded.Language);
            Assert.True(reloaded.LanguageChosen);
        }
        finally
        {
            if (File.Exists(tempPrefs)) File.Delete(tempPrefs);
        }

        HeadlessDispatcher.Run(() =>
        {
            try
            {
                Loc.SetLanguage(UiLanguage.Vietnamese);
                OriginTheme.SetMode(UiThemeMode.Dark);

                // Part B: Fresh first-launch user sees Vietnam & USA flag cards before onboarding spotlight
                var stateEn = new WorkspaceState(SandboxWorldGenerator.Create());
                stateEn.Preferences.LanguageChosen = false;
                stateEn.Preferences.OnboardingCompleted = false;
                stateEn.Preferences.PersistToDisk = false;

                var shellEn = new MainShellWindow(stateEn, suppressAutoOnboarding: false, autoConnectLive: false)
                {
                    Width = 1480,
                    Height = 920,
                };
                shellEn.Show();
                ForceLayout(shellEn);

                var viBtn = shellEn.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagViBtn");
                var enBtn = shellEn.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagEnBtn");
                Assert.NotNull(viBtn);
                Assert.NotNull(enBtn);
                Assert.Contains(shellEn.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "") == "Tiếng Việt");
                Assert.Contains(shellEn.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "") == "English");
                Assert.DoesNotContain(shellEn.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("FIRST-TIME SETUP") || (t.Text ?? "").Contains("HƯỚNG DẪN LẦN ĐẦU"));

                if (Environment.GetEnvironmentVariable("SHINRYO_ORIGIN_CAPTURE_LANG_PICKER") == "1")
                {
                    string shotPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "docs", "screenshots", "00-language-picker.png"));
                    SavePng(shellEn, shotPath);
                }

                // Selecting USA flag sets English and transitions into English FIRST-TIME SETUP
                enBtn!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shellEn);

                Assert.Equal(UiLanguage.English, stateEn.Preferences.Language);
                Assert.True(stateEn.Preferences.LanguageChosen);
                Assert.False(Loc.IsVi);
                Assert.Null(shellEn.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagEnBtn"));
                Assert.Contains(shellEn.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("FIRST-TIME SETUP"));

                shellEn.Close();
                HeadlessDispatcher.Pump();

                // Part C: Previously onboarded user opening v3.9.6 picks Vietnam flag and enters Vietnamese workspace directly
                var stateVi = new WorkspaceState(SandboxWorldGenerator.Create());
                stateVi.Preferences.Language = UiLanguage.English;
                stateVi.Preferences.LanguageChosen = false;
                stateVi.Preferences.OnboardingCompleted = true;
                stateVi.Preferences.PersistToDisk = false;

                var shellVi = new MainShellWindow(stateVi, suppressAutoOnboarding: false, autoConnectLive: false)
                {
                    Width = 1480,
                    Height = 920,
                };
                shellVi.Show();
                ForceLayout(shellVi);

                var pickVi = shellVi.GetVisualDescendants().OfType<Button>().First(b => b.Name == "LangFlagViBtn");
                pickVi.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shellVi);

                Assert.Equal(UiLanguage.Vietnamese, stateVi.Preferences.Language);
                Assert.True(stateVi.Preferences.LanguageChosen);
                Assert.True(Loc.IsVi);
                Assert.Null(shellVi.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagViBtn"));
                Assert.DoesNotContain(shellVi.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("HƯỚNG DẪN LẦN ĐẦU"));

                shellVi.Close();
                HeadlessDispatcher.Pump();

                // Part D: Returning user (LanguageChosen = true) skips flag picker completely on launch
                var stateReturn = new WorkspaceState(SandboxWorldGenerator.Create());
                stateReturn.Preferences.Language = UiLanguage.English;
                stateReturn.Preferences.LanguageChosen = true;
                stateReturn.Preferences.OnboardingCompleted = true;
                stateReturn.Preferences.PersistToDisk = false;

                var shellReturn = new MainShellWindow(stateReturn, suppressAutoOnboarding: false, autoConnectLive: false)
                {
                    Width = 1480,
                    Height = 920,
                };
                shellReturn.Show();
                ForceLayout(shellReturn);

                Assert.Null(shellReturn.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagViBtn"));
                Assert.Null(shellReturn.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagEnBtn"));

                shellReturn.Close();
                HeadlessDispatcher.Pump();
            }
            finally
            {
                Loc.SetLanguage(prevLang);
                OriginTheme.SetMode(prevTheme);
            }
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

    static void AssertZeroPitchTokenOverlap(TacticalPitchControl pitch)
    {
        var canvas = pitch.GetVisualDescendants().OfType<Canvas>().First();
        var rects = new List<Rect>();
        foreach (var btn in canvas.Children.OfType<Button>())
        {
            double x = Canvas.GetLeft(btn);
            double y = Canvas.GetTop(btn);
            double w = btn.Width;
            double h = btn.Height;
            Assert.True(x >= 0 && y >= 0, $"Token outside pitch top/left ({x},{y})");
            Assert.True(x + w <= pitch.Bounds.Width + 1.0 && y + h <= pitch.Bounds.Height + 1.0,
                $"Token overflows pitch ({x + w},{y + h}) > ({pitch.Bounds.Width},{pitch.Bounds.Height})");
            var r = new Rect(x + 1, y + 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            foreach (var prev in rects)
                Assert.False(prev.Intersects(r), $"Pitch tokens overlap: {prev} vs {r}");
            rects.Add(r);
        }
        Assert.Equal(11, rects.Count);
    }

    [Fact]
    public void DisconnectedLiveWorldBlocksFakeSandboxCommitAndReportsHonestStatus()
    {
        HeadlessDispatcher.Run(() =>
        {
            const ulong modBase = 0x1_4000_0000UL;
            using var ram = new SyntheticMemoryChannel(modBase, 0x1000, 0x11223344u);
            var catalog = Fm27BuildCatalog.LoadDefault();
            var profile = catalog.LatestSteamOrDefault()
                ?? new Fm27BuildProfile("test", "Steam", "fm.exe", 0, 0, 0, 0, 0, 0, 0, Array.Empty<uint>(), 0, 0, 0, 0, 0, 0, 0, 0, 0);
            var session = new Fm27LiveSession(ram, catalog, profile);

            var liveWorld = new WorldSnapshot { SourceLabel = "Live Test", IsLiveProcess = true };
            var livePlayer = new PlayerEntity { Id = 101, Address = 0x5100_0000UL, FirstName = "Live", LastName = "Player", Ca = 150, Pa = 175 };
            liveWorld.Players.Add(livePlayer);

            using var ws = new WorkspaceState(liveWorld);
            ws.ApplyLiveWorld(session, liveWorld);
            Assert.False(ws.IsSandboxMode);
            Assert.False(ws.IsDisconnectedLiveWorld);

            // Empty live commit must not falsely report edits saved to game
            var emptyRes = ws.CommitPendingEditsWithMessage(isVi: true);
            Assert.Equal(0, emptyRes.RamCommitted);
            Assert.Contains("Không có thay đổi", emptyRes.Message);

            // Detaching live session enters read-only disconnected state and refuses fake Sandbox writes
            ws.DetachDeadLiveSession();
            Assert.True(ws.IsDisconnectedLiveWorld);
            Assert.False(ws.CanEditSandbox);
            Assert.False(AttributeStudioEngine.WriteAbilities(livePlayer, 190, 195, ws.LiveSession, ws.Ledger));
            Assert.Equal(0, ws.Ledger.PendingCount);

            var disRes = ws.CommitPendingEditsWithMessage(isVi: true);
            Assert.True(disRes.DisconnectedLive);
            Assert.True(disRes.IsWarning);
            Assert.Contains("mất kết nối", disRes.Message);

            // Explicit Sandbox world enters Sandbox mode cleanly and distinguishes Demo saves
            ws.ApplyLiveWorld(null, SandboxWorldGenerator.Create());
            Assert.False(ws.IsDisconnectedLiveWorld);
            Assert.True(ws.IsSandboxMode);
            Assert.True(ws.CanEditSandbox);
            Assert.True(AttributeStudioEngine.WriteAbilities(ws.World.Players[0], 190, 195, ws.LiveSession, ws.Ledger));
            var sbxRes = ws.CommitPendingEditsWithMessage(isVi: true);
            Assert.Equal(0, sbxRes.RamCommitted);
            Assert.True(sbxRes.SandboxCommitted > 0);
            Assert.Contains("Sandbox", sbxRes.Message);
        });
    }

    [Fact]
    public void SquadBuilder_StarterProfileAndGlobalCandidateHunt_Work()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            var shell = new MainShellWindow(new WorkspaceState(SandboxWorldGenerator.Create()), suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);
            try
            {
                shell.SelectSection(2);
                ForceLayout(shell);
                var sb = shell.GetVisualDescendants().OfType<SquadBuilderView>().First();

                // Verify removed "Matchday Top 18" clutter button is absent and live dynamic compare label is shown
                Assert.DoesNotContain(sb.GetVisualDescendants().OfType<Button>(),
                    b => (b.Content?.ToString() ?? "") is "Sẵn sàng Top 18" or "Matchday Top 18");
                Assert.Contains(sb.GetVisualDescendants().OfType<Button>(),
                    b => (b.Content?.ToString() ?? "").StartsWith("So sánh:", StringComparison.Ordinal)
                      || (b.Content?.ToString() ?? "").StartsWith("Compare:", StringComparison.Ordinal)
                      || (b.Content?.ToString() ?? "").StartsWith("So sánh ", StringComparison.Ordinal)
                      || (b.Content?.ToString() ?? "").StartsWith("Inspect ", StringComparison.Ordinal));

                // 1. Opening active starter profile via top-right "Mở hồ sơ →" button opens that starter's profile tab
                var openProfileBtn = sb.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "") is "Mở hồ sơ →" or "Open Profile →");
                Assert.True(openProfileBtn.IsVisible);
                openProfileBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                var openedEditor = shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().FirstOrDefault();
                Assert.NotNull(openedEditor);

                // Switch back to Squad Builder and verify double-clicking a pitch token opens a starter's profile tab
                shell.SelectSection(2);
                ForceLayout(shell);
                var pitch = sb.GetVisualDescendants().OfType<TacticalPitchControl>().First();
                var targetToken = pitch.GetVisualDescendants().OfType<Button>().Skip(2).First();
                double tx = Canvas.GetLeft(targetToken);
                double ty = Canvas.GetTop(targetToken);
                targetToken.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                // Re-acquire token button after slot selection re-renders pitch overlay, then click again within double-click window
                var tokenAfterSelect = pitch.GetVisualDescendants().OfType<Button>()
                    .First(b => Math.Abs(Canvas.GetLeft(b) - tx) < 2 && Math.Abs(Canvas.GetTop(b) - ty) < 2);
                tokenAfterSelect.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.NotNull(shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().FirstOrDefault());

                // 2. Return to Squad Builder and verify candidate pool scope & auto-selection
                shell.SelectSection(2);
                ForceLayout(shell);

                var clubOnlyCheck = sb.GetVisualDescendants().OfType<CheckBox>()
                    .First(c => (c.Content?.ToString() ?? "").Contains("Chỉ CLB đang chọn") || (c.Content?.ToString() ?? "").Contains("My club only"));
                Assert.True(clubOnlyCheck.IsChecked == true);

                var candList = sb.GetVisualDescendants().OfType<ListBox>().First();
                Assert.NotNull(candList.SelectedItem);
                var targetClubId = shell.State.TargetClub?.Id;
                var clubItems = candList.ItemsSource!.Cast<CandidateRankItem>().ToArray();
                Assert.NotEmpty(clubItems);
                if (targetClubId is { } cid)
                    Assert.All(clubItems, c => Assert.Equal(cid, c.Player.ClubId));

                // 3. Switch to All Clubs Hunt -> unchecks "Chỉ CLB đang chọn", includes external players, and finds Mbappé
                var worldHuntBtn = sb.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "").StartsWith("Săn toàn cầu", StringComparison.Ordinal)
                             || (b.Content?.ToString() ?? "").StartsWith("All Clubs · Hunt", StringComparison.Ordinal));
                worldHuntBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.False(clubOnlyCheck.IsChecked == true);

                var worldItems = candList.ItemsSource!.Cast<CandidateRankItem>().ToArray();
                Assert.Contains(worldItems, c => c.Player.ClubId != targetClubId);

                var searchBox = sb.GetVisualDescendants().OfType<TextBox>()
                    .First(t => (t.Watermark ?? "").Contains("toàn thế giới") || (t.Watermark ?? "").Contains("worldwide"));
                searchBox.Text = "Mbappé";
                HeadlessDispatcher.Pump();
                searchBox.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Input.InputElement.LostFocusEvent));
                ForceLayout(shell);
                var filteredWorld = candList.ItemsSource!.Cast<CandidateRankItem>().ToArray();
                Assert.NotEmpty(filteredWorld);
                Assert.All(filteredWorld, c => Assert.True(
                    c.Player.DisplayName.Contains("Mbappé", StringComparison.OrdinalIgnoreCase)
                    || c.Player.ClubName.Contains("Mbappé", StringComparison.OrdinalIgnoreCase)));

                // 4. Switch back to My Club with "Mbappé" filter active -> empty-state switch button becomes visible and restores Global Hunt on click
                var myClubBtn = sb.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "").StartsWith("Chỉ CLB (", StringComparison.Ordinal)
                             || (b.Content?.ToString() ?? "").StartsWith("My Club (", StringComparison.Ordinal));
                myClubBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.True(clubOnlyCheck.IsChecked == true);
                Assert.Empty(candList.ItemsSource!.Cast<CandidateRankItem>());

                var switchFromEmptyBtn = sb.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "") is "Chuyển sang Săn toàn cầu" or "Switch to All Clubs · Hunt");
                Assert.True(switchFromEmptyBtn.IsVisible);
                switchFromEmptyBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);

                Assert.False(clubOnlyCheck.IsChecked == true);
                Assert.Contains(candList.ItemsSource!.Cast<CandidateRankItem>(), c => c.Player.DisplayName.Contains("Mbappé", StringComparison.OrdinalIgnoreCase));
            }
            finally
            {
                shell.Close();
            }
        });
    }

    [Fact]
    public void RegenLabAndMakeWonderkid_DefaultToPlayerMatchingLegends()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            var shell = new MainShellWindow(new WorkspaceState(SandboxWorldGenerator.Create()), suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);
            try
            {
                // 1. RegenLabView -> Make Wonderkid (C-SS) tab defaults to matching the selected player's position
                RegenLabView? regenView = null;
                foreach (int sec in new[] { 5, 4, 6 })
                {
                    shell.SelectSection(sec);
                    ForceLayout(shell);
                    regenView = shell.GetVisualDescendants().OfType<RegenLabView>().FirstOrDefault();
                    if (regenView is not null) break;
                }
                Assert.NotNull(regenView);

                var regenTabs = regenView.GetVisualDescendants().OfType<TabControl>().First();
                regenTabs.SelectedIndex = 1; // Make Wonderkid (C-SS)
                ForceLayout(shell);

                var wkCombos = regenView.GetVisualDescendants().OfType<ComboBox>().ToArray();
                var playerCombo = wkCombos.First(c => c.SelectedItem is PlayerEntity);
                var legendCombo = wkCombos.First(c => c.SelectedItem is LegendTemplate);
                var selectedPlayer = (PlayerEntity)playerCombo.SelectedItem!;

                var matchChip = regenView.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "").StartsWith("Cùng vị trí (", StringComparison.Ordinal)
                             || (b.Content?.ToString() ?? "").StartsWith("Match (", StringComparison.Ordinal));
                Assert.Contains(selectedPlayer.PrimaryPositionCode(), matchChip.Content?.ToString() ?? "");

                var matchedLegends = legendCombo.ItemsSource!.Cast<LegendTemplate>().ToArray();
                Assert.NotEmpty(matchedLegends);
                Assert.True(matchedLegends.Length < LegendCatalog.All.Count);
                Assert.All(matchedLegends, l => Assert.True(LegendCatalog.PositionMatchTier(l, selectedPlayer) <= 2));
                Assert.Equal(matchedLegends[0].Key, ((LegendTemplate)legendCombo.SelectedItem!).Key);

                var allChip = regenView.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "").StartsWith($"Tất cả ({LegendCatalog.All.Count})", StringComparison.Ordinal)
                             || (b.Content?.ToString() ?? "").StartsWith($"All ({LegendCatalog.All.Count})", StringComparison.Ordinal));
                allChip.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                var allLegends = legendCombo.ItemsSource!.Cast<LegendTemplate>().ToArray();
                Assert.Equal(LegendCatalog.All.Count, allLegends.Length);
                Assert.True(LegendCatalog.PositionMatchTier(allLegends[0], selectedPlayer) <= 1);

                // 2. MakeWonderkidDialog for Christian Pulisic (AMR/AML/AMC) defaults to attacking midfield/winger legends
                var pulisic = shell.State.World.Players.First(p => p.DisplayName == "Christian Pulisic");
                var dlg = new MakeWonderkidDialog(shell.State, pulisic);
                dlg.Show();
                ForceLayout(dlg);
                try
                {
                    var dlgLegendList = dlg.GetVisualDescendants().OfType<ListBox>().First();
                    var dlgMatched = dlgLegendList.ItemsSource!.Cast<LegendTemplate>().ToArray();
                    Assert.NotEmpty(dlgMatched);
                    Assert.True(dlgMatched.Length < LegendCatalog.All.Count);
                    Assert.All(dlgMatched, l => Assert.True(LegendCatalog.PositionMatchTier(l, pulisic) <= 2));
                    Assert.DoesNotContain(dlgMatched, l => l.PrimaryPosition == PositionSlot.Goalkeeper);

                    var dlgAllChip = dlg.GetVisualDescendants().OfType<Button>()
                        .First(b => (b.Content?.ToString() ?? "").StartsWith($"Tất cả ({LegendCatalog.All.Count})", StringComparison.Ordinal)
                                 || (b.Content?.ToString() ?? "").StartsWith($"All ({LegendCatalog.All.Count})", StringComparison.Ordinal));
                    dlgAllChip.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                    ForceLayout(dlg);
                    Assert.Equal(LegendCatalog.All.Count, dlgLegendList.ItemsSource!.Cast<LegendTemplate>().Count());
                }
                finally
                {
                    dlg.Close();
                }
            }
            finally
            {
                shell.Close();
            }
        });
    }

    [Fact]
    public void SquadBuilder_ApplyLoadedFmf_ShowsHonestAppliedAndFallbackBanners()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            var shell = new MainShellWindow(new WorkspaceState(SandboxWorldGenerator.Create()), suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);
            try
            {
                shell.SelectSection(2);
                ForceLayout(shell);
                var sb = shell.GetVisualDescendants().OfType<SquadBuilderView>().First();

                // 1. Detected .fmf updates formation & preset and displays unmistakable FMF APPLIED banner
                shell.State.ApplyLoadedFmf(new FmfProbeResult(
                    "3-4-3",
                    TacticalPresetKind.Gegenpress,
                    "AttackV3.fmf",
                    TeamMentality.Attacking,
                    WasZlibDecompressed: true,
                    MappedFromAlias: "3-4-2-1"));
                ForceLayout(shell);

                Assert.Equal("3-4-3", shell.State.SelectedFormationName);
                Assert.Equal(TacticalPresetKind.Gegenpress, shell.State.SelectedPreset);
                Assert.Contains(sb.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsVisible && (t.Text ?? "").Contains("ĐÃ ÁP DỤNG .FMF"));
                Assert.Contains(sb.GetVisualDescendants().OfType<TextBlock>(),
                    t => (t.Text ?? "").Contains("AttackV3.fmf") && (t.Text ?? "").Contains("3-4-3"));

                // 2. Undetected binary .fmf must display honest manual-match guidance rather than pretending it parsed a formation
                shell.State.ApplyLoadedFmf(new FmfProbeResult(null, null, "SecretCustom.fmf"));
                ForceLayout(shell);
                Assert.Contains(sb.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsVisible && (t.Text ?? "").Contains("CẦN CHỌN SƠ ĐỒ"));
                Assert.Contains(sb.GetVisualDescendants().OfType<TextBlock>(),
                    t => (t.Text ?? "").Contains("SecretCustom.fmf") && (t.Text ?? "").Contains("không chứa nhãn sơ đồ"));

                // 3. Clearing LoadedFmf hides the banner cleanly
                shell.State.ClearLoadedFmf();
                ForceLayout(shell);
                Assert.DoesNotContain(sb.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && (t.Text ?? "").Contains("SecretCustom.fmf"));
            }
            finally
            {
                shell.Close();
            }
        });
    }

    [Fact]
    public void RegenLab_InjectNewgenDna_ShowsExactHostPlayerMappingAndOpensProfile()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            var shell = new MainShellWindow(new WorkspaceState(SandboxWorldGenerator.Create()), suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);
            try
            {
                RegenLabView? regenView = null;
                foreach (int sec in new[] { 5, 4, 6 })
                {
                    shell.SelectSection(sec);
                    ForceLayout(shell);
                    regenView = shell.GetVisualDescendants().OfType<RegenLabView>().FirstOrDefault();
                    if (regenView is not null) break;
                }
                Assert.NotNull(regenView);

                var regenTabs = regenView.GetVisualDescendants().OfType<TabControl>().First();
                regenTabs.SelectedIndex = 2; // Database Newgen & Descendants
                ForceLayout(shell);

                // Live RAM limitation banner is clearly visible
                Assert.Contains(regenView.GetVisualDescendants().OfType<TextBlock>(),
                    t => t.IsEffectivelyVisible && (t.Text ?? "").Contains("Lưu ý FM27 Live RAM"));

                // Injecting DNA reveals exact clickable host <-> Newgen mapping rows
                var injectBtn = regenView.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "") is "Cấy DNA vào lứa trẻ" or "Inject DNA into Youth");
                injectBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);

                var mappingRowBtn = regenView.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(b => b.IsEffectivelyVisible
                        && b.Content is TextBlock tb
                        && (tb.Text ?? "").Contains("← DNA "));
                Assert.NotNull(mappingRowBtn);

                mappingRowBtn!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.NotNull(shell.GetVisualDescendants().OfType<PlayerProfileEditorView>().FirstOrDefault());
            }
            finally
            {
                shell.Close();
            }
        });
    }

    [Fact]
    public void SquadBuilder_SyncsLiveInGameLineupAndTogglesAutoBestXi()
    {
        HeadlessDispatcher.Run(() =>
        {
            Loc.SetLanguage(UiLanguage.Vietnamese);
            var world = SandboxWorldGenerator.Create();
            var userClub = world.Clubs.First();
            userClub.IsUserControlled = true;
            world.UserActiveFormation = "4-2-3-1";
            world.UserActiveTacticName = "TEST LIVE 4231";

            // Deliberately pick lower-CA squad players (e.g. bench/reserve players) into UserActiveLineup
            var pool = world.Players.Where(p => p.ClubId == userClub.Id).OrderBy(p => p.Ca).ToArray();
            var gk = pool.First(p => p.GetPos(PositionSlot.Goalkeeper) >= 15);
            var outfield = pool.Where(p => p.Id != gk.Id && p.GetPos(PositionSlot.Goalkeeper) < 15).Take(10).ToArray();
            Assert.Equal(10, outfield.Length);

            var masks = new ushort[] { 0x0001, 0x0004, 0x0010, 0x0010, 0x0008, 0x0080, 0x2000, 0x0080, 0x0800, 0x1000, 0x4000 };
            var sides = new ushort[] { 0, 0, 0x0020, 0x0010, 0, 0x0010, 0, 0x0020, 0, 0, 0 };
            var expectedPlayers = new[] { gk }.Concat(outfield).ToArray();
            for (int i = 0; i < 11; i++)
                world.UserActiveLineup.Add(new LiveTacticSlotPick(i, masks[i], sides[i], expectedPlayers[i].Id));

            var shell = new MainShellWindow(new WorkspaceState(world), suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1480;
            shell.Height = 920;
            shell.Show();
            ForceLayout(shell);
            try
            {
                Assert.True(shell.State.IsUsingLiveInGameLineup);
                Assert.Equal(11, shell.State.PinnedStarters.Count);
                Assert.Equal(expectedPlayers.Select(p => p.Id).OrderBy(id => id), shell.State.PinnedStarters.Values.Select(p => p.Id).OrderBy(id => id));

                shell.SelectSection(2);
                ForceLayout(shell);
                var sb = shell.GetVisualDescendants().OfType<SquadBuilderView>().First();

                var syncBtn = sb.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "") is "Khớp đội hình FM27" or "Sync FM27 XI");
                Assert.True(syncBtn.IsVisible);
                Assert.Contains("TEST LIVE 4231", string.Join(" ", sb.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "")));

                // Click Auto Best XI -> clears live pins
                var autoBtn = sb.GetVisualDescendants().OfType<Button>()
                    .First(b => (b.Content?.ToString() ?? "") is "Tự xếp đội hình mạnh nhất" or "Auto Best XI");
                autoBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.False(shell.State.IsUsingLiveInGameLineup);
                Assert.Empty(shell.State.PinnedStarters);

                // Click Sync FM27 XI -> restores all 11 live starters cleanly
                syncBtn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.True(shell.State.IsUsingLiveInGameLineup);
                Assert.Equal(11, shell.State.PinnedStarters.Count);

                // Switching formation dropdown clears live-in-game-lineup flag
                var combos = sb.GetVisualDescendants().OfType<ComboBox>().ToArray();
                var formCombo = combos.First(c => (c.ItemsSource as IEnumerable<string>)?.Contains("4-3-3") == true);
                formCombo.SelectedItem = "4-3-3";
                ForceLayout(shell);
                Assert.False(shell.State.IsUsingLiveInGameLineup);
            }
            finally
            {
                shell.Close();
            }
        });
    }

    [Fact]
    public void StrictQaRegression_MediaAssetResolverMultiLineXmlAndShellLightThemeChrome()
    {
        // 1. MediaAssetResolver: multi-line <record>, word-boundary attr, XML entities & segment logo priority
        string tmpRoot = Path.Combine(Path.GetTempPath(), $"shinryo-gfx-{Guid.NewGuid():N}");
        bool prevAuto = MediaAssetResolver.AutoDetectSystemRoots;
        string? prevCustom = MediaAssetResolver.CustomDirectory;
        try
        {
            // Folder "My_Icons_Pack/normal" must have priority 3 (not penalized by "Icons" in parent folder name) vs "small" priority 1
            string smallDir = Path.Combine(tmpRoot, "logos", "small");
            string normalDir = Path.Combine(tmpRoot, "logos", "My_Icons_Pack", "normal");
            Directory.CreateDirectory(smallDir);
            Directory.CreateDirectory(normalDir);

            byte[] png1x1 = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            File.WriteAllBytes(Path.Combine(smallDir, "small_77777.png"), png1x1);
            File.WriteAllBytes(Path.Combine(normalDir, "club & badge.png"), png1x1);

            File.WriteAllText(Path.Combine(smallDir, "config.xml"), """
                <record>
                  <list id="maps">
                    <record from="small_77777" to="graphics/pictures/club/77777/logo"/>
                  </list>
                </record>
                """);
            File.WriteAllText(Path.Combine(normalDir, "config.xml"), """
                <record>
                  <list id="maps">
                    <!-- <record from="commented_out" to="graphics/pictures/club/88888/logo"/> -->
                    <record
                      random_from="wrong_attr"
                      from = "club &amp; badge"
                      to = "graphics/pictures/club/77777/logo"
                    />
                    <record from="fc.bayern" to="graphics/pictures/club/77778/logo"/><record from="dotted.two" to="graphics/pictures/club/77779/logo"/>
                  </list>
                </record>
                """);
            File.WriteAllBytes(Path.Combine(normalDir, "fc.bayern.png"), png1x1);
            File.WriteAllBytes(Path.Combine(normalDir, "dotted.two.png"), png1x1);

            MediaAssetResolver.AutoDetectSystemRoots = false;
            MediaAssetResolver.SetCustomDirectory(tmpRoot);
            MediaAssetResolver.EnsureIndexedSynchronously();

            using var resolvedBmp = MediaAssetResolver.TryLoadClubLogo(77777);
            Assert.NotNull(resolvedBmp);
            using var dotted1 = MediaAssetResolver.TryLoadClubLogo(77778);
            Assert.NotNull(dotted1);
            using var dotted2 = MediaAssetResolver.TryLoadClubLogo(77779);
            Assert.NotNull(dotted2);
            Assert.Null(MediaAssetResolver.TryLoadClubLogo(88888));
            Assert.Equal(2, MediaAssetResolver.IndexedConfigCount);
        }
        finally
        {
            MediaAssetResolver.SetCustomDirectory(prevCustom);
            MediaAssetResolver.AutoDetectSystemRoots = prevAuto;
            MediaAssetResolver.ClearCache();
            if (Directory.Exists(tmpRoot)) Directory.Delete(tmpRoot, recursive: true);
        }

        // 2. MainShellWindow theme toggle updates shell background between Dark & Light
        HeadlessDispatcher.Run(() =>
        {
            var prevTheme = OriginTheme.Mode;
            OriginTheme.SetMode(UiThemeMode.Dark);
            using var state = new WorkspaceState(SandboxWorldGenerator.Create());
            var shell = new MainShellWindow(state, suppressAutoOnboarding: true, autoConnectLive: false);
            shell.Width = 1280;
            shell.Height = 800;
            shell.Show();
            ForceLayout(shell);
            try
            {
                var darkBg = (shell.Background as Avalonia.Media.ISolidColorBrush)?.Color;
                OriginTheme.SetMode(UiThemeMode.Light);
                ForceLayout(shell);
                var lightBg = (shell.Background as Avalonia.Media.ISolidColorBrush)?.Color;
                Assert.NotEqual(darkBg, lightBg);
                Assert.Equal(Avalonia.Media.Color.Parse("#F3F5F8"), lightBg);
            }
            finally
            {
                OriginTheme.SetMode(prevTheme);
                shell.Close();
            }
        });

        // 3. ScoutingHubView.RefreshAll() preserves _savedTabIndex when called on Tab 2
        HeadlessDispatcher.Run(() =>
        {
            using var state = new WorkspaceState(SandboxWorldGenerator.Create());
            var scouting = new ScoutingHubView(state, _ => { });
            var win = new Window { Width = 1280, Height = 800, Content = scouting };
            win.Show();
            ForceLayout(win);
            try
            {
                var tabCtrl = win.GetVisualDescendants().OfType<TabControl>().First();
                tabCtrl.SelectedIndex = 2;
                scouting.RefreshAll();
                ForceLayout(win);
                Assert.Equal(2, tabCtrl.SelectedIndex);
            }
            finally
            {
                win.Close();
                scouting.Detach();
            }
        });
    }

    [Fact]
    public void PreReleaseQaRegression_SimXiFormationResetAndMultilineXmlRemainder()
    {
        // 1. Exiting Simulate-in-XI due to SetFormation / SetTargetClub must NOT restore _preSimPinnedPlayer into PinnedStarters
        using var state = new WorkspaceState(SandboxWorldGenerator.Create());
        var club = state.TargetClub!;
        var squad = state.SquadOf(club);
        for (int i = 0; i < Math.Min(11, squad.Count); i++)
            state.PinnedStarters[i] = squad[i];

        var simCandidate = state.World.Players.First(p => p.ClubId != club.Id);
        var simRes = state.StartSimulateInXi(simCandidate);
        Assert.True(simRes.Ok);
        Assert.NotNull(state.SimulatedPlayer);

        string altFormation = string.Equals(state.SelectedFormationName, "4-3-3", StringComparison.OrdinalIgnoreCase)
            ? "4-2-3-1"
            : "4-3-3";
        state.SetFormation(altFormation);
        Assert.Null(state.SimulatedPlayer);
        Assert.Empty(state.PinnedStarters);

        for (int i = 0; i < Math.Min(11, squad.Count); i++)
            state.PinnedStarters[i] = squad[i];
        var simRes2 = state.StartSimulateInXi(simCandidate);
        Assert.True(simRes2.Ok);
        var otherClub = state.World.Clubs.First(c => c.Id != club.Id);
        state.SetTargetClub(otherClub.Id);
        Assert.Null(state.SimulatedPlayer);
        Assert.Empty(state.PinnedStarters);

        // 2. MediaAssetResolver parses closing multi-line record + inline record + trailing unclosed <record on same line
        string tmpRoot = Path.Combine(Path.GetTempPath(), $"shinryo-gfx-rem-{Guid.NewGuid():N}");
        bool prevAuto = MediaAssetResolver.AutoDetectSystemRoots;
        string? prevCustom = MediaAssetResolver.CustomDirectory;
        try
        {
            string normalDir = Path.Combine(tmpRoot, "logos", "normal");
            Directory.CreateDirectory(normalDir);
            byte[] png1x1 = Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            File.WriteAllBytes(Path.Combine(normalDir, "multi_one.png"), png1x1);
            File.WriteAllBytes(Path.Combine(normalDir, "inline_two.png"), png1x1);
            File.WriteAllBytes(Path.Combine(normalDir, "tail_three.png"), png1x1);

            File.WriteAllText(Path.Combine(normalDir, "config.xml"), """
                <record>
                  <list id="maps">
                    <record
                      from="multi_one"
                      to="graphics/pictures/club/81001/logo"/> <record from="inline_two" to="graphics/pictures/club/81002/logo"/> <record
                      from="tail_three"
                      to="graphics/pictures/club/81003/logo"/>
                  </list>
                </record>
                """);

            MediaAssetResolver.AutoDetectSystemRoots = false;
            MediaAssetResolver.SetCustomDirectory(tmpRoot);
            MediaAssetResolver.EnsureIndexedSynchronously();

            using var b1 = MediaAssetResolver.TryLoadClubLogo(81001);
            using var b2 = MediaAssetResolver.TryLoadClubLogo(81002);
            using var b3 = MediaAssetResolver.TryLoadClubLogo(81003);
            Assert.NotNull(b1);
            Assert.NotNull(b2);
            Assert.NotNull(b3);
        }
        finally
        {
            MediaAssetResolver.SetCustomDirectory(prevCustom);
            MediaAssetResolver.AutoDetectSystemRoots = prevAuto;
            MediaAssetResolver.ClearCache();
            if (Directory.Exists(tmpRoot)) Directory.Delete(tmpRoot, recursive: true);
        }
    }

    [Fact]
    public void FmTouchEditionSwitchPersistsAndRendersUsbHubCleanly()
    {
        // 1. UserPreferences JSON persistence round-trip for FM Touch mode & USB settings (isolated temp file)
        string tempPrefsPath = Path.Combine(Path.GetTempPath(), $"shinryo-touch-prefs-{Guid.NewGuid():N}.json");
        try
        {
            var origPrefs = UserPreferences.Load(tempPrefsPath);
            origPrefs.Edition = FmEditionMode.Touch;
            origPrefs.LastUsbHost = "127.0.0.1";
            origPrefs.LastUsbPort = 23456;
            origPrefs.LastUsbDeviceSerial = "TEST-USB-SERIAL-01";
            origPrefs.Save(tempPrefsPath);

            var reloaded = UserPreferences.Load(tempPrefsPath);
            Assert.Equal(FmEditionMode.Touch, reloaded.Edition);
            Assert.Equal("127.0.0.1", reloaded.LastUsbHost);
            Assert.Equal(23456, reloaded.LastUsbPort);
            Assert.Equal("TEST-USB-SERIAL-01", reloaded.LastUsbDeviceSerial);

            // 2. OnboardingDialog ScreenGuides includes Screen 11 (FM Touch USB)
            Assert.True(OnboardingDialog.ScreenGuides.Count >= 11);
            Assert.Contains(OnboardingDialog.ScreenGuides, g => g.ShortEn.Contains("FM Touch", StringComparison.OrdinalIgnoreCase));

            // 3. Headless Avalonia shell switch Desktop <-> FM Touch & LiveTools USB Hub rendering
            HeadlessDispatcher.Run(() =>
            {
                var state = new WorkspaceState(WorkspaceState.CreateEmptyLiveReadyWorld());
                state.Preferences.PersistToDisk = false;
                state.SetEditionMode(FmEditionMode.Desktop, savePreference: false);
                var shell = new MainShellWindow(state, suppressAutoOnboarding: true, autoConnectLive: false);
                shell.Width = 1400;
                shell.Height = 860;
                shell.Show();
                ForceLayout(shell);

                var bottomSwitch = shell.GetVisualDescendants().OfType<Button>().First(b => b.Name == "EditionSwitchBtn");
                var topSwitch = shell.GetVisualDescendants().OfType<Button>().First(b => b.Name == "TopEditionSwitchBtn");
                Assert.Equal(FmEditionMode.Desktop, state.EditionMode);
                Assert.Contains("DESKTOP", topSwitch.Content?.ToString() ?? "", StringComparison.OrdinalIgnoreCase);

                // Toggle to FM Touch mode via bottom status bar switch (like Dark/Light mode)
                bottomSwitch.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(FmEditionMode.Touch, state.EditionMode);
                Assert.Contains("FM TOUCH", topSwitch.Content?.ToString() ?? "", StringComparison.OrdinalIgnoreCase);

                // Open Live Tools (section 5) and verify FM-Touch USB Live Hub v2 smart CTA, tabbed guide, and collapsible Advanced panel
                shell.SelectSection(5);
                ForceLayout(shell);
                var liveTools = shell.GetVisualDescendants().OfType<LiveToolsView>().First();
                var btns = liveTools.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Contains(btns, b => b.Name == "UsbSmartConnectBtn" && b.IsVisible);
                Assert.Contains(btns, b => b.Name == "UsbScanBtn" && b.IsVisible);
                Assert.Contains(btns, b => b.Name == "UsbGuideAndroidTabBtn" && b.IsVisible);
                Assert.Contains(btns, b => b.Name == "UsbGuideIosTabBtn" && b.IsVisible);
                var advToggle = btns.First(b => b.Name == "UsbAdvancedToggleBtn" && b.IsVisible);

                // Expanding Advanced reveals explicit low-level USB buttons for power users
                advToggle.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                var btnsAfterAdv = liveTools.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Contains(btnsAfterAdv, b => b.Name == "UsbConnectAndroidRootBtn" && b.IsVisible);
                Assert.Contains(btnsAfterAdv, b => b.Name == "UsbConnectAndroidFwdBtn" && b.IsVisible);
                Assert.Contains(btnsAfterAdv, b => b.Name == "UsbConnectIosBtn" && b.IsVisible);
                Assert.Contains(btnsAfterAdv, b => b.Name == "UsbConnectTcpBtn" && b.IsVisible);

                // Verify Smart CTA adapts cleanly when an Android Root + PID device is applied
                var readyAndroid = new UsbMobileDevice("SER-1", "Pixel 9 Pro", UsbDevicePlatform.Android, "Android 15", "device", true, true, "com.sega.score.touch", 9001, "USB Root + FM Touch Ready");
                liveTools.ApplyDiscoveredUsbDevices([readyAndroid], new UsbEnvironmentDiagnostics(true, "adb", false, false, 12345, [readyAndroid]));
                ForceLayout(shell);
                var smartBtn = liveTools.GetVisualDescendants().OfType<Button>().First(b => b.Name == "UsbSmartConnectBtn");
                Assert.Contains("Pixel 9 Pro", smartBtn.Content?.ToString() ?? "");

                // Verify constructing LiveToolsView while CachedUsbDevices is populated does NOT fire UsbDevicesChanged mid-rebuild
                int spuriousUsbEvents = 0;
                Action countUsbEvent = () => spuriousUsbEvents++;
                state.UsbDevicesChanged += countUsbEvent;
                try
                {
                    var rebuiltLiveTools = new LiveToolsView(state, () => { });
                    rebuiltLiveTools.Detach();
                    Assert.Equal(0, spuriousUsbEvents);
                }
                finally
                {
                    state.UsbDevicesChanged -= countUsbEvent;
                }

                // Verify external Waiting-View poll updating State.CachedUsbDevices immediately syncs into LiveToolsView
                var iosReady = new UsbMobileDevice("IOS-UDID-9", "iPad Pro M4", UsbDevicePlatform.Ios, "iOS/iPadOS", "usb", true, true, null, null, "iOS USB", UsbmuxDeviceId: 9);
                state.LastUsbDiagnostics = new UsbEnvironmentDiagnostics(false, null, true, true, 12345, [iosReady]);
                state.CachedUsbDevices = [iosReady];
                state.NotifyUsbDevicesChanged();
                ForceLayout(shell);
                var smartBtnAfterExternalPoll = liveTools.GetVisualDescendants().OfType<Button>().First(b => b.Name == "UsbSmartConnectBtn");
                Assert.Contains("iPad Pro M4", smartBtnAfterExternalPoll.Content?.ToString() ?? "");

                // Toggle back to Desktop via top badge pill and verify Desktop card returns
                topSwitch.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(FmEditionMode.Desktop, state.EditionMode);

                // Verify disconnected Touch USB session resets cleanly when switching Touch -> Desktop
                using var synthChan = new SyntheticMemoryChannel(0x1_0400_0000UL, 0x2000, 0x1234u, "game_plugin");
                using var pagedChan = new PagedMemoryChannel(synthChan);
                var dummyCatalog = Fm27BuildCatalog.LoadDefault();
                var dummyBuild = dummyCatalog.LatestSteamOrDefault() ?? new Fm27BuildProfile("TouchTest", "USB", "game_plugin", 0x1234u, 0x2000u, 0, 0, 0, 0, 0, [], 0, 0, 0, 0, 0, 0, 0, 0, 0);
                var dummySession = new Fm27LiveSession(pagedChan, dummyCatalog, dummyBuild);
                var touchWorld = SandboxWorldGenerator.Create();
                touchWorld.IsLiveProcess = true;
                Assert.True(state.ApplyUsbLiveWorld(dummySession, touchWorld, null, "iOS USB Test"));
                Assert.Equal(FmEditionMode.Touch, state.EditionMode);
                Assert.True(state.IsTouchSessionWorld);
                Assert.Equal("iOS USB Test", state.ActiveUsbTransport);

                // Simulate cable disconnect -> LiveSession becomes null, IsDisconnectedLiveWorld = true
                state.DetachDeadLiveSession();
                Assert.True(state.IsDisconnectedLiveWorld);
                Assert.True(state.IsSessionMismatchedFor(FmEditionMode.Desktop));

                // Switching back to Desktop MUST clear the disconnected Touch world
                state.SetEditionMode(FmEditionMode.Desktop, savePreference: false);
                Assert.False(state.IsDisconnectedLiveWorld);
                Assert.False(state.IsTouchSessionWorld);
                Assert.Empty(state.World.Players);

                shell.Close();
                HeadlessDispatcher.Pump();
            });
        }
        finally
        {
            if (File.Exists(tempPrefsPath))
                File.Delete(tempPrefsPath);
        }
    }

    [Fact]
    public void ReturningUserStartHubKeepsModePickerOpenAndAllowsLanguageSwitchingAnytime()
    {
        var prevLang = Loc.IsVi ? UiLanguage.Vietnamese : UiLanguage.English;
        var prevTheme = OriginTheme.IsDark ? UiThemeMode.Dark : UiThemeMode.Light;

        // Read-only desktop process check must never throw
        _ = Fm27LiveSession.IsDesktopGameProcessRunning();

        HeadlessDispatcher.Run(() =>
        {
            try
            {
                Loc.SetLanguage(UiLanguage.Vietnamese);
                OriginTheme.SetMode(UiThemeMode.Dark);

                // Part 1: Returning user (LanguageChosen = true, OnboardingCompleted = true) with autoConnectLive: true
                var state = new WorkspaceState(WorkspaceState.CreateEmptyLiveReadyWorld());
                state.Preferences.Language = UiLanguage.Vietnamese;
                state.Preferences.LanguageChosen = true;
                state.Preferences.OnboardingCompleted = true;
                state.Preferences.PersistToDisk = false;
                state.SetEditionMode(FmEditionMode.Desktop, savePreference: false);

                var shell = new MainShellWindow(state, suppressAutoOnboarding: false, autoConnectLive: true)
                {
                    Width = 1480,
                    Height = 920,
                };
                shell.Show();
                ForceLayout(shell);

                // Start Hub must stay calmly open for mode/language choice — never auto-attached/dismissed
                Assert.Empty(state.World.Players);
                Assert.False(state.IsConnectingLive);
                Assert.Null(shell.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagViBtn"));
                Assert.Null(shell.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagEnBtn"));

                static Button FindBtn(Window w, string name) =>
                    w.GetVisualDescendants().OfType<Button>().First(b => b.Name == name && b.IsVisible);

                var startLangVi = FindBtn(shell, "StartLangViBtn");
                var startLangEn = FindBtn(shell, "StartLangEnBtn");
                var footerLang = FindBtn(shell, "FooterLangBtn");
                var desktopCard = FindBtn(shell, "StartModeDesktopBtn");
                var touchCard = FindBtn(shell, "StartModeTouchBtn");
                var connectBtn = FindBtn(shell, "StartConnectBtn");
                Assert.True(startLangVi.IsEnabled);
                Assert.True(startLangEn.IsEnabled);
                Assert.True(footerLang.IsEnabled);
                Assert.True(desktopCard.IsEnabled);
                Assert.True(touchCard.IsEnabled);
                Assert.True(connectBtn.IsEnabled);

                // Switch to English inline on Start Hub
                startLangEn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(UiLanguage.English, state.Preferences.Language);
                Assert.False(Loc.IsVi);

                // Switch back to Vietnamese inline on Start Hub
                FindBtn(shell, "StartLangViBtn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(UiLanguage.Vietnamese, state.Preferences.Language);
                Assert.True(Loc.IsVi);

                // Mode cards stay interactive and never vanish when toggling Desktop <-> Touch
                FindBtn(shell, "StartModeTouchBtn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(FmEditionMode.Touch, state.EditionMode);
                Assert.Empty(state.World.Players);

                FindBtn(shell, "StartModeDesktopBtn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(FmEditionMode.Desktop, state.EditionMode);
                Assert.Empty(state.World.Players);

                // Footer flag pill toggles VI <-> EN live
                FindBtn(shell, "FooterLangBtn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Equal(UiLanguage.English, state.Preferences.Language);
                Assert.False(Loc.IsVi);

                // Returning user can re-open the full 2-Flag modal picker anytime
                shell.ReopenLanguagePicker();
                ForceLayout(shell);
                var modalEn = FindBtn(shell, "LangFlagEnBtn");
                modalEn.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(shell);
                Assert.Null(shell.GetVisualDescendants().OfType<Button>().FirstOrDefault(b => b.Name == "LangFlagEnBtn"));
                Assert.Equal(UiLanguage.English, state.Preferences.Language);

                shell.Close();
                HeadlessDispatcher.Pump();

                // Part 2: First-time user (LanguageChosen = false, OnboardingCompleted = false) stays on Step 1 mode cards with inline VI/EN switcher
                var firstState = new WorkspaceState(WorkspaceState.CreateEmptyLiveReadyWorld());
                firstState.Preferences.Language = UiLanguage.English;
                firstState.Preferences.LanguageChosen = false;
                firstState.Preferences.OnboardingCompleted = false;
                firstState.Preferences.PersistToDisk = false;
                firstState.SetEditionMode(FmEditionMode.Desktop, savePreference: false);

                var firstShell = new MainShellWindow(firstState, suppressAutoOnboarding: false, autoConnectLive: true)
                {
                    Width = 1480,
                    Height = 920,
                };
                firstShell.Show();
                ForceLayout(firstShell);

                FindBtn(firstShell, "LangFlagViBtn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(firstShell);

                Assert.True(Loc.IsVi);
                Assert.Empty(firstState.World.Players);
                Assert.False(firstState.IsConnectingLive);
                Assert.Contains(firstShell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("HƯỚNG DẪN LẦN ĐẦU"));
                var onbDesktop = FindBtn(firstShell, "OnboardingModeDesktopBtn");
                var onbTouch = FindBtn(firstShell, "OnboardingModeTouchBtn");
                Assert.True(onbDesktop.IsEnabled);
                Assert.True(onbTouch.IsEnabled);
                onbTouch.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(firstShell);
                Assert.Equal(FmEditionMode.Touch, firstState.EditionMode);
                Assert.Empty(firstState.World.Players);

                // Switch Onboarding header language VI -> EN cleanly in place
                FindBtn(firstShell, "OnboardingLangEnBtn").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                ForceLayout(firstShell);
                Assert.False(Loc.IsVi);
                Assert.Contains(firstShell.GetVisualDescendants().OfType<TextBlock>(), t => (t.Text ?? "").Contains("FIRST-TIME SETUP"));

                firstShell.Close();
                HeadlessDispatcher.Pump();
            }
            finally
            {
                Loc.SetLanguage(prevLang);
                OriginTheme.SetMode(prevTheme);
            }
        });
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
