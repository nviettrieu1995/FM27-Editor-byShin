using System.IO.Compression;
using System.Text;
using ShinryoOrigin.Analytics.DataHub;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Scouting;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;

namespace ShinryoOrigin.Tests;

public class AnalyticsTests
{
    [Fact]
    public void RoleCatalogContains98UniqueNonDuplicateRoles()
    {
        Assert.Equal(98, RoleCatalog.All.Count);
        Assert.Equal(98, RoleCatalog.All.Select(r => r.UniqueKey).Distinct(StringComparer.Ordinal).Count());

        var signatures = RoleCatalog.All
            .Select(r => string.Join(",", r.Primary) + "|" + string.Join(",", r.Secondary))
            .ToArray();
        Assert.Equal(98, signatures.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TraitFitEngineDistinguishesSynergyAndConflict()
    {
        var striker = new PlayerEntity
        {
            Id = 1, FirstName = "Test", LastName = "Poacher",
            Traits = TraitFlag.GetsIntoOppositionArea | TraitFlag.StaysBackAtAllTimes | TraitFlag.PlacesShots,
        };
        var af = RoleCatalog.Find("AF_A")!;
        var report = TraitFitEngine.EvaluateForSlot(striker, PositionSlot.Striker, af, TacticalPresetKind.Gegenpress);

        Assert.Equal(2, report.SynergisticCount);
        Assert.Equal(1, report.ConflictCount);
        Assert.Contains(report.Evaluations, e => e.Trait == TraitFlag.StaysBackAtAllTimes && e.Fit == TraitFitLevel.Conflict);

        // Role-level ST differentiation: ComesDeepToGetBall fits DLF(S)/F9(S) but conflicts with AF(A)
        var dlf = RoleCatalog.Find("DLF_S")!;
        var tf = RoleCatalog.Find("TF_S")!;
        var allAf = TraitFitEngine.EvaluateAllTraits(striker, PositionSlot.Striker, af, TacticalPresetKind.Gegenpress);
        var allDlf = TraitFitEngine.EvaluateAllTraits(striker, PositionSlot.Striker, dlf, TacticalPresetKind.Balanced);
        var allTf = TraitFitEngine.EvaluateAllTraits(striker, PositionSlot.Striker, tf, TacticalPresetKind.Balanced);
        Assert.Equal(63, EnumCatalog.AllTraits.Count);
        Assert.Equal(EnumCatalog.AllTraits.Count, allAf.Count);
        Assert.Equal(TraitFitLevel.Conflict, allAf.First(r => r.Trait == TraitFlag.ComesDeepToGetBall).Fit);
        Assert.Equal(TraitFitLevel.Synergistic, allAf.First(r => r.Trait == TraitFlag.LikesToBeatOffsideTrap).Fit);
        Assert.Equal(TraitFitLevel.Synergistic, allDlf.First(r => r.Trait == TraitFlag.ComesDeepToGetBall).Fit);
        Assert.Equal(TraitFitLevel.Conflict, allDlf.First(r => r.Trait == TraitFlag.LikesToBeatOffsideTrap).Fit);
        Assert.Equal(TraitFitLevel.Conflict, allAf.First(r => r.Trait == TraitFlag.LooksForPassRatherThanAttemptingToScore).Fit);
        Assert.Equal(TraitFitLevel.Synergistic, allDlf.First(r => r.Trait == TraitFlag.LooksForPassRatherThanAttemptingToScore).Fit);
        Assert.Equal(TraitFitLevel.Conflict, allTf.First(r => r.Trait == TraitFlag.RunsWithBallOften).Fit);
        Assert.Equal(TraitFlag.PlacesShots, allAf.First(r => r.Trait == TraitFlag.ShootsWithPower).ClashesWithOwned);

        // Goalkeeper check: outfield finishing/running traits conflict while PlaysShortSimplePasses/PlaysBallWithFeet/UsesLongThrow fit SK(S)
        var gk = new PlayerEntity { Id = 2, FirstName = "Keeper", LastName = "Test" };
        var sk = RoleCatalog.Find("SK_S")!;
        var allGk = TraitFitEngine.EvaluateAllTraits(gk, PositionSlot.Goalkeeper, sk, TacticalPresetKind.ControlPossession);
        Assert.Equal(TraitFitLevel.Synergistic, allGk.First(r => r.Trait == TraitFlag.PlaysShortSimplePasses).Fit);
        Assert.Equal(TraitFitLevel.Synergistic, allGk.First(r => r.Trait == TraitFlag.PlaysBallWithFeet).Fit);
        Assert.Equal(TraitFitLevel.Synergistic, allGk.First(r => r.Trait == TraitFlag.UsesLongThrowToStartCounterAttacks).Fit);
        Assert.Equal(TraitFitLevel.Conflict, allGk.First(r => r.Trait == TraitFlag.GetsIntoOppositionArea).Fit);
    }

    [Fact]
    public void FormationsPresetsAndDeepTacticsWorkEndToEnd()
    {
        Assert.Equal(12, FormationCatalog.All.Count);
        Assert.Equal(10, TacticalPresets.OfficialTen.Count);
        Assert.Equal(7, TacticalPresets.AllMentalities.Count);

        var world = SandboxWorldGenerator.Create();
        var milan = world.Clubs.First(c => c.Name == "Milan");
        var squad = world.Players.Where(p => p.ClubId == milan.Id).ToArray();
        var form343 = FormationCatalog.FindOrDefault("3-4-3");

        var summary = TacticsEngine.EvaluateSquad(squad, form343, TacticalPresetKind.Gegenpress, TeamMentality.Positive, optimizeRolePerSlot: true);
        Assert.Equal(11, summary.Picks.Count);
        Assert.True(summary.OverallScore > 65);
        Assert.Equal(11, summary.Picks.Where(p => p.Starter is not null).Select(p => p.Starter!.Id).Distinct().Count());

        var deep = TacticsEngine.AnalyzeDeep(summary);
        Assert.Equal(4, deep.Phases.Count);
        Assert.Equal(14, deep.InPossessionInstructions.Count);
        Assert.Equal(9, deep.OutOfPossessionInstructions.Count);
        Assert.All(deep.InPossessionInstructions.Concat(deep.OutOfPossessionInstructions), instr =>
        {
            Assert.False(string.IsNullOrWhiteSpace(instr.ReplaceWithVi));
            Assert.False(string.IsNullOrWhiteSpace(instr.ReplaceWithEn));
            Assert.False(string.IsNullOrWhiteSpace(instr.ActionTipVi));
            Assert.False(string.IsNullOrWhiteSpace(instr.ActionTipEn));
        });
        Assert.Equal(11, deep.TeamTraitAudits.Count);
        Assert.Equal(10, deep.BestPresetsRanked.Count);
    }

    [Fact]
    public void DataHubComputesThreeRadarsScatterAndFiveStandouts()
    {
        var world = SandboxWorldGenerator.Create();
        var milan = world.Clubs.First(c => c.Name == "Milan");
        var inter = world.Clubs.First(c => c.Name == "Inter");
        var report = LeagueDataHubEngine.AnalyzeLeague(world, milan, inter, FormationCatalog.FindOrDefault("3-4-3"), TacticalPresetKind.Balanced);

        Assert.Equal("Serie A", report.LeagueName);
        Assert.True(report.ClubCount >= 16);
        Assert.Equal(6, report.OverviewRadar.Axes.Count);
        Assert.Equal(6, report.AttackRadar.Axes.Count);
        Assert.Equal(6, report.DefenceRadar.Axes.Count);
        Assert.Equal(5, report.PlayerStandouts.Count);
        Assert.Contains(report.ScatterClubs, s => s.ClubId == milan.Id && s.IsTargetClub);
    }

    [Fact]
    public void QueryParserAndScoutingFiltersMatchAccurately()
    {
        var world = SandboxWorldGenerator.Create();
        var filtered = QueryParser.Filter(world.Players, "st u21 ca>=140", world.GameDate);
        Assert.All(filtered, p =>
        {
            Assert.True(p.GetPos(PositionSlot.Striker) >= 15);
            Assert.True(p.AgeAt(world.GameDate) <= 21);
            Assert.True(p.Ca >= 140);
        });

        var wonderkids = ScoutingAnalytics.FindWonderkids(world.Players, world.GameDate, 21, 155);
        Assert.NotEmpty(wonderkids);
        Assert.All(wonderkids, w => Assert.True(w.Age <= 21 && w.Player.Pa >= 155));

        // Club Upgrade Planner, Bosman Market, and DNA Replacement Finder
        var milan = world.Clubs.First(c => c.Name == "Milan");
        var starterSt = world.Players.First(p => p.ClubId == milan.Id && p.DisplayName == "Christian Pulisic");
        var stRole = RoleCatalog.Find("AF_A")!;
        var upgrades = ScoutingAnalytics.FindSlotUpgrades(world.Players, milan.Id, PositionSlot.Striker, stRole, starterSt, world.GameDate);
        Assert.NotEmpty(upgrades);
        Assert.All(upgrades, u => Assert.NotEqual(milan.Id, u.Candidate.ClubId));

        var freePlayer = new PlayerEntity
        {
            Id = 99999, FirstName = "Free", LastName = "Star", ClubId = 0, ClubName = "Free Agent",
            Ca = 152, Pa = 158, DateOfBirth = new DateOnly(2000, 3, 10),
        };
        freePlayer.Positions[(int)PositionSlot.Striker] = 20;
        var poolWithFree = world.Players.Append(freePlayer).ToArray();
        var bosmans = ScoutingAnalytics.FindBosmanAndFreeAgents(poolWithFree, milan.Id, world.GameDate, maxMonthsLeft: 12, minCa: 130);
        Assert.Contains(bosmans, b => b.Player.Id == freePlayer.Id && b.IsFreeAgent);
        Assert.All(bosmans, b => Assert.True(b.IsFreeAgent || b.MonthsLeft <= 12));

        var clones = ScoutingAnalytics.FindSimilarPlayers(starterSt, world.Players, world.GameDate, excludeSameClub: true);
        Assert.NotEmpty(clones);
        Assert.All(clones, c => Assert.NotEqual(milan.Id, c.Candidate.ClubId));
        Assert.True(clones[0].SimilarityPct >= 75.0);
    }

    [Fact]
    public void PersonalityClassifierAndTacticsDossierExporterWorkEndToEnd()
    {
        var leader = new PlayerEntity
        {
            Id = 10,
            FirstName = "Model",
            LastName = "Leader",
        };
        leader.Attributes[(int)Attr.Determination] = 18;
        leader.Attributes[(int)Attr.Leadership] = 17;
        leader.Personality[(int)PersonalityTrait.Professionalism] = 18;
        leader.Personality[(int)PersonalityTrait.Ambition] = 17;
        leader.Personality[(int)PersonalityTrait.Loyalty] = 16;
        leader.Personality[(int)PersonalityTrait.Pressure] = 17;
        leader.Personality[(int)PersonalityTrait.Sportsmanship] = 17;
        leader.Personality[(int)PersonalityTrait.Temperament] = 16;

        var modelArch = PersonalityClassifier.Classify(leader);
        Assert.Equal("Model Citizen", modelArch.NameEn);
        Assert.StartsWith("#", modelArch.TierColorHex);

        var bornLeader = new PlayerEntity { Id = 12, FirstName = "Born", LastName = "Leader" };
        bornLeader.Attributes[(int)Attr.Determination] = 18;
        bornLeader.Attributes[(int)Attr.Leadership] = 19;
        bornLeader.Personality[(int)PersonalityTrait.Professionalism] = 14;
        bornLeader.Personality[(int)PersonalityTrait.Temperament] = 13;
        Assert.Equal("Born Leader", PersonalityClassifier.Classify(bornLeader).NameEn);

        var captain = new PlayerEntity { Id = 13, FirstName = "Club", LastName = "Captain" };
        captain.Attributes[(int)Attr.Determination] = 14;
        captain.Attributes[(int)Attr.Leadership] = 17;
        captain.Personality[(int)PersonalityTrait.Professionalism] = 12;
        Assert.Equal("Leader", PersonalityClassifier.Classify(captain).NameEn);

        var hotHead = new PlayerEntity
        {
            Id = 11,
            FirstName = "Hot",
            LastName = "Head",
        };
        hotHead.Attributes[(int)Attr.Determination] = 6;
        hotHead.Attributes[(int)Attr.Leadership] = 5;
        hotHead.Personality[(int)PersonalityTrait.Controversy] = 18;
        hotHead.Personality[(int)PersonalityTrait.Temperament] = 4;
        var hotArch = PersonalityClassifier.Classify(hotHead);
        Assert.Equal("Temperamental", hotArch.NameEn);

        var world = SandboxWorldGenerator.Create();
        var milan = world.Clubs.First(c => c.Name == "Milan");
        var squad = world.Players.Where(p => p.ClubId == milan.Id).ToArray();
        var form = FormationCatalog.FindOrDefault("3-4-3");
        var sum = TacticsEngine.EvaluateSquad(squad, form, TacticalPresetKind.Gegenpress, TeamMentality.Positive, true);
        var deep = TacticsEngine.AnalyzeDeep(sum);
        var hub = LeagueDataHubEngine.AnalyzeLeague(world, milan, null, form, TacticalPresetKind.Gegenpress);

        string mdVi = TacticsDossierExporter.ExportMarkdown(milan, sum, deep, hub, vi: true);
        string mdEn = TacticsDossierExporter.ExportMarkdown(milan, sum, deep, hub, vi: false);
        Assert.Contains("Milan", mdVi);
        Assert.Contains("3-4-3", mdVi);
        Assert.Contains("Serie A", mdEn);
        Assert.Contains("|", mdEn);
    }

    [Fact]
    public void ScoutingWorkbenchEngineAndFocusVaultWorkEndToEnd()
    {
        var world = SandboxWorldGenerator.Create();
        var milan = world.Clubs.First(c => c.Name == "Milan");
        var squad = world.Players.Where(p => p.ClubId == milan.Id).ToArray();
        var form = FormationCatalog.FindOrDefault("4-2-3-1");

        // 1. Report generation (Stars, Grade A+..E, Hidden Pros & Cons)
        var fragile = new PlayerEntity
        {
            Id = 70001, FirstName = "Fragile", LastName = "Star", ClubId = 999, ClubName = "Rival FC",
            Ca = 162, Pa = 180, DateOfBirth = new DateOnly(2005, 5, 1),
            Traits = TraitFlag.LikesToBeatOffsideTrap | TraitFlag.TriesFirstTimeShots,
        };
        fragile.Positions[(int)PositionSlot.Striker] = 20;
        fragile.Attributes[(int)Attr.Finishing] = 17;
        fragile.Attributes[(int)Attr.Pace] = 17;
        fragile.Attributes[(int)Attr.OffTheBall] = 16;
        fragile.Attributes[(int)Attr.Consistency] = 16;
        fragile.Attributes[(int)Attr.ImportantMatches] = 16;
        fragile.Attributes[(int)Attr.InjuryProneness] = 16;
        fragile.Personality[(int)PersonalityTrait.Professionalism] = 16;

        var rep = ScoutingWorkbenchEngine.GenerateScoutReport(fragile, milan, squad, form, world.GameDate);
        Assert.Contains(rep.Grade, new[] { "A+", "A", "B", "C", "D", "E" });
        Assert.InRange(rep.CurrentStars, 1.0, 5.0);
        Assert.InRange(rep.PotentialStars, rep.CurrentStars, 5.0);
        Assert.Contains(rep.Pros, b => b.TextEn.Contains("Consistent", StringComparison.OrdinalIgnoreCase) || b.TextVi.Contains("ổn định", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(rep.Cons, b => b.TextEn.Contains("Injury", StringComparison.OrdinalIgnoreCase) || b.TextVi.Contains("chấn thương", StringComparison.OrdinalIgnoreCase));

        // 2. Multi-condition search (AttrRules + Hidden attrs + Traits + Contract)
        var pool = world.Players.Append(fragile).ToArray();
        var spec = new ScoutFilterSpec
        {
            Position = PositionSlot.Striker,
            MinConsistency = 15,
            MaxInjuryProneness = 12,
            AttrRules = [new(Attr.Finishing, 15), new(Attr.Pace, 15)],
            RequiredTraits = TraitFlag.LikesToBeatOffsideTrap,
        };
        var strictHits = ScoutingWorkbenchEngine.Search(pool, spec, milan, squad, form, world.GameDate);
        Assert.DoesNotContain(strictHits, r => r.Player.Id == fragile.Id); // fails InjuryProneness <= 12

        spec.MaxInjuryProneness = 18;
        var hitsWithFragile = ScoutingWorkbenchEngine.Search(pool, spec, milan, squad, form, world.GameDate);
        Assert.Contains(hitsWithFragile, r => r.Player.Id == fragile.Id);

        // 3. Squad Planner 11 slots
        var planner = ScoutingWorkbenchEngine.BuildSquadPlanner(squad, form, world.GameDate);
        Assert.Equal(11, planner.Count);
        Assert.All(planner, sl => Assert.False(string.IsNullOrWhiteSpace(sl.HealthStatus)));

        // 4. 1v1 Comparison (6-axis dual radar, role & hidden metrics, 63-trait diff)
        var pulisic = world.Players.First(p => p.ClubId == milan.Id && p.DisplayName == "Christian Pulisic");
        var stRole = RoleCatalog.Find("AF_A")!;
        var cmp = ScoutingWorkbenchEngine.CompareTwoPlayers(pulisic, fragile, PositionSlot.Striker, stRole, world.GameDate);
        Assert.Equal(6, cmp.RadarValuesA.Count);
        Assert.Equal(6, cmp.RadarValuesB.Count);
        Assert.Contains(cmp.HiddenAttributes, m => m.LowerIsBetter);
        Assert.NotEmpty(cmp.RoleAttributes);

        // 5. Scatter & ScoutFocusVault JSON round-trip
        var scatter = ScoutingWorkbenchEngine.BuildScatterPoints(hitsWithFragile, ScoutScatterPreset.AgeVsPa, world.GameDate);
        Assert.NotEmpty(scatter.Points);

        string tmpPath = Path.Combine(Path.GetTempPath(), $"origin-focus-{Guid.NewGuid():N}.json");
        try
        {
            var vault = new ShinryoOrigin.Core.Storage.ScoutFocusVault(tmpPath);
            string id = vault.Save("Fast Strikers", spec.ToJson());
            var loaded = vault.LoadAll();
            Assert.Single(loaded);
            var parsed = ScoutFilterSpec.FromJson(loaded[0].SpecJson);
            Assert.Equal(PositionSlot.Striker, parsed.Position);
            Assert.Equal(15, parsed.MinConsistency);
            Assert.Equal(2, parsed.AttrRules.Count);
            Assert.Equal(TraitFlag.LikesToBeatOffsideTrap, parsed.RequiredTraits);
            Assert.True(vault.Delete(id));
            Assert.Empty(vault.LoadAll());
        }
        finally
        {
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    [Fact]
    public void TraitFitEngineAppliesAttributeGatesFootFamiliarityAllPresetsMentalityAndFitScoreSorting()
    {
        // 1. Real populated DR/FB(S) with strong Crossing/Passing/Vision/FirstTouch/Composure but weak LongThrows/LongShots
        var fb = new PlayerEntity
        {
            Id = 501,
            FirstName = "Zach",
            LastName = "Test",
        };
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) fb.SetAttr(a, 13);
        fb.SetAttr(Attr.Crossing, 17);
        fb.SetAttr(Attr.Passing, 16);
        fb.SetAttr(Attr.Vision, 15);
        fb.SetAttr(Attr.FirstTouch, 16);
        fb.SetAttr(Attr.Composure, 15);
        fb.SetAttr(Attr.Decisions, 16);
        fb.SetAttr(Attr.Dribbling, 15);
        fb.SetAttr(Attr.Pace, 16);
        fb.SetAttr(Attr.LongThrows, 6);
        fb.SetAttr(Attr.LongShots, 6);
        fb.SetAttr(Attr.LeftFoot, 10);
        fb.SetAttr(Attr.RightFoot, 19);

        var fbs = RoleCatalog.Find("FB_S")!;
        var recs = TraitFitEngine.EvaluateAllTraits(
            fb, PositionSlot.DefenderRight, fbs, TacticalPresetKind.Gegenpress, TeamMentality.Positive);

        var longThrow = recs.First(r => r.Trait == TraitFlag.PossessesLongFlatThrow);
        Assert.Equal(TraitFitLevel.Neutral, longThrow.Fit);
        Assert.True(longThrow.DemotedByAttributes);

        var crossEarly = recs.First(r => r.Trait == TraitFlag.CrossesEarly);
        Assert.Equal(TraitFitLevel.Synergistic, crossEarly.Fit);
        Assert.InRange(crossEarly.FitScore, 80, 99);

        var oneTwos = recs.First(r => r.Trait == TraitFlag.PlaysOneTwos);
        Assert.Equal(TraitFitLevel.Synergistic, oneTwos.Fit);

        var synScores = recs.Where(r => r.Fit == TraitFitLevel.Synergistic).Select(r => r.FitScore).ToArray();
        Assert.NotEmpty(synScores);
        for (int i = 1; i < synScores.Length; i++)
            Assert.True(synScores[i - 1] >= synScores[i], $"Synergistic recommendations must be sorted descending by FitScore ({synScores[i - 1]} < {synScores[i]}).");

        // 2. Foot-familiarity checks on AML Inverted Forward
        var ifA = RoleCatalog.Find("IF_A")!;
        var rightFootedAml = new PlayerEntity { Id = 502, FirstName = "Right", LastName = "Inverter" };
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) rightFootedAml.SetAttr(a, 15);
        rightFootedAml.SetAttr(Attr.LeftFoot, 8);
        rightFootedAml.SetAttr(Attr.RightFoot, 20);
        var rfCutIn = TraitFitEngine.EvaluateAllTraits(rightFootedAml, PositionSlot.AttackingMidLeft, ifA, TacticalPresetKind.Gegenpress, TeamMentality.Attacking)
            .First(r => r.Trait == TraitFlag.CutsInsideFromLeftWing);
        Assert.Equal(TraitFitLevel.Synergistic, rfCutIn.Fit);
        Assert.True(rfCutIn.FitScore >= 82);

        var leftFootedAml = new PlayerEntity { Id = 503, FirstName = "Left", LastName = "Winger", Traits = TraitFlag.AvoidsUsingWeakerFoot };
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) leftFootedAml.SetAttr(a, 15);
        leftFootedAml.SetAttr(Attr.LeftFoot, 20);
        leftFootedAml.SetAttr(Attr.RightFoot, 8);
        var lfCutIn = TraitFitEngine.EvaluateAllTraits(leftFootedAml, PositionSlot.AttackingMidLeft, ifA, TacticalPresetKind.Gegenpress, TeamMentality.Attacking)
            .First(r => r.Trait == TraitFlag.CutsInsideFromLeftWing);
        Assert.Equal(TraitFitLevel.Neutral, lfCutIn.Fit);
        Assert.True(lfCutIn.DemotedByAttributes);

        var twoFooted = new PlayerEntity { Id = 504, FirstName = "Dual", LastName = "Foot" };
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) twoFooted.SetAttr(a, 15);
        twoFooted.SetAttr(Attr.LeftFoot, 20);
        twoFooted.SetAttr(Attr.RightFoot, 20);
        var avoidWeak = TraitFitEngine.EvaluateAllTraits(twoFooted, PositionSlot.AttackingMidLeft, ifA, TacticalPresetKind.Balanced)
            .First(r => r.Trait == TraitFlag.AvoidsUsingWeakerFoot);
        Assert.Equal(TraitFitLevel.Conflict, avoidWeak.Fit);

        // 3. Preset & Mentality differentiation (TikiTaka vs WingPlay, ParkTheBus/VeryDefensive vs Gegenpress/Attacking)
        var tiki = TraitFitEngine.EvaluateAllTraits(fb, PositionSlot.DefenderRight, fbs, TacticalPresetKind.TikiTaka, TeamMentality.Positive);
        Assert.Equal(TraitFitLevel.Neutral, tiki.First(r => r.Trait == TraitFlag.CrossesEarly).Fit);
        Assert.Equal(TraitFitLevel.Synergistic, tiki.First(r => r.Trait == TraitFlag.PlaysShortSimplePasses).Fit);

        var wbS = RoleCatalog.Find("WB_S")!;
        var parkRecs = TraitFitEngine.EvaluateAllTraits(fb, PositionSlot.WingBackRight, wbS, TacticalPresetKind.ParkTheBus, TeamMentality.VeryDefensive);
        Assert.Equal(TraitFitLevel.Conflict, parkRecs.First(r => r.Trait == TraitFlag.GetsForwardWheneverPossible).Fit);
        var gegRecs = TraitFitEngine.EvaluateAllTraits(fb, PositionSlot.WingBackRight, wbS, TacticalPresetKind.Gegenpress, TeamMentality.Attacking);
        Assert.Equal(TraitFitLevel.Synergistic, gegRecs.First(r => r.Trait == TraitFlag.GetsForwardWheneverPossible).Fit);

        // 4. Cardon QA fixes: pre-existing Conflict does not set DemotedByAttributes; Outfield skips GK Throwing penalty; partial foot (0,18) ignored; Vietnamese "Khéo léo" typo fixed
        var cbWeakLongShots = new PlayerEntity { Id = 505, FirstName = "Defender", LastName = "Zero" };
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) cbWeakLongShots.SetAttr(a, 14);
        cbWeakLongShots.SetAttr(Attr.LongShots, 5);
        cbWeakLongShots.SetAttr(Attr.Agility, 8);
        cbWeakLongShots.SetAttr(Attr.Throwing, 2);
        cbWeakLongShots.SetAttr(Attr.LeftFoot, 0);
        cbWeakLongShots.SetAttr(Attr.RightFoot, 18);
        var cdD = RoleCatalog.Find("CD_D")!;
        var cbRecs = TraitFitEngine.EvaluateAllTraits(cbWeakLongShots, PositionSlot.DefenderCentral, cdD, TacticalPresetKind.Balanced);
        Assert.False(cbRecs.First(r => r.Trait == TraitFlag.ShootsFromDistance).DemotedByAttributes);
        var gkThrowOnCb = cbRecs.First(r => r.Trait == TraitFlag.UsesLongThrowToStartCounterAttacks);
        Assert.Equal(TraitFitLevel.Conflict, gkThrowOnCb.Fit);
        Assert.Null(gkThrowOnCb.AttrNoteEn);
        var stWeakAgility = new PlayerEntity { Id = 506, FirstName = "Stiff", LastName = "Striker" };
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs) stWeakAgility.SetAttr(a, 14);
        stWeakAgility.SetAttr(Attr.Agility, 8);
        var afA = RoleCatalog.Find("AF_A")!;
        var stRecs = TraitFitEngine.EvaluateAllTraits(stWeakAgility, PositionSlot.Striker, afA, TacticalPresetKind.Balanced);
        Assert.Contains("Khéo léo", stRecs.First(r => r.Trait == TraitFlag.AttemptsOverheadKicks).AttrNoteVi ?? "");
        Assert.Null(cbRecs.First(r => r.Trait == TraitFlag.AvoidsUsingWeakerFoot).AttrNoteEn); // partial foot 0/18 ignored
    }

