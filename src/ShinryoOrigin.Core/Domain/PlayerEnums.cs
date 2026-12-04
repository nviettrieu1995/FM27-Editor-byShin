namespace ShinryoOrigin.Core.Domain;

/// <summary>The 14 tactical positional ratings stored on each Football Manager player.</summary>
public enum PositionSlot
{
    Goalkeeper = 0,
    DefenderLeft = 1,
    DefenderCentral = 2,
    DefenderRight = 3,
    WingBackLeft = 4,
    WingBackRight = 5,
    DefensiveMidfielder = 6,
    MidfielderLeft = 7,
    MidfielderCentral = 8,
    MidfielderRight = 9,
    AttackingMidLeft = 10,
    AttackingMidCentral = 11,
    AttackingMidRight = 12,
    Striker = 13,
}

public enum AttrCategory
{
    Technical,
    Mental,
    Physical,
    Goalkeeping,
    Hidden,
    Foot,
}

/// <summary>All 54 Football Manager player attributes (0..20 display scale; internal 0..100 scale / 5).</summary>
public enum Attr
{
    Crossing = 0,
    Dribbling,
    Finishing,
    Heading,
    LongShots,
    Marking,
    OffTheBall,
    Passing,
    PenaltyTaking,
    Tackling,
    Vision,
    Handling,
    AerialReach,
    CommandOfArea,
    Communication,
    Kicking,
    Throwing,
    Anticipation,
    Decisions,
    OneOnOnes,
    Positioning,
    Reflexes,
    FirstTouch,
    Technique,
    LeftFoot,
    RightFoot,
    Flair,
    Corners,
    Teamwork,
    WorkRate,
    LongThrows,
    Eccentricity,
    RushingOut,
    TendencyToPunch,
    Acceleration,
    FreeKicks,
    Strength,
    Stamina,
    Pace,
    JumpingReach,
    Leadership,
    Dirtiness,
    Balance,
    Bravery,
    Consistency,
    Aggression,
    Agility,
    ImportantMatches,
    InjuryProneness,
    Versatility,
    NaturalFitness,
    Determination,
    Composure,
    Concentration,
}

public enum PersonalityTrait
{
    Adaptability = 0,
    Ambition = 1,
    Loyalty = 2,
    Pressure = 3,
    Professionalism = 4,
    Sportsmanship = 5,
    Temperament = 6,
    Controversy = 7,
}

/// <summary>64-bit bitmask representing Football Manager Player Traits / Preferred Moves.</summary>
[Flags]
public enum TraitFlag : ulong
{
    None = 0UL,
    RunsWithBallDownLeft = 1UL << 0,
    RunsWithBallDownRight = 1UL << 1,
    RunsWithBallThroughCentre = 1UL << 2,
    GetsIntoOppositionArea = 1UL << 3,
    MovesIntoChannels = 1UL << 4,
    GetsForwardWheneverPossible = 1UL << 5,
    StaysBackAtAllTimes = 1UL << 6,
    PlaysShortSimplePasses = 1UL << 7,
    TriesKillerBallsOften = 1UL << 8,
    ShootsFromDistance = 1UL << 9,
    ShootsWithPower = 1UL << 10,
    PlacesShots = 1UL << 11,
    CurlsBall = 1UL << 12,
    LikesToRoundKeeper = 1UL << 13,
    LikesToLobKeeper = 1UL << 14,
    PlaysOneTwos = 1UL << 15,
    LikesToBeatOpponentRepeatedly = 1UL << 16,
    DictatesTempo = 1UL << 17,
    ComesDeepToGetBall = 1UL << 18,
    HugsLine = 1UL << 19,
    CutsInsideFromBothWings = 1UL << 20,
    CutsInsideFromLeftWing = 1UL << 21,
    CutsInsideFromRightWing = 1UL << 22,
    StopsPlay = 1UL << 23,
    KnocksBallPastOpponent = 1UL << 24,
    RunsWithBallOften = 1UL << 25,
    RunsWithBallRarely = 1UL << 26,
    AttemptsOverheadKicks = 1UL << 27,
    LooksForPassRatherThanAttemptingToScore = 1UL << 28,
    PlaysNoThroughBalls = 1UL << 29,
    TriesLongRangePasses = 1UL << 30,
    SwitchesBallToOtherFlank = 1UL << 31,
    TriesFirstTimeShots = 1UL << 32,
    HitsFreeKicksWithPower = 1UL << 33,
    TriesLongRangeFreeKicks = 1UL << 34,
    DivesIntoTackles = 1UL << 35,
    DoesNotDiveIntoTackles = 1UL << 36,
    MarksOpponentTightly = 1UL << 37,
    WindsUpOpponents = 1UL << 38,
    ArguesWithOfficials = 1UL << 39,
    PlaysWayOutOfTrouble = 1UL << 40,
    AvoidsUsingWeakerFoot = 1UL << 41,
    AttemptsToDevelopWeakerFoot = 1UL << 42,
    ArrivesLateInOppositionArea = 1UL << 43,
    PossessesLongFlatThrow = 1UL << 44,
    BringsBallOutOfDefence = 1UL << 45,
    GetsCrowdGoing = 1UL << 46,
    UsesOutsideOfBoot = 1UL << 47,
}

