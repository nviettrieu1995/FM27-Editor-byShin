using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;
using ShinryoOrigin.Core.Storage;

namespace ShinryoOrigin.Analytics.Regen;

public sealed record MakeWonderkidOptions(
    WonderkidTier Tier = WonderkidTier.S,
    string? LegendKey = null,
    bool KeepOriginalPositions = true,
    bool ApplyTraits = true,
    bool OptimizePersonality = true,
    bool TwoFooted = false,
    bool ImmediateStarterCa = false,
    bool GradualPotentialOnly = false);

public sealed record MakeWonderkidResult(
    PlayerEntity Player,
    WonderkidTier Tier,
    string? LegendName,
    short CaBefore,
    short CaAfter,
    short PaBefore,
    short PaAfter,
    string TopRoleLabel,
    double TopRoleScore,
    int AppliedTraitCount);

public enum GoldenGenScope
{
    Club,
    DomesticNation,
}

public sealed record GoldenGenOptions(
    GoldenGenScope Scope = GoldenGenScope.Club,
    int TargetClubId = 0,
    string? TargetNationName = null,
    int Count = 5,
    int MaxAge = 21,
    WonderkidTier? FixedTier = null,
    int LegendDnaPct = 60,
    bool OptimizePersonality = true,
    bool ApplyTraits = true,
    bool ImmediateStarterCa = false,
    int? Seed = null);

public sealed record GoldenGenBatchResult(
    int ModifiedCount,
    int RequestedCount,
    string ScopeSummaryVi,
    string ScopeSummaryEn,
    IReadOnlyList<MakeWonderkidResult> Results);

/// <summary>
/// Clean-room Make Wonderkid engine &amp; Golden Generation regen forge
/// supporting 5 tiers (C-SS), 64 historic Legend DNA + Trait templates, and full TransactionLedger Undo/Redo.
/// </summary>
public static class WonderkidForge
{
    static readonly IReadOnlyDictionary<PositionSlot, TraitFlag> RoleDefaultTraits = new Dictionary<PositionSlot, TraitFlag>
    {
        [PositionSlot.Goalkeeper] = TraitFlag.PlaysWayOutOfTrouble | TraitFlag.PossessesLongFlatThrow,
        [PositionSlot.DefenderLeft] = TraitFlag.GetsForwardWheneverPossible | TraitFlag.RunsWithBallDownLeft,
        [PositionSlot.DefenderCentral] = TraitFlag.MarksOpponentTightly | TraitFlag.BringsBallOutOfDefence,
        [PositionSlot.DefenderRight] = TraitFlag.GetsForwardWheneverPossible | TraitFlag.RunsWithBallDownRight,
        [PositionSlot.WingBackLeft] = TraitFlag.GetsForwardWheneverPossible | TraitFlag.HugsLine | TraitFlag.RunsWithBallDownLeft,
        [PositionSlot.WingBackRight] = TraitFlag.GetsForwardWheneverPossible | TraitFlag.HugsLine | TraitFlag.RunsWithBallDownRight,
        [PositionSlot.DefensiveMidfielder] = TraitFlag.DictatesTempo | TraitFlag.PlaysShortSimplePasses | TraitFlag.ComesDeepToGetBall,
        [PositionSlot.MidfielderLeft] = TraitFlag.CutsInsideFromLeftWing | TraitFlag.PlaysOneTwos,
        [PositionSlot.MidfielderCentral] = TraitFlag.DictatesTempo | TraitFlag.TriesKillerBallsOften | TraitFlag.PlaysOneTwos,
        [PositionSlot.MidfielderRight] = TraitFlag.CutsInsideFromRightWing | TraitFlag.CurlsBall,
        [PositionSlot.AttackingMidLeft] = TraitFlag.CutsInsideFromLeftWing | TraitFlag.PlacesShots | TraitFlag.MovesIntoChannels,
        [PositionSlot.AttackingMidCentral] = TraitFlag.TriesKillerBallsOften | TraitFlag.PlaysOneTwos | TraitFlag.ComesDeepToGetBall,
        [PositionSlot.AttackingMidRight] = TraitFlag.CutsInsideFromRightWing | TraitFlag.PlacesShots | TraitFlag.CurlsBall,
        [PositionSlot.Striker] = TraitFlag.PlacesShots | TraitFlag.MovesIntoChannels | TraitFlag.GetsIntoOppositionArea,
    };

    static readonly Attr[] UniversalOutfieldCore =
    [
        Attr.FirstTouch, Attr.Technique, Attr.Passing,
        Attr.Decisions, Attr.Composure, Attr.Concentration, Attr.Anticipation, Attr.Teamwork, Attr.WorkRate,
        Attr.Acceleration, Attr.Pace, Attr.Agility, Attr.Balance, Attr.Stamina, Attr.Strength, Attr.NaturalFitness,
    ];

    static readonly Attr[] GeneralOutfieldBaseline =
    [
        Attr.Passing, Attr.FirstTouch, Attr.Technique, Attr.Dribbling, Attr.Heading,
        Attr.Decisions, Attr.Composure, Attr.Concentration, Attr.Anticipation, Attr.Teamwork, Attr.WorkRate, Attr.Vision,
        Attr.Aggression, Attr.Bravery, Attr.OffTheBall, Attr.Positioning, Attr.Tackling, Attr.Marking,
        Attr.Acceleration, Attr.Pace, Attr.Agility, Attr.Balance, Attr.Stamina, Attr.Strength, Attr.JumpingReach, Attr.NaturalFitness,
    ];

    static Attr[] ComplementaryAttrsForPosition(PositionSlot slot, int heightCm) => slot switch
    {
        PositionSlot.Goalkeeper =>
        [
            Attr.Reflexes, Attr.Handling, Attr.AerialReach, Attr.CommandOfArea, Attr.OneOnOnes,
            Attr.Communication, Attr.Kicking, Attr.Throwing, Attr.RushingOut, Attr.Agility,
            Attr.Positioning, Attr.Concentration, Attr.Decisions, Attr.Composure, Attr.Anticipation,
            Attr.Bravery, Attr.Strength, Attr.JumpingReach,
        ],
        PositionSlot.DefenderCentral =>
        [
            Attr.Tackling, Attr.Marking, Attr.Heading, Attr.JumpingReach, Attr.Strength,
            Attr.Positioning, Attr.Concentration, Attr.Bravery, Attr.Balance, Attr.Composure,
            Attr.Decisions, Attr.Anticipation, Attr.Passing, Attr.FirstTouch, Attr.Pace, Attr.Acceleration, Attr.Agility, Attr.Stamina,
        ],
        PositionSlot.DefenderLeft or PositionSlot.DefenderRight or PositionSlot.WingBackLeft or PositionSlot.WingBackRight =>
        [
            Attr.Pace, Attr.Acceleration, Attr.Stamina, Attr.Crossing, Attr.Tackling, Attr.Marking,
            Attr.Positioning, Attr.WorkRate, Attr.Teamwork, Attr.Agility, Attr.Balance, Attr.Dribbling,
            Attr.FirstTouch, Attr.Technique, Attr.Decisions, Attr.Anticipation, Attr.Passing, Attr.Strength,
        ],
        PositionSlot.DefensiveMidfielder =>
        [
            Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Passing, Attr.FirstTouch, Attr.Technique,
            Attr.Strength, Attr.Balance, Attr.Stamina, Attr.Teamwork, Attr.WorkRate, Attr.Decisions,
            Attr.Composure, Attr.Concentration, Attr.Anticipation, Attr.Vision, Attr.Aggression, Attr.Bravery,
            Attr.Pace, Attr.Acceleration, Attr.Agility,
        ],
        PositionSlot.MidfielderCentral =>
        [
            Attr.Passing, Attr.Vision, Attr.FirstTouch, Attr.Technique, Attr.Decisions, Attr.Composure,
            Attr.OffTheBall, Attr.Teamwork, Attr.WorkRate, Attr.Stamina, Attr.Agility, Attr.Balance,
            Attr.Pace, Attr.Acceleration, Attr.Tackling, Attr.Dribbling, Attr.Anticipation, Attr.Strength,
        ],
        PositionSlot.MidfielderLeft or PositionSlot.MidfielderRight =>
        [
            Attr.Pace, Attr.Acceleration, Attr.Stamina, Attr.Crossing, Attr.Dribbling, Attr.FirstTouch,
            Attr.Technique, Attr.Passing, Attr.Vision, Attr.OffTheBall, Attr.WorkRate, Attr.Teamwork,
            Attr.Agility, Attr.Balance, Attr.Decisions, Attr.Composure,
        ],
        PositionSlot.AttackingMidLeft or PositionSlot.AttackingMidRight =>
        [
            Attr.Pace, Attr.Acceleration, Attr.Agility, Attr.Balance, Attr.Dribbling, Attr.FirstTouch,
            Attr.Technique, Attr.Crossing, Attr.Passing, Attr.Vision, Attr.OffTheBall, Attr.Flair,
            Attr.Composure, Attr.Decisions, Attr.Finishing, Attr.Anticipation, Attr.Stamina,
        ],
        PositionSlot.AttackingMidCentral =>
        [
            Attr.Passing, Attr.Vision, Attr.Technique, Attr.FirstTouch, Attr.Dribbling, Attr.OffTheBall,
            Attr.Flair, Attr.Composure, Attr.Decisions, Attr.Finishing, Attr.Anticipation, Attr.Agility,
            Attr.Balance, Attr.Pace, Attr.Acceleration, Attr.Stamina,
        ],
        _ => heightCm >= 182
            ? [Attr.Finishing, Attr.OffTheBall, Attr.Composure, Attr.Anticipation, Attr.FirstTouch, Attr.Technique, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Agility, Attr.Balance, Attr.Strength, Attr.Heading, Attr.JumpingReach, Attr.Decisions, Attr.Stamina]
            : [Attr.Finishing, Attr.OffTheBall, Attr.Composure, Attr.Anticipation, Attr.FirstTouch, Attr.Technique, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Agility, Attr.Balance, Attr.Strength, Attr.Decisions, Attr.Passing, Attr.Stamina],
    };

    internal static bool ShouldSkipAttrForRole(Attr attr, bool isGk)
    {
        var cat = EnumCatalog.CategoryOf(attr);
        if (!isGk) return cat == AttrCategory.Goalkeeping;
        return cat == AttrCategory.Technical && attr is not (Attr.FirstTouch or Attr.Passing);
    }

