using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Roles;

public enum RoleDuty { Defend, Support, Attack, Automatic, Stopper, Cover }

public sealed record RoleDefinition(
    string Code,
    string NameEn,
    string NameVi,
    RoleDuty Duty,
    IReadOnlyList<PositionSlot> ValidSlots,
    IReadOnlyList<Attr> Primary,
    IReadOnlyList<Attr> Secondary)
{
    public string DutyCode => Duty switch
    {
        RoleDuty.Defend => "D",
        RoleDuty.Support => "S",
        RoleDuty.Attack => "A",
        RoleDuty.Automatic => "Au",
        RoleDuty.Stopper => "St",
        RoleDuty.Cover => "Co",
        _ => "S",
    };

    public string ShortLabel => $"{Code} ({DutyCode})";
    public string UniqueKey => $"{Code}_{DutyCode}";

    public string DisplayName(bool vi) => vi ? $"{NameVi} · {ShortLabel}" : $"{NameEn} · {ShortLabel}";
}

/// <summary>Catalog of 98 distinct FM27 tactical roles & duties with calibrated primary/secondary attribute matrices.</summary>
public static class RoleCatalog
{
    static readonly PositionSlot[] Cb = [PositionSlot.DefenderCentral];
    static readonly PositionSlot[] FbLeft = [PositionSlot.DefenderLeft, PositionSlot.WingBackLeft];
    static readonly PositionSlot[] FbRight = [PositionSlot.DefenderRight, PositionSlot.WingBackRight];
    static readonly PositionSlot[] FbBoth = [PositionSlot.DefenderLeft, PositionSlot.DefenderRight, PositionSlot.WingBackLeft, PositionSlot.WingBackRight];
    static readonly PositionSlot[] WbBoth = [PositionSlot.WingBackLeft, PositionSlot.WingBackRight, PositionSlot.DefenderLeft, PositionSlot.DefenderRight];
    static readonly PositionSlot[] Dm = [PositionSlot.DefensiveMidfielder];
    static readonly PositionSlot[] Cm = [PositionSlot.MidfielderCentral];
    static readonly PositionSlot[] WmBoth = [PositionSlot.MidfielderLeft, PositionSlot.MidfielderRight, PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidRight];
    static readonly PositionSlot[] AmWide = [PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidRight, PositionSlot.MidfielderLeft, PositionSlot.MidfielderRight];
    static readonly PositionSlot[] Amc = [PositionSlot.AttackingMidCentral];
    static readonly PositionSlot[] St = [PositionSlot.Striker];
    static readonly PositionSlot[] Gk = [PositionSlot.Goalkeeper];

    static RoleDefinition R(string code, string en, string vi, RoleDuty duty, PositionSlot[] slots, Attr[] pri, Attr[] sec) =>
        new(code, en, vi, duty, slots, pri, sec);