    [Fact]
    public void FormationCatalog_ProbeFmf_DecompressesZlibAndHandlesAliasesHonestly()
    {
        // 1. Zlib-compressed binary payload with generic filename containing UTF-16LE "3-4-2-1" + ASCII "Gegenpress" & "Attacking"
        using var compressedBody = new MemoryStream();
        using (var zlib = new ZLibStream(compressedBody, CompressionLevel.Optimal, leaveOpen: true))
        {
            byte[] headerMarker = Encoding.ASCII.GetBytes("TACTIC_HDR\0");
            byte[] utf16Form = Encoding.Unicode.GetBytes("Formation: 3-4-2-1 Wide");
            byte[] tailAscii = Encoding.ASCII.GetBytes("\0Style=Gegenpress\0Mentality=Attacking\0");
            zlib.Write(headerMarker);
            zlib.Write(utf16Form);
            zlib.Write(tailAscii);
        }

        byte[] fmfBytes = [0x01, 0x02, 0x66, 0x6D, 0x66, 0x00, .. compressedBody.ToArray()];
        var detected = FormationCatalog.ProbeFmf("CustomV3.fmf", fmfBytes);
        Assert.True(detected.WasZlibDecompressed);
        Assert.True(detected.HasDetectedHint);
        Assert.Equal("3-4-3", detected.FormationName);
        Assert.Equal("3-4-2-1", detected.MappedFromAlias);
        Assert.Equal(TacticalPresetKind.Gegenpress, detected.Preset);
        Assert.Equal(TeamMentality.Attacking, detected.Mentality);

        // 2. Opaque binary .fmf with generic filename and no readable tokens must report HasDetectedHint == false
        byte[] opaque = [0xDE, 0xAD, 0xBE, 0xEF, 0x00, 0x01, 0x02, 0x03, 0x11, 0x22, 0x33, 0x44];
        var undetected = FormationCatalog.ProbeFmf("MySecretTac.fmf", opaque);
        Assert.False(undetected.HasDetectedHint);
        Assert.Null(undetected.FormationName);
        Assert.Null(undetected.Preset);
        Assert.Null(undetected.Mentality);
    }

