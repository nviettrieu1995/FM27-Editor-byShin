using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;
using ShinryoOrigin.Core.Memory;

namespace ShinryoOrigin.Analytics.Roles;

public sealed record RebalanceResult(
    int PointsShifted,
    int AttrsRaised,
    int AttrsLowered,
    int RecommendedCaBefore,
    int RecommendedCaAfter);

public sealed record CloneDnaOptions(
    bool RoleKeyAttrsScaledToPa = true,
    bool HiddenMentals = true,
    bool Personality = true,
    bool NonConflictingTraits = true);

public sealed record CloneDnaResult(
    int AttrsChanged,
    int HiddenChanged,
    int PersonalityChanged,
    int TraitsAdded,
    int TraitsSkippedForConflict);

/// <summary>
/// Pure-Editor Attribute Studio: Recommended CA estimator, role-budget rebalancer,
/// surgical DNA cloning, and Live/Sandbox deterministic ledger helpers.
/// </summary>
public static class AttributeStudioEngine
{
    static readonly Attr[] LowPriorityOutfieldDonors =
    [
        Attr.LongThrows,
        Attr.Corners,
        Attr.FreeKicks,
        Attr.PenaltyTaking,
        Attr.Leadership,
        Attr.Aggression,
        Attr.Flair,
    ];

    static readonly Attr[] ProtectedCoreAttrs =
    [
        Attr.Determination,
        Attr.NaturalFitness,
        Attr.Stamina,
        Attr.WorkRate,
    ];

    public static ulong SandboxAttrKey(int playerId, Attr attr) =>
        ((ulong)(uint)playerId << 16) | (0x100u + (uint)attr);

    public static ulong SandboxPosKey(int playerId, PositionSlot slot) =>
        ((ulong)(uint)playerId << 16) | (0x200u + (uint)slot);

    public static ulong SandboxPersonalityKey(int playerId, PersonalityTrait trait) =>
        ((ulong)(uint)playerId << 16) | (0x300u + (uint)trait);

    public static ulong SandboxCaKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x401u;
    public static ulong SandboxPaKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x402u;
    public static ulong SandboxTraitsKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x403u;
    public static ulong SandboxMoraleKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x404u;
    public static ulong SandboxConditionKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x405u;
    public static ulong SandboxSharpnessKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x406u;
    public static ulong SandboxAskingPriceKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x407u;
    public static ulong SandboxHomeRepKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x408u;
    public static ulong SandboxCurrentRepKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x409u;
    public static ulong SandboxWorldRepKey(int playerId) => ((ulong)(uint)playerId << 16) | 0x40Au;