public static class EnumCatalog
{
    public static readonly IReadOnlyList<Attr> StandardPlayerAttrs =
    [
        Attr.Crossing, Attr.Dribbling, Attr.Finishing, Attr.FirstTouch, Attr.FreeKicks, Attr.Heading,
        Attr.LongShots, Attr.LongThrows, Attr.Marking, Attr.Passing, Attr.PenaltyTaking, Attr.Tackling,
        Attr.Technique, Attr.Corners,
        Attr.Aggression, Attr.Anticipation, Attr.Bravery, Attr.Composure, Attr.Concentration, Attr.Decisions,
        Attr.Determination, Attr.Flair, Attr.Leadership, Attr.OffTheBall, Attr.Positioning, Attr.Teamwork,
        Attr.Vision, Attr.WorkRate,
        Attr.Acceleration, Attr.Agility, Attr.Balance, Attr.JumpingReach, Attr.NaturalFitness, Attr.Pace,
        Attr.Stamina, Attr.Strength,
    ];

    public static readonly IReadOnlyList<Attr> GoalkeeperAttrs =
    [
        Attr.AerialReach, Attr.CommandOfArea, Attr.Communication, Attr.Eccentricity, Attr.FirstTouch,
        Attr.Handling, Attr.Kicking, Attr.OneOnOnes, Attr.Passing, Attr.Reflexes, Attr.RushingOut,
        Attr.TendencyToPunch, Attr.Throwing,
    ];

    public static readonly IReadOnlyList<Attr> HiddenAttrs =
    [
        Attr.Consistency, Attr.Dirtiness, Attr.ImportantMatches, Attr.InjuryProneness, Attr.Versatility,
    ];

    public static AttrCategory CategoryOf(Attr attr) => attr switch
    {
        Attr.AerialReach or Attr.CommandOfArea or Attr.Communication or Attr.Eccentricity or Attr.Handling
            or Attr.Kicking or Attr.OneOnOnes or Attr.Reflexes or Attr.RushingOut or Attr.TendencyToPunch
            or Attr.Throwing => AttrCategory.Goalkeeping,
        Attr.Consistency or Attr.Dirtiness or Attr.ImportantMatches or Attr.InjuryProneness
            or Attr.Versatility => AttrCategory.Hidden,
        Attr.LeftFoot or Attr.RightFoot => AttrCategory.Foot,
        Attr.Aggression or Attr.Anticipation or Attr.Bravery or Attr.Composure or Attr.Concentration
            or Attr.Decisions or Attr.Determination or Attr.Flair or Attr.Leadership or Attr.OffTheBall
            or Attr.Positioning or Attr.Teamwork or Attr.Vision or Attr.WorkRate => AttrCategory.Mental,
        Attr.Acceleration or Attr.Agility or Attr.Balance or Attr.JumpingReach or Attr.NaturalFitness
            or Attr.Pace or Attr.Stamina or Attr.Strength => AttrCategory.Physical,
        _ => AttrCategory.Technical,
    };