    public static MakeWonderkidResult ApplyToPlayer(
        PlayerEntity player,
        MakeWonderkidOptions options,
        Fm27LiveSession? liveSession = null,
        TransactionLedger? ledger = null,
        Random? rng = null)
    {
        rng ??= Random.Shared;
        var spec = WonderkidTierCatalog.Get(options.Tier);
        var legend = LegendCatalog.Find(options.LegendKey);

        short caBefore = player.Ca;
        short paBefore = player.Pa;
        PositionSlot primarySlot = DeterminePrimarySlot(player);
        bool isLiveEntity = player.Address >= 0x10000 || player.PersonSubobjectAddress >= 0x10000;
        if (isLiveEntity && (liveSession is null || ledger is null))
        {
            var idleFit = RoleEvaluator.TopRoles(player, 1).FirstOrDefault();
            return new MakeWonderkidResult(
                player, spec.Tier, legend?.Name, caBefore, player.Ca, paBefore, player.Pa,
                idleFit?.Role.ShortLabel ?? EnumCatalog.ShortPosCode(primarySlot), idleFit?.Score ?? 0, player.OwnedTraits().Count);
        }

        byte[]? posSnap = liveSession is null && ledger is not null ? (byte[])player.Positions.Clone() : null;
        byte[]? attrSnap = liveSession is null && ledger is not null ? (byte[])player.Attributes.Clone() : null;
        byte[]? persSnap = liveSession is null && ledger is not null ? (byte[])player.Personality.Clone() : null;
        short homeRepBefore = player.HomeRep;
        short curRepBefore = player.CurrentRep;
        short worldRepBefore = player.WorldRep;
        TraitFlag traitsBefore = player.Traits;

        ledger?.BeginBatch();
        try
        {
            short newPa = (short)Math.Clamp(rng.Next(spec.PaMin, spec.PaMax + 1), 1, 200);
            if (player.Pa > newPa && player.Pa <= 200)
                newPa = (short)Math.Max(player.Pa, spec.PaMin);
            if (player.Ca > newPa)
                newPa = (short)Math.Clamp(Math.Max((int)player.Ca, spec.PaMin), 1, 200);

            bool gradual = options.GradualPotentialOnly && !options.ImmediateStarterCa;
            short minCa = options.ImmediateStarterCa ? spec.StarterCaMin : spec.YouthCaMin;
            short maxCa = options.ImmediateStarterCa ? spec.StarterCaMax : spec.YouthCaMax;
            short minBound = Math.Clamp(Math.Min(player.Ca, newPa), (short)1, newPa);
            short rawCa = gradual
                ? (short)Math.Clamp(player.Ca + rng.Next(4, 11), Math.Min(minBound, player.Ca), Math.Min((int)newPa, (int)spec.YouthCaMax))
                : (short)rng.Next(minCa, maxCa + 1);
            short targetCa = (short)Math.Clamp(rawCa, minBound, newPa);

            var planned = new Dictionary<Attr, byte>();
            foreach (Attr a in Enum.GetValues<Attr>())
                planned[a] = (byte)player.GetAttr(a);

            // Positions & Feet
            if (legend is not null && !options.KeepOriginalPositions)
            {
                primarySlot = legend.PrimaryPosition;
                for (int i = 0; i < player.Positions.Length; i++)
                {
                    var slot = (PositionSlot)i;
                    byte targetPos = slot == legend.PrimaryPosition
                        ? (byte)20
                        : legend.SecondaryPositions.Contains(slot)
                            ? (byte)rng.Next(15, 19)
                            : (byte)Math.Min((int)player.Positions[i], 8);
                    WritePosition(player, slot, targetPos, liveSession, ledger);
                }
                if (options.TwoFooted)
                {
                    planned[Attr.LeftFoot] = 20;
                    planned[Attr.RightFoot] = 20;
                }
                else
                {
                    planned[Attr.LeftFoot] = Math.Max(planned[Attr.LeftFoot], legend.LeftFoot);
                    planned[Attr.RightFoot] = Math.Max(planned[Attr.RightFoot], legend.RightFoot);
                }
            }
            else if (options.TwoFooted)
            {
                planned[Attr.LeftFoot] = 20;
                planned[Attr.RightFoot] = 20;
            }

            bool playerIsGk = primarySlot == PositionSlot.Goalkeeper || player.GetPos(PositionSlot.Goalkeeper) >= 15;
            int tierRank = (int)spec.Tier; // 0=C .. 4=SS

            void RaiseFloor(Attr attr, int minVal, int cap = 20)
            {
                if (ShouldSkipAttrForRole(attr, playerIsGk)) return;
                byte next = (byte)Math.Clamp(Math.Max((int)planned[attr], Math.Min(cap, minVal)), 1, 20);
                planned[attr] = next;
            }

            if (gradual)
            {
                // Organic progression path: preserve natural level while fixing < 10 holes so talent grows naturally in FM27
                int academyFloor = Math.Clamp(9 + (tierRank / 2), 9, 12);
                if (playerIsGk)
                {
                    foreach (Attr a in ComplementaryAttrsForPosition(PositionSlot.Goalkeeper, player.HeightCm))
                        RaiseFloor(a, academyFloor, 13);
                }
                else
                {
                    foreach (Attr a in UniversalOutfieldCore)
                        RaiseFloor(a, academyFloor, 13);
                    foreach (Attr a in ComplementaryAttrsForPosition(primarySlot, player.HeightCm))
                        RaiseFloor(a, academyFloor + 1, 14);
                }
            }
            else
            {
                int coreFloor = 10 + tierRank + (options.ImmediateStarterCa ? 1 : 0);
                int compFloor = Math.Min(spec.KeyAttrMax - 1, coreFloor + 1);
                int generalFloor = 7 + tierRank;

                // 1. General baseline & Universal Athletic/Mental/Technical Core (prevents 5-8 physical/technical holes)
                if (playerIsGk)
                {
                    foreach (Attr a in ComplementaryAttrsForPosition(PositionSlot.Goalkeeper, player.HeightCm))
                        RaiseFloor(a, compFloor + rng.Next(0, 2), spec.KeyAttrMax);
                    foreach (Attr a in new[] { Attr.Passing, Attr.FirstTouch, Attr.Pace, Attr.Acceleration, Attr.Balance, Attr.Teamwork, Attr.WorkRate, Attr.Stamina, Attr.NaturalFitness })
                        RaiseFloor(a, coreFloor - 1, spec.KeyAttrMax - 1);
                }
                else
                {
                    foreach (Attr a in GeneralOutfieldBaseline)
                        RaiseFloor(a, generalFloor, spec.KeyAttrMax - 2);

                    foreach (Attr a in UniversalOutfieldCore)
                        RaiseFloor(a, coreFloor + rng.Next(0, 2), spec.KeyAttrMax - 1);

                    // 2. Position-Aware Complementary Attributes across primary & natural secondary slots
                    var activeSlots = new HashSet<PositionSlot> { primarySlot };
                    for (int i = 0; i < player.Positions.Length; i++)
                    {
                        var sl = (PositionSlot)i;
                        if (sl != PositionSlot.Goalkeeper && player.Positions[i] >= 16)
                            activeSlots.Add(sl);
                    }
                    foreach (var sl in activeSlots)
                    {
                        int slotCompFloor = sl == primarySlot ? compFloor : Math.Max(coreFloor, compFloor - 1);
                        foreach (Attr a in ComplementaryAttrsForPosition(sl, player.HeightCm))
                            RaiseFloor(a, slotCompFloor + rng.Next(0, 2), spec.KeyAttrMax - 1);
                    }
                }

                // 3. Prime Legend or Multi-Role Organic Highlights
                if (legend is not null)
                {
                    double tierScale = options.ImmediateStarterCa
                        ? spec.Tier switch
                        {
                            WonderkidTier.C => 0.80,
                            WonderkidTier.B => 0.87,
                            WonderkidTier.A => 0.92,
                            WonderkidTier.S => 0.96,
                            _ => 1.00,
                        }
                        : spec.Tier switch
                        {
                            WonderkidTier.C => 0.74,
                            WonderkidTier.B => 0.81,
                            WonderkidTier.A => 0.87,
                            WonderkidTier.S => 0.91,
                            _ => 0.95,
                        };

                    foreach (var (attr, target20) in legend.PrimeAttributes)
                    {
                        if (ShouldSkipAttrForRole(attr, playerIsGk))
                            continue;
                        if (attr == Attr.InjuryProneness)
                        {
                            planned[attr] = (byte)Math.Clamp(Math.Min((int)target20, spec.InjMax), 1, spec.InjMax);
                            continue;
                        }
                        int scaled = (int)Math.Round(Math.Clamp(target20 * tierScale + rng.Next(-1, 2), spec.KeyAttrMin - 1, 20));
                        planned[attr] = (byte)Math.Clamp(Math.Max((int)planned[attr], scaled), 1, 20);
                    }
                }
                else
                {
                    var roleCandidates = RoleEvaluator.TopRoles(player, 10)
                        .Where(r => r.Role.ValidSlots.Contains(primarySlot))
                        .Select(r => r.Role)
                        .Take(2)
                        .ToArray();
                    if (roleCandidates.Length == 0)
                        roleCandidates = [RoleCatalog.ForSlot(primarySlot).First()];

                    for (int ri = 0; ri < roleCandidates.Length; ri++)
                    {
                        var role = roleCandidates[ri];
                        int priFloor = ri == 0 ? spec.KeyAttrMin : Math.Max(compFloor, spec.KeyAttrMin - 1);
                        int secFloor = Math.Max(coreFloor, spec.KeyAttrMin - 2);
                        foreach (Attr a in role.Primary)
                            RaiseFloor(a, rng.Next(priFloor, spec.KeyAttrMax + 1), 20);
                        foreach (Attr a in role.Secondary)
                            RaiseFloor(a, rng.Next(secFloor, Math.Min(20, spec.KeyAttrMax)), 20);
                    }
                }
            }

            // 4. Mental / Hidden growth backbone
            RaiseFloor(Attr.Determination, rng.Next(spec.ProDetMin, spec.ProDetMax + 1), 20);
            RaiseFloor(Attr.NaturalFitness, rng.Next(spec.ConsImpMin, 19), 20);
            RaiseFloor(Attr.Consistency, rng.Next(spec.ConsImpMin, spec.ConsImpMax + 1), 20);
            RaiseFloor(Attr.ImportantMatches, rng.Next(spec.ConsImpMin, spec.ConsImpMax + 1), 20);
            int curInj = planned[Attr.InjuryProneness] == 0 ? spec.InjMax : planned[Attr.InjuryProneness];
            planned[Attr.InjuryProneness] = (byte)Math.Clamp(Math.Min(curInj, rng.Next(1, spec.InjMax + 1)), 1, 20);

            // 5. Harmonize CA <-> Recommended CA budget so FM27 neither nerfs stats nor leaves hollow gaps
            var simPlayer = player.Clone();
            foreach (var (attr, val) in planned)
                simPlayer.SetAttr(attr, val);

            int recCa = AttributeStudioEngine.EstimateRecommendedCa(simPlayer);
            if (!gradual && recCa < targetCa - 2)
            {
                var slotPool = new HashSet<Attr>();
                for (int i = 0; i < player.Positions.Length; i++)
                {
                    var sl = (PositionSlot)i;
                    if (sl == primarySlot || (sl != PositionSlot.Goalkeeper && player.Positions[i] >= 16))
                    {
                        foreach (Attr a in ComplementaryAttrsForPosition(sl, player.HeightCm))
                        {
                            if (!ShouldSkipAttrForRole(a, playerIsGk))
                                slotPool.Add(a);
                        }
                    }
                }
                Attr[] stageA = slotPool.ToArray();
                Attr[] stageB = playerIsGk
                    ? ComplementaryAttrsForPosition(PositionSlot.Goalkeeper, player.HeightCm)
                    : UniversalOutfieldCore;
                Attr[] stageC = playerIsGk
                    ? []
                    : [Attr.Vision, Attr.Aggression, Attr.Bravery, Attr.OffTheBall, Attr.Dribbling, Attr.LongShots, Attr.Heading, Attr.JumpingReach, Attr.Crossing, Attr.Finishing];

                int tierCapA = options.ImmediateStarterCa ? Math.Min(19, Math.Max(spec.KeyAttrMax, 16)) : Math.Min(18, spec.KeyAttrMax);
                int tierCapB = options.ImmediateStarterCa ? Math.Min(18, Math.Max(spec.KeyAttrMax - 1, 15)) : Math.Min(16, spec.KeyAttrMax - 1);
                int tierCapC = Math.Min(16, 11 + tierRank + (options.ImmediateStarterCa ? 1 : 0));

                for (int step = 0; step < 220 && recCa < targetCa - 2; step++)
                {
                    Attr? pick = stageA
                        .Where(a => planned[a] < tierCapA)
                        .OrderBy(a => planned[a])
                        .Cast<Attr?>()
                        .FirstOrDefault()
                        ?? stageB
                        .Where(a => !ShouldSkipAttrForRole(a, playerIsGk) && planned[a] < tierCapB)
                        .OrderBy(a => planned[a])
                        .Cast<Attr?>()
                        .FirstOrDefault()
                        ?? stageC
                        .Where(a => !ShouldSkipAttrForRole(a, playerIsGk) && planned[a] < tierCapC)
                        .OrderBy(a => planned[a])
                        .Cast<Attr?>()
                        .FirstOrDefault();

                    if (pick is null) break;
                    byte bumped = (byte)(planned[pick.Value] + 1);
                    planned[pick.Value] = bumped;
                    simPlayer.SetAttr(pick.Value, bumped);
                    recCa = AttributeStudioEngine.EstimateRecommendedCa(simPlayer);
                }
            }
            if (!gradual && recCa > targetCa && targetCa < newPa)
                targetCa = (short)Math.Clamp(recCa, (int)targetCa, (int)newPa);

            WriteAbilities(player, targetCa, newPa, liveSession, ledger);
            var (repHomeTarget, repCurTarget, repWorldTarget) = ComputeOrganicReputationTargets(spec.Tier, options.ImmediateStarterCa, gradual);
            WriteReputation(
                player,
                Math.Max(player.HomeRep, repHomeTarget),
                Math.Max(player.CurrentRep, repCurTarget),
                Math.Max(player.WorldRep, repWorldTarget),
                liveSession,
                ledger);
            foreach (var (attr, val) in planned)
            {
                if (ShouldSkipAttrForRole(attr, playerIsGk) && attr is not (Attr.LeftFoot or Attr.RightFoot))
                    continue;
                if (player.GetAttr(attr) != val)
                    WriteAttr(player, attr, val, liveSession, ledger);
            }

            // Personality
            if (options.OptimizePersonality)
            {
                if (legend is not null)
                {
                    foreach (var (pt, pv) in legend.PersonalityTargets)
                    {
                        byte v = pt == PersonalityTrait.Controversy
                            ? pv
                            : (byte)Math.Clamp(pv - (WonderkidTier.SS - spec.Tier), 10, 20);
                        WritePersonality(player, pt, v, liveSession, ledger);
                    }
                }
                else
                {
                    WritePersonality(player, PersonalityTrait.Professionalism, (byte)rng.Next(spec.ProDetMin, spec.ProDetMax + 1), liveSession, ledger);
                    WritePersonality(player, PersonalityTrait.Ambition, (byte)rng.Next(spec.ProDetMin, 20), liveSession, ledger);
                    WritePersonality(player, PersonalityTrait.Pressure, (byte)rng.Next(spec.ConsImpMin, 20), liveSession, ledger);
                    WritePersonality(player, PersonalityTrait.Temperament, (byte)rng.Next(13, 19), liveSession, ledger);
                    WritePersonality(player, PersonalityTrait.Controversy, (byte)rng.Next(1, 7), liveSession, ledger);
                }
            }

            // Traits (strip mutually exclusive conflicts before applying signature traits)
            if (options.ApplyTraits)
            {
                TraitFlag nextTraits = player.Traits;
                TraitFlag toAdd = legend is not null
                    ? legend.SignatureTraits
                    : (RoleDefaultTraits.TryGetValue(primarySlot, out var defTraits) ? defTraits : TraitFlag.None);
                foreach (TraitFlag t in EnumCatalog.AllTraits)
                {
                    if ((toAdd & t) != t) continue;
                    foreach (TraitFlag partner in ShinryoOrigin.Analytics.Traits.TraitFitEngine.MutuallyExclusivePartners(t))
                        nextTraits &= ~partner;
                }
                nextTraits |= toAdd;
                WriteTraits(player, nextTraits, liveSession, ledger);
            }

            if (liveSession is null && ledger is not null && posSnap is not null && attrSnap is not null && persSnap is not null)
            {
                short caAfter = player.Ca;
                short paAfter = player.Pa;
                short homeRepAfter = player.HomeRep;
                short curRepAfter = player.CurrentRep;
                short worldRepAfter = player.WorldRep;
                byte[] posAfter = (byte[])player.Positions.Clone();
                byte[] attrAfter = (byte[])player.Attributes.Clone();
                byte[] persAfter = (byte[])player.Personality.Clone();
                TraitFlag traitsAfter = player.Traits;
                string tag = legend is not null ? $"{spec.Code} ({legend.Name})" : $"Tier {spec.Code}";
                ledger.Record(
                    ((ulong)(uint)player.Id << 16) | 0xA1u,
                    [0],
                    [1],
                    $"{player.DisplayName}: Wonderkid {tag} (CA {caBefore}->{caAfter}, PA {paBefore}->{paAfter})",
                    onUndo: () =>
                    {
                        player.Ca = caBefore;
                        player.Pa = paBefore;
                        player.HomeRep = homeRepBefore;
                        player.CurrentRep = curRepBefore;
                        player.WorldRep = worldRepBefore;
                        Array.Copy(posSnap, player.Positions, 14);
                        Array.Copy(attrSnap, player.Attributes, 54);
                        Array.Copy(persSnap, player.Personality, 8);
                        player.Traits = traitsBefore;
                    },
                    onRedo: () =>
                    {
                        player.Ca = caAfter;
                        player.Pa = paAfter;
                        player.HomeRep = homeRepAfter;
                        player.CurrentRep = curRepAfter;
                        player.WorldRep = worldRepAfter;
                        Array.Copy(posAfter, player.Positions, 14);
                        Array.Copy(attrAfter, player.Attributes, 54);
                        Array.Copy(persAfter, player.Personality, 8);
                        player.Traits = traitsAfter;
                    },
                    isRamBacked: false);
            }
        }
        finally
        {
            ledger?.EndBatch();
        }

        var topFit = RoleEvaluator.TopRoles(player, 1).FirstOrDefault();
        return new MakeWonderkidResult(
            player,
            spec.Tier,
            legend?.Name,
            caBefore,
            player.Ca,
            paBefore,
            player.Pa,
            topFit?.Role.ShortLabel ?? EnumCatalog.ShortPosCode(primarySlot),
            topFit?.Score ?? 0,
            player.OwnedTraits().Count);
    }