    /// <summary>
    /// Computes an FM-calibrated Recommended Current Ability (1..200) directly from visible attributes,
    /// weak foot proficiency, and natural positional versatility. Monotonic with attribute increases.
    /// </summary>
    public static int EstimateRecommendedCa(PlayerEntity p)
    {
        bool isGk = p.GetPos(PositionSlot.Goalkeeper) >= 15;
        double weightedSum = 0;
        double weightTotal = 0;

        if (isGk)
        {
            foreach (Attr a in EnumCatalog.GoalkeeperAttrs)
            {
                double w = a is Attr.Reflexes or Attr.Handling or Attr.AerialReach or Attr.CommandOfArea or Attr.OneOnOnes
                    ? 2.0
                    : (a is Attr.Communication or Attr.Kicking or Attr.Throwing or Attr.RushingOut ? 1.5 : 1.1);
                weightedSum += p.GetAttr(a) * w;
                weightTotal += w;
            }
            Attr[] gkMentalsPhys =
            [
                Attr.Agility, Attr.Anticipation, Attr.Concentration, Attr.Decisions, Attr.Positioning,
                Attr.Composure, Attr.Bravery, Attr.Acceleration, Attr.JumpingReach, Attr.Strength,
            ];
            foreach (Attr a in gkMentalsPhys)
            {
                double w = a is Attr.Agility or Attr.Anticipation or Attr.Concentration or Attr.Decisions or Attr.Positioning ? 1.65 : 1.05;
                weightedSum += p.GetAttr(a) * w;
                weightTotal += w;
            }
        }
        else
        {
            foreach (Attr a in EnumCatalog.StandardPlayerAttrs)
            {
                double w = EnumCatalog.CategoryOf(a) switch
                {
                    AttrCategory.Physical => a is Attr.Acceleration or Attr.Pace or Attr.Agility or Attr.Balance or Attr.Stamina or Attr.Strength ? 1.75 : 1.45,
                    AttrCategory.Mental => a is Attr.Anticipation or Attr.Composure or Attr.Concentration or Attr.Decisions or Attr.WorkRate or Attr.OffTheBall or Attr.Positioning or Attr.Vision ? 1.35 : 0.95,
                    _ => a is Attr.LongThrows or Attr.Corners or Attr.FreeKicks or Attr.PenaltyTaking ? 0.55 : 1.15,
                };
                weightedSum += p.GetAttr(a) * w;
                weightTotal += w;
            }
        }

        double avg = weightTotal > 0 ? weightedSum / weightTotal : 10.0;
        int weakFoot = Math.Min(p.GetAttr(Attr.LeftFoot), p.GetAttr(Attr.RightFoot));
        double weakFootBonus = isGk ? 0.0 : Math.Max(0, weakFoot - 8) * 0.45;

        int naturalPosCount = Enum.GetValues<PositionSlot>().Count(sl => p.GetPos(sl) >= 18);
        double versatilityBonus = isGk ? 0.0 : Math.Min(5.0, Math.Max(0, naturalPosCount - 1) * 1.15);

        // Smooth calibrated map: avg 6 -> ~55, avg 12 -> ~118, avg 16 -> ~162, avg 18.5 -> ~190
        double rawCa = ((avg - 1.0) / 19.0) * 194.0 + 4.0 + weakFootBonus + versatilityBonus;
        return Math.Clamp((int)Math.Round(rawCa), 1, 200);
    }

    public static bool WriteAttr(PlayerEntity p, Attr attr, byte value, Fm27LiveSession? live, TransactionLedger ledger)
    {
        byte clamped = Math.Clamp(value, (byte)1, (byte)20);
        byte oldVal = (byte)p.GetAttr(attr);
        if (oldVal == clamped) return false;

        if (live is not null && p.Address >= 0x10000)
            return live.WritePlayerField(p, ledger, attr, clamped);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        p.SetAttr(attr, clamped);
        ledger.Record(
            SandboxAttrKey(p.Id, attr),
            [oldVal],
            [clamped],
            $"{p.DisplayName}: {attr} {oldVal}->{clamped}",
            onUndo: () => p.SetAttr(attr, oldVal),
            onRedo: () => p.SetAttr(attr, clamped),
            isRamBacked: false);
        return true;
    }

    public static bool WritePersonality(PlayerEntity p, PersonalityTrait pt, byte value, Fm27LiveSession? live, TransactionLedger ledger)
    {
        byte clamped = Math.Clamp(value, (byte)1, (byte)20);
        byte oldVal = p.Personality[(int)pt];
        if (oldVal == clamped) return false;

        if (live is not null && p.Address >= 0x10000)
            return live.WritePlayerPersonality(p, ledger, pt, clamped);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        p.Personality[(int)pt] = clamped;
        ledger.Record(
            SandboxPersonalityKey(p.Id, pt),
            [oldVal],
            [clamped],
            $"{p.DisplayName}: {pt} {oldVal}->{clamped}",
            onUndo: () => p.Personality[(int)pt] = oldVal,
            onRedo: () => p.Personality[(int)pt] = clamped,
            isRamBacked: false);
        return true;
    }