    public static string ShortPosCode(PositionSlot slot) => slot switch
    {
        PositionSlot.Goalkeeper => "GK",
        PositionSlot.DefenderLeft => "DL",
        PositionSlot.DefenderCentral => "DC",
        PositionSlot.DefenderRight => "DR",
        PositionSlot.WingBackLeft => "WBL",
        PositionSlot.WingBackRight => "WBR",
        PositionSlot.DefensiveMidfielder => "DM",
        PositionSlot.MidfielderLeft => "ML",
        PositionSlot.MidfielderCentral => "MC",
        PositionSlot.MidfielderRight => "MR",
        PositionSlot.AttackingMidLeft => "AML",
        PositionSlot.AttackingMidCentral => "AMC",
        PositionSlot.AttackingMidRight => "AMR",
        PositionSlot.Striker => "ST",
        _ => "MC",
    };

    public static (string En, string Vi) AttrName(Attr attr) => attr switch
    {
        Attr.Crossing => ("Crossing", "Tạt bóng"),
        Attr.Dribbling => ("Dribbling", "Rê bóng"),
        Attr.Finishing => ("Finishing", "Dứt điểm"),
        Attr.Heading => ("Heading", "Đánh đầu"),
        Attr.LongShots => ("Long Shots", "Sút xa"),
        Attr.Marking => ("Marking", "Kèm người"),
        Attr.OffTheBall => ("Off The Ball", "Chạy chỗ"),
        Attr.Passing => ("Passing", "Chuyền bóng"),
        Attr.PenaltyTaking => ("Penalty Taking", "Phạt đền"),
        Attr.Tackling => ("Tackling", "Tắc bóng"),
        Attr.Vision => ("Vision", "Tầm nhìn"),
        Attr.Handling => ("Handling", "Bắt dính"),
        Attr.AerialReach => ("Aerial Reach", "Bắt bóng bổng"),
        Attr.CommandOfArea => ("Command of Area", "Làm chủ vòng cấm"),
        Attr.Communication => ("Communication", "Chỉ huy hàng thủ"),
        Attr.Kicking => ("Kicking", "Phát bóng"),
        Attr.Throwing => ("Throwing", "Ném bóng"),
        Attr.Anticipation => ("Anticipation", "Phán đoán"),
        Attr.Decisions => ("Decisions", "Ra quyết định"),
        Attr.OneOnOnes => ("One on Ones", "Đối mặt 1v1"),
        Attr.Positioning => ("Positioning", "Chọn vị trí"),
        Attr.Reflexes => ("Reflexes", "Phản xạ"),
        Attr.FirstTouch => ("First Touch", "Bước một"),
        Attr.Technique => ("Technique", "Kỹ thuật"),
        Attr.LeftFoot => ("Left Foot", "Chân trái"),
        Attr.RightFoot => ("Right Foot", "Chân phải"),
        Attr.Flair => ("Flair", "Ngẫu hứng"),
        Attr.Corners => ("Corners", "Phạt góc"),
        Attr.Teamwork => ("Teamwork", "Đồng đội"),
        Attr.WorkRate => ("Work Rate", "Chăm chỉ"),
        Attr.LongThrows => ("Long Throws", "Ném biên dài"),
        Attr.Eccentricity => ("Eccentricity", "Đột biến (TM)"),
        Attr.RushingOut => ("Rushing Out", "Băng ra"),
        Attr.TendencyToPunch => ("Tendency to Punch", "Đấm bóng"),
        Attr.Acceleration => ("Acceleration", "Tăng tốc"),
        Attr.FreeKicks => ("Free Kick Taking", "Đá phạt"),
        Attr.Strength => ("Strength", "Sức mạnh"),
        Attr.Stamina => ("Stamina", "Thể lực"),
        Attr.Pace => ("Pace", "Tốc độ"),
        Attr.JumpingReach => ("Jumping Reach", "Sức bật"),
        Attr.Leadership => ("Leadership", "Lãnh đạo"),
        Attr.Dirtiness => ("Dirtiness", "Tiểu xảo"),
        Attr.Balance => ("Balance", "Thăng bằng"),
        Attr.Bravery => ("Bravery", "Quả cảm"),
        Attr.Consistency => ("Consistency", "Ổn định"),
        Attr.Aggression => ("Aggression", "Quyết liệt"),
        Attr.Agility => ("Agility", "Khéo léo"),
        Attr.ImportantMatches => ("Important Matches", "Trận cầu lớn"),
        Attr.InjuryProneness => ("Injury Proneness", "Dễ chấn thương"),
        Attr.Versatility => ("Versatility", "Đa năng"),
        Attr.NaturalFitness => ("Natural Fitness", "Thể chất tự nhiên"),
        Attr.Determination => ("Determination", "Quyết tâm"),
        Attr.Composure => ("Composure", "Bình tĩnh"),
        Attr.Concentration => ("Concentration", "Tập trung"),
        _ => (attr.ToString(), attr.ToString()),
    };

