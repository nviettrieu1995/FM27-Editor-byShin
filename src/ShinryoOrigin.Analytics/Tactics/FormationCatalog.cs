using System.IO.Compression;
using System.Text;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Tactics;

public enum PitchLine { Goalkeeper, Defence, Midfield, Attack }

public sealed record FormationSlot(
    int Index,
    string Label,
    PositionSlot Position,
    PitchLine Line,
    RoleDefinition DefaultRole,
    double PitchX,
    double PitchY);

public sealed record FormationTemplate(string Name, IReadOnlyList<FormationSlot> Slots);

public sealed record FmfProbeResult(
    string? FormationName,
    TacticalPresetKind? Preset,
    string FileName,
    TeamMentality? Mentality = null,
    bool WasZlibDecompressed = false,
    string? MappedFromAlias = null)
{
    public bool HasDetectedHint => FormationName is not null || Preset is not null || Mentality is not null;
}

/// <summary>All 12 official FM27 formations with normalized pitch coordinates (0..1) and default roles.</summary>
public static class FormationCatalog
{
    static RoleDefinition Role(string shortOrKey) => RoleCatalog.Find(shortOrKey) ?? RoleCatalog.All[0];

    static FormationSlot S(int idx, string label, PositionSlot pos, PitchLine line, string roleKey, double x, double y) =>
        new(idx, label, pos, line, Role(roleKey), x, y);