    public static GoldenGenBatchResult GenerateGoldenGeneration(
        WorldSnapshot world,
        GoldenGenOptions options,
        Fm27LiveSession? liveSession = null,
        TransactionLedger? ledger = null)
    {
        var rng = options.Seed is { } s ? new Random(s) : new Random();
        var refDate = world.GameDate;
        int targetCount = Math.Clamp(options.Count, 1, 20);

        IEnumerable<PlayerEntity> pool = world.Players.Where(p => p.AgeAt(refDate) <= options.MaxAge);
        string clubName = "";
        string nationName = options.TargetNationName ?? "";

        if (options.Scope == GoldenGenScope.Club)
        {
            var club = world.Clubs.FirstOrDefault(c => c.Id == options.TargetClubId) ?? world.Clubs.FirstOrDefault();
            if (club is not null)
            {
                clubName = club.Name;
                pool = pool.Where(p => p.ClubId == club.Id);
            }
        }
        else if (!string.IsNullOrWhiteSpace(nationName))
        {
            pool = pool.Where(p => string.Equals(p.NationalityName, nationName, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = pool
            .OrderBy(p => p.Pa >= 165 ? 1 : 0)
            .ThenBy(p => p.Pa)
            .ThenBy(p => p.Ca)
            .Take(targetCount)
            .ToArray();

        // Fallback if very small club has fewer U-MaxAge players: widen age cap cleanly by +2 years
        if (ordered.Length < targetCount && options.Scope == GoldenGenScope.Club)
        {
            var club = world.Clubs.FirstOrDefault(c => c.Id == options.TargetClubId) ?? world.Clubs.FirstOrDefault();
            if (club is not null)
            {
                ordered = world.Players
                    .Where(p => p.ClubId == club.Id && p.AgeAt(refDate) <= options.MaxAge + 2)
                    .OrderBy(p => p.AgeAt(refDate))
                    .ThenBy(p => p.Pa)
                    .Take(targetCount)
                    .ToArray();
            }
        }

        var results = new List<MakeWonderkidResult>(ordered.Length);
        ledger?.BeginBatch();
        try
        {
            foreach (var player in ordered)
            {
                bool isLiveEntity = player.Address >= 0x10000 || player.PersonSubobjectAddress >= 0x10000;
                if (isLiveEntity && (liveSession is null || ledger is null))
                    continue;

                WonderkidTier tier = options.FixedTier ?? RollGoldenGenTier(rng);
                string? legendKey = null;
                if (rng.Next(100) < options.LegendDnaPct)
                {
                    var posSlot = DeterminePrimarySlot(player);
                    var matchingLegends = LegendCatalog.All
                        .Where(l => l.PrimaryPosition == posSlot || l.SecondaryPositions.Contains(posSlot))
                        .ToArray();
                    var candidatePool = matchingLegends.Length > 0 ? matchingLegends : [.. LegendCatalog.All];
                    if (options.Scope == GoldenGenScope.DomesticNation && !string.IsNullOrWhiteSpace(nationName))
                    {
                        var sameNation = candidatePool.Where(l => string.Equals(l.NationalityName, nationName, StringComparison.OrdinalIgnoreCase)).ToArray();
                        if (sameNation.Length > 0 && rng.Next(100) < 65)
                            candidatePool = sameNation;
                    }
                    legendKey = candidatePool[rng.Next(candidatePool.Length)].Key;
                }

                int pendingBefore = ledger?.PendingCount ?? 0;
                var res = ApplyToPlayer(
                    player,
                    new MakeWonderkidOptions(
                        Tier: tier,
                        LegendKey: legendKey,
                        KeepOriginalPositions: legendKey is null,
                        ApplyTraits: options.ApplyTraits,
                        OptimizePersonality: options.OptimizePersonality,
                        TwoFooted: false,
                        ImmediateStarterCa: options.ImmediateStarterCa),
                    liveSession,
                    ledger,
                    rng);
                if (!isLiveEntity || (ledger is not null && ledger.PendingCount > pendingBefore) || res.CaAfter != res.CaBefore || res.PaAfter != res.PaBefore)
                    results.Add(res);
            }
        }
        finally
        {
            ledger?.EndBatch();
        }

        string scopeVi = options.Scope == GoldenGenScope.Club
            ? $"Thế hệ Vàng CLB {clubName}: {results.Count}/{targetCount} cầu thủ trẻ được nâng cấp"
            : $"Thế hệ Vàng Quốc gia {nationName}: {results.Count}/{targetCount} tài năng nội địa";
        string scopeEn = options.Scope == GoldenGenScope.Club
            ? $"Club Golden Generation ({clubName}): upgraded {results.Count}/{targetCount} youth prospects"
            : $"Domestic Golden Generation ({nationName}): upgraded {results.Count}/{targetCount} domestic prospects";

        return new GoldenGenBatchResult(results.Count, targetCount, scopeVi, scopeEn, results);
    }

    static WonderkidTier RollGoldenGenTier(Random rng)
    {
        int r = rng.Next(100);
        return r switch
        {
            < 10 => WonderkidTier.SS,
            < 35 => WonderkidTier.S,
            < 70 => WonderkidTier.A,
            < 90 => WonderkidTier.B,
            _ => WonderkidTier.C,
        };
    }

    public static PositionSlot DeterminePrimarySlot(PlayerEntity p)
    {
        PositionSlot best = PositionSlot.MidfielderCentral;
        byte max = 0;
        for (int i = 0; i < p.Positions.Length; i++)
        {
            if (p.Positions[i] > max)
            {
                max = p.Positions[i];
                best = (PositionSlot)i;
            }
        }
        return best;
    }

    static bool WriteAbilities(PlayerEntity p, short ca, short pa, Fm27LiveSession? live, TransactionLedger? ledger)
    {
        if (live is not null && ledger is not null)
            return live.WritePlayerAbilities(p, ledger, ca, pa);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;
        p.Ca = ca;
        p.Pa = pa;
        return true;
    }

    static bool WriteAttr(PlayerEntity p, Attr a, byte val, Fm27LiveSession? live, TransactionLedger? ledger)
    {
        if (live is not null && ledger is not null)
            return live.WritePlayerField(p, ledger, a, val);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;
        p.SetAttr(a, val);
        return true;
    }

    static bool WritePosition(PlayerEntity p, PositionSlot s, byte val, Fm27LiveSession? live, TransactionLedger? ledger)
    {
        if (live is not null && ledger is not null)
            return live.WritePlayerPosition(p, ledger, s, val);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;
        p.Positions[(int)s] = Math.Clamp(val, (byte)1, (byte)20);
        return true;
    }

    static bool WritePersonality(PlayerEntity p, PersonalityTrait pt, byte val, Fm27LiveSession? live, TransactionLedger? ledger)
    {
        if (live is not null && ledger is not null)
            return live.WritePlayerPersonality(p, ledger, pt, val);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;
        p.Personality[(int)pt] = Math.Clamp(val, (byte)1, (byte)20);
        return true;
    }

    public static (short HomeRep, short CurrentRep, short WorldRep) ComputeOrganicReputationTargets(
        WonderkidTier tier,
        bool immediateStarterCa,
        bool gradualPotentialOnly)
    {
        if (gradualPotentialOnly)
        {
            return tier switch
            {
                WonderkidTier.C => (3500, 3200, 2500),
                WonderkidTier.B => (3900, 3600, 2900),
                WonderkidTier.A => (4300, 4000, 3300),
                WonderkidTier.S => (4700, 4400, 3700),
                _ => (5200, 4800, 4100),
            };
        }
        if (immediateStarterCa)
        {
            return tier switch
            {
                WonderkidTier.C => (5400, 5200, 4600),
                WonderkidTier.B => (6300, 6100, 5500),
                WonderkidTier.A => (7200, 7000, 6400),
                WonderkidTier.S => (8000, 7800, 7300),
                _ => (8700, 8500, 8100),
            };
        }
        return tier switch
        {
            WonderkidTier.C => (4200, 4000, 3300),
            WonderkidTier.B => (5000, 4700, 3900),
            WonderkidTier.A => (5700, 5400, 4600),
            WonderkidTier.S => (6500, 6200, 5400),
            _ => (7200, 6900, 6100),
        };
    }

    public static string BuildOriginLoreText(
        PlayerEntity player,
        WonderkidTier tier,
        LegendTemplate? legend,
        DateOnly gameDate,
        bool gradualPotentialOnly = false,
        string? customRelationship = null)
    {
        string club = string.IsNullOrWhiteSpace(player.ClubName) ? "Học viện địa phương" : player.ClubName;
        int age = player.AgeAt(gameDate);
        string tierCode = WonderkidTierCatalog.Get(tier).Code;
        string pathLabel = gradualPotentialOnly
            ? "Phát triển tự nhiên theo lộ trình (giữ lực nền, chờ bứt phá qua thi đấu)"
            : "Tài năng nổi bật được nâng tầm từ học viện";

        if (legend is not null)
        {
            string rel = !string.IsNullOrWhiteSpace(customRelationship)
                ? customRelationship
                : $"Lấy cảm hứng & kế thừa phong cách từ {legend.Name} ({legend.FavouredClub})";
            return $"""
                [SHINRYO ORIGIN · TIỂU SỬ & MỐI LIÊN HỆ]
                • Hồ sơ: {player.DisplayName} ({age}t · {club} · Tier {tierCode})
                • Người liên quan / Hình mẫu: {rel}
                • Lộ trình: {pathLabel}
                • Bối cảnh: Trưởng thành qua hệ thống đào tạo trẻ của {club}, rèn lối chơi {legend.RoleCode} theo khuôn mẫu {legend.Name}. Danh tiếng đã đồng bộ tương xứng tại FM27 (lịch sử mùa giải & danh sách Người yêu thích nội bộ trong game không ghi đè trực tiếp trên save đang chạy để bảo toàn dữ liệu).
                """.Trim();
        }

        return $"""
            [SHINRYO ORIGIN · TIỂU SỬ & MỐI LIÊN HỆ]
            • Hồ sơ: {player.DisplayName} ({age}t · {club} · Tier {tierCode})
            • Người liên quan / Hình mẫu: Tuyển chọn nổi bật từ lò đào tạo {club} ({player.NationalityName})
            • Lộ trình: {pathLabel}
            • Bối cảnh: Được ban huấn luyện {club} quy hoạch phát triển lên đội một và đồng bộ Danh tiếng phù hợp thực lực.
            """.Trim();
    }

    public static void AppendOriginLoreToNotes(
        PlayerEntity player,
        WonderkidTier tier,
        LegendTemplate? legend,
        DateOnly gameDate,
        bool gradualPotentialOnly = false,
        string? customRelationship = null)
    {
        string lore = BuildOriginLoreText(player, tier, legend, gameDate, gradualPotentialOnly, customRelationship);
        string existing = PlayerNotesVault.Load(player.Id);
        const string Marker = "[SHINRYO ORIGIN";
        int idx = existing.IndexOf(Marker, StringComparison.Ordinal);
        string updated;
        if (idx >= 0)
        {
            string prefix = existing[..idx].TrimEnd();
            updated = string.IsNullOrEmpty(prefix) ? lore : $"{prefix}\n\n{lore}";
        }
        else
        {
            updated = string.IsNullOrWhiteSpace(existing) ? lore : $"{existing.TrimEnd()}\n\n{lore}";
        }
        PlayerNotesVault.Save(player.Id, updated);
    }

    static bool WriteTraits(PlayerEntity p, TraitFlag traits, Fm27LiveSession? live, TransactionLedger? ledger)
    {
        if (live is not null && ledger is not null)
            return live.WritePlayerTraits(p, ledger, traits);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;
        p.Traits = traits;
        return true;
    }

    static bool WriteReputation(PlayerEntity p, short homeRep, short curRep, short worldRep, Fm27LiveSession? live, TransactionLedger? ledger)
    {
        if (live is not null && ledger is not null)
            return live.WritePlayerReputation(p, ledger, homeRep, curRep, worldRep);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;
        p.HomeRep = Math.Clamp(homeRep, (short)0, (short)10000);
        p.CurrentRep = Math.Clamp(curRep, (short)0, (short)10000);
        p.WorldRep = Math.Clamp(worldRep, (short)0, (short)10000);
        return true;
    }
}

public sealed class NewgenEntry
{
    public int Id { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public DateOnly DateOfBirth { get; set; }
    public int HeightCm { get; set; } = 180;
    public string NationalityName { get; set; } = "";
    public string SuggestedClubName { get; set; } = "";
    public WonderkidTier Tier { get; set; }
    public short Ca { get; set; }
    public short Pa { get; set; }
    public short HomeRep { get; set; }
    public short CurrentRep { get; set; }
    public short WorldRep { get; set; }
    public PositionSlot PrimaryPosition { get; set; }
    public byte[] Positions { get; set; } = new byte[14];
    public byte[] Attributes { get; set; } = new byte[54];
    public byte[] Personality { get; set; } = new byte[8];
    public TraitFlag Traits { get; set; }

    public bool IsLegendDescendant { get; set; }
    public string? ParentLegendKey { get; set; }
    public string? ParentLegendName { get; set; }
    public string? RelationshipLabelVi { get; set; }
    public string? RelationshipLabelEn { get; set; }
    public string? FavouredClubName { get; set; }
    public string BackstoryVi { get; set; } = "";
    public string BackstoryEn { get; set; } = "";

    public string FullName => $"{FirstName} {LastName}".Trim();
    public string PosCode => EnumCatalog.ShortPosCode(PrimaryPosition);

    public int AgeAt(DateOnly refDate)
    {
        int age = refDate.Year - DateOfBirth.Year;
        if (DateOfBirth > refDate.AddYears(-age)) age--;
        return Math.Max(14, age);
    }

    public PlayerEntity ToPlayerEntity() => new()
    {
        Id = Id,
        FirstName = FirstName,
        LastName = LastName,
        DateOfBirth = DateOfBirth,
        HeightCm = HeightCm,
        NationalityName = NationalityName,
        ClubName = SuggestedClubName,
        Ca = Ca,
        Pa = Pa,
        HomeRep = HomeRep > 0 ? HomeRep : (short)(Ca * 42),
        CurrentRep = CurrentRep > 0 ? CurrentRep : (short)(Ca * 40),
        WorldRep = WorldRep > 0 ? WorldRep : (short)(Ca * 34),
        Positions = (byte[])Positions.Clone(),
        Attributes = (byte[])Attributes.Clone(),
        Personality = (byte[])Personality.Clone(),
        Traits = Traits,
        Condition = 9800,
        MatchSharpness = 9500,
        Morale = 18,
        AskingPriceEur = Pa * 240_000,
        WageWeeklyEur = Math.Max(1200, Ca * 160),
    };
}

public sealed record NewgenBatchOptions(
    int Count = 50,
    string? NationFilter = null,
    int LegendDescendantPct = 30,
    bool GoldenEraDistribution = false,
    int MinAge = 15,
    int MaxAge = 18,
    int? Seed = null);

public sealed record NewgenInjectMapping(PlayerEntity HostPlayer, NewgenEntry SourceNewgen, string Summary);

public sealed record NewgenInjectResult(
    int InjectedCount,
    int RequestedCount,
    IReadOnlyList<string> MappedNames,
    IReadOnlyList<NewgenInjectMapping>? Mappings = null);

/// <summary>
/// Generates full Newgen databases (~30% Legend Descendants with surname/club/traits lineage),
/// supports direct injection into live youth squads, and exports Football Manager Editor XML/JSON/CSV.
/// </summary>
public static class NewgenDatabaseGenerator
{
    static readonly IReadOnlyDictionary<string, (string[] First, string[] Last, string[] Clubs)> CulturePools =
        new Dictionary<string, (string[] First, string[] Last, string[] Clubs)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Italy"] = (["Lorenzo", "Matteo", "Alessandro", "Federico", "Nicolò", "Tommaso", "Gabriele", "Davide", "Riccardo", "Simone", "Edoardo", "Mattia", "Marco", "Andrea", "Leonardo", "Filippo"],
                         ["Esposito", "Conti", "Moretti", "De Luca", "Galli", "Barbieri", "Lombardi", "Rinaldi", "Greco", "Mancini", "Ferri", "Romano", "Marino", "Fontana", "Pellegrini"],
                         ["Milan", "Inter", "Juventus", "AS Roma", "Napoli", "Atalanta", "Fiorentina"]),
            ["Spain"] = (["Pablo", "Hugo", "Martín", "Álvaro", "Iker", "Unai", "Adrián", "Javier", "Sergio", "Marc", "Oriol", "Pol", "Mateo", "Daniel", "Carlos", "Diego"],
                         ["García", "Fernández", "Navarro", "Torres", "Ruiz", "Domínguez", "Morales", "Ortega", "Vázquez", "Alonso", "Serrano", "Molina", "Delgado", "Giménez"],
                         ["Barcelona", "Real Madrid", "Atlético Madrid", "Athletic Club", "Real Sociedad", "Sevilla", "Villarreal"]),
            ["England"] = (["Jude", "Bukayo", "Cole", "Kobbie", "Oliver", "Archie", "Ethan", "Lewis", "Harry", "Charlie", "Jack", "George", "Mason", "Declan", "Callum", "Alfie"],
                           ["Taylor", "Walker", "Bellingham", "Palmer", "Foden", "Ward", "Hughes", "Bennett", "Wright", "Cook", "Stones", "Shaw", "Morgan", "Cooper", "Carter"],
                           ["Arsenal", "Man City", "Liverpool", "Chelsea", "Man Utd", "Newcastle", "Aston Villa"]),
            ["France"] = (["Léo", "Noah", "Sacha", "Mathis", "Théo", "Kylian", "Antoine", "Jules", "Lucas", "Raphaël", "Enzo", "Maxime", "Clément", "Adrien", "Hugo", "Romain"],
                          ["Laurent", "Morel", "Dupont", "Lefèvre", "Mercier", "Chevalier", "Girard", "Camara", "Konaté", "Fournier", "Rousseau", "Garnier", "Faure", "Marchand", "Bernard"],
                          ["PSG", "Monaco", "Lyon", "Marseille", "Lille", "Rennes"]),
            ["Germany"] = (["Lukas", "Felix", "Jonas", "Florian", "Jamal", "Maximilian", "Leon", "Tim", "Julian", "Paul", "Niklas", "Tobias", "Moritz", "David", "Finn", "Jan"],
                           ["Müller", "Weber", "Schäfer", "Wagner", "Becker", "Hoffmann", "Koch", "Richter", "Krüger", "Bauer", "Zimmermann", "Hartmann", "Schulz", "Schmitt"],
                           ["FC Bayern", "Dortmund", "Leverkusen", "RB Leipzig", "Stuttgart"]),
            ["Brazil"] = (["Gabriel", "Lucas", "Vinícius", "Endrick", "Estevão", "Matheus", "Rafael", "Cauã", "Bruno", "João", "Pedro", "Thiago", "Arthur", "Felipe", "Rodrigo", "Gustavo"],
                          ["Silva", "Santos", "Oliveira", "Pereira", "Costa", "Rodrigues", "Almeida", "Ferreira", "Souza", "Barbosa", "Ribeiro", "Carvalho", "Gomes", "Martins"],
                          ["Flamengo", "Palmeiras", "Santos", "São Paulo", "Real Madrid", "Barcelona"]),
            ["Argentina"] = (["Thiago", "Mateo", "Julián", "Valentín", "Santino", "Lautaro", "Franco", "Nicolás", "Enzo", "Claudio", "Tomás", "Joaquín", "Ignacio", "Agustín", "Bautista", "Luciano"],
                             ["Álvarez", "Fernández", "Romero", "Paz", "Gómez", "Díaz", "López", "Sosa", "Correa", "Acuña", "Medina", "Quiroga", "Vera", "Castro"],
                             ["River Plate", "Boca Juniors", "Inter", "Atlético Madrid", "Napoli"]),
            ["Holland"] = (["Siem", "Jorrel", "Daan", "Luuk", "Timo", "Bram", "Koen", "Sem", "Ruben", "Max", "Thijs", "Sander", "Finn", "Lars", "Quincy", "Kai"],
                           ["de Jong", "Bakker", "van Dijk", "Meijer", "Vermeer", "de Vries", "Koopmeiners", "Kluivert", "Bos", "Mulder", "Smit", "Visser", "van der Berg"],
                           ["Ajax", "PSV", "Feyenoord", "AZ Alkmaar"]),
            ["Portugal"] = (["Diogo", "João", "Rafael", "Rodrigo", "Martim", "Tiago", "Vítor", "Gonçalo", "Pedro", "Nuno", "Francisco", "Henrique", "Bernardo", "Rúben", "Tomás", "Duarte"],
                            ["Silva", "Fernandes", "Neves", "Mendes", "Costa", "Ferreira", "Pereira", "Cardoso", "Sousa", "Oliveira", "Ribeiro", "Martins", "Carvalho"],
                            ["Benfica", "Sporting CP", "FC Porto", "PSG"]),
            ["Croatia"] = (["Luka", "Mateo", "Ivano", "Ante", "Marko", "Josko", "Lovro", "Dominik", "Borna", "Petar"],
                           ["Kovačić", "Gvardiol", "Šutalo", "Baturina", "Brozović", "Livaković", "Perišić", "Kramarić", "Oršić", "Vlašić"],
                           ["Dinamo Zagreb", "Hajduk Split", "Real Madrid", "Inter"]),
            ["Ireland"] = (["Aidan", "Callum", "Cillian", "Declan", "Evan", "Sean", "Conor", "Liam", "Finn", "Eoin"],
                           ["Ferguson", "O'Brien", "Murphy", "Byrne", "Kelleher", "Cullen", "Collins", "Walsh", "Doyle", "Brennan"],
                           ["Man Utd", "Celtic", "Liverpool", "Aston Villa"]),
            ["Sweden"] = (["Viktor", "Alexander", "Lucas", "Emil", "Hugo", "Sebastian", "Isak", "Linus", "Erik", "Oskar"],
                          ["Gyökeres", "Bergvall", "Larsson", "Lindelöf", "Forsberg", "Kulusevski", "Karlsson", "Eriksson", "Nilsson", "Holm"],
                          ["Malmö FF", "AIK", "Milan", "Arsenal"]),
            ["Denmark"] = (["Kasper", "Mikkel", "Christian", "Rasmus", "Jonas", "Mads", "Andreas", "Victor", "Jeppe", "Frederik"],
                           ["Eriksen", "Højlund", "Christensen", "Damsgaard", "Jensen", "Nielsen", "Møller", "Lindstrøm", "Nørgaard", "Olsen"],
                           ["FC København", "Man Utd", "Milan", "Barcelona"]),
            ["Uruguay"] = (["Federico", "Rodrigo", "Lautaro", "Benjamín", "Facundo", "Maximiliano", "Nicolás", "Darwin", "Matías", "Luciano"],
                           ["Valverde", "Bentancur", "Araújo", "Pellistri", "Ugarte", "Giménez", "Núñez", "Torres", "Olivera", "Cabrera"],
                           ["Peñarol", "Nacional", "Barcelona", "Real Madrid", "Liverpool"]),
            ["Ukraine"] = (["Oleksandr", "Artem", "Mykhailo", "Georgiy", "Illya", "Vitalii", "Taras", "Andriy", "Viktor", "Bohdan"],
                           ["Zabarnyi", "Sudakov", "Zinchenko", "Tsygankov", "Dovbyk", "Shaparenko", "Bondar", "Trubin", "Mykolenko", "Yarmolenko"],
                           ["Dynamo Kyiv", "Shakhtar", "Milan", "Arsenal", "Chelsea"]),
            ["Ivory Coast"] = (["Isaac", "Yann", "Franck", "Simon", "Karim", "Oumar", "Wilfried", "Ibrahim", "Sébastien", "Jean"],
                               ["Kessié", "Diomandé", "Adingra", "Sangaré", "Boli", "Kossounou", "Fofana", "Konan", "Doumbia", "Traoré"],
                               ["Chelsea", "ASEC Mimosas", "Sporting CP", "Milan"]),
            ["Cameroon"] = (["Etienne", "André", "Bryan", "Carlos", "Samuel", "Vincent", "Frank", "Nouhou", "Eric", "Georges"],
                            ["Onana", "Mbeumo", "Baleba", "Anguissa", "Aboubakar", "Bassogog", "Ngadeu", "Kameni", "Tolo", "N'Koulou"],
                            ["Barcelona", "Inter", "Man Utd", "Napoli"]),
            ["Russia"] = (["Alexei", "Dmitri", "Nikita", "Sergei", "Ivan", "Matvei", "Arsen", "Maksim", "Kirill", "Daniil"],
                          ["Golovin", "Zakharyan", "Safonov", "Miranchuk", "Sokolov", "Smirnov", "Kuznetsov", "Petrov", "Volkov", "Lebedev"],
                          ["Dynamo Moscow", "CSKA Moscow", "Arsenal", "Monaco"]),
        };

    static readonly string[] FallbackNations = [.. CulturePools.Keys];

    public static IReadOnlyList<NewgenEntry> GenerateBatch(NewgenBatchOptions options, DateOnly gameDate)
    {
        int count = Math.Clamp(options.Count, 1, 500);
        int descendantCount = (int)Math.Round(count * Math.Clamp(options.LegendDescendantPct, 0, 100) / 100.0);
        var rng = options.Seed is { } s ? new Random(s) : new Random();

        var legendsPool = string.IsNullOrWhiteSpace(options.NationFilter)
            ? LegendCatalog.All.ToArray()
            : LegendCatalog.All.Where(l => string.Equals(l.NationalityName, options.NationFilter, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (legendsPool.Length == 0) legendsPool = [.. LegendCatalog.All];

        // Shuffle legend blueprints so each batch draws diversely across all 64 Legends
        for (int i = legendsPool.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (legendsPool[i], legendsPool[j]) = (legendsPool[j], legendsPool[i]);
        }

        var usedFullNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<NewgenEntry>(count);
        for (int i = 0; i < count; i++)
        {
            bool isDescendant = i < descendantCount;
            var legend = isDescendant ? legendsPool[i % legendsPool.Length] : null;
            list.Add(BuildSingleNewgen(200_000_001 + i, gameDate, options, legend, rng, usedFullNames));
        }

        // Fisher-Yates shuffle so descendants blend organically across the database
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    static NewgenEntry BuildSingleNewgen(
        int id,
        DateOnly gameDate,
        NewgenBatchOptions opt,
        LegendTemplate? legend,
        Random rng,
        HashSet<string> usedFullNames)
    {
        int age = rng.Next(Math.Min(opt.MinAge, opt.MaxAge), Math.Max(opt.MinAge, opt.MaxAge) + 1);
        var dob = gameDate.AddYears(-age).AddDays(-rng.Next(0, 360));

        string nation = legend?.NationalityName
            ?? (!string.IsNullOrWhiteSpace(opt.NationFilter) ? opt.NationFilter! : FallbackNations[rng.Next(FallbackNations.Length)]);

        string poolKey = string.Equals(nation, "Netherlands", StringComparison.OrdinalIgnoreCase) ? "Holland" : nation;
        var culture = CulturePools.TryGetValue(poolKey, out var cp) ? cp : CulturePools["Italy"];

        string first = "";
        string last = "";
        for (int attempt = 0; attempt < 36; attempt++)
        {
            if (legend is not null)
            {
                first = attempt < legend.HeirFirstNames.Count
                    ? legend.HeirFirstNames[(attempt + rng.Next(legend.HeirFirstNames.Count)) % legend.HeirFirstNames.Count]
                    : culture.First[rng.Next(culture.First.Length)];
                last = legend.LegacySurname;
            }
            else
            {
                var c = attempt < 24
                    ? culture
                    : CulturePools[FallbackNations[rng.Next(FallbackNations.Length)]];
                first = c.First[rng.Next(c.First.Length)];
                last = c.Last[rng.Next(c.Last.Length)];
            }

            if (usedFullNames.Add($"{first} {last}".Trim()))
                break;
        }

        string club = legend is not null && rng.Next(100) < 70
            ? legend.FavouredClub
            : culture.Clubs[rng.Next(culture.Clubs.Length)];

        WonderkidTier tier = legend is not null
            ? RollDescendantTier(opt.GoldenEraDistribution, rng)
            : RollOrganicTier(opt.GoldenEraDistribution, rng);

        var spec = WonderkidTierCatalog.Get(tier);
        short pa = (short)rng.Next(spec.PaMin, spec.PaMax + 1);
        short ca = (short)rng.Next(spec.YouthCaMin, Math.Min(pa, spec.YouthCaMax) + 1);

        PositionSlot primaryPos = legend?.PrimaryPosition ?? Enum.GetValues<PositionSlot>()[rng.Next(14)];
        int height = legend is not null
            ? Math.Clamp(legend.TypicalHeightCm + rng.Next(-4, 5), 163, 202)
            : (primaryPos == PositionSlot.Goalkeeper ? rng.Next(186, 198) : rng.Next(170, 190));

        var entry = new NewgenEntry
        {
            Id = id,
            FirstName = first,
            LastName = last,
            DateOfBirth = dob,
            HeightCm = height,
            NationalityName = nation,
            SuggestedClubName = club,
            Tier = tier,
            Ca = ca,
            Pa = pa,
            PrimaryPosition = primaryPos,
            IsLegendDescendant = legend is not null,
            ParentLegendKey = legend?.Key,
            ParentLegendName = legend?.Name,
            RelationshipLabelVi = legend is not null ? $"{legend.RelationPrefixVi} {legend.Name}" : null,
            RelationshipLabelEn = legend is not null ? $"{legend.RelationPrefixEn} {legend.Name}" : null,
            FavouredClubName = legend?.FavouredClub,
            BackstoryVi = legend is not null
                ? legend.BackstoryVi
                : $"Tài năng trẻ tự đào tạo nổi bật trưởng thành từ lò {club} ({nation}).",
            BackstoryEn = legend is not null
                ? legend.BackstoryEn
                : $"Homegrown academy prospect rising through the ranks at {club} ({nation}).",
        };

        // Populate positions & baseline attributes + apply WonderkidForge with optional Legend DNA
        var tempPlayer = entry.ToPlayerEntity();
        for (int i = 0; i < tempPlayer.Positions.Length; i++)
            tempPlayer.Positions[i] = 1;
        tempPlayer.Positions[(int)primaryPos] = 20;
        if (legend is not null)
        {
            foreach (var sp in legend.SecondaryPositions)
                tempPlayer.Positions[(int)sp] = (byte)rng.Next(14, 18);
        }
        foreach (Attr a in EnumCatalog.StandardPlayerAttrs)
            tempPlayer.SetAttr(a, (byte)rng.Next(8, 13));
        if (primaryPos == PositionSlot.Goalkeeper)
        {
            foreach (Attr a in EnumCatalog.GoalkeeperAttrs)
                tempPlayer.SetAttr(a, (byte)rng.Next(10, 14));
        }
        tempPlayer.SetAttr(Attr.RightFoot, legend is not null ? legend.RightFoot : (byte)rng.Next(15, 21));
        tempPlayer.SetAttr(Attr.LeftFoot, legend is not null ? legend.LeftFoot : (byte)rng.Next(8, 15));
        tempPlayer.SetAttr(Attr.Versatility, (byte)rng.Next(10, 16));
        tempPlayer.SetAttr(Attr.Dirtiness, (byte)rng.Next(4, 11));
        for (int i = 0; i < tempPlayer.Personality.Length; i++)
        {
            if (tempPlayer.Personality[i] == 0)
                tempPlayer.Personality[i] = (byte)rng.Next(9, 15);
        }

        WonderkidForge.ApplyToPlayer(
            tempPlayer,
            new MakeWonderkidOptions(
                Tier: tier,
                LegendKey: legend?.Key,
                KeepOriginalPositions: true,
                ApplyTraits: legend is not null || rng.Next(100) < 55,
                OptimizePersonality: legend is not null || tier >= WonderkidTier.B,
                TwoFooted: false,
                ImmediateStarterCa: false),
            null, null, rng);

        short ageCaCap = age switch
        {
            <= 15 => 132,
            16 => 144,
            17 => 156,
            _ => 168,
        };
        if (tempPlayer.Ca > ageCaCap)
        {
            tempPlayer.Ca = Math.Min(tempPlayer.Pa, ageCaCap);
            bool isGk = primaryPos == PositionSlot.Goalkeeper;
            var trimPool = EnumCatalog.StandardPlayerAttrs
                .Concat(isGk ? EnumCatalog.GoalkeeperAttrs : [])
                .Where(a => a is not (Attr.Determination or Attr.NaturalFitness))
                .Distinct()
                .ToArray();
            for (int step = 0; step < 90 && AttributeStudioEngine.EstimateRecommendedCa(tempPlayer) > tempPlayer.Ca + 5; step++)
            {
                Attr? high = trimPool
                    .Where(a => tempPlayer.GetAttr(a) > 13)
                    .OrderByDescending(a => tempPlayer.GetAttr(a))
                    .Cast<Attr?>()
                    .FirstOrDefault();
                if (high is null) break;
                tempPlayer.SetAttr(high.Value, (byte)(tempPlayer.GetAttr(high.Value) - 1));
            }
        }

        for (int i = 0; i < tempPlayer.Positions.Length; i++)
            tempPlayer.Positions[i] = Math.Max((byte)1, tempPlayer.Positions[i]);
        for (int i = 0; i < tempPlayer.Personality.Length; i++)
            tempPlayer.Personality[i] = Math.Max((byte)1, tempPlayer.Personality[i]);
        bool ngIsGk = entry.PrimaryPosition == PositionSlot.Goalkeeper;
        foreach (Attr a in Enum.GetValues<Attr>())
        {
            if (tempPlayer.GetAttr(a) == 0)
            {
                byte fill = !ngIsGk && EnumCatalog.CategoryOf(a) == AttrCategory.Goalkeeping
                    ? (byte)rng.Next(1, 5)
                    : ngIsGk && a is Attr.Finishing or Attr.Heading or Attr.Marking or Attr.Tackling or Attr.Dribbling or Attr.Crossing or Attr.LongShots
                        ? (byte)rng.Next(2, 7)
                        : (byte)rng.Next(7, 13);
                tempPlayer.SetAttr(a, fill);
            }
        }

        entry.Positions = tempPlayer.Positions;
        entry.Attributes = tempPlayer.Attributes;
        entry.Personality = tempPlayer.Personality;
        entry.Traits = tempPlayer.Traits;
        entry.Ca = tempPlayer.Ca;
        entry.Pa = tempPlayer.Pa;
        entry.HomeRep = tempPlayer.HomeRep;
        entry.CurrentRep = tempPlayer.CurrentRep;
        entry.WorldRep = tempPlayer.WorldRep;
        return entry;
    }

    static WonderkidTier RollDescendantTier(bool goldenEra, Random rng)
    {
        int r = rng.Next(100);
        if (goldenEra)
        {
            return r switch
            {
                < 20 => WonderkidTier.SS,
                < 55 => WonderkidTier.S,
                < 85 => WonderkidTier.A,
                _ => WonderkidTier.B,
            };
        }
        return r switch
        {
            < 8 => WonderkidTier.SS,
            < 28 => WonderkidTier.S,
            < 62 => WonderkidTier.A,
            < 88 => WonderkidTier.B,
            _ => WonderkidTier.C,
        };
    }

    static WonderkidTier RollOrganicTier(bool goldenEra, Random rng)
    {
        int r = rng.Next(100);
        if (goldenEra)
        {
            return r switch
            {
                < 8 => WonderkidTier.SS,
                < 28 => WonderkidTier.S,
                < 60 => WonderkidTier.A,
                < 88 => WonderkidTier.B,
                _ => WonderkidTier.C,
            };
        }
        return r switch
        {
            < 3 => WonderkidTier.SS,
            < 14 => WonderkidTier.S,
            < 38 => WonderkidTier.A,
            < 72 => WonderkidTier.B,
            _ => WonderkidTier.C,
        };
    }

    /// <summary>
    /// Maps generated Newgen entries onto youth/reserve players in the active save and writes their stats cleanly
    /// via <see cref="TransactionLedger"/>. Prioritizes the selected club first, then matching nations/youth players.
    /// </summary>
    public static NewgenInjectResult InjectIntoLiveYouth(
        IReadOnlyList<NewgenEntry> entries,
        WorldSnapshot world,
        int targetClubId,
        Fm27LiveSession? liveSession = null,
        TransactionLedger? ledger = null,
        int maxCount = 25)
    {
        if (entries.Count == 0 || world.Players.Count == 0)
            return new NewgenInjectResult(0, entries.Count, []);

        var refDate = world.GameDate;
        int limit = Math.Clamp(maxCount, 1, entries.Count);
        bool hasClubPlayers = world.Players.Any(p => p.ClubId > 0);
        var orderedPool = world.Players
            .Where(p => !hasClubPlayers || p.ClubId > 0)
            .OrderBy(p => p.ClubId == targetClubId ? 0 : 1)
            .ThenBy(p => p.AgeAt(refDate) <= 21 ? 0 : 1)
            .ThenBy(p => p.Pa)
            .ThenBy(p => p.Ca)
            .ToArray();

        int injected = 0;
        var mapped = new List<string>(limit);
        var mappings = new List<NewgenInjectMapping>(limit);
        var usedIds = new HashSet<int>();
        ledger?.BeginBatch();
        try
        {
            for (int i = 0; i < entries.Count && injected < limit; i++)
            {
                var ng = entries[i];
                bool ngIsGk = ng.PrimaryPosition == PositionSlot.Goalkeeper;
                var host = orderedPool.FirstOrDefault(p =>
                    !usedIds.Contains(p.Id)
                    && (p.GetPos(PositionSlot.Goalkeeper) >= 15) == ngIsGk
                    && ((liveSession is not null && ledger is not null) || (p.Address < 0x10000 && p.PersonSubobjectAddress < 0x10000)));
                if (host is null) continue;
                usedIds.Add(host.Id);

                bool hostIsGk = host.GetPos(PositionSlot.Goalkeeper) >= 15;
                bool anyWritten = false;
                if (liveSession is not null && ledger is not null)
                {
                    if (liveSession.WritePlayerAbilities(host, ledger, ng.Ca, ng.Pa)) anyWritten = true;
                    if (ngIsGk == hostIsGk)
                    {
                        for (int s = 0; s < ng.Positions.Length; s++)
                        {
                            if (liveSession.WritePlayerPosition(host, ledger, (PositionSlot)s, Math.Max((byte)1, ng.Positions[s])))
                                anyWritten = true;
                        }
                    }
                    foreach (Attr a in Enum.GetValues<Attr>())
                    {
                        if (ng.Attributes[(int)a] == 0) continue;
                        if (WonderkidForge.ShouldSkipAttrForRole(a, hostIsGk)) continue;
                        if (liveSession.WritePlayerField(host, ledger, a, ng.Attributes[(int)a]))
                            anyWritten = true;
                    }
                    foreach (PersonalityTrait pt in Enum.GetValues<PersonalityTrait>())
                    {
                        if (ng.Personality[(int)pt] > 0 && liveSession.WritePlayerPersonality(host, ledger, pt, ng.Personality[(int)pt]))
                            anyWritten = true;
                    }
                    if (liveSession.WritePlayerTraits(host, ledger, ng.Traits))
                        anyWritten = true;
                    short targetHome = Math.Max(host.HomeRep, ng.HomeRep > 0 ? ng.HomeRep : (short)Math.Clamp(ng.Ca * 42, 3200, 7500));
                    short targetCur = Math.Max(host.CurrentRep, ng.CurrentRep > 0 ? ng.CurrentRep : (short)Math.Clamp(ng.Ca * 40, 3000, 7200));
                    short targetWorld = Math.Max(host.WorldRep, ng.WorldRep > 0 ? ng.WorldRep : (short)Math.Clamp(ng.Ca * 34, 2400, 6500));
                    if (liveSession.WritePlayerReputation(host, ledger, targetHome, targetCur, targetWorld))
                        anyWritten = true;
                }
                else
                {
                    short caBefore = host.Ca;
                    short paBefore = host.Pa;
                    short hRepBefore = host.HomeRep;
                    short cRepBefore = host.CurrentRep;
                    short wRepBefore = host.WorldRep;
                    byte[] posSnap = (byte[])host.Positions.Clone();
                    byte[] attrSnap = (byte[])host.Attributes.Clone();
                    byte[] persSnap = (byte[])host.Personality.Clone();
                    TraitFlag traitsBefore = host.Traits;

                    host.Ca = ng.Ca;
                    host.Pa = ng.Pa;
                    host.HomeRep = Math.Max(host.HomeRep, ng.HomeRep > 0 ? ng.HomeRep : (short)Math.Clamp(ng.Ca * 42, 3200, 7500));
                    host.CurrentRep = Math.Max(host.CurrentRep, ng.CurrentRep > 0 ? ng.CurrentRep : (short)Math.Clamp(ng.Ca * 40, 3000, 7200));
                    host.WorldRep = Math.Max(host.WorldRep, ng.WorldRep > 0 ? ng.WorldRep : (short)Math.Clamp(ng.Ca * 34, 2400, 6500));
                    if (ngIsGk == hostIsGk)
                        Array.Copy(ng.Positions, host.Positions, 14);
                    foreach (Attr a in Enum.GetValues<Attr>())
                    {
                        if (!WonderkidForge.ShouldSkipAttrForRole(a, hostIsGk) && ng.Attributes[(int)a] > 0)
                            host.SetAttr(a, ng.Attributes[(int)a]);
                    }
                    Array.Copy(ng.Personality, host.Personality, 8);
                    host.Traits = ng.Traits;
                    anyWritten = true;

                    if (ledger is not null)
                    {
                        short hRepAfter = host.HomeRep;
                        short cRepAfter = host.CurrentRep;
                        short wRepAfter = host.WorldRep;
                        byte[] posAfter = (byte[])host.Positions.Clone();
                        byte[] attrAfter = (byte[])host.Attributes.Clone();
                        byte[] persAfter = (byte[])host.Personality.Clone();
                        ledger.Record(
                            ((ulong)(uint)host.Id << 16) | 0xA2u,
                            [0],
                            [1],
                            $"{host.DisplayName} <- DNA Newgen {ng.FullName} (CA {caBefore}->{ng.Ca}, PA {paBefore}->{ng.Pa})",
                            onUndo: () =>
                            {
                                host.Ca = caBefore;
                                host.Pa = paBefore;
                                host.HomeRep = hRepBefore;
                                host.CurrentRep = cRepBefore;
                                host.WorldRep = wRepBefore;
                                Array.Copy(posSnap, host.Positions, 14);
                                Array.Copy(attrSnap, host.Attributes, 54);
                                Array.Copy(persSnap, host.Personality, 8);
                                host.Traits = traitsBefore;
                            },
                            onRedo: () =>
                            {
                                host.Ca = ng.Ca;
                                host.Pa = ng.Pa;
                                host.HomeRep = hRepAfter;
                                host.CurrentRep = cRepAfter;
                                host.WorldRep = wRepAfter;
                                Array.Copy(posAfter, host.Positions, 14);
                                Array.Copy(attrAfter, host.Attributes, 54);
                                Array.Copy(persAfter, host.Personality, 8);
                                host.Traits = ng.Traits;
                            },
                            isRamBacked: false);
                    }
                }

                if (!anyWritten) continue;
                string relTag = ng.IsLegendDescendant ? $" [{ng.RelationshipLabelVi ?? ng.ParentLegendName}]" : "";
                string summary = $"{host.DisplayName} ({host.ClubName}) ← {ng.FullName}{relTag}";
                mapped.Add(summary);
                mappings.Add(new NewgenInjectMapping(host, ng, summary));
                injected++;
            }
        }
        finally
        {
            ledger?.EndBatch();
        }
        return new NewgenInjectResult(injected, entries.Count, mapped, mappings);
    }

    public static string ExportFmEditorXml(IReadOnlyList<NewgenEntry> entries, DateOnly gameDate)
    {
        var dbChanges = new XElement("list", new XAttribute("id", "db_changes"));
        foreach (var e in entries)
        {
            var rec = new XElement("record",
                new XComment(e.IsLegendDescendant
                    ? $"Legend Descendant: {e.FullName} | {e.RelationshipLabelEn} | Club: {e.SuggestedClubName} | Traits: {e.Traits}"
                    : $"Newgen: {e.FullName} | Tier {e.Tier} | Club: {e.SuggestedClubName}"),
                new XElement("unsigned", new XAttribute("id", "database_table_type"), new XAttribute("value", "1")),
                new XElement("large", new XAttribute("id", "db_unique_id"), new XAttribute("value", e.Id.ToString(CultureInfo.InvariantCulture))),
                new XElement("string", new XAttribute("id", "first_name"), new XAttribute("value", e.FirstName)),
                new XElement("string", new XAttribute("id", "last_name"), new XAttribute("value", e.LastName)),
                new XElement("string", new XAttribute("id", "nationality"), new XAttribute("value", e.NationalityName)),
                new XElement("string", new XAttribute("id", "club_hint"), new XAttribute("value", e.SuggestedClubName)),
                new XElement("date", new XAttribute("id", "date_of_birth"),
                    new XAttribute("day", e.DateOfBirth.Day),
                    new XAttribute("month", e.DateOfBirth.Month),
                    new XAttribute("year", e.DateOfBirth.Year),
                    new XAttribute("age", e.AgeAt(gameDate))),
                new XElement("integer", new XAttribute("id", "height"), new XAttribute("value", e.HeightCm)),
                new XElement("integer", new XAttribute("id", "current_ability"), new XAttribute("value", e.Ca)),
                new XElement("integer", new XAttribute("id", "potential_ability"), new XAttribute("value", e.Pa)),
                new XElement("integer", new XAttribute("id", "home_reputation"), new XAttribute("value", e.HomeRep > 0 ? e.HomeRep : e.Ca * 42)),
                new XElement("integer", new XAttribute("id", "current_reputation"), new XAttribute("value", e.CurrentRep > 0 ? e.CurrentRep : e.Ca * 40)),
                new XElement("integer", new XAttribute("id", "world_reputation"), new XAttribute("value", e.WorldRep > 0 ? e.WorldRep : e.Ca * 34)),
                new XElement("string", new XAttribute("id", "primary_position"), new XAttribute("value", e.PosCode)),
                new XElement("string", new XAttribute("id", "career_backstory"), new XAttribute("value", e.BackstoryEn)),
                new XElement("unsigned", new XAttribute("id", "preferred_moves_mask"), new XAttribute("value", ((ulong)e.Traits).ToString(CultureInfo.InvariantCulture))));

            if (e.IsLegendDescendant)
            {
                rec.Add(new XElement("record", new XAttribute("id", "legend_lineage"),
                    new XElement("string", new XAttribute("id", "legend_key"), new XAttribute("value", e.ParentLegendKey ?? "")),
                    new XElement("string", new XAttribute("id", "legend_name"), new XAttribute("value", e.ParentLegendName ?? "")),
                    new XElement("string", new XAttribute("id", "relationship"), new XAttribute("value", e.RelationshipLabelEn ?? "")),
                    new XElement("string", new XAttribute("id", "favoured_club"), new XAttribute("value", e.FavouredClubName ?? "")),
                    new XElement("string", new XAttribute("id", "backstory"), new XAttribute("value", e.BackstoryEn))));
            }

            dbChanges.Add(rec);
        }

        var root = new XElement("record",
            new XElement("string", new XAttribute("id", "generator"), new XAttribute("value", "ShinryoFM27-Origin Newgen Legacy Studio")),
            new XElement("integer", new XAttribute("id", "version"), new XAttribute("value", "1")),
            dbChanges);

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        return doc.ToString();
    }

    public static string ExportJson(IReadOnlyList<NewgenEntry> entries, DateOnly gameDate)
    {
        var arr = new JsonArray();
        foreach (var e in entries)
        {
            arr.Add((JsonNode)SerializeEntry(e, gameDate));
        }
        return new JsonObject
        {
            ["exportedAt"] = DateTimeOffset.UtcNow.ToString("O"),
            ["total"] = entries.Count,
            ["legendDescendants"] = entries.Count(x => x.IsLegendDescendant),
            ["newgens"] = arr,
        }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    internal static JsonObject SerializeEntry(NewgenEntry e, DateOnly? refDate = null)
    {
        var posArr = new JsonArray();
        foreach (byte b in e.Positions) posArr.Add((JsonNode)JsonValue.Create((int)b)!);
        var attrArr = new JsonArray();
        foreach (byte b in e.Attributes) attrArr.Add((JsonNode)JsonValue.Create((int)b)!);
        var persArr = new JsonArray();
        foreach (byte b in e.Personality) persArr.Add((JsonNode)JsonValue.Create((int)b)!);

        var obj = new JsonObject
        {
            ["id"] = e.Id,
            ["firstName"] = e.FirstName,
            ["lastName"] = e.LastName,
            ["dob"] = e.DateOfBirth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["heightCm"] = e.HeightCm,
            ["nation"] = e.NationalityName,
            ["club"] = e.SuggestedClubName,
            ["tier"] = e.Tier.ToString(),
            ["ca"] = e.Ca,
            ["pa"] = e.Pa,
            ["homeRep"] = e.HomeRep,
            ["currentRep"] = e.CurrentRep,
            ["worldRep"] = e.WorldRep,
            ["primaryPos"] = (int)e.PrimaryPosition,
            ["positions"] = posArr,
            ["attributes"] = attrArr,
            ["personality"] = persArr,
            ["traitsMask"] = ((ulong)e.Traits).ToString(CultureInfo.InvariantCulture),
            ["isLegendDescendant"] = e.IsLegendDescendant,
            ["parentLegendKey"] = e.ParentLegendKey ?? "",
            ["parentLegendName"] = e.ParentLegendName ?? "",
            ["relationshipVi"] = e.RelationshipLabelVi ?? "",
            ["relationshipEn"] = e.RelationshipLabelEn ?? "",
            ["favouredClub"] = e.FavouredClubName ?? "",
            ["backstoryVi"] = e.BackstoryVi,
            ["backstoryEn"] = e.BackstoryEn,
        };
        if (refDate is { } d) obj["age"] = e.AgeAt(d);
        return obj;
    }

    internal static NewgenEntry? DeserializeEntry(JsonObject o)
    {
        try
        {
            var e = new NewgenEntry
            {
                Id = o["id"]?.GetValue<int>() ?? 0,
                FirstName = o["firstName"]?.GetValue<string>() ?? "",
                LastName = o["lastName"]?.GetValue<string>() ?? "",
                DateOfBirth = DateOnly.TryParse(o["dob"]?.GetValue<string>(), out var dt) ? dt : new DateOnly(2009, 5, 1),
                HeightCm = o["heightCm"]?.GetValue<int>() ?? 180,
                NationalityName = o["nation"]?.GetValue<string>() ?? "",
                SuggestedClubName = o["club"]?.GetValue<string>() ?? "",
                Tier = Enum.TryParse<WonderkidTier>(o["tier"]?.GetValue<string>(), out var t) ? t : WonderkidTier.B,
                Ca = (short)(o["ca"]?.GetValue<int>() ?? 100),
                Pa = (short)(o["pa"]?.GetValue<int>() ?? 150),
                HomeRep = (short)(o["homeRep"]?.GetValue<int>() ?? 0),
                CurrentRep = (short)(o["currentRep"]?.GetValue<int>() ?? 0),
                WorldRep = (short)(o["worldRep"]?.GetValue<int>() ?? 0),
                PrimaryPosition = (PositionSlot)(o["primaryPos"]?.GetValue<int>() ?? 8),
                IsLegendDescendant = o["isLegendDescendant"]?.GetValue<bool>() ?? false,
                ParentLegendKey = o["parentLegendKey"]?.GetValue<string>() is { Length: > 0 } pk ? pk : null,
                ParentLegendName = o["parentLegendName"]?.GetValue<string>() is { Length: > 0 } pn ? pn : null,
                RelationshipLabelVi = o["relationshipVi"]?.GetValue<string>() is { Length: > 0 } rv ? rv : null,
                RelationshipLabelEn = o["relationshipEn"]?.GetValue<string>() is { Length: > 0 } re ? re : null,
                FavouredClubName = o["favouredClub"]?.GetValue<string>() is { Length: > 0 } fc ? fc : null,
                BackstoryVi = o["backstoryVi"]?.GetValue<string>() ?? "",
                BackstoryEn = o["backstoryEn"]?.GetValue<string>() ?? "",
            };
            if (ulong.TryParse(o["traitsMask"]?.GetValue<string>(), out ulong mask)) e.Traits = (TraitFlag)mask;
            var posArr = (o["positions"] as JsonArray ?? []).ToArray();
            for (int i = 0; i < Math.Min(14, posArr.Length); i++) e.Positions[i] = (byte)(posArr[i]?.GetValue<int>() ?? 1);
            var attrArr = (o["attributes"] as JsonArray ?? []).ToArray();
            for (int i = 0; i < Math.Min(54, attrArr.Length); i++) e.Attributes[i] = (byte)(attrArr[i]?.GetValue<int>() ?? 10);
            var persArr = (o["personality"] as JsonArray ?? []).ToArray();
            for (int i = 0; i < Math.Min(8, persArr.Length); i++) e.Personality[i] = (byte)(persArr[i]?.GetValue<int>() ?? 10);
            return e;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>Persistent local store for the user's generated Newgen & Legend Descendant database.</summary>
public sealed class NewgenDatabaseVault
{
    readonly string _filePath;
    readonly object _gate = new();

    public NewgenDatabaseVault(string? filePath = null)
    {
        _filePath = filePath ?? OriginPaths.File("newgen-database.json");
    }

    public IReadOnlyList<NewgenEntry> LoadAll()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_filePath)) return [];
                var obj = JsonNode.Parse(File.ReadAllText(_filePath, Encoding.UTF8))?.AsObject();
                var list = new List<NewgenEntry>();
                foreach (var node in (obj?["newgens"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (NewgenDatabaseGenerator.DeserializeEntry(node) is { } e)
                        list.Add(e);
                }
                return list;
            }
            catch
            {
                return [];
            }
        }
    }

    public void ReplaceAll(IEnumerable<NewgenEntry> entries)
    {
        lock (_gate)
        {
            var arr = new JsonArray();
            foreach (var e in entries)
                arr.Add((JsonNode)NewgenDatabaseGenerator.SerializeEntry(e));
            OriginPaths.WriteTextAtomic(_filePath, new JsonObject { ["newgens"] = arr }.ToJsonString(), Encoding.UTF8);
        }
    }
}
