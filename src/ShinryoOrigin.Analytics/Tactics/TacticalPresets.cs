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

    public static IReadOnlyList<TeamMentality> AllMentalities { get; } = Enum.GetValues<TeamMentality>();

    public static PresetProfile ProfileOf(TacticalPresetKind kind) =>
        OfficialTen.FirstOrDefault(p => p.Kind == kind) ?? OfficialTen[0];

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
}
