using System.Xml.Linq;
using ShinryoOrigin.Analytics.Regen;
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
}