    public static IReadOnlyList<RoleDefinition> All { get; } =
    [
        // Goalkeepers (6)
        R("GK", "Goalkeeper", "Thủ môn truyền thống", RoleDuty.Defend, Gk,
            [Attr.Handling, Attr.Reflexes, Attr.AerialReach, Attr.CommandOfArea, Attr.Positioning],
            [Attr.Communication, Attr.Concentration, Attr.Decisions, Attr.Agility, Attr.Kicking]),
        R("SK", "Sweeper Keeper", "Thủ môn quét", RoleDuty.Defend, Gk,
            [Attr.Reflexes, Attr.OneOnOnes, Attr.RushingOut, Attr.Positioning, Attr.CommandOfArea],
            [Attr.Passing, Attr.FirstTouch, Attr.Kicking, Attr.Anticipation, Attr.Concentration]),
        R("SK", "Sweeper Keeper", "Thủ môn quét", RoleDuty.Support, Gk,
            [Attr.Reflexes, Attr.OneOnOnes, Attr.RushingOut, Attr.Passing, Attr.Vision, Attr.Kicking],
            [Attr.FirstTouch, Attr.Composure, Attr.Decisions, Attr.Handling, Attr.Agility]),
        R("SK", "Sweeper Keeper", "Thủ môn quét", RoleDuty.Attack, Gk,
            [Attr.Reflexes, Attr.RushingOut, Attr.OneOnOnes, Attr.Acceleration, Attr.Passing, Attr.Vision],
            [Attr.FirstTouch, Attr.Composure, Attr.Decisions, Attr.Flair, Attr.Throwing]),
        R("BPK", "Ball-Playing Keeper", "Thủ môn kiến tạo", RoleDuty.Defend, Gk,
            [Attr.Passing, Attr.FirstTouch, Attr.Composure, Attr.Kicking, Attr.Reflexes],
            [Attr.Vision, Attr.Decisions, Attr.Throwing, Attr.OneOnOnes, Attr.Positioning]),
        R("BPK", "Ball-Playing Keeper", "Thủ môn kiến tạo", RoleDuty.Support, Gk,
            [Attr.Passing, Attr.Vision, Attr.FirstTouch, Attr.Composure, Attr.Throwing, Attr.Kicking],
            [Attr.Decisions, Attr.Reflexes, Attr.RushingOut, Attr.Technique, Attr.Concentration]),

        // Central Defenders (14)
        R("CD", "Central Defender", "Trung vệ chuẩn", RoleDuty.Defend, Cb,
            [Attr.Tackling, Attr.Marking, Attr.Heading, Attr.Positioning, Attr.JumpingReach],
            [Attr.Strength, Attr.Concentration, Attr.Decisions, Attr.Bravery, Attr.Composure]),
        R("CD", "Central Defender", "Trung vệ dập", RoleDuty.Stopper, Cb,
            [Attr.Tackling, Attr.Aggression, Attr.Bravery, Attr.Heading, Attr.JumpingReach, Attr.Strength],
            [Attr.Marking, Attr.Positioning, Attr.Determination, Attr.Anticipation]),
        R("CD", "Central Defender", "Trung vệ bọc lót", RoleDuty.Cover, Cb,
            [Attr.Anticipation, Attr.Concentration, Attr.Decisions, Attr.Pace, Attr.Positioning],
            [Attr.Acceleration, Attr.Tackling, Attr.Marking, Attr.Composure]),
        R("BPD", "Ball-Playing Defender", "Trung vệ phát động bóng", RoleDuty.Defend, Cb,
            [Attr.Passing, Attr.Composure, Attr.Tackling, Attr.Marking, Attr.Positioning],
            [Attr.Vision, Attr.FirstTouch, Attr.Technique, Attr.Decisions, Attr.JumpingReach]),
        R("BPD", "Ball-Playing Defender", "Trung vệ phát động bóng", RoleDuty.Stopper, Cb,
            [Attr.Passing, Attr.Tackling, Attr.Bravery, Attr.Aggression, Attr.Composure, Attr.Strength],
            [Attr.Vision, Attr.FirstTouch, Attr.Heading, Attr.JumpingReach, Attr.Decisions]),
        R("BPD", "Ball-Playing Defender", "Trung vệ phát động bóng", RoleDuty.Cover, Cb,
            [Attr.Passing, Attr.Vision, Attr.Anticipation, Attr.Pace, Attr.Composure, Attr.Positioning],
            [Attr.FirstTouch, Attr.Concentration, Attr.Tackling, Attr.Decisions]),
        R("NCB", "No-Nonsense Centre-Back", "Trung vệ phá bóng", RoleDuty.Defend, Cb,
            [Attr.Heading, Attr.JumpingReach, Attr.Strength, Attr.Tackling, Attr.Bravery],
            [Attr.Marking, Attr.Positioning, Attr.Aggression, Attr.Concentration]),
        R("NCB", "No-Nonsense Centre-Back", "Trung vệ phá bóng dập", RoleDuty.Stopper, Cb,
            [Attr.Aggression, Attr.Bravery, Attr.Strength, Attr.Heading, Attr.JumpingReach],
            [Attr.Tackling, Attr.Determination, Attr.Positioning, Attr.WorkRate]),
        R("NCB", "No-Nonsense Centre-Back", "Trung vệ phá bóng bọc lót", RoleDuty.Cover, Cb,
            [Attr.Pace, Attr.Anticipation, Attr.Positioning, Attr.Heading, Attr.JumpingReach],
            [Attr.Acceleration, Attr.Concentration, Attr.Tackling, Attr.Strength]),
        R("WCB", "Wide Centre-Back", "Trung vệ dạt biên", RoleDuty.Defend, Cb,
            [Attr.Tackling, Attr.Marking, Attr.Pace, Attr.Positioning, Attr.Passing],
            [Attr.Stamina, Attr.Strength, Attr.JumpingReach, Attr.Crossing, Attr.WorkRate]),
        R("WCB", "Wide Centre-Back", "Trung vệ dạt biên", RoleDuty.Support, Cb,
            [Attr.Tackling, Attr.Pace, Attr.Stamina, Attr.Crossing, Attr.Dribbling, Attr.Passing],
            [Attr.OffTheBall, Attr.WorkRate, Attr.JumpingReach, Attr.Marking, Attr.FirstTouch]),
        R("WCB", "Wide Centre-Back", "Trung vệ dạt biên", RoleDuty.Attack, Cb,
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Stamina, Attr.OffTheBall, Attr.Tackling],
            [Attr.Passing, Attr.Acceleration, Attr.Technique, Attr.WorkRate, Attr.JumpingReach]),
        R("LIB", "Libero", "Trung vệ tự do", RoleDuty.Defend, Cb,
            [Attr.Passing, Attr.Decisions, Attr.Positioning, Attr.Tackling, Attr.Anticipation],
            [Attr.Composure, Attr.FirstTouch, Attr.Vision, Attr.Marking, Attr.Teamwork]),
        R("LIB", "Libero", "Trung vệ tự do", RoleDuty.Support, Cb,
            [Attr.Passing, Attr.Vision, Attr.Dribbling, Attr.Composure, Attr.Decisions, Attr.Positioning],
            [Attr.FirstTouch, Attr.Technique, Attr.Stamina, Attr.Tackling, Attr.LongShots]),
        R("ICB", "Inside Centre-Back", "Trung vệ bó trong", RoleDuty.Defend, Cb,
            [Attr.Positioning, Attr.Concentration, Attr.Marking, Attr.Decisions, Attr.Passing],
            [Attr.Anticipation, Attr.Composure, Attr.Tackling, Attr.JumpingReach]),
        R("OCB", "Overlapping Centre-Back", "Trung vệ chồng biên", RoleDuty.Support, Cb,
            [Attr.Crossing, Attr.Stamina, Attr.Pace, Attr.WorkRate, Attr.Tackling],
            [Attr.OffTheBall, Attr.Dribbling, Attr.Passing, Attr.Teamwork, Attr.Strength]),