    public static IReadOnlyList<FormationTemplate> All { get; } =
    [
        new("4-2-3-1", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_S", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "WB_S", 0.14, 0.71),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "FB_S", 0.86, 0.71),
            S(5, "DML", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "DLP_D", 0.36, 0.54),
            S(6, "DMR", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "VOL_S", 0.64, 0.54),
            S(7, "AML", PositionSlot.AttackingMidLeft, PitchLine.Attack, "IF_A", 0.17, 0.30),
            S(8, "AMC", PositionSlot.AttackingMidCentral, PitchLine.Attack, "AP_S", 0.50, 0.31),
            S(9, "AMR", PositionSlot.AttackingMidRight, PitchLine.Attack, "IW_S", 0.83, 0.30),
            S(10, "ST", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.50, 0.12),
        ]),
        new("4-3-3", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_S", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "WB_S", 0.14, 0.71),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "IWB_S", 0.86, 0.71),
            S(5, "DM", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "DLP_D", 0.50, 0.55),
            S(6, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "MEZ_S", 0.31, 0.41),
            S(7, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.69, 0.41),
            S(8, "AML", PositionSlot.AttackingMidLeft, PitchLine.Attack, "IF_A", 0.18, 0.22),
            S(9, "AMR", PositionSlot.AttackingMidRight, PitchLine.Attack, "W_A", 0.82, 0.22),
            S(10, "ST", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.50, 0.12),
        ]),
        new("3-4-3", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_D", 0.50, 0.90),
            S(1, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "WCB_S", 0.23, 0.72),
            S(2, "DCC", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_Co", 0.50, 0.74),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "WCB_D", 0.77, 0.72),
            S(4, "WBL", PositionSlot.WingBackLeft, PitchLine.Midfield, "CWB_S", 0.12, 0.49),
            S(5, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "DLP_D", 0.38, 0.50),
            S(6, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.62, 0.50),
            S(7, "WBR", PositionSlot.WingBackRight, PitchLine.Midfield, "WB_S", 0.88, 0.49),
            S(8, "AML", PositionSlot.AttackingMidLeft, PitchLine.Attack, "IF_A", 0.22, 0.22),
            S(9, "ST", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.50, 0.13),
            S(10, "AMR", PositionSlot.AttackingMidRight, PitchLine.Attack, "IW_A", 0.78, 0.22),
        ]),
        new("4-4-2", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "GK_D", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "FB_S", 0.14, 0.72),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "FB_S", 0.86, 0.72),
            S(5, "ML", PositionSlot.MidfielderLeft, PitchLine.Midfield, "IW_S", 0.14, 0.46),
            S(6, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "CM_D", 0.37, 0.48),
            S(7, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.63, 0.48),
            S(8, "MR", PositionSlot.MidfielderRight, PitchLine.Midfield, "W_A", 0.86, 0.46),
            S(9, "STL", PositionSlot.Striker, PitchLine.Attack, "DLF_S", 0.36, 0.16),
            S(10, "STR", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.64, 0.14),
        ]),
        new("3-5-2", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_S", 0.50, 0.90),
            S(1, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "WCB_D", 0.24, 0.73),
            S(2, "DCC", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_Co", 0.50, 0.75),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "WCB_D", 0.76, 0.73),
            S(4, "WBL", PositionSlot.WingBackLeft, PitchLine.Midfield, "WB_A", 0.12, 0.48),
            S(5, "DM", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "A_D", 0.50, 0.57),
            S(6, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "MEZ_S", 0.34, 0.41),
            S(7, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "CM_S", 0.66, 0.41),
            S(8, "WBR", PositionSlot.WingBackRight, PitchLine.Midfield, "CWB_S", 0.88, 0.48),
            S(9, "STL", PositionSlot.Striker, PitchLine.Attack, "DLF_S", 0.36, 0.16),
            S(10, "STR", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.64, 0.14),
        ]),
        new("4-1-2-1-2 Narrow", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_S", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "WB_A", 0.14, 0.71),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "WB_A", 0.86, 0.71),
            S(5, "DM", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "DLP_D", 0.50, 0.57),
            S(6, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "CAR_S", 0.30, 0.44),
            S(7, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "MEZ_S", 0.70, 0.44),
            S(8, "AMC", PositionSlot.AttackingMidCentral, PitchLine.Attack, "AM_S", 0.50, 0.31),
            S(9, "STL", PositionSlot.Striker, PitchLine.Attack, "PF_S", 0.36, 0.15),
            S(10, "STR", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.64, 0.14),
        ]),
        new("4-2-2-2", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_D", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "FB_A", 0.14, 0.71),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "FB_A", 0.86, 0.71),
            S(5, "DML", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "DLP_S", 0.36, 0.53),
            S(6, "DMR", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "BWM_D", 0.64, 0.53),
            S(7, "AML", PositionSlot.AttackingMidLeft, PitchLine.Attack, "AM_S", 0.25, 0.32),
            S(8, "AMR", PositionSlot.AttackingMidRight, PitchLine.Attack, "IW_A", 0.75, 0.32),
            S(9, "STL", PositionSlot.Striker, PitchLine.Attack, "DLF_S", 0.36, 0.15),
            S(10, "STR", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.64, 0.14),
        ]),
        new("5-2-3", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "GK_D", 0.50, 0.90),
            S(1, "WBL", PositionSlot.WingBackLeft, PitchLine.Defence, "WB_A", 0.12, 0.65),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.31, 0.73),
            S(3, "DCC", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_Co", 0.50, 0.75),
            S(4, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.69, 0.73),
            S(5, "WBR", PositionSlot.WingBackRight, PitchLine.Defence, "WB_A", 0.88, 0.65),
            S(6, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "DLP_S", 0.37, 0.46),
            S(7, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.63, 0.46),
            S(8, "AML", PositionSlot.AttackingMidLeft, PitchLine.Attack, "IF_A", 0.20, 0.22),
            S(9, "ST", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.50, 0.13),
            S(10, "AMR", PositionSlot.AttackingMidRight, PitchLine.Attack, "W_A", 0.80, 0.22),
        ]),
        new("5-3-2", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "GK_D", 0.50, 0.90),
            S(1, "WBL", PositionSlot.WingBackLeft, PitchLine.Defence, "WB_S", 0.12, 0.64),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.31, 0.73),
            S(3, "DCC", PositionSlot.DefenderCentral, PitchLine.Defence, "NCB_Co", 0.50, 0.75),
            S(4, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.69, 0.73),
            S(5, "WBR", PositionSlot.WingBackRight, PitchLine.Defence, "WB_S", 0.88, 0.64),
            S(6, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "CM_D", 0.28, 0.46),
            S(7, "MCC", PositionSlot.MidfielderCentral, PitchLine.Midfield, "DLP_S", 0.50, 0.49),
            S(8, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.72, 0.46),
            S(9, "STL", PositionSlot.Striker, PitchLine.Attack, "PF_A", 0.36, 0.16),
            S(10, "STR", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.64, 0.14),
        ]),
        new("4-3-2-1", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_S", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "WB_A", 0.14, 0.71),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "WB_A", 0.86, 0.71),
            S(5, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "CAR_S", 0.28, 0.50),
            S(6, "MCC", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "DLP_D", 0.50, 0.53),
            S(7, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.72, 0.50),
            S(8, "AMCL", PositionSlot.AttackingMidCentral, PitchLine.Attack, "SS_A", 0.34, 0.31),
            S(9, "AMCR", PositionSlot.AttackingMidCentral, PitchLine.Attack, "AP_S", 0.66, 0.31),
            S(10, "ST", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.50, 0.13),
        ]),
        new("4-1-4-1", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_D", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "FB_S", 0.14, 0.72),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "FB_S", 0.86, 0.72),
            S(5, "DM", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "A_D", 0.50, 0.58),
            S(6, "ML", PositionSlot.MidfielderLeft, PitchLine.Midfield, "IW_A", 0.14, 0.39),
            S(7, "MCL", PositionSlot.MidfielderCentral, PitchLine.Midfield, "MEZ_S", 0.37, 0.42),
            S(8, "MCR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "BBM_S", 0.63, 0.42),
            S(9, "MR", PositionSlot.MidfielderRight, PitchLine.Midfield, "W_S", 0.86, 0.39),
            S(10, "ST", PositionSlot.Striker, PitchLine.Attack, "PF_A", 0.50, 0.14),
        ]),
        new("4-4-2 Diamond", [
            S(0, "GK", PositionSlot.Goalkeeper, PitchLine.Goalkeeper, "SK_S", 0.50, 0.90),
            S(1, "DL", PositionSlot.DefenderLeft, PitchLine.Defence, "CWB_S", 0.14, 0.71),
            S(2, "DCL", PositionSlot.DefenderCentral, PitchLine.Defence, "BPD_D", 0.37, 0.73),
            S(3, "DCR", PositionSlot.DefenderCentral, PitchLine.Defence, "CD_D", 0.63, 0.73),
            S(4, "DR", PositionSlot.DefenderRight, PitchLine.Defence, "CWB_S", 0.86, 0.71),
            S(5, "DM", PositionSlot.DefensiveMidfielder, PitchLine.Midfield, "HB_D", 0.50, 0.57),
            S(6, "ML", PositionSlot.MidfielderCentral, PitchLine.Midfield, "MEZ_S", 0.28, 0.44),
            S(7, "MR", PositionSlot.MidfielderCentral, PitchLine.Midfield, "CAR_S", 0.72, 0.44),
            S(8, "AMC", PositionSlot.AttackingMidCentral, PitchLine.Attack, "T_A", 0.50, 0.30),
            S(9, "STL", PositionSlot.Striker, PitchLine.Attack, "CF_S", 0.36, 0.15),
            S(10, "STR", PositionSlot.Striker, PitchLine.Attack, "AF_A", 0.64, 0.14),
        ]),
    ];

    public static FormationTemplate FindOrDefault(string? name) =>
        All.FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    public static Dictionary<int, PlayerEntity> MapLiveLineupToFormationSlots(
        IReadOnlyList<LiveTacticSlotPick> livePicks,
        IReadOnlyDictionary<int, PlayerEntity> playerById,
        FormationTemplate formation)
    {
        var result = new Dictionary<int, PlayerEntity>();
        if (livePicks.Count == 0 || formation.Slots.Count == 0) return result;

        static PositionSlot? MaskToPosition(ushort mask) => mask switch
        {
            0x0001 => PositionSlot.Goalkeeper,
            0x0004 => PositionSlot.DefenderRight,
            0x0008 => PositionSlot.DefenderLeft,
            0x0002 or 0x0010 => PositionSlot.DefenderCentral,
            0x0020 => PositionSlot.WingBackRight,
            0x0040 => PositionSlot.WingBackLeft,
            0x0080 => PositionSlot.DefensiveMidfielder,
            0x0100 => PositionSlot.MidfielderRight,
            0x0200 => PositionSlot.MidfielderLeft,
            0x0400 => PositionSlot.MidfielderCentral,
            0x0800 => PositionSlot.AttackingMidRight,
            0x1000 => PositionSlot.AttackingMidLeft,
            0x2000 => PositionSlot.AttackingMidCentral,
            0x4000 => PositionSlot.Striker,
            _ => null,
        };

        static PositionSlot? CompatBand(PositionSlot pos) => pos switch
        {
            PositionSlot.DefensiveMidfielder => PositionSlot.MidfielderCentral,
            PositionSlot.MidfielderCentral => PositionSlot.DefensiveMidfielder,
            PositionSlot.WingBackLeft => PositionSlot.DefenderLeft,
            PositionSlot.DefenderLeft => PositionSlot.WingBackLeft,
            PositionSlot.WingBackRight => PositionSlot.DefenderRight,
            PositionSlot.DefenderRight => PositionSlot.WingBackRight,
            PositionSlot.MidfielderLeft => PositionSlot.AttackingMidLeft,
            PositionSlot.AttackingMidLeft => PositionSlot.MidfielderLeft,
            PositionSlot.MidfielderRight => PositionSlot.AttackingMidRight,
            PositionSlot.AttackingMidRight => PositionSlot.MidfielderRight,
            PositionSlot.AttackingMidCentral => PositionSlot.MidfielderCentral,
            _ => null,
        };

        static FormationSlot PickSidePreferred(IEnumerable<FormationSlot> candidates, ushort sideMod) => sideMod switch
        {
            0x0010 => candidates.OrderBy(s => s.PitchX).First(),
            0x0020 => candidates.OrderByDescending(s => s.PitchX).First(),
            _ => candidates.OrderBy(s => Math.Abs(s.PitchX - 0.5)).First(),
        };

        var usedPlayerIds = new HashSet<int>();
        var remaining = new List<(LiveTacticSlotPick Pick, PlayerEntity Player)>();
        foreach (var pk in livePicks.OrderByDescending(p => p.SideModifier != 0 ? 1 : 0).ThenBy(p => p.RawSlotIndex))
        {
            if (pk.PlayerId <= 0 || !playerById.TryGetValue(pk.PlayerId, out var pl)) continue;
            if (!usedPlayerIds.Add(pl.Id)) continue;
            remaining.Add((pk, pl));
        }

        // Pass 1: Exact PositionSlot match (explicit Left/Right side modifiers first)
        var unmatched1 = new List<(LiveTacticSlotPick Pick, PlayerEntity Player)>();
        foreach (var item in remaining)
        {
            var mappedPos = MaskToPosition(item.Pick.PositionMask);
            if (mappedPos is { } targetPos)
            {
                var exactSlots = formation.Slots.Where(s => !result.ContainsKey(s.Index) && s.Position == targetPos).ToArray();
                if (exactSlots.Length > 0)
                {
                    var chosen = PickSidePreferred(exactSlots, item.Pick.SideModifier);
                    result[chosen.Index] = item.Player;
                    continue;
                }
            }
            unmatched1.Add(item);
        }

        // Pass 2: Compatible tactical band fallback (e.g., DM <-> MC, WB <-> FB, WM <-> AM)
        var unmatched2 = new List<(LiveTacticSlotPick Pick, PlayerEntity Player)>();
        foreach (var item in unmatched1)
        {
            var mappedPos = MaskToPosition(item.Pick.PositionMask);
            var compatPos = mappedPos is { } mp ? CompatBand(mp) : null;
            if (compatPos is { } targetCompat)
            {
                var compatSlots = formation.Slots.Where(s => !result.ContainsKey(s.Index) && s.Position == targetCompat).ToArray();
                if (compatSlots.Length > 0)
                {
                    var chosen = PickSidePreferred(compatSlots, item.Pick.SideModifier);
                    result[chosen.Index] = item.Player;
                    continue;
                }
            }
            unmatched2.Add(item);
        }

        // Pass 3: Remaining slots by highest natural Position familiarity
        foreach (var item in unmatched2)
        {
            var openSlots = formation.Slots.Where(s => !result.ContainsKey(s.Index)).ToArray();
            if (openSlots.Length == 0) break;
            bool isGk = item.Player.GetPos(PositionSlot.Goalkeeper) >= 15;
            var bestSlot = openSlots
                .OrderBy(s => (s.Position == PositionSlot.Goalkeeper) == isGk ? 0 : 1)
                .ThenByDescending(s => item.Player.GetPos(s.Position))
                .First();
            result[bestSlot.Index] = item.Player;
        }

        return result;
    }

    /// <summary>Detects formation, tactical style, and mentality hints from an FM .fmf filename, raw strings, or embedded Zlib streams.</summary>
    public static FmfProbeResult ProbeFmf(string filePath, ReadOnlySpan<byte> bytes)
    {
        string name = Path.GetFileNameWithoutExtension(filePath);
        var (streams, wasZlib) = TryExtractDecompressedBuffers(bytes);

        var hintSb = new StringBuilder(4096);
        hintSb.Append(name).Append(' ');
        AppendReadableStrings(hintSb, bytes, maxBytes: 8192, maxChars: 4096);
        foreach (byte[] buf in streams)
        {
            hintSb.Append(' ');
            AppendReadableStrings(hintSb, buf, maxBytes: Math.Min(buf.Length, 256 * 1024), maxChars: 16384);
        }

        string textHint = hintSb.ToString();
        string? matchedFormation = null;
        string? mappedFromAlias = null;

        // 1. Exact official names (longest first so "4-1-2-1-2 Narrow" beats shorter tokens)
        foreach (string fn in All.Select(f => f.Name).OrderByDescending(n => n.Length))
        {
            if (textHint.Contains(fn, StringComparison.OrdinalIgnoreCase)
                || textHint.Contains(fn.Replace(" ", ""), StringComparison.OrdinalIgnoreCase))
            {
                matchedFormation = fn;
                break;
            }
        }

        // 2. Common FM formation codes & closest-template aliases
        if (matchedFormation is null)
        {
            (string Pattern, string Target, string? Alias)[] aliases =
            [
                ("4-1-2-1-2", "4-1-2-1-2 Narrow", "4-1-2-1-2"),
                ("41212", "4-1-2-1-2 Narrow", "4-1-2-1-2"),
                ("4-4-2 diamond", "4-4-2 Diamond", null),
                ("diamond", "4-4-2 Diamond", null),
                ("4-2-3-1", "4-2-3-1", null),
                ("4231", "4-2-3-1", null),
                ("4-1-2-2-1", "4-3-3", "4-1-2-2-1"),
                ("41221", "4-3-3", "4-1-2-2-1"),
                ("4-3-3", "4-3-3", null),
                ("433", "4-3-3", null),
                ("3-4-2-1", "3-4-3", "3-4-2-1"),
                ("3421", "3-4-3", "3-4-2-1"),
                ("3-4-3", "3-4-3", null),
                ("343", "3-4-3", null),
                ("4-2-4", "4-2-2-2", "4-2-4"),
                ("424", "4-2-2-2", "4-2-4"),
                ("4-2-2-2", "4-2-2-2", null),
                ("4222", "4-2-2-2", null),
                ("5-2-1-2", "5-3-2", "5-2-1-2"),
                ("5212", "5-3-2", "5-2-1-2"),
                ("5-2-3", "5-2-3", null),
                ("523", "5-2-3", null),
                ("5-3-2", "5-3-2", null),
                ("532", "5-3-2", null),
                ("4-3-2-1", "4-3-2-1", null),
                ("4321", "4-3-2-1", null),
                ("4-1-4-1", "4-1-4-1", null),
                ("4141", "4-1-4-1", null),
                ("4-5-1", "4-1-4-1", "4-5-1"),
                ("451", "4-1-4-1", "4-5-1"),
                ("4-4-1-1", "4-2-3-1", "4-4-1-1"),
                ("4411", "4-2-3-1", "4-4-1-1"),
                ("3-5-2", "3-5-2", null),
                ("352", "3-5-2", null),
                ("4-4-2", "4-4-2", null),
                ("442", "4-4-2", null),
            ];

            foreach (var (pat, target, alias) in aliases)
            {
                if (textHint.Contains(pat, StringComparison.OrdinalIgnoreCase))
                {
                    matchedFormation = target;
                    mappedFromAlias = alias;
                    break;
                }
            }
        }

        // 3. Preset matching (all 10 official presets, specific before general)
        TacticalPresetKind? preset = null;
        if (textHint.Contains("vertical tiki", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.VerticalTikiTaka;
        else if (textHint.Contains("tiki", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.TikiTaka;
        else if (textHint.Contains("gegen", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.Gegenpress;
        else if (textHint.Contains("wing", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.WingPlay;
        else if (textHint.Contains("route", StringComparison.OrdinalIgnoreCase) || textHint.Contains("long ball", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.RouteOne;
        else if (textHint.Contains("direct counter", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.DirectCounterAttack;
        else if (textHint.Contains("fluid counter", StringComparison.OrdinalIgnoreCase) || textHint.Contains("counter", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.FluidCounterAttack;
        else if (textHint.Contains("control", StringComparison.OrdinalIgnoreCase) || textHint.Contains("possession", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.ControlPossession;
        else if (textHint.Contains("catenaccio", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.Catenaccio;
        else if (textHint.Contains("park the bus", StringComparison.OrdinalIgnoreCase) || textHint.Contains("parkthebus", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.ParkTheBus;

        // 4. Mentality matching (check "very *" before single word)
        TeamMentality? mentality = null;
        if (textHint.Contains("very attacking", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.VeryAttacking;
        else if (textHint.Contains("attacking", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.Attacking;
        else if (textHint.Contains("positive", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.Positive;
        else if (textHint.Contains("cautious", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.Cautious;
        else if (textHint.Contains("very defensive", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.VeryDefensive;
        else if (textHint.Contains("defensive", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.Defensive;
        else if (textHint.Contains("balanced", StringComparison.OrdinalIgnoreCase)) mentality = TeamMentality.Balanced;

        return new FmfProbeResult(matchedFormation, preset, Path.GetFileName(filePath), mentality, wasZlib, mappedFromAlias);
    }

    static (List<byte[]> Streams, bool AnyDecompressed) TryExtractDecompressedBuffers(ReadOnlySpan<byte> bytes)
    {
        var result = new List<byte[]>();
        bool any = false;
        if (bytes.Length < 6) return (result, false);

        const int maxStreams = 6;
        const int maxDecompressBytes = 512 * 1024;
        byte[]? rawCopy = null;

        for (int i = 0; i <= bytes.Length - 6 && result.Count < maxStreams; i++)
        {
            byte cmf = bytes[i];
            byte flg = bytes[i + 1];
            if (cmf != 0x78 || flg is not (0x01 or 0x5E or 0x9C or 0xDA))
                continue;
            if (((cmf << 8) | flg) % 31 != 0)
                continue;

            rawCopy ??= bytes.ToArray();
            try
            {
                using var input = new MemoryStream(rawCopy, i, rawCopy.Length - i, writable: false);
                using var zlib = new ZLibStream(input, CompressionMode.Decompress, leaveOpen: true);
                using var output = new MemoryStream();
                byte[] chunk = new byte[8192];
                int total = 0;
                int read;
                while (total < maxDecompressBytes && (read = zlib.Read(chunk, 0, Math.Min(chunk.Length, maxDecompressBytes - total))) > 0)
                {
                    output.Write(chunk, 0, read);
                    total += read;
                }
                if (total >= 16)
                {
                    result.Add(output.ToArray());
                    any = true;
                }
            }
            catch
            {
                // False-positive 0x78 header or truncated stream: ignore and continue scanning.
            }
        }
        return (result, any);
    }

    static void AppendReadableStrings(StringBuilder sb, ReadOnlySpan<byte> bytes, int maxBytes, int maxChars)
    {
        int len = Math.Min(bytes.Length, maxBytes);
        int startChars = sb.Length;

        // Pass A: ASCII printable runs >= 3 chars
        int runStart = -1;
        for (int i = 0; i < len && sb.Length - startChars < maxChars; i++)
        {
            byte b = bytes[i];
            if (b is >= 32 and <= 126)
            {
                if (runStart < 0) runStart = i;
            }
            else
            {
                if (runStart >= 0 && i - runStart >= 3)
                {
                    for (int k = runStart; k < i && sb.Length - startChars < maxChars; k++)
                        sb.Append((char)bytes[k]);
                    sb.Append(' ');
                }
                runStart = -1;
            }
        }
        if (runStart >= 0 && len - runStart >= 3)
        {
            for (int k = runStart; k < len && sb.Length - startChars < maxChars; k++)
                sb.Append((char)bytes[k]);
            sb.Append(' ');
        }

        // Pass B: UTF-16LE printable ASCII runs >= 3 chars
        for (int parity = 0; parity <= 1 && sb.Length - startChars < maxChars; parity++)
        {
            var utfRun = new StringBuilder(64);
            for (int i = parity; i + 1 < len && sb.Length - startChars < maxChars; i += 2)
            {
                byte lo = bytes[i];
                byte hi = bytes[i + 1];
                if (hi == 0 && lo is >= 32 and <= 126)
                {
                    utfRun.Append((char)lo);
                }
                else
                {
                    if (utfRun.Length >= 3)
                    {
                        sb.Append(utfRun).Append(' ');
                    }
                    utfRun.Clear();
                }
            }
            if (utfRun.Length >= 3 && sb.Length - startChars < maxChars)
                sb.Append(utfRun).Append(' ');
        }
    }
}
