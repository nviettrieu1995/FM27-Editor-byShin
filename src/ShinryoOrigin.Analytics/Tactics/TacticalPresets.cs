using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Tactics;

/// <summary>The 10 official Football Manager 27 tactical presets.</summary>
public enum TacticalPresetKind
{
    ControlPossession = 0,
    Gegenpress = 1,
    TikiTaka = 2,
    VerticalTikiTaka = 3,
    WingPlay = 4,
    RouteOne = 5,
    FluidCounterAttack = 6,
    DirectCounterAttack = 7,
    Catenaccio = 8,
    ParkTheBus = 9,
    Balanced = 10,
}

/// <summary>The 7 Football Manager team mentalities.</summary>
public enum TeamMentality
{
    VeryDefensive = 0,
    Defensive = 1,
    Cautious = 2,
    Balanced = 3,
    Positive = 4,
    Attacking = 5,
    VeryAttacking = 6,
}

public sealed record PresetProfile(
    TacticalPresetKind Kind,
    string NameEn,
    string NameVi,
    IReadOnlyList<Attr> KeyAttributes,
    double IdealTempoBias,
    double IdealPressBias);

public static class TacticalPresets
{
    public static IReadOnlyList<PresetProfile> OfficialTen { get; } =
    [
        new(TacticalPresetKind.ControlPossession, "Control Possession", "Kiểm soát bóng",
            [Attr.Passing, Attr.FirstTouch, Attr.Vision, Attr.Decisions, Attr.Composure, Attr.Technique], 0.35, 0.60),
        new(TacticalPresetKind.Gegenpress, "Gegenpress", "Gegenpress",
            [Attr.WorkRate, Attr.Stamina, Attr.Aggression, Attr.Pace, Attr.Acceleration, Attr.Anticipation], 0.85, 1.00),
        new(TacticalPresetKind.TikiTaka, "Tiki-Taka", "Tiki-Taka",
            [Attr.Passing, Attr.FirstTouch, Attr.Technique, Attr.OffTheBall, Attr.Decisions, Attr.Composure], 0.50, 0.72),
        new(TacticalPresetKind.VerticalTikiTaka, "Vertical Tiki-Taka", "Tiki-Taka dọc",
            [Attr.Passing, Attr.Vision, Attr.OffTheBall, Attr.FirstTouch, Attr.Acceleration, Attr.Decisions], 0.65, 0.78),
        new(TacticalPresetKind.WingPlay, "Wing Play", "Chơi biên",
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Heading, Attr.OffTheBall], 0.68, 0.55),
        new(TacticalPresetKind.RouteOne, "Route One", "Route One",
            [Attr.JumpingReach, Attr.Strength, Attr.Heading, Attr.Passing, Attr.Pace, Attr.Bravery], 0.90, 0.40),
        new(TacticalPresetKind.FluidCounterAttack, "Fluid Counter-Attack", "Phản công linh hoạt",
            [Attr.Acceleration, Attr.Pace, Attr.Passing, Attr.Decisions, Attr.OffTheBall, Attr.Teamwork], 0.75, 0.48),
        new(TacticalPresetKind.DirectCounterAttack, "Direct Counter-Attack", "Phản công trực diện",
            [Attr.Pace, Attr.Acceleration, Attr.Finishing, Attr.Vision, Attr.Positioning, Attr.WorkRate], 0.88, 0.42),
        new(TacticalPresetKind.Catenaccio, "Catenaccio", "Catenaccio",
            [Attr.Marking, Attr.Tackling, Attr.Positioning, Attr.Concentration, Attr.Composure, Attr.Bravery], 0.42, 0.25),
        new(TacticalPresetKind.ParkTheBus, "Park the Bus", "Đổ xe buýt",
            [Attr.Positioning, Attr.Marking, Attr.Tackling, Attr.Concentration, Attr.Strength, Attr.JumpingReach], 0.30, 0.15),
    ];

    public static PresetProfile BalancedProfile { get; } = new(
        TacticalPresetKind.Balanced, "Balanced", "Cân bằng",
        [Attr.Passing, Attr.Decisions, Attr.WorkRate, Attr.Positioning, Attr.Stamina, Attr.Teamwork], 0.50, 0.50);

    public static IReadOnlyList<TeamMentality> AllMentalities { get; } = Enum.GetValues<TeamMentality>();

    public static PresetProfile ProfileOf(TacticalPresetKind kind) =>
        kind == TacticalPresetKind.Balanced
            ? BalancedProfile
            : (OfficialTen.FirstOrDefault(p => p.Kind == kind) ?? BalancedProfile);

    public static string NameOf(TacticalPresetKind kind, bool vi) => kind == TacticalPresetKind.Balanced
        ? (vi ? "Cân bằng" : "Balanced")
        : (vi ? ProfileOf(kind).NameVi : ProfileOf(kind).NameEn);

    public static string MentalityName(TeamMentality mentality, bool vi) => mentality switch
    {
        TeamMentality.VeryDefensive => vi ? "Tử thủ (Very Defensive)" : "Very Defensive",
        TeamMentality.Defensive => vi ? "Phòng ngự (Defensive)" : "Defensive",
        TeamMentality.Cautious => vi ? "Thận trọng (Cautious)" : "Cautious",
        TeamMentality.Balanced => vi ? "Cân bằng (Balanced)" : "Balanced",
        TeamMentality.Positive => vi ? "Tích cực (Positive)" : "Positive",
        TeamMentality.Attacking => vi ? "Tấn công (Attacking)" : "Attacking",
        TeamMentality.VeryAttacking => vi ? "Tổng lực (Very Attacking)" : "Very Attacking",
        _ => mentality.ToString(),
    };

    public static double ScorePlayerForPreset(PlayerEntity p, TacticalPresetKind preset)
    {
        var prof = ProfileOf(preset);
        double avg = prof.KeyAttributes.Average(a => p.GetAttr(a));
        return Math.Round(Math.Clamp(avg * 5.0, 0, 100), 1);
    }

    public static double ScoreSquadForPreset(IReadOnlyList<SlotAssignment> picks, TacticalPresetKind preset)
    {
        var starters = picks.Where(p => p.Starter is not null).ToArray();
        var outfield = starters.Where(p => p.Slot.Position != PositionSlot.Goalkeeper).ToArray();
        if (outfield.Length == 0)
            return starters.Length == 0 ? 50.0 : Math.Round(starters.Average(p => ScorePlayerForPreset(p.Starter!, preset)), 1);

        double baseScore = outfield.Average(p => ScorePlayerForPreset(p.Starter!, preset));
        var gk = starters.FirstOrDefault(p => p.Slot.Position == PositionSlot.Goalkeeper)?.Starter;
        double avgCa = outfield.Average(p => (double)p.Starter!.Ca);

        double midAtkTech = outfield
            .Where(p => p.Slot.Line is PitchLine.Midfield or PitchLine.Attack)
            .DefaultIfEmpty(outfield[0])
            .Average(p => (p.Starter!.GetAttr(Attr.Passing) + p.Starter.GetAttr(Attr.FirstTouch) + p.Starter.GetAttr(Attr.Technique)
                         + p.Starter.GetAttr(Attr.Vision) + p.Starter.GetAttr(Attr.Decisions)) / 5.0);

        double atkTechAvg = outfield.Average(p => (p.Starter!.GetAttr(Attr.Passing) + p.Starter.GetAttr(Attr.Technique)
                                                + p.Starter.GetAttr(Attr.Dribbling) + p.Starter.GetAttr(Attr.OffTheBall)
                                                + p.Starter.GetAttr(Attr.Finishing) + p.Starter.GetAttr(Attr.Vision)) / 6.0);

        double defAvg = outfield.Average(p => (p.Starter!.GetAttr(Attr.Marking) + p.Starter.GetAttr(Attr.Tackling)
                                            + p.Starter.GetAttr(Attr.Positioning) + p.Starter.GetAttr(Attr.Strength)) / 4.0);

        double pressEngine = outfield.Average(p => (p.Starter!.GetAttr(Attr.WorkRate) + p.Starter.GetAttr(Attr.Stamina)
                                                 + p.Starter.GetAttr(Attr.Pace) + p.Starter.GetAttr(Attr.Acceleration)
                                                 + p.Starter.GetAttr(Attr.Anticipation)) / 5.0);

        double wideThreat = outfield
            .Where(p => p.Slot.Position is PositionSlot.DefenderLeft or PositionSlot.DefenderRight
                     or PositionSlot.WingBackLeft or PositionSlot.WingBackRight
                     or PositionSlot.MidfielderLeft or PositionSlot.MidfielderRight
                     or PositionSlot.AttackingMidLeft or PositionSlot.AttackingMidRight)
            .DefaultIfEmpty(outfield[0])
            .Average(p => (p.Starter!.GetAttr(Attr.Crossing) + p.Starter.GetAttr(Attr.Pace) + p.Starter.GetAttr(Attr.Dribbling)) / 3.0);

        double targetAerial = outfield
            .Where(p => p.Slot.Line == PitchLine.Attack)
            .DefaultIfEmpty(outfield[0])
            .Average(p => (p.Starter!.GetAttr(Attr.Heading) + p.Starter.GetAttr(Attr.JumpingReach) + p.Starter.GetAttr(Attr.OffTheBall)) / 3.0);

        double frontSpeed = outfield
            .Where(p => p.Slot.Line == PitchLine.Attack
                     || p.Slot.Position is PositionSlot.MidfielderLeft or PositionSlot.MidfielderRight
                     or PositionSlot.AttackingMidLeft or PositionSlot.AttackingMidRight)
            .DefaultIfEmpty(outfield[0])
            .Average(p => (p.Starter!.GetAttr(Attr.Pace) + p.Starter.GetAttr(Attr.Acceleration) + p.Starter.GetAttr(Attr.OffTheBall)) / 3.0);

        double gkDistBonus = gk is null ? 0 : Math.Clamp((gk.GetAttr(Attr.Passing) + gk.GetAttr(Attr.Composure) - 22.0) * 0.15, -1.5, 2.0);

        double adj = preset switch
        {
            TacticalPresetKind.ControlPossession => Math.Clamp((midAtkTech - 12.5) * 1.4, -3.5, 4.5) + gkDistBonus,
            TacticalPresetKind.TikiTaka => Math.Clamp((midAtkTech - 12.6) * 1.55, -4.0, 5.0) + gkDistBonus,
            TacticalPresetKind.VerticalTikiTaka => Math.Clamp((midAtkTech - 12.3) * 1.2 + (frontSpeed - 12.5) * 0.6, -3.0, 4.5),
            TacticalPresetKind.Gegenpress => Math.Clamp((pressEngine - 12.5) * 1.5, -3.5, 5.0),
            TacticalPresetKind.WingPlay => Math.Clamp((wideThreat - 12.5) * 1.1 + (targetAerial - 12.2) * 0.6, -3.5, 4.2),
            TacticalPresetKind.RouteOne => Math.Clamp((targetAerial - 12.5) * 1.1 - Math.Max(0.0, midAtkTech - 14.0) * 1.2, -5.0, 3.5),
            TacticalPresetKind.FluidCounterAttack => Math.Clamp((frontSpeed - 12.5) * 1.25 + (midAtkTech - 12.0) * 0.4, -3.0, 4.2),
            TacticalPresetKind.DirectCounterAttack => Math.Clamp((frontSpeed - 12.6) * 1.35 - Math.Max(0.0, avgCa - 150.0) * 0.12, -4.0, 4.0),
            TacticalPresetKind.Catenaccio => LowBlockRealismAdjust(avgCa, atkTechAvg, defAvg, isParkBus: false),
            TacticalPresetKind.ParkTheBus => LowBlockRealismAdjust(avgCa, atkTechAvg, defAvg, isParkBus: true),
            _ => 0,
        };

        return Math.Round(Math.Clamp(baseScore + adj, 0, 100), 1);
    }

    static double LowBlockRealismAdjust(double avgCa, double atkTechAvg, double defAvg, bool isParkBus)
    {
        double pen = 0;
        if (avgCa >= 142)
            pen -= Math.Clamp((avgCa - 140.0) * (isParkBus ? 0.42 : 0.28), 1.0, isParkBus ? 8.5 : 5.5);
        if (atkTechAvg > defAvg + 0.6)
            pen -= Math.Clamp((atkTechAvg - defAvg) * (isParkBus ? 2.4 : 1.6), 1.0, isParkBus ? 4.5 : 3.0);
        if (avgCa <= 130 && defAvg >= atkTechAvg)
            pen += isParkBus ? 2.8 : 2.2;
        return pen;
    }
}