        // Full-Backs & Wing-Backs (16)
        R("FB", "Full-Back", "Hậu vệ biên", RoleDuty.Defend, FbBoth,
            [Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Concentration, Attr.Anticipation],
            [Attr.Pace, Attr.Stamina, Attr.Decisions, Attr.Passing, Attr.Strength]),
        R("FB", "Full-Back", "Hậu vệ biên", RoleDuty.Support, FbBoth,
            [Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Crossing, Attr.Stamina, Attr.WorkRate],
            [Attr.Pace, Attr.Teamwork, Attr.Passing, Attr.Concentration, Attr.Decisions]),
        R("FB", "Full-Back", "Hậu vệ biên", RoleDuty.Attack, FbBoth,
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Stamina, Attr.Tackling],
            [Attr.OffTheBall, Attr.WorkRate, Attr.Passing, Attr.FirstTouch, Attr.Teamwork]),
        R("FB", "Full-Back", "Hậu vệ biên tự động", RoleDuty.Automatic, FbBoth,
            [Attr.Tackling, Attr.Positioning, Attr.Crossing, Attr.Stamina, Attr.Pace],
            [Attr.Decisions, Attr.Teamwork, Attr.WorkRate, Attr.Passing, Attr.Marking]),
        R("WB", "Wing-Back", "Hậu vệ chạy cánh", RoleDuty.Defend, WbBoth,
            [Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Stamina, Attr.Pace],
            [Attr.Acceleration, Attr.Crossing, Attr.WorkRate, Attr.Anticipation]),
        R("WB", "Wing-Back", "Hậu vệ chạy cánh", RoleDuty.Support, WbBoth,
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Stamina, Attr.WorkRate, Attr.Tackling],
            [Attr.Acceleration, Attr.OffTheBall, Attr.Teamwork, Attr.FirstTouch, Attr.Positioning]),
        R("WB", "Wing-Back", "Hậu vệ chạy cánh", RoleDuty.Attack, WbBoth,
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.OffTheBall, Attr.Stamina],
            [Attr.FirstTouch, Attr.Technique, Attr.WorkRate, Attr.Flair, Attr.Tackling]),
        R("WB", "Wing-Back", "Hậu vệ chạy cánh tự động", RoleDuty.Automatic, WbBoth,
            [Attr.Crossing, Attr.Stamina, Attr.WorkRate, Attr.Pace, Attr.Tackling],
            [Attr.Dribbling, Attr.Decisions, Attr.OffTheBall, Attr.Teamwork, Attr.Passing]),
        R("CWB", "Complete Wing-Back", "Hậu vệ cánh toàn năng", RoleDuty.Support, WbBoth,
            [Attr.Crossing, Attr.Dribbling, Attr.FirstTouch, Attr.Passing, Attr.Stamina, Attr.Pace],
            [Attr.Flair, Attr.Technique, Attr.OffTheBall, Attr.Decisions, Attr.Tackling]),
        R("CWB", "Complete Wing-Back", "Hậu vệ cánh toàn năng", RoleDuty.Attack, WbBoth,
            [Attr.Crossing, Attr.Dribbling, Attr.Flair, Attr.OffTheBall, Attr.Acceleration, Attr.Pace],
            [Attr.Technique, Attr.FirstTouch, Attr.Stamina, Attr.Agility, Attr.WorkRate]),
        R("IWB", "Inverted Wing-Back", "Hậu vệ biên bó trung lộ", RoleDuty.Defend, FbBoth,
            [Attr.Passing, Attr.Decisions, Attr.Tackling, Attr.Positioning, Attr.Marking],
            [Attr.FirstTouch, Attr.Composure, Attr.Concentration, Attr.Stamina, Attr.WorkRate]),
        R("IWB", "Inverted Wing-Back", "Hậu vệ biên bó trung lộ", RoleDuty.Support, FbBoth,
            [Attr.Passing, Attr.Vision, Attr.FirstTouch, Attr.Decisions, Attr.Tackling, Attr.WorkRate],
            [Attr.Dribbling, Attr.Composure, Attr.Stamina, Attr.Positioning, Attr.Teamwork]),
        R("IWB", "Inverted Wing-Back", "Hậu vệ biên bó trung lộ", RoleDuty.Attack, FbBoth,
            [Attr.Passing, Attr.Vision, Attr.LongShots, Attr.OffTheBall, Attr.Dribbling, Attr.FirstTouch],
            [Attr.Technique, Attr.Decisions, Attr.Composure, Attr.Stamina, Attr.Tackling]),
        R("IWB", "Inverted Wing-Back", "Hậu vệ biên bó trung lộ tự động", RoleDuty.Automatic, FbBoth,
            [Attr.Passing, Attr.Tackling, Attr.Decisions, Attr.WorkRate, Attr.FirstTouch],
            [Attr.Vision, Attr.Stamina, Attr.Positioning, Attr.Composure, Attr.Teamwork]),
        R("IFB", "Inverted Full-Back", "Hậu vệ biên lùi thành trung vệ", RoleDuty.Defend, FbBoth,
            [Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Strength, Attr.JumpingReach],
            [Attr.Heading, Attr.Concentration, Attr.Decisions, Attr.Passing, Attr.Bravery]),
        R("NFB", "No-Nonsense Full-Back", "Hậu vệ biên thuần thủ", RoleDuty.Defend, FbBoth,
            [Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Bravery, Attr.Strength],
            [Attr.Heading, Attr.Aggression, Attr.Concentration, Attr.Anticipation]),

        // Defensive Midfielders (11)
        R("DM", "Defensive Midfielder", "Tiền vệ phòng ngự", RoleDuty.Defend, Dm,
            [Attr.Tackling, Attr.Positioning, Attr.Anticipation, Attr.Concentration, Attr.Marking],
            [Attr.Decisions, Attr.Passing, Attr.Stamina, Attr.WorkRate, Attr.Strength]),
        R("DM", "Defensive Midfielder", "Tiền vệ phòng ngự", RoleDuty.Support, Dm,
            [Attr.Tackling, Attr.Positioning, Attr.Passing, Attr.Decisions, Attr.WorkRate, Attr.Stamina],
            [Attr.Anticipation, Attr.FirstTouch, Attr.Teamwork, Attr.Composure]),
        R("DLP", "Deep-Lying Playmaker", "Kiến thiết lùi sâu", RoleDuty.Defend, Dm,
            [Attr.Passing, Attr.Vision, Attr.FirstTouch, Attr.Composure, Attr.Decisions],
            [Attr.Positioning, Attr.Tackling, Attr.Technique, Attr.Anticipation, Attr.Concentration]),
        R("DLP", "Deep-Lying Playmaker", "Kiến thiết lùi sâu", RoleDuty.Support, Dm,
            [Attr.Passing, Attr.Vision, Attr.FirstTouch, Attr.Technique, Attr.Composure, Attr.Decisions],
            [Attr.Teamwork, Attr.OffTheBall, Attr.Anticipation, Attr.Tackling]),
        R("BWM", "Ball-Winning Midfielder", "Tiền vệ đánh chặn", RoleDuty.Defend, Dm,
            [Attr.Tackling, Attr.Aggression, Attr.Bravery, Attr.WorkRate, Attr.Stamina],
            [Attr.Positioning, Attr.Marking, Attr.Strength, Attr.Anticipation, Attr.Determination]),
        R("BWM", "Ball-Winning Midfielder", "Tiền vệ đánh chặn", RoleDuty.Support, Dm,
            [Attr.Tackling, Attr.WorkRate, Attr.Stamina, Attr.Aggression, Attr.Passing],
            [Attr.Pace, Attr.Bravery, Attr.Teamwork, Attr.Anticipation, Attr.Strength]),
        R("A", "Anchor", "Mỏ neo trước hàng thủ", RoleDuty.Defend, Dm,
            [Attr.Positioning, Attr.Marking, Attr.Tackling, Attr.Concentration, Attr.Anticipation],
            [Attr.Decisions, Attr.Strength, Attr.Composure, Attr.Teamwork]),
        R("HB", "Half Back", "Tiền vệ lùi kẹp trung vệ", RoleDuty.Defend, Dm,
            [Attr.Positioning, Attr.Tackling, Attr.Marking, Attr.Decisions, Attr.Composure],
            [Attr.Passing, Attr.JumpingReach, Attr.Strength, Attr.Concentration, Attr.FirstTouch]),
        R("REG", "Regista", "Nhạc trưởng lùi sâu", RoleDuty.Support, Dm,
            [Attr.Passing, Attr.Vision, Attr.Flair, Attr.Technique, Attr.Composure, Attr.FirstTouch],
            [Attr.Decisions, Attr.OffTheBall, Attr.LongShots, Attr.Teamwork, Attr.Agility]),
        R("RPM", "Roaming Playmaker", "Kiến thiết cơ động", RoleDuty.Support, [PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderCentral],
            [Attr.Passing, Attr.Vision, Attr.Stamina, Attr.WorkRate, Attr.FirstTouch, Attr.Decisions],
            [Attr.OffTheBall, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Composure]),
        R("VOL", "Segundo Volante", "Tiền vệ quét dâng cao", RoleDuty.Support, Dm,
            [Attr.Tackling, Attr.Passing, Attr.Stamina, Attr.WorkRate, Attr.OffTheBall],
            [Attr.LongShots, Attr.Decisions, Attr.Finishing, Attr.Pace, Attr.Positioning]),
        R("VOL", "Segundo Volante", "Tiền vệ quét xâm nhập", RoleDuty.Attack, Dm,
            [Attr.Finishing, Attr.LongShots, Attr.OffTheBall, Attr.Pace, Attr.Stamina],
            [Attr.Tackling, Attr.Passing, Attr.Anticipation, Attr.Acceleration, Attr.WorkRate]),

        // Central Midfielders (12)
        R("CM", "Central Midfielder", "Tiền vệ trung tâm", RoleDuty.Defend, Cm,
            [Attr.Tackling, Attr.Positioning, Attr.Decisions, Attr.Passing, Attr.Concentration],
            [Attr.Marking, Attr.Stamina, Attr.WorkRate, Attr.Teamwork, Attr.FirstTouch]),
        R("CM", "Central Midfielder", "Tiền vệ trung tâm", RoleDuty.Support, Cm,
            [Attr.Passing, Attr.FirstTouch, Attr.Decisions, Attr.Teamwork, Attr.WorkRate],
            [Attr.Vision, Attr.Tackling, Attr.Stamina, Attr.Composure, Attr.Technique]),
        R("CM", "Central Midfielder", "Tiền vệ trung tâm", RoleDuty.Attack, Cm,
            [Attr.OffTheBall, Attr.Passing, Attr.Finishing, Attr.LongShots, Attr.FirstTouch],
            [Attr.Vision, Attr.Decisions, Attr.Acceleration, Attr.Stamina, Attr.Technique]),
        R("CM", "Central Midfielder", "Tiền vệ trung tâm tự động", RoleDuty.Automatic, Cm,
            [Attr.Passing, Attr.Decisions, Attr.Stamina, Attr.WorkRate, Attr.FirstTouch],
            [Attr.Tackling, Attr.Teamwork, Attr.Positioning, Attr.Vision, Attr.OffTheBall]),
        R("BBM", "Box-to-Box Midfielder", "Tiền vệ con thoi", RoleDuty.Support, Cm,
            [Attr.Stamina, Attr.WorkRate, Attr.Passing, Attr.Tackling, Attr.OffTheBall],
            [Attr.Finishing, Attr.LongShots, Attr.Decisions, Attr.Determination, Attr.Pace]),
        R("CAR", "Carrilero", "Tiền vệ con thoi lệch biên", RoleDuty.Support, Cm,
            [Attr.Stamina, Attr.WorkRate, Attr.Passing, Attr.Positioning, Attr.Decisions],
            [Attr.Tackling, Attr.Teamwork, Attr.FirstTouch, Attr.Concentration, Attr.OffTheBall]),
        R("MEZ", "Mezzala", "Tiền vệ tấn công lệch nách", RoleDuty.Support, Cm,
            [Attr.Passing, Attr.Dribbling, Attr.OffTheBall, Attr.Technique, Attr.Vision],
            [Attr.LongShots, Attr.WorkRate, Attr.Stamina, Attr.FirstTouch, Attr.Acceleration]),
        R("MEZ", "Mezzala", "Tiền vệ tấn công lệch nách", RoleDuty.Attack, Cm,
            [Attr.Finishing, Attr.LongShots, Attr.Dribbling, Attr.OffTheBall, Attr.Flair, Attr.Technique],
            [Attr.Passing, Attr.Vision, Attr.Acceleration, Attr.Composure, Attr.FirstTouch]),
        R("AP", "Advanced Playmaker", "Nhạc trưởng tấn công", RoleDuty.Support, [PositionSlot.MidfielderCentral, PositionSlot.AttackingMidCentral],
            [Attr.Vision, Attr.Passing, Attr.FirstTouch, Attr.Technique, Attr.Decisions, Attr.Composure],
            [Attr.Flair, Attr.OffTheBall, Attr.Dribbling, Attr.Teamwork, Attr.Agility]),
        R("AP", "Advanced Playmaker", "Nhạc trưởng tấn công", RoleDuty.Attack, [PositionSlot.MidfielderCentral, PositionSlot.AttackingMidCentral],
            [Attr.Vision, Attr.Passing, Attr.Dribbling, Attr.Flair, Attr.Technique, Attr.FirstTouch],
            [Attr.Acceleration, Attr.OffTheBall, Attr.Composure, Attr.Decisions, Attr.Agility]),
        R("BCM", "Box-Crasher Midfielder", "Tiền vệ xâm nhập vòng cấm", RoleDuty.Attack, Cm,
            [Attr.OffTheBall, Attr.Finishing, Attr.Anticipation, Attr.Heading, Attr.Stamina],
            [Attr.JumpingReach, Attr.Composure, Attr.Acceleration, Attr.WorkRate, Attr.FirstTouch]),
        R("CHM", "Channel Midfielder", "Tiền vệ chạy nách half-space", RoleDuty.Attack, Cm,
            [Attr.OffTheBall, Attr.Acceleration, Attr.Passing, Attr.Crossing, Attr.Dribbling],
            [Attr.Vision, Attr.Stamina, Attr.WorkRate, Attr.FirstTouch, Attr.Finishing]),

        // Wide Midfielders & Wingers (16)
        R("WM", "Wide Midfielder", "Tiền vệ cánh cân bằng", RoleDuty.Defend, WmBoth,
            [Attr.Tackling, Attr.Positioning, Attr.Marking, Attr.Stamina, Attr.WorkRate],
            [Attr.Passing, Attr.Crossing, Attr.Decisions, Attr.Teamwork, Attr.Concentration]),
        R("WM", "Wide Midfielder", "Tiền vệ cánh cân bằng", RoleDuty.Support, WmBoth,
            [Attr.Crossing, Attr.Passing, Attr.Stamina, Attr.WorkRate, Attr.Decisions],
            [Attr.FirstTouch, Attr.Teamwork, Attr.Tackling, Attr.Technique, Attr.Vision]),
        R("WM", "Wide Midfielder", "Tiền vệ cánh cân bằng", RoleDuty.Attack, WmBoth,
            [Attr.Crossing, Attr.OffTheBall, Attr.Passing, Attr.Technique, Attr.Stamina],
            [Attr.Dribbling, Attr.Pace, Attr.FirstTouch, Attr.Decisions, Attr.WorkRate]),
        R("WM", "Wide Midfielder", "Tiền vệ cánh tự động", RoleDuty.Automatic, WmBoth,
            [Attr.Crossing, Attr.Passing, Attr.WorkRate, Attr.Stamina, Attr.Teamwork],
            [Attr.Decisions, Attr.Positioning, Attr.Dribbling, Attr.Tackling, Attr.FirstTouch]),
        R("W", "Winger", "Tiền vệ chạy cánh thuần", RoleDuty.Support, AmWide,
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Technique],
            [Attr.Agility, Attr.Stamina, Attr.OffTheBall, Attr.FirstTouch]),
        R("W", "Winger", "Tiền vệ chạy cánh thuần", RoleDuty.Attack, AmWide,
            [Attr.Crossing, Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Agility, Attr.OffTheBall],
            [Attr.Flair, Attr.Technique, Attr.FirstTouch, Attr.Finishing]),
        R("DW", "Defensive Winger", "Tiền vệ cánh pressing", RoleDuty.Defend, WmBoth,
            [Attr.WorkRate, Attr.Stamina, Attr.Tackling, Attr.Marking, Attr.Aggression],
            [Attr.Crossing, Attr.Pace, Attr.Positioning, Attr.Teamwork, Attr.Determination]),
        R("DW", "Defensive Winger", "Tiền vệ cánh pressing", RoleDuty.Support, WmBoth,
            [Attr.WorkRate, Attr.Stamina, Attr.Crossing, Attr.Tackling, Attr.Teamwork],
            [Attr.Dribbling, Attr.Pace, Attr.OffTheBall, Attr.Determination, Attr.FirstTouch]),
        R("IW", "Inverted Winger", "Tiền vệ cánh nghịch chân", RoleDuty.Support, AmWide,
            [Attr.Dribbling, Attr.Passing, Attr.Vision, Attr.Technique, Attr.Acceleration],
            [Attr.Crossing, Attr.FirstTouch, Attr.LongShots, Attr.OffTheBall, Attr.Agility]),
        R("IW", "Inverted Winger", "Tiền vệ cánh nghịch chân", RoleDuty.Attack, AmWide,
            [Attr.Dribbling, Attr.Acceleration, Attr.Pace, Attr.LongShots, Attr.Technique, Attr.Passing],
            [Attr.Finishing, Attr.Flair, Attr.OffTheBall, Attr.Composure, Attr.Agility]),
        R("WP", "Wide Playmaker", "Kiến thiết lệch biên", RoleDuty.Support, WmBoth,
            [Attr.Vision, Attr.Passing, Attr.FirstTouch, Attr.Technique, Attr.Decisions],
            [Attr.Dribbling, Attr.Composure, Attr.Teamwork, Attr.Flair, Attr.OffTheBall]),
        R("WP", "Wide Playmaker", "Kiến thiết lệch biên", RoleDuty.Attack, WmBoth,
            [Attr.Vision, Attr.Passing, Attr.Dribbling, Attr.Flair, Attr.Technique, Attr.OffTheBall],
            [Attr.Composure, Attr.Acceleration, Attr.FirstTouch, Attr.Decisions, Attr.Finishing]),
        R("IF", "Inside Forward", "Tiền đạo cánh cắt trong", RoleDuty.Support, AmWide,
            [Attr.Dribbling, Attr.Finishing, Attr.OffTheBall, Attr.Acceleration, Attr.Technique],
            [Attr.Passing, Attr.FirstTouch, Attr.Composure, Attr.LongShots, Attr.Pace]),
        R("IF", "Inside Forward", "Tiền đạo cánh cắt trong", RoleDuty.Attack, AmWide,
            [Attr.Finishing, Attr.Dribbling, Attr.Acceleration, Attr.Pace, Attr.OffTheBall, Attr.Composure],
            [Attr.FirstTouch, Attr.Technique, Attr.Agility, Attr.Anticipation, Attr.LongShots]),
        R("WTF", "Wide Target Forward", "Tiền đạo mục tiêu dạt biên", RoleDuty.Support, AmWide,
            [Attr.JumpingReach, Attr.Strength, Attr.Heading, Attr.Bravery, Attr.Teamwork],
            [Attr.OffTheBall, Attr.Stamina, Attr.WorkRate, Attr.FirstTouch, Attr.Crossing]),
        R("WTF", "Wide Target Forward", "Tiền đạo mục tiêu dạt biên", RoleDuty.Attack, AmWide,
            [Attr.JumpingReach, Attr.Heading, Attr.Strength, Attr.Finishing, Attr.OffTheBall],
            [Attr.Bravery, Attr.Composure, Attr.WorkRate, Attr.Balance, Attr.FirstTouch]),
        R("RMD", "Raumdeuter", "Thợ săn khoảng trống", RoleDuty.Attack, AmWide,
            [Attr.OffTheBall, Attr.Anticipation, Attr.Finishing, Attr.Composure, Attr.Decisions],
            [Attr.Concentration, Attr.Acceleration, Attr.WorkRate, Attr.Balance, Attr.Determination]),

        // Attacking Midfielders Central (6)
        R("AM", "Attacking Midfielder", "Tiền vệ tấn công", RoleDuty.Support, Amc,
            [Attr.Passing, Attr.Vision, Attr.FirstTouch, Attr.Technique, Attr.Decisions],
            [Attr.LongShots, Attr.OffTheBall, Attr.Dribbling, Attr.Composure, Attr.Flair]),
        R("AM", "Attacking Midfielder", "Tiền vệ tấn công", RoleDuty.Attack, Amc,
            [Attr.Finishing, Attr.LongShots, Attr.Dribbling, Attr.OffTheBall, Attr.Passing],
            [Attr.Vision, Attr.FirstTouch, Attr.Technique, Attr.Composure, Attr.Flair]),
        R("SS", "Shadow Striker", "Tiền đạo ảo", RoleDuty.Attack, Amc,
            [Attr.Finishing, Attr.OffTheBall, Attr.Acceleration, Attr.Anticipation, Attr.Composure],
            [Attr.Dribbling, Attr.FirstTouch, Attr.Pace, Attr.WorkRate, Attr.Determination]),
        R("EG", "Enganche", "Số 10 cổ điển", RoleDuty.Support, Amc,
            [Attr.Vision, Attr.Passing, Attr.Technique, Attr.FirstTouch, Attr.Composure],
            [Attr.Decisions, Attr.Flair, Attr.LongShots, Attr.OffTheBall, Attr.Teamwork]),
        R("T", "Trequartista", "Nghệ sĩ tự do số 10", RoleDuty.Attack, [PositionSlot.AttackingMidCentral, PositionSlot.Striker, PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidRight],
            [Attr.Flair, Attr.Vision, Attr.Dribbling, Attr.Passing, Attr.Technique, Attr.OffTheBall],
            [Attr.Finishing, Attr.FirstTouch, Attr.Composure, Attr.Acceleration, Attr.Agility]),
        R("FRP", "Free-Role Playmaker", "Nhạc trưởng di chuyển tự do", RoleDuty.Attack, Amc,
            [Attr.Flair, Attr.Vision, Attr.OffTheBall, Attr.Passing, Attr.Dribbling],
            [Attr.Agility, Attr.Technique, Attr.Acceleration, Attr.Decisions, Attr.Finishing]),

        // Strikers (14)
        R("AF", "Advanced Forward", "Tiền đạo cắm dâng cao", RoleDuty.Attack, St,
            [Attr.Finishing, Attr.OffTheBall, Attr.Acceleration, Attr.Pace, Attr.Composure, Attr.Dribbling],
            [Attr.FirstTouch, Attr.Technique, Attr.Anticipation, Attr.Agility, Attr.WorkRate]),
        R("DLF", "Deep-Lying Forward", "Tiền đạo lùi làm bóng", RoleDuty.Support, St,
            [Attr.Passing, Attr.FirstTouch, Attr.Composure, Attr.Decisions, Attr.Strength],
            [Attr.Vision, Attr.Finishing, Attr.OffTheBall, Attr.Technique, Attr.Teamwork]),
        R("DLF", "Deep-Lying Forward", "Tiền đạo lùi dứt điểm", RoleDuty.Attack, St,
            [Attr.Finishing, Attr.FirstTouch, Attr.Passing, Attr.Composure, Attr.OffTheBall],
            [Attr.Vision, Attr.Strength, Attr.Technique, Attr.Anticipation, Attr.Decisions]),
        R("PF", "Pressing Forward", "Tiền đạo pressing", RoleDuty.Defend, St,
            [Attr.WorkRate, Attr.Stamina, Attr.Aggression, Attr.Bravery, Attr.Tackling],
            [Attr.Pace, Attr.Strength, Attr.Teamwork, Attr.Anticipation, Attr.Determination]),
        R("PF", "Pressing Forward", "Tiền đạo pressing", RoleDuty.Support, St,
            [Attr.WorkRate, Attr.Stamina, Attr.Aggression, Attr.Passing, Attr.OffTheBall],
            [Attr.Finishing, Attr.Strength, Attr.Teamwork, Attr.Pace, Attr.Bravery]),
        R("PF", "Pressing Forward", "Tiền đạo pressing", RoleDuty.Attack, St,
            [Attr.WorkRate, Attr.Stamina, Attr.Acceleration, Attr.Finishing, Attr.OffTheBall],
            [Attr.Aggression, Attr.Composure, Attr.Anticipation, Attr.Pace, Attr.Strength]),
        R("P", "Poacher", "Tiền đạo chớp thời cơ", RoleDuty.Attack, St,
            [Attr.Finishing, Attr.OffTheBall, Attr.Anticipation, Attr.Composure, Attr.FirstTouch],
            [Attr.Acceleration, Attr.Concentration, Attr.Decisions, Attr.Heading]),
        R("TF", "Target Forward", "Tiền đạo mục tiêu", RoleDuty.Support, St,
            [Attr.JumpingReach, Attr.Strength, Attr.Heading, Attr.Bravery, Attr.FirstTouch],
            [Attr.Teamwork, Attr.Passing, Attr.Balance, Attr.Composure, Attr.Aggression]),
        R("TF", "Target Forward", "Tiền đạo mục tiêu", RoleDuty.Attack, St,
            [Attr.JumpingReach, Attr.Heading, Attr.Strength, Attr.Finishing, Attr.Bravery],
            [Attr.OffTheBall, Attr.Composure, Attr.Balance, Attr.FirstTouch, Attr.Determination]),
        R("CF", "Complete Forward", "Tiền đạo toàn năng", RoleDuty.Support, St,
            [Attr.FirstTouch, Attr.Passing, Attr.Dribbling, Attr.Strength, Attr.Vision, Attr.OffTheBall],
            [Attr.Finishing, Attr.Composure, Attr.Heading, Attr.Technique, Attr.Acceleration]),
        R("CF", "Complete Forward", "Tiền đạo toàn năng", RoleDuty.Attack, St,
            [Attr.Finishing, Attr.Dribbling, Attr.OffTheBall, Attr.Composure, Attr.Strength, Attr.Acceleration],
            [Attr.FirstTouch, Attr.Heading, Attr.Technique, Attr.Pace, Attr.JumpingReach]),
        R("F9", "False Nine", "Số 9 ảo", RoleDuty.Support, St,
            [Attr.Vision, Attr.Passing, Attr.Dribbling, Attr.FirstTouch, Attr.Composure, Attr.Decisions],
            [Attr.Technique, Attr.OffTheBall, Attr.Flair, Attr.Agility, Attr.Acceleration]),
        R("SSP", "Split Striker", "Tiền đạo lệch biên vòng cấm", RoleDuty.Attack, St,
            [Attr.Pace, Attr.Acceleration, Attr.OffTheBall, Attr.Finishing, Attr.Dribbling],
            [Attr.Crossing, Attr.Composure, Attr.FirstTouch, Attr.Stamina, Attr.Agility]),
    ];

    public static RoleDefinition? Find(string? uniqueKeyOrShort)
    {
        if (string.IsNullOrWhiteSpace(uniqueKeyOrShort)) return null;
        return All.FirstOrDefault(r =>
            r.UniqueKey.Equals(uniqueKeyOrShort, StringComparison.OrdinalIgnoreCase)
            || r.ShortLabel.Equals(uniqueKeyOrShort, StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<RoleDefinition> ForSlot(PositionSlot slot) =>
        All.Where(r => r.ValidSlots.Contains(slot)).ToArray();

    public static RoleDefinition DefaultForSlot(PositionSlot slot) =>
        ForSlot(slot).FirstOrDefault() ?? All.First(r => r.Code == "CM" && r.Duty == RoleDuty.Support);
}

public sealed record PlayerRoleScore(RoleDefinition Role, double Score, string Grade);

public static class RoleEvaluator
{
    public static double RawRoleFit(PlayerEntity player, RoleDefinition role)
    {
        double weightedSum = 0;
        double totalWeight = 0;
        foreach (Attr a in role.Primary)
        {
            weightedSum += player.GetAttr(a) * 3.0;
            totalWeight += 3.0;
        }
        foreach (Attr a in role.Secondary)
        {
            weightedSum += player.GetAttr(a) * 1.5;
            totalWeight += 1.5;
        }
        if (totalWeight <= 0) return 0;
        return (weightedSum / totalWeight) * 5.0; // 0..100 scale
    }

    public static double ScoreForSlot(PlayerEntity player, PositionSlot slot, RoleDefinition role, int? styleBoostPct = null)
    {
        double raw = RawRoleFit(player, role);
        int familiarity = Math.Clamp(player.GetPos(slot), 1, 20);
        // Natural (18-20) retains ~100%; accomplished (15-17) slight dip; out-of-position drops proportionally
        double factor = familiarity >= 18
            ? 1.0
            : familiarity >= 14
                ? 0.90 + (familiarity - 14) * 0.024
                : 0.56 + (familiarity - 1) * 0.025;
        double score = raw * factor;
        if (styleBoostPct.HasValue)
            score = Math.Clamp(score + styleBoostPct.Value * 0.15, 0, 100);
        return Math.Round(Math.Clamp(score, 0, 100), 1);
    }

    public static string GradeOf(double score) => score switch
    {
        >= 84.0 => "S",
        >= 74.0 => "A",
        >= 64.0 => "B",
        >= 52.0 => "C",
        _ => "D",
    };

    public static IReadOnlyList<PlayerRoleScore> TopRoles(PlayerEntity player, int count = 3)
    {
        var list = new List<PlayerRoleScore>();
        foreach (var role in RoleCatalog.All)
        {
            PositionSlot bestSlot = role.ValidSlots[0];
            int bestFam = 0;
            foreach (var s in role.ValidSlots)
            {
                int fam = player.GetPos(s);
                if (fam > bestFam) { bestFam = fam; bestSlot = s; }
            }
            double sc = ScoreForSlot(player, bestSlot, role);
            list.Add(new PlayerRoleScore(role, sc, GradeOf(sc)));
        }
        return list.OrderByDescending(r => r.Score).Take(count).ToArray();
    }

    public static RoleDefinition BestRoleForSlot(PlayerEntity player, PositionSlot slot)
    {
        var candidates = RoleCatalog.ForSlot(slot);
        RoleDefinition best = candidates[0];
        double bestScore = -1;
        foreach (var r in candidates)
        {
            double s = ScoreForSlot(player, slot, r);
            if (s > bestScore) { bestScore = s; best = r; }
        }
        return best;
    }

    public static PositionSlot BestSlotForRole(PlayerEntity player, RoleDefinition role)
    {
        if (role.ValidSlots.Count == 0) return PositionSlot.Striker;
        PositionSlot best = role.ValidSlots[0];
        byte bestFit = player.Positions[(int)best];
        for (int i = 1; i < role.ValidSlots.Count; i++)
        {
            var slot = role.ValidSlots[i];
            byte fit = player.Positions[(int)slot];
            if (fit > bestFit)
            {
                bestFit = fit;
                best = slot;
            }
        }
        return best;
    }
}
