using System.Xml.Linq;
using ShinryoOrigin.Analytics.Regen;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using Xunit;

namespace ShinryoOrigin.Tests;

public sealed class WonderkidAndRegenTests
{
    [Fact]
    public void LegendCatalogContains64AuthenticTemplatesWithHistoricTraitsAndCleanHeirNames()
    {
        Assert.Equal(64, LegendCatalog.All.Count);
        Assert.Equal(64, LegendCatalog.All.Select(l => l.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(LegendCatalog.All, lg =>
        {
            Assert.False(string.IsNullOrWhiteSpace(lg.Key));
            Assert.False(string.IsNullOrWhiteSpace(lg.Name));
            Assert.NotEqual(TraitFlag.None, lg.SignatureTraits);
            Assert.True(lg.PrimeAttributes.Count >= 12);
            Assert.NotEmpty(lg.HeirFirstNames);
            Assert.DoesNotContain(lg.HeirFirstNames, h => h.Contains("Jr.", StringComparison.OrdinalIgnoreCase));
            Assert.False(string.IsNullOrWhiteSpace(lg.LegacySurname));
        });

        var pirlo = LegendCatalog.Find("pirlo")!;
        Assert.True((pirlo.SignatureTraits & TraitFlag.DictatesTempo) == TraitFlag.DictatesTempo);
        Assert.True((pirlo.SignatureTraits & TraitFlag.TriesLongRangePasses) == TraitFlag.TriesLongRangePasses);
        Assert.True((pirlo.SignatureTraits & TraitFlag.CurlsBall) == TraitFlag.CurlsBall);

        var beckenbauer = LegendCatalog.Find("beckenbauer")!;
        Assert.True((beckenbauer.SignatureTraits & TraitFlag.BringsBallOutOfDefence) == TraitFlag.BringsBallOutOfDefence);

        var robben = LegendCatalog.Find("robben")!;
        Assert.True((robben.SignatureTraits & TraitFlag.CutsInsideFromRightWing) == TraitFlag.CutsInsideFromRightWing);

        var ibra = LegendCatalog.Find("ibrahimovic")!;
        Assert.True((ibra.SignatureTraits & TraitFlag.AttemptsOverheadKicks) == TraitFlag.AttemptsOverheadKicks);

        var casillas = LegendCatalog.Find("casillas")!;
        Assert.Equal(PositionSlot.Goalkeeper, casillas.PrimaryPosition);

        Assert.NotNull(LegendCatalog.Find("pele"));
        Assert.NotNull(LegendCatalog.Find("drogba"));
        Assert.NotNull(LegendCatalog.Find("kroos"));

        var maldini = LegendCatalog.Find("maldini")!;
        Assert.True((maldini.SignatureTraits & TraitFlag.DoesNotDiveIntoTackles) == TraitFlag.DoesNotDiveIntoTackles);
        Assert.True((maldini.SignatureTraits & TraitFlag.MarksOpponentTightly) == TraitFlag.MarksOpponentTightly);
        Assert.True((maldini.SignatureTraits & TraitFlag.BringsBallOutOfDefence) == TraitFlag.BringsBallOutOfDefence);

        var r9 = LegendCatalog.Find("r9")!;
        Assert.True((r9.SignatureTraits & TraitFlag.LikesToRoundKeeper) == TraitFlag.LikesToRoundKeeper);

        var messi = LegendCatalog.Find("messi")!;
        Assert.True((messi.SignatureTraits & TraitFlag.CutsInsideFromRightWing) == TraitFlag.CutsInsideFromRightWing);
        Assert.True((messi.SignatureTraits & TraitFlag.PlacesShots) == TraitFlag.PlacesShots);

        var cr7 = LegendCatalog.Find("cristiano")!;
        Assert.True((cr7.SignatureTraits & TraitFlag.CutsInsideFromLeftWing) == TraitFlag.CutsInsideFromLeftWing);
        Assert.True((cr7.SignatureTraits & TraitFlag.ShootsWithPower) == TraitFlag.ShootsWithPower);
    }

    [Theory]
    [InlineData(WonderkidTier.C, 145, 155)]
    [InlineData(WonderkidTier.B, 156, 167)]
    [InlineData(WonderkidTier.A, 168, 178)]
    [InlineData(WonderkidTier.S, 179, 189)]
    [InlineData(WonderkidTier.SS, 190, 200)]
    public void MakeWonderkidByTierAndLegendAppliesAccurateBoundsAndUndo(WonderkidTier tier, short minPa, short maxPa)
    {
        var world = SandboxWorldGenerator.Create();
        var prospect = world.Players.OrderBy(p => p.Pa).First();
        var ledger = new TransactionLedger();

        var res = WonderkidForge.ApplyToPlayer(
            prospect,
            new MakeWonderkidOptions(
                Tier: tier,
                LegendKey: "pirlo",
                KeepOriginalPositions: false,
                ApplyTraits: true,
                OptimizePersonality: true,
                TwoFooted: false,
                ImmediateStarterCa: true),
            liveSession: null,
            ledger: ledger,
            rng: new Random(42));

        Assert.InRange(res.PaAfter, minPa, maxPa);
        Assert.True(res.CaAfter >= WonderkidTierCatalog.Get(tier).StarterCaMin);
        Assert.Equal(20, prospect.GetPos(PositionSlot.DefensiveMidfielder));
        Assert.True((prospect.Traits & TraitFlag.DictatesTempo) == TraitFlag.DictatesTempo);
        Assert.True(prospect.Personality[(int)PersonalityTrait.Professionalism] >= 13);
        Assert.Equal(1, ledger.PendingCount);
        Assert.NotNull(ledger.Undo(null));
        Assert.Equal(0, ledger.PendingCount);
    }

    [Fact]
    public void GoldenGenerationSupportsClubAndDomesticNationScopes()
    {
        var world = SandboxWorldGenerator.Create();
        var milan = world.Clubs.First(c => c.Name.Contains("Milan", StringComparison.OrdinalIgnoreCase));
        var ledger = new TransactionLedger();

        var clubBatch = WonderkidForge.GenerateGoldenGeneration(
            world,
            new GoldenGenOptions(
                Scope: GoldenGenScope.Club,
                TargetClubId: milan.Id,
                Count: 4,
                MaxAge: 23,
                FixedTier: WonderkidTier.A,
                LegendDnaPct: 75,
                Seed: 123),
            liveSession: null,
            ledger: ledger);

        Assert.True(clubBatch.ModifiedCount >= 1);
        Assert.All(clubBatch.Results, r =>
        {
            Assert.Equal(milan.Id, r.Player.ClubId);
            Assert.True(r.PaAfter >= 168);
        });

        var domesticBatch = WonderkidForge.GenerateGoldenGeneration(
            world,
            new GoldenGenOptions(
                Scope: GoldenGenScope.DomesticNation,
                TargetNationName: "Italy",
                Count: 5,
                MaxAge: 22,
                FixedTier: WonderkidTier.S,
                LegendDnaPct: 60,
                Seed: 456),
            liveSession: null,
            ledger: ledger);

        Assert.Equal(5, domesticBatch.ModifiedCount);
        Assert.All(domesticBatch.Results, r =>
        {
            Assert.Equal("Italy", r.Player.NationalityName);
            Assert.True(r.PaAfter >= 179);
        });
    }

    [Fact]
    public void NewgenDatabaseGenerates30PercentLegendDescendantsPersistsAndExportsValidXml()
    {
        var gameDate = new DateOnly(2026, 9, 12);
        var entries = NewgenDatabaseGenerator.GenerateBatch(
            new NewgenBatchOptions(
                Count: 50,
                NationFilter: null,
                LegendDescendantPct: 30,
                GoldenEraDistribution: true,
                Seed: 777),
            gameDate);

        Assert.Equal(50, entries.Count);
        Assert.Equal(50, entries.Select(e => e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        int descendants = entries.Count(e => e.IsLegendDescendant);
        Assert.Equal(15, descendants); // exact 30% of 50

        Assert.All(entries.Where(e => e.IsLegendDescendant), e =>
        {
            Assert.False(string.IsNullOrWhiteSpace(e.ParentLegendKey));
            Assert.False(string.IsNullOrWhiteSpace(e.RelationshipLabelVi));
            Assert.False(string.IsNullOrWhiteSpace(e.BackstoryVi));
            Assert.NotEqual(TraitFlag.None, e.Traits);
        });

        string xml = NewgenDatabaseGenerator.ExportFmEditorXml(entries, gameDate);
        var doc = XDocument.Parse(xml);
        Assert.Equal("record", doc.Root?.Name.LocalName);
        Assert.Equal(50, doc.Descendants("record").Count(x => x.Elements("string").Any(s => s.Attribute("id")?.Value == "first_name")));

        // Vault roundtrip + Live Youth injection test
        string tempJson = Path.Combine(Path.GetTempPath(), $"shinryo-newgen-{Guid.NewGuid():N}.json");
        try
        {
            var vault = new NewgenDatabaseVault(tempJson);
            vault.ReplaceAll(entries);
            var loaded = vault.LoadAll();
            Assert.Equal(50, loaded.Count);
            Assert.Equal(15, loaded.Count(x => x.IsLegendDescendant));

            var world = SandboxWorldGenerator.Create();
            var ledger = new TransactionLedger();
            var injectRes = NewgenDatabaseGenerator.InjectIntoLiveYouth(
                loaded.Take(6).ToArray(),
                world,
                world.Clubs[0].Id,
                liveSession: null,
                ledger: ledger,
                maxCount: 6);
            Assert.Equal(6, injectRes.InjectedCount);
            Assert.Equal(6, ledger.PendingCount);
            Assert.NotNull(injectRes.Mappings);
            Assert.Equal(6, injectRes.Mappings!.Count);
            for (int i = 0; i < 6; i++)
            {
                Assert.Equal(loaded[i].FullName, injectRes.Mappings[i].SourceNewgen.FullName);
                Assert.True(injectRes.Mappings[i].HostPlayer.Id > 0);
                Assert.Contains(injectRes.Mappings[i].HostPlayer.DisplayName, injectRes.Mappings[i].Summary);
            }
        }
        finally
        {
            if (File.Exists(tempJson)) File.Delete(tempJson);
        }
    }

    [Fact]
    public void All15PersonalityPresetsClassifyAccuratelyAndHaveDetailedNotes()
    {
        Assert.Equal(15, PersonalityPresetCatalog.All.Count);
        var world = SandboxWorldGenerator.Create();
        var player = world.Players[0].Clone();

        foreach (var preset in PersonalityPresetCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(preset.TrainingImpactVi));
            Assert.False(string.IsNullOrWhiteSpace(preset.MatchImpactVi));
            Assert.False(string.IsNullOrWhiteSpace(preset.DressingRoomImpactVi));

            PersonalityPresetCatalog.Apply(
                player,
                preset,
                (a, v) => player.SetAttr(a, v),
                (pt, v) => player.Personality[(int)pt] = v);

            var classified = PersonalityClassifier.Classify(player);
            Assert.Equal(preset.NameEn, classified.NameEn);
        }
    }

    [Fact]
    public void LegendCatalog_RecommendForPlayer_PrioritizesAndFiltersByPlayerPositions()
    {
        var world = SandboxWorldGenerator.Create();
        var template = world.Players[0].Clone();

        // 1. Midfielder DM/MC/AMC (like Christian Comotto): exact DM primary ranked first, strict mode excludes GK / DC / pure ST
        var mid = template.Clone();
        Array.Fill(mid.Positions, (byte)1);
        mid.Positions[(int)PositionSlot.DefensiveMidfielder] = 20;
        mid.Positions[(int)PositionSlot.MidfielderCentral] = 18;
        mid.Positions[(int)PositionSlot.AttackingMidCentral] = 15;

        var strictMid = LegendCatalog.RecommendForPlayer(mid, strictPositionOnly: true);
        Assert.NotEmpty(strictMid);
        Assert.Equal(PositionSlot.DefensiveMidfielder, strictMid[0].PrimaryPosition);
        Assert.DoesNotContain(strictMid, l => l.PrimaryPosition == PositionSlot.Goalkeeper);
        Assert.All(strictMid, l => Assert.True(LegendCatalog.PositionMatchTier(l, mid) <= 2));

        var allOrderedMid = LegendCatalog.RecommendForPlayer(mid, strictPositionOnly: false);
        Assert.Equal(LegendCatalog.All.Count, allOrderedMid.Count);
        Assert.True(LegendCatalog.PositionMatchTier(allOrderedMid[0], mid) == 0);
        Assert.True(LegendCatalog.PositionMatchTier(allOrderedMid[^1], mid) >= 3);

        // 2. Goalkeeper: strict mode returns only Goalkeeper legends
        var gk = template.Clone();
        Array.Fill(gk.Positions, (byte)1);
        gk.Positions[(int)PositionSlot.Goalkeeper] = 20;

        var strictGk = LegendCatalog.RecommendForPlayer(gk, strictPositionOnly: true);
        Assert.NotEmpty(strictGk);
        Assert.All(strictGk, l => Assert.Equal(PositionSlot.Goalkeeper, l.PrimaryPosition));
    }

    [Fact]
    public void StrictQaRegression_WonderkidDisallowsNullLiveMutationAndNewgenDoesNotCrossTypeInject()
    {
        var world = SandboxWorldGenerator.Create();

        // 1. WonderkidForge refuses silent mutation on a live-addressed player when liveSession is null
        var liveAddressed = world.Players[0].Clone();
        liveAddressed.Address = 0x2000_1234UL;
        short origCa = liveAddressed.Ca;
        short origPa = liveAddressed.Pa;
        var refused = WonderkidForge.ApplyToPlayer(
            liveAddressed,
            new MakeWonderkidOptions(WonderkidTier.SS),
            liveSession: null,
            ledger: new TransactionLedger());
        Assert.Equal(origCa, liveAddressed.Ca);
        Assert.Equal(origPa, liveAddressed.Pa);
        Assert.Equal(origCa, refused.CaAfter);
        Assert.Equal(origPa, refused.PaAfter);

        // 2. InjectIntoLiveYouth never injects a GK Newgen onto an outfielder or an outfield Newgen onto a GK
        var youthClub = world.Clubs.First();
        var outfieldOnlyWorld = new WorldSnapshot { GameDate = world.GameDate };
        outfieldOnlyWorld.Clubs.Add(youthClub);
        var hostSt = new PlayerEntity
        {
            Id = 9001,
            ClubId = youthClub.Id,
            ClubName = youthClub.Name,
            DateOfBirth = world.GameDate.AddYears(-17),
            Ca = 95,
            Pa = 120,
        };
        hostSt.Positions[(int)PositionSlot.Striker] = 20;
        outfieldOnlyWorld.Players.Add(hostSt);

        var gkEntry = new NewgenEntry
        {
            Id = 1,
            FirstName = "Gianluigi",
            LastName = "Young",
            DateOfBirth = world.GameDate.AddYears(-17),
            PrimaryPosition = PositionSlot.Goalkeeper,
            Ca = 120,
            Pa = 185,
        };
        gkEntry.Positions[(int)PositionSlot.Goalkeeper] = 20;
        var gkRes = NewgenDatabaseGenerator.InjectIntoLiveYouth(
            [gkEntry],
            outfieldOnlyWorld,
            youthClub.Id,
            liveSession: null,
            ledger: new TransactionLedger(),
            maxCount: 5);
        Assert.Equal(0, gkRes.InjectedCount);
        Assert.Equal(120, hostSt.Pa);

        var gkOnlyWorld = new WorldSnapshot { GameDate = world.GameDate };
        gkOnlyWorld.Clubs.Add(youthClub);
        var hostGk = new PlayerEntity
        {
            Id = 9002,
            ClubId = youthClub.Id,
            ClubName = youthClub.Name,
            DateOfBirth = world.GameDate.AddYears(-17),
            Ca = 90,
            Pa = 115,
        };
        hostGk.Positions[(int)PositionSlot.Goalkeeper] = 20;
        gkOnlyWorld.Players.Add(hostGk);

        var stEntry = new NewgenEntry
        {
            Id = 2,
            FirstName = "Marco",
            LastName = "Regen",
            DateOfBirth = world.GameDate.AddYears(-17),
            PrimaryPosition = PositionSlot.Striker,
            Ca = 125,
            Pa = 188,
        };
        stEntry.Positions[(int)PositionSlot.Striker] = 20;
        var stRes = NewgenDatabaseGenerator.InjectIntoLiveYouth(
            [stEntry],
            gkOnlyWorld,
            youthClub.Id,
            liveSession: null,
            ledger: new TransactionLedger(),
            maxCount: 5);
        Assert.Equal(0, stRes.InjectedCount);
        Assert.Equal(115, hostGk.Pa);

        // 3. GenerateGoldenGeneration reports ModifiedCount == 0 when targeting live-addressed entities offline
        var liveYouthWorld = new WorldSnapshot { GameDate = world.GameDate, IsLiveProcess = true };
        var liveClub = world.Clubs.First();
        liveYouthWorld.Clubs.Add(liveClub);
        var liveYouth = new PlayerEntity
        {
            Id = 9501,
            FirstName = "Live",
            LastName = "Prospect",
            ClubId = liveClub.Id,
            ClubName = liveClub.Name,
            DateOfBirth = world.GameDate.AddYears(-17),
            Ca = 95,
            Pa = 125,
            Address = 0x2000_5555UL,
        };
        liveYouth.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        liveYouthWorld.Players.Add(liveYouth);

        var gg = WonderkidForge.GenerateGoldenGeneration(
            liveYouthWorld,
            new GoldenGenOptions(GoldenGenScope.Club, liveClub.Id, null, Count: 3, MaxAge: 21),
            liveSession: null,
            ledger: new TransactionLedger());
        Assert.Equal(0, gg.ModifiedCount);
        Assert.Equal((short)125, liveYouth.Pa);
    }

    [Fact]
    public void WonderkidForge_BalancesComplementaryAttributesAndInjectSkipsFreeAgents()
    {
        // 1. Weak-baseline DM prospect upgraded via MakeWonderkid (Makelele SS) gets balanced physical/technical/mental floors without 5-8 holes
        var world = SandboxWorldGenerator.Create();
        var template = world.Players.First().Clone();
        template.Address = 0;
        template.PersonSubobjectAddress = 0;
        template.Ca = 92;
        template.Pa = 120;
        Array.Fill(template.Positions, (byte)1);
        template.Positions[(int)PositionSlot.DefensiveMidfielder] = 20;
        template.Positions[(int)PositionSlot.MidfielderCentral] = 17;
        template.Positions[(int)PositionSlot.AttackingMidCentral] = 14;
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs)
            template.SetAttr(a, 7);
        template.SetAttr(Attr.Strength, 5);
        template.SetAttr(Attr.Balance, 6);
        template.SetAttr(Attr.Vision, 6);
        template.SetAttr(Attr.FirstTouch, 7);
        template.SetAttr(Attr.Pace, 8);

        var res = WonderkidForge.ApplyToPlayer(
            template,
            new MakeWonderkidOptions(
                Tier: WonderkidTier.SS,
                LegendKey: "makelele",
                KeepOriginalPositions: true,
                ApplyTraits: true,
                OptimizePersonality: true,
                TwoFooted: false,
                ImmediateStarterCa: true),
            liveSession: null,
            ledger: new TransactionLedger(),
            rng: new Random(77));

        Assert.True(template.GetAttr(Attr.Strength) >= 14);
        Assert.True(template.GetAttr(Attr.Balance) >= 14);
        Assert.True(template.GetAttr(Attr.Vision) >= 13);
        Assert.True(template.GetAttr(Attr.FirstTouch) >= 14);
        Assert.True(template.GetAttr(Attr.Pace) >= 13);
        int recCa = AttributeStudioEngine.EstimateRecommendedCa(template);
        Assert.InRange(recCa, res.CaAfter - 12, res.CaAfter + 12);
        Assert.True(RoleEvaluator.TopRoles(template, 1)[0].Score >= 78.0);

        // 2. Generated Newgen Legend descendants also avoid 7-8 physical craters
        var newgens = NewgenDatabaseGenerator.GenerateBatch(
            new NewgenBatchOptions(Count: 20, LegendDescendantPct: 50, GoldenEraDistribution: true, Seed: 321),
            world.GameDate);
        Assert.All(newgens.Where(n => n.Tier >= WonderkidTier.S && n.PrimaryPosition != PositionSlot.Goalkeeper), ng =>
        {
            var pe = ng.ToPlayerEntity();
            Assert.True(pe.GetAttr(Attr.Pace) >= 11);
            Assert.True(pe.GetAttr(Attr.Stamina) >= 12);
            Assert.True(pe.GetAttr(Attr.FirstTouch) >= 11);
        });

        // 3. InjectIntoLiveYouth excludes ClubId == 0 free agents when clubbed players exist
        var club = world.Clubs.First();
        var mixedWorld = new WorldSnapshot { GameDate = world.GameDate };
        mixedWorld.Clubs.Add(club);
        var clubYouth = new PlayerEntity
        {
            Id = 5001,
            ClubId = club.Id,
            ClubName = club.Name,
            DateOfBirth = world.GameDate.AddYears(-17),
            Ca = 95,
            Pa = 125,
        };
        clubYouth.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        var freeAgentYouth = new PlayerEntity
        {
            Id = 5002,
            ClubId = 0,
            ClubName = "Free Agent",
            DateOfBirth = world.GameDate.AddYears(-17),
            Ca = 40,
            Pa = 55,
        };
        freeAgentYouth.Positions[(int)PositionSlot.MidfielderCentral] = 20;
        mixedWorld.Players.Add(clubYouth);
        mixedWorld.Players.Add(freeAgentYouth);

        var inj = NewgenDatabaseGenerator.InjectIntoLiveYouth(
            newgens.Where(n => n.PrimaryPosition != PositionSlot.Goalkeeper).Take(5).ToArray(),
            mixedWorld,
            club.Id,
            liveSession: null,
            ledger: new TransactionLedger(),
            maxCount: 5);
        Assert.Equal(1, inj.InjectedCount);
        Assert.Equal(55, freeAgentYouth.Pa);
    }

    [Fact]
    public void WonderkidForge_OrganicReputationGradualModeAndOriginLore()
    {
        var world = SandboxWorldGenerator.Create();
        var prospect = world.Players.First().Clone();
        prospect.Address = 0;
        prospect.PersonSubobjectAddress = 0;
        prospect.Ca = 102;
        prospect.Pa = 128;
        prospect.HomeRep = 2200;
        prospect.CurrentRep = 2000;
        prospect.WorldRep = 1500;
        prospect.ClubName = "Milan";
        Array.Fill(prospect.Positions, (byte)1);
        prospect.Positions[(int)PositionSlot.DefensiveMidfielder] = 20;

        var ledger = new TransactionLedger();
        var resGradual = WonderkidForge.ApplyToPlayer(
            prospect,
            new MakeWonderkidOptions(
                Tier: WonderkidTier.SS,
                LegendKey: "makelele",
                KeepOriginalPositions: true,
                ApplyTraits: true,
                OptimizePersonality: true,
                TwoFooted: false,
                ImmediateStarterCa: false,
                GradualPotentialOnly: true),
            liveSession: null,
            ledger: ledger,
            rng: new Random(99));

        Assert.InRange(resGradual.PaAfter, 190, 200);
        Assert.InRange(resGradual.CaAfter, 102, 120); // stays gradual rather than spiking to 170+
        Assert.InRange(prospect.HomeRep, (short)4500, (short)5600);
        Assert.True((prospect.Traits & TraitFlag.MarksOpponentTightly) == TraitFlag.MarksOpponentTightly);

        var makelele = LegendCatalog.Find("makelele");
        string lore = WonderkidForge.BuildOriginLoreText(prospect, WonderkidTier.SS, makelele, world.GameDate, gradualPotentialOnly: true);
        Assert.Contains("Claude Makélélé", lore);
        Assert.Contains("Milan", lore);

        // Undo restores reputation alongside CA/PA
        Assert.NotNull(ledger.Undo(null));
        Assert.Equal((short)2200, prospect.HomeRep);
        Assert.Equal((short)102, prospect.Ca);

        // Export XML carries reputation & backstory tags
        var entries = NewgenDatabaseGenerator.GenerateBatch(new NewgenBatchOptions(Count: 4, LegendDescendantPct: 50, Seed: 7), world.GameDate);
        string xml = NewgenDatabaseGenerator.ExportFmEditorXml(entries, world.GameDate);
        Assert.Contains("home_reputation", xml);
        Assert.Contains("career_backstory", xml);
    }
}
