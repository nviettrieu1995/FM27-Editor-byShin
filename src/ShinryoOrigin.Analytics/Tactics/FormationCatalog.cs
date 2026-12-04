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

public sealed record FmfProbeResult(string? FormationName, TacticalPresetKind? Preset, string FileName);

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

    /// <summary>Detects formation & tactical style hints from an FM .fmf filename or raw ASCII markers.</summary>
    public static FmfProbeResult ProbeFmf(string filePath, ReadOnlySpan<byte> bytes)
    {
        string name = Path.GetFileNameWithoutExtension(filePath);
        string textHint = name + " " + ExtractAsciiTokens(bytes, 4096);
        string? matchedFormation = All.Select(f => f.Name)
            .FirstOrDefault(fn => textHint.Contains(fn.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)
                || textHint.Contains(fn, StringComparison.OrdinalIgnoreCase));
        if (matchedFormation is null && textHint.Contains("343", StringComparison.OrdinalIgnoreCase)) matchedFormation = "3-4-3";
        if (matchedFormation is null && textHint.Contains("4231", StringComparison.OrdinalIgnoreCase)) matchedFormation = "4-2-3-1";
        if (matchedFormation is null && textHint.Contains("433", StringComparison.OrdinalIgnoreCase)) matchedFormation = "4-3-3";
        if (matchedFormation is null && textHint.Contains("442", StringComparison.OrdinalIgnoreCase)) matchedFormation = "4-4-2";

        TacticalPresetKind? preset = null;
        if (textHint.Contains("gegen", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.Gegenpress;
        else if (textHint.Contains("tiki", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.TikiTaka;
        else if (textHint.Contains("wing", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.WingPlay;
        else if (textHint.Contains("route", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.RouteOne;
        else if (textHint.Contains("counter", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.FluidCounterAttack;
        else if (textHint.Contains("control", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.ControlPossession;
        else if (textHint.Contains("catenaccio", StringComparison.OrdinalIgnoreCase)) preset = TacticalPresetKind.Catenaccio;

        return new FmfProbeResult(matchedFormation, preset, Path.GetFileName(filePath));
    }

    static string ExtractAsciiTokens(ReadOnlySpan<byte> bytes, int maxBytes)
    {
        int len = Math.Min(bytes.Length, maxBytes);
        var sb = new StringBuilder(len / 2);
        for (int i = 0; i < len; i++)
        {
            byte b = bytes[i];
            if (b is >= 32 and <= 126) sb.Append((char)b);
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
        }
        return sb.ToString();
    }
}