    public static (string En, string Vi) TraitName(TraitFlag trait) => trait switch
    {
        TraitFlag.RunsWithBallDownLeft => ("Runs With Ball Down Left", "Dốc bóng cánh trái"),
        TraitFlag.RunsWithBallDownRight => ("Runs With Ball Down Right", "Dốc bóng cánh phải"),
        TraitFlag.RunsWithBallThroughCentre => ("Runs With Ball Through Centre", "Dốc bóng trung lộ"),
        TraitFlag.GetsIntoOppositionArea => ("Gets Into Opposition Area", "Băng vào vòng cấm đối phương"),
        TraitFlag.MovesIntoChannels => ("Moves Into Channels", "Di chuyển vào nách"),
        TraitFlag.GetsForwardWheneverPossible => ("Gets Forward Whenever Possible", "Dâng cao mỗi khi có cơ hội"),
        TraitFlag.StaysBackAtAllTimes => ("Stays Back At All Times", "Luôn giữ vị trí lùi sâu"),
        TraitFlag.PlaysShortSimplePasses => ("Plays Short Simple Passes", "Chuyền ngắn đơn giản"),
        TraitFlag.TriesKillerBallsOften => ("Tries Killer Balls Often", "Thường xuyên chọc khe mạo hiểm"),
        TraitFlag.ShootsFromDistance => ("Shoots From Distance", "Thích sút xa"),
        TraitFlag.ShootsWithPower => ("Shoots With Power", "Sút bóng uy lực"),
        TraitFlag.PlacesShots => ("Places Shots", "Cứa lòng / đặt lòng"),
        TraitFlag.CurlsBall => ("Curls Ball", "Cứa bóng xoáy"),
        TraitFlag.LikesToRoundKeeper => ("Likes To Round Keeper", "Thích rê qua thủ môn"),
        TraitFlag.LikesToLobKeeper => ("Likes To Lob Keeper", "Thích lốp bóng qua thủ môn"),
        TraitFlag.PlaysOneTwos => ("Plays One-Twos", "Phối hợp bật nhả 1-2"),
        TraitFlag.LikesToBeatOpponentRepeatedly => ("Beats Opponent Repeatedly", "Thích qua người liên tục"),
        TraitFlag.DictatesTempo => ("Dictates Tempo", "Điều tiết nhịp độ trận đấu"),
        TraitFlag.ComesDeepToGetBall => ("Comes Deep To Get Ball", "Lùi sâu nhận bóng"),
        TraitFlag.HugsLine => ("Hugs Line", "Bám biên rộng"),
        TraitFlag.CutsInsideFromBothWings => ("Cuts Inside From Both Wings", "Cắt vào trong từ hai cánh"),
        TraitFlag.CutsInsideFromLeftWing => ("Cuts Inside From Left Wing", "Cắt vào trong từ cánh trái"),
        TraitFlag.CutsInsideFromRightWing => ("Cuts Inside From Right Wing", "Cắt vào trong từ cánh phải"),
        TraitFlag.StopsPlay => ("Stops Play", "Hãm nhịp / giữ bóng"),
        TraitFlag.KnocksBallPastOpponent => ("Knocks Ball Past Opponent", "Đẩy bóng dài vượt đối thủ"),
        TraitFlag.RunsWithBallOften => ("Runs With Ball Often", "Thường xuyên cầm bóng đột phá"),
        TraitFlag.RunsWithBallRarely => ("Runs With Ball Rarely", "Ít khi rê dắt bóng"),
        TraitFlag.AttemptsOverheadKicks => ("Attempts Overhead Kicks", "Thích ngả người móc bóng"),
        TraitFlag.LooksForPassRatherThanAttemptingToScore => ("Looks For Pass Over Shot", "Ưu tiên chuyền hơn tự dứt điểm"),
        TraitFlag.PlaysNoThroughBalls => ("Plays No Through Balls", "Không chọc khe mạo hiểm"),
        TraitFlag.TriesLongRangePasses => ("Tries Long Range Passes", "Hay chuyền dài vượt tuyến"),
        TraitFlag.SwitchesBallToOtherFlank => ("Switches Ball To Other Flank", "Chuyển cánh đổi hướng tấn công"),
        TraitFlag.TriesFirstTimeShots => ("Tries First Time Shots", "Dứt điểm một chạm"),
        TraitFlag.HitsFreeKicksWithPower => ("Hits Free Kicks With Power", "Đá phạt trực tiếp uy lực"),
        TraitFlag.TriesLongRangeFreeKicks => ("Tries Long Range Free Kicks", "Sút phạt từ cự ly xa"),
        TraitFlag.DivesIntoTackles => ("Dives Into Tackles", "Hay xoạc bóng quyết liệt"),
        TraitFlag.DoesNotDiveIntoTackles => ("Does Not Dive Into Tackles", "Không xoạc bóng liều lĩnh"),
        TraitFlag.MarksOpponentTightly => ("Marks Opponent Tightly", "Kèm người áp sát"),
        TraitFlag.WindsUpOpponents => ("Winds Up Opponents", "Khiêu khích tâm lý đối thủ"),
        TraitFlag.ArguesWithOfficials => ("Argues With Officials", "Hay tranh cãi trọng tài"),
        TraitFlag.PlaysWayOutOfTrouble => ("Plays Way Out Of Trouble", "Bình tĩnh phối hợp thoát pressing"),
        TraitFlag.AvoidsUsingWeakerFoot => ("Avoids Using Weaker Foot", "Tránh dùng chân không thuận"),
        TraitFlag.AttemptsToDevelopWeakerFoot => ("Attempts To Develop Weaker Foot", "Chủ động rèn chân không thuận"),
        TraitFlag.ArrivesLateInOppositionArea => ("Arrives Late In Opposition Area", "Băng tuyến hai muộn vào vòng cấm"),
        TraitFlag.PossessesLongFlatThrow => ("Possesses Long Flat Throw", "Ném biên xa căng"),
        TraitFlag.BringsBallOutOfDefence => ("Brings Ball Out Of Defence", "Dẫn bóng triển khai từ hàng thủ"),
        TraitFlag.GetsCrowdGoing => ("Gets Crowd Going", "Khuấy động khán giả"),
        TraitFlag.UsesOutsideOfBoot => ("Uses Outside Of Boot", "Chuyền/sút bằng má ngoài"),
        _ => (trait.ToString(), trait.ToString()),
    };

    public static IReadOnlyList<TraitFlag> AllTraits { get; } = Enum.GetValues<TraitFlag>()
        .Where(t => t != TraitFlag.None)
        .ToArray();
}