    public static bool WriteTraits(PlayerEntity p, TraitFlag nextTraits, Fm27LiveSession? live, TransactionLedger ledger)
    {
        TraitFlag oldTraits = p.Traits;
        if (nextTraits == oldTraits) return false;

        if (live is not null && (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000))
            return live.WritePlayerTraits(p, ledger, nextTraits);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        p.Traits = nextTraits;
        ledger.Record(
            SandboxTraitsKey(p.Id),
            TransactionLedger.UInt64Bytes((ulong)oldTraits),
            TransactionLedger.UInt64Bytes((ulong)nextTraits),
            $"{p.DisplayName}: Traits updated",
            onUndo: () => p.Traits = oldTraits,
            onRedo: () => p.Traits = nextTraits,
            isRamBacked: false);
        return true;
    }

    public static bool WriteAbilities(PlayerEntity p, short newCa, short newPa, Fm27LiveSession? live, TransactionLedger ledger)
    {
        short oldCa = p.Ca;
        short oldPa = p.Pa;
        short ca = Math.Clamp(newCa, (short)1, (short)200);
        short pa = Math.Clamp(newPa, (short)1, (short)200);
        if (ca == oldCa && pa == oldPa) return false;

        if (live is not null && p.Address >= 0x10000)
        {
            ledger.BeginBatch();
            try
            {
                return live.WritePlayerAbilities(p, ledger, ca, pa);
            }
            finally
            {
                ledger.EndBatch();
            }
        }
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        ledger.BeginBatch();
        try
        {
            if (ca != oldCa)
            {
                p.Ca = ca;
                ledger.Record(
                    SandboxCaKey(p.Id),
                    TransactionLedger.Int16Bytes(oldCa),
                    TransactionLedger.Int16Bytes(ca),
                    $"{p.DisplayName}: CA {oldCa}->{ca}",
                    onUndo: () => p.Ca = oldCa,
                    onRedo: () => p.Ca = ca,
                    isRamBacked: false);
            }
            if (pa != oldPa)
            {
                p.Pa = pa;
                ledger.Record(
                    SandboxPaKey(p.Id),
                    TransactionLedger.Int16Bytes(oldPa),
                    TransactionLedger.Int16Bytes(pa),
                    $"{p.DisplayName}: PA {oldPa}->{pa}",
                    onUndo: () => p.Pa = oldPa,
                    onRedo: () => p.Pa = pa,
                    isRamBacked: false);
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return true;
    }

    public static bool WriteReputation(
        PlayerEntity p,
        Fm27LiveSession? live,
        TransactionLedger ledger,
        short? homeRep = null,
        short? currentRep = null,
        short? worldRep = null)
    {
        if (live is not null && p.Address >= 0x10000)
            return live.WritePlayerReputation(p, ledger, homeRep, currentRep, worldRep);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        bool changed = false;
        ledger.BeginBatch();
        try
        {
            if (homeRep is short nextHome)
            {
                short clamped = Math.Clamp(nextHome, (short)0, (short)10000);
                short oldVal = p.HomeRep;
                if (clamped != oldVal)
                {
                    p.HomeRep = clamped;
                    ledger.Record(SandboxHomeRepKey(p.Id), TransactionLedger.Int16Bytes(oldVal), TransactionLedger.Int16Bytes(clamped),
                        $"{p.DisplayName}: Home Rep {oldVal}->{clamped}", () => p.HomeRep = oldVal, () => p.HomeRep = clamped, isRamBacked: false);
                    changed = true;
                }
            }
            if (currentRep is short nextCur)
            {
                short clamped = Math.Clamp(nextCur, (short)0, (short)10000);
                short oldVal = p.CurrentRep;
                if (clamped != oldVal)
                {
                    p.CurrentRep = clamped;
                    ledger.Record(SandboxCurrentRepKey(p.Id), TransactionLedger.Int16Bytes(oldVal), TransactionLedger.Int16Bytes(clamped),
                        $"{p.DisplayName}: Current Rep {oldVal}->{clamped}", () => p.CurrentRep = oldVal, () => p.CurrentRep = clamped, isRamBacked: false);
                    changed = true;
                }
            }
            if (worldRep is short nextWorld)
            {
                short clamped = Math.Clamp(nextWorld, (short)0, (short)10000);
                short oldVal = p.WorldRep;
                if (clamped != oldVal)
                {
                    p.WorldRep = clamped;
                    ledger.Record(SandboxWorldRepKey(p.Id), TransactionLedger.Int16Bytes(oldVal), TransactionLedger.Int16Bytes(clamped),
                        $"{p.DisplayName}: World Rep {oldVal}->{clamped}", () => p.WorldRep = oldVal, () => p.WorldRep = clamped, isRamBacked: false);
                    changed = true;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return changed;
    }

    public static bool WritePosition(PlayerEntity p, PositionSlot slot, byte value, Fm27LiveSession? live, TransactionLedger ledger)
    {
        byte clamped = Math.Clamp(value, (byte)1, (byte)20);
        byte oldVal = p.Positions[(int)slot];
        if (oldVal == clamped) return false;

        if (live is not null && p.Address >= 0x10000)
            return live.WritePlayerPosition(p, ledger, slot, clamped);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        p.Positions[(int)slot] = clamped;
        ledger.Record(
            SandboxPosKey(p.Id, slot),
            [oldVal],
            [clamped],
            $"{p.DisplayName}: {slot} {oldVal}->{clamped}",
            onUndo: () => p.Positions[(int)slot] = oldVal,
            onRedo: () => p.Positions[(int)slot] = clamped,
            isRamBacked: false);
        return true;
    }

    public static bool WriteStatus(
        PlayerEntity p,
        Fm27LiveSession? live,
        TransactionLedger ledger,
        short? condition = null,
        short? sharpness = null,
        byte? morale = null,
        int? askingPriceEur = null)
    {
        if (live is not null)
            return live.WritePlayerStatus(p, ledger, condition, sharpness, morale, askingPriceEur);
        if (p.Address >= 0x10000 || p.PersonSubobjectAddress >= 0x10000)
            return false;

        bool changed = false;
        ledger.BeginBatch();
        try
        {
            if (condition is short nextCond)
            {
                short oldCond = p.Condition;
                short clamped = Math.Clamp(nextCond, (short)0, (short)10000);
                if (clamped != oldCond)
                {
                    p.Condition = clamped;
                    ledger.Record(
                        SandboxConditionKey(p.Id),
                        TransactionLedger.Int16Bytes(oldCond),
                        TransactionLedger.Int16Bytes(clamped),
                        $"{p.DisplayName}: Condition -> {clamped / 100.0:0.0}%",
                        onUndo: () => p.Condition = oldCond,
                        onRedo: () => p.Condition = clamped,
                        isRamBacked: false);
                    changed = true;
                }
            }
            if (sharpness is short nextSharp)
            {
                short oldSharp = p.MatchSharpness;
                short clamped = Math.Clamp(nextSharp, (short)0, (short)10000);
                if (clamped != oldSharp)
                {
                    p.MatchSharpness = clamped;
                    ledger.Record(
                        SandboxSharpnessKey(p.Id),
                        TransactionLedger.Int16Bytes(oldSharp),
                        TransactionLedger.Int16Bytes(clamped),
                        $"{p.DisplayName}: Sharpness -> {clamped / 100.0:0.0}%",
                        onUndo: () => p.MatchSharpness = oldSharp,
                        onRedo: () => p.MatchSharpness = clamped,
                        isRamBacked: false);
                    changed = true;
                }
            }
            if (morale is byte nextMorale)
            {
                byte oldMorale = p.Morale;
                byte clamped = Math.Clamp(nextMorale, (byte)1, (byte)20);
                if (clamped != oldMorale)
                {
                    p.Morale = clamped;
                    ledger.Record(
                        SandboxMoraleKey(p.Id),
                        [oldMorale],
                        [clamped],
                        $"{p.DisplayName}: Morale -> {clamped}",
                        onUndo: () => p.Morale = oldMorale,
                        onRedo: () => p.Morale = clamped,
                        isRamBacked: false);
                    changed = true;
                }
            }
            if (askingPriceEur is int nextPrice)
            {
                int oldPrice = p.AskingPriceEur;
                int clamped = Math.Max(0, nextPrice);
                if (clamped != oldPrice)
                {
                    p.AskingPriceEur = clamped;
                    ledger.Record(
                        SandboxAskingPriceKey(p.Id),
                        TransactionLedger.Int32Bytes(oldPrice),
                        TransactionLedger.Int32Bytes(clamped),
                        $"{p.DisplayName}: Asking Price -> €{clamped:N0}",
                        onUndo: () => p.AskingPriceEur = oldPrice,
                        onRedo: () => p.AskingPriceEur = clamped,
                        isRamBacked: false);
                    changed = true;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }
        return changed;
    }

    /// <summary>
    /// Rebalances attribute budget toward the target role's Primary (cap 19) & Secondary (cap 17) attributes
    /// by shifting surplus points from low-priority non-role attributes while preserving total balance.
    /// </summary>
    public static RebalanceResult RebalanceForRole(
        PlayerEntity player,
        RoleDefinition role,
        Fm27LiveSession? live,
        TransactionLedger ledger)
    {
        int rcaBefore = EstimateRecommendedCa(player);
        bool isGk = player.GetPos(PositionSlot.Goalkeeper) >= 15;
        var primarySet = role.Primary.ToHashSet();
        var secondarySet = role.Secondary.ToHashSet();
        var roleSet = primarySet.Concat(secondarySet).ToHashSet();
        var protectedSet = ProtectedCoreAttrs.ToHashSet();

        // Working copy of attribute values so transfers are balanced cleanly before writing once per attr
        var working = new Dictionary<Attr, int>();
        var eligiblePool = (isGk ? EnumCatalog.GoalkeeperAttrs : EnumCatalog.StandardPlayerAttrs)
            .Concat(roleSet)
            .Distinct()
            .ToArray();
        foreach (Attr a in eligiblePool)
            working[a] = player.GetAttr(a);

        // Build ordered donor list (lowest priority first, then high-surplus non-role attributes)
        var donors = new List<Attr>();
        foreach (Attr lp in LowPriorityOutfieldDonors)
        {
            if (working.ContainsKey(lp) && !roleSet.Contains(lp) && !protectedSet.Contains(lp))
                donors.Add(lp);
        }
        foreach (Attr a in (isGk ? EnumCatalog.GoalkeeperAttrs : EnumCatalog.StandardPlayerAttrs)
            .Where(x => !roleSet.Contains(x) && !protectedSet.Contains(x) && !donors.Contains(x))
            .OrderByDescending(x => working[x]))
        {
            donors.Add(a);
        }

        int shifted = 0;
        const int MaxShiftPoints = 24;
        for (int step = 0; step < MaxShiftPoints; step++)
        {
            // Pick lowest-valued role target below its cap (Primary first up to 19, then Secondary up to 17)
            Attr? targetAttr = role.Primary
                .Where(a => working.TryGetValue(a, out int cur) && cur < 19)
                .OrderBy(a => working[a])
                .Cast<Attr?>()
                .FirstOrDefault()
                ?? role.Secondary
                .Where(a => working.TryGetValue(a, out int cur) && cur < 17)
                .OrderBy(a => working[a])
                .Cast<Attr?>()
                .FirstOrDefault();

            if (targetAttr is null) break;

            // Pick highest-priority / highest-value donor above floor 7
            Attr? donorAttr = donors
                .Where(a => working.TryGetValue(a, out int cur) && cur > 7)
                .Cast<Attr?>()
                .FirstOrDefault();

            if (donorAttr is null) break;

            working[donorAttr.Value]--;
            working[targetAttr.Value]++;
            shifted++;
        }

        int raised = 0;
        int lowered = 0;
        ledger.BeginBatch();
        try
        {
            foreach (var (attr, nextVal) in working)
            {
                int origVal = player.GetAttr(attr);
                if (nextVal == origVal) continue;
                if (WriteAttr(player, attr, (byte)nextVal, live, ledger))
                {
                    if (nextVal > origVal) raised++;
                    else lowered++;
                }
            }
        }
        finally
        {
            ledger.EndBatch();
        }

        int effectiveShifted = (raised == 0 && lowered == 0) ? 0 : shifted;
        int rcaAfter = EstimateRecommendedCa(player);
        return new RebalanceResult(effectiveShifted, raised, lowered, rcaBefore, rcaAfter);
    }

    /// <summary>
    /// Surgically clones selected DNA components from source to target in a single atomic Undo/Redo batch:
    /// role key attributes scaled by target PA ratio, hidden mentals, personality, and non-conflicting traits.
    /// </summary>
    public static CloneDnaResult ClonePlayerDna(
        PlayerEntity target,
        PlayerEntity source,
        CloneDnaOptions options,
        Fm27LiveSession? live,
        TransactionLedger ledger)
    {
        if (target.Id == source.Id)
            return new CloneDnaResult(0, 0, 0, 0, 0);

        int attrsChanged = 0;
        int hiddenChanged = 0;
        int personalityChanged = 0;
        int traitsAdded = 0;
        int traitsSkipped = 0;

        ledger.BeginBatch();
        try
        {
            if (options.RoleKeyAttrsScaledToPa)
            {
                var topRole = RoleEvaluator.TopRoles(source, 1).FirstOrDefault()?.Role;
                var keyAttrs = topRole is not null
                    ? topRole.Primary.Concat(topRole.Secondary).Distinct().ToArray()
                    : EnumCatalog.StandardPlayerAttrs.Take(10).ToArray();
                double scale = Math.Clamp((double)Math.Max(target.Pa, target.Ca) / Math.Max((int)source.Pa, 100), 0.72, 1.05);

                foreach (Attr a in keyAttrs)
                {
                    if (options.Personality && a == Attr.Determination) continue;
                    byte nextVal = (byte)Math.Clamp((int)Math.Round(source.GetAttr(a) * scale), 1, 20);
                    if (WriteAttr(target, a, nextVal, live, ledger))
                        attrsChanged++;
                }
            }

            if (options.HiddenMentals)
            {
                foreach (Attr ha in EnumCatalog.HiddenAttrs)
                {
                    byte nextVal = (byte)Math.Clamp(source.GetAttr(ha), 1, 20);
                    if (WriteAttr(target, ha, nextVal, live, ledger))
                        hiddenChanged++;
                }
            }

            if (options.Personality)
            {
                foreach (PersonalityTrait pt in Enum.GetValues<PersonalityTrait>())
                {
                    byte nextVal = Math.Clamp(source.Personality[(int)pt], (byte)1, (byte)20);
                    if (WritePersonality(target, pt, nextVal, live, ledger))
                        personalityChanged++;
                }
                if (WriteAttr(target, Attr.Determination, (byte)Math.Clamp(source.GetAttr(Attr.Determination), 1, 20), live, ledger))
                    personalityChanged++;
            }

            if (options.NonConflictingTraits)
            {
                TraitFlag running = target.Traits;
                foreach (TraitFlag tr in source.OwnedTraits())
                {
                    if ((running & tr) == tr) continue;
                    bool clashes = TraitFitEngine.MutuallyExclusivePartners(tr)
                        .Any(ex => (running & ex) == ex);
                    if (clashes)
                    {
                        traitsSkipped++;
                        continue;
                    }
                    running |= tr;
                    traitsAdded++;
                }
                if (running != target.Traits && !WriteTraits(target, running, live, ledger))
                    traitsAdded = 0;
            }
        }
        finally
        {
            ledger.EndBatch();
        }

        return new CloneDnaResult(attrsChanged, hiddenChanged, personalityChanged, traitsAdded, traitsSkipped);
    }
}