    [Fact]
    public void FormationCatalog_MapLiveLineupToFormationSlots_PreservesExactStartersAndSides()
    {
        var world = SandboxWorldGenerator.Create();
        var template = world.Players[0];
        var formation = FormationCatalog.FindOrDefault("4-2-3-1");

        // Exact slot masks & Left (0x0010) / Right (0x0020) side modifiers observed in live FM27 4-2-3-1
        var specs = new (int RawSlot, ushort Mask, ushort Side, int Id, string Name, PositionSlot Pos)[]
        {
            (0,  0x0001, 0x0000, 9100, "Mike Penders",       PositionSlot.Goalkeeper),
            (1,  0x0004, 0x0000, 9101, "Zachary Athekame",   PositionSlot.DefenderRight),
            (2,  0x0010, 0x0020, 9102, "Valeri Vladimirov",  PositionSlot.DefenderCentral), // Right CB
            (3,  0x0010, 0x0010, 9103, "Koni De Winter",     PositionSlot.DefenderCentral), // Left CB
            (4,  0x0008, 0x0000, 9104, "Davide Bartesaghi",  PositionSlot.DefenderLeft),
            (5,  0x0080, 0x0010, 9105, "Kevin Zeroli",       PositionSlot.DefensiveMidfielder), // Left DM
            (6,  0x2000, 0x0000, 9106, "Cole Palmer",        PositionSlot.AttackingMidCentral), // AMC
            (7,  0x0080, 0x0020, 9107, "Jacopo Sardo",       PositionSlot.DefensiveMidfielder), // Right DM
            (8,  0x0800, 0x0000, 9108, "Christian Pulisic",  PositionSlot.AttackingMidRight),
            (9,  0x1000, 0x0000, 9109, "Yeremy Pino",        PositionSlot.AttackingMidLeft),
            (10, 0x4000, 0x0000, 9110, "Zépiqueno Redmond",  PositionSlot.Striker),
        };

        var playerById = new Dictionary<int, PlayerEntity>();
        var picks = new List<LiveTacticSlotPick>();
        foreach (var sp in specs)
        {
            var p = template.Clone();
            p.Id = sp.Id;
            p.FirstName = sp.Name.Split(' ')[0];
            p.LastName = string.Join(" ", sp.Name.Split(' ').Skip(1));
            p.CommonName = null;
            Array.Fill(p.Positions, (byte)1);
            p.Positions[(int)sp.Pos] = 20;
            playerById[p.Id] = p;
            picks.Add(new LiveTacticSlotPick(sp.RawSlot, sp.Mask, sp.Side, p.Id));
        }

        var mapped = FormationCatalog.MapLiveLineupToFormationSlots(picks, playerById, formation);
        Assert.Equal(11, mapped.Count);
        Assert.Equal(9100, mapped[0].Id);  // GK -> Penders
        Assert.Equal(9104, mapped[1].Id);  // DL -> Bartesaghi
        Assert.Equal(9103, mapped[2].Id);  // DCL -> De Winter (0x1000 left)
        Assert.Equal(9102, mapped[3].Id);  // DCR -> Vladimirov (0x2000 right)
        Assert.Equal(9101, mapped[4].Id);  // DR -> Athekame
        Assert.Equal(9105, mapped[5].Id);  // DML -> Zeroli (0x1000 left)
        Assert.Equal(9107, mapped[6].Id);  // DMR -> Sardo (0x2000 right)
        Assert.Equal(9109, mapped[7].Id);  // AML -> Pino
        Assert.Equal(9106, mapped[8].Id);  // AMC -> Palmer
        Assert.Equal(9108, mapped[9].Id);  // AMR -> Pulisic
        Assert.Equal(9110, mapped[10].Id); // ST -> Redmond
    }
}
