using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Regen;

/// <summary>Wonderkid potential &amp; readiness tiers (C -&gt; SS).</summary>
public enum WonderkidTier
{
    C = 0,
    B = 1,
    A = 2,
    S = 3,
    SS = 4,
}

public sealed record WonderkidTierSpec(
    WonderkidTier Tier,
    string Code,
    string LabelEn,
    string LabelVi,
    string SubtitleVi,
    short PaMin,
    short PaMax,
    short YouthCaMin,
    short YouthCaMax,
    short StarterCaMin,
    short StarterCaMax,
    int KeyAttrMin,
    int KeyAttrMax,
    int ProDetMin,
    int ProDetMax,
    int ConsImpMin,
    int ConsImpMax,
    int InjMax,
    string AccentHex);

public static class WonderkidTierCatalog
{
    public static readonly IReadOnlyList<WonderkidTierSpec> All =
    [
        new(
            WonderkidTier.C, "C", "Tier C · Prospect", "Hạng C · Triển vọng",
            "PA 145–155 · Trụ cột giải vừa / dự bị CLB lớn",
            145, 155, 95, 114, 116, 128, 12, 15, 13, 15, 12, 14, 10, "#94A3B8"),
        new(
            WonderkidTier.B, "B", "Tier B · Wonderkid", "Hạng B · Sao mai",
            "PA 156–167 · Đá chính Top 5 giải VĐQG",
            156, 167, 108, 126, 130, 142, 13, 16, 14, 16, 13, 15, 9, "#38BDF8"),
        new(
            WonderkidTier.A, "A", "Tier A · Elite Gem", "Hạng A · Ngọc quý",
            "PA 168–178 · Ngôi sao C1, đá chính đội bóng lớn",
            168, 178, 122, 140, 145, 158, 15, 17, 15, 18, 15, 17, 7, "#22B07D"),
        new(
            WonderkidTier.S, "S", "Tier S · World Class", "Hạng S · Siêu sao thế hệ",
            "PA 179–189 · Ứng viên Quả Bóng Vàng tương lai",
            179, 189, 136, 154, 160, 174, 16, 18, 16, 19, 16, 18, 5, "#8B8CF2"),
        new(
            WonderkidTier.SS, "SS", "Tier SS · Generational Icon", "Hạng SS · Kiệt xuất trăm năm có một",
            "PA 190–200 · Đẳng cấp Huyền thoại (Goat-tier)",
            190, 200, 150, 168, 176, 192, 17, 20, 18, 20, 18, 20, 4, "#E09F3E"),
    ];

    public static WonderkidTierSpec Get(WonderkidTier tier) => All.First(x => x.Tier == tier);
}

public sealed record LegendTemplate(
    string Key,
    string Name,
    string Era,
    string NationalityName,
    string FavouredClub,
    string RoleCode,
    string ArchetypeVi,
    string ArchetypeEn,
    int TypicalHeightCm,
    PositionSlot PrimaryPosition,
    IReadOnlyList<PositionSlot> SecondaryPositions,
    byte LeftFoot,
    byte RightFoot,
    IReadOnlyDictionary<Attr, byte> PrimeAttributes,
    TraitFlag SignatureTraits,
    IReadOnlyDictionary<PersonalityTrait, byte> PersonalityTargets,
    string LegacySurname,
    IReadOnlyList<string> HeirFirstNames,
    string RelationPrefixVi,
    string RelationPrefixEn,
    string BackstoryVi,
    string BackstoryEn);

public static class LegendCatalog
{
    public static readonly IReadOnlyList<LegendTemplate> All = BuildCatalog();

    public static LegendTemplate? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(l => string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase));

    static Dictionary<Attr, byte> BuildAttrs(params (Attr Attr, int Val)[] pairs)
    {
        var map = new Dictionary<Attr, byte>();
        foreach (var (a, v) in pairs)
            map[a] = (byte)Math.Clamp(v, 1, 20);
        return map;
    }

    static Dictionary<PersonalityTrait, byte> BuildPersonality(int prof, int amb, int loy, int press, int sport, int temp, int adapt, int contro) => new()
    {
        [PersonalityTrait.Professionalism] = (byte)prof,
        [PersonalityTrait.Ambition] = (byte)amb,
        [PersonalityTrait.Loyalty] = (byte)loy,
        [PersonalityTrait.Pressure] = (byte)press,
        [PersonalityTrait.Sportsmanship] = (byte)sport,
        [PersonalityTrait.Temperament] = (byte)temp,
        [PersonalityTrait.Adaptability] = (byte)adapt,
        [PersonalityTrait.Controversy] = (byte)contro,
    };

    static LegendTemplate L(
        string key, string name, string era, string nation, string club, string roleCode,
        string archVi, string archEn, int heightCm,
        PositionSlot pos, PositionSlot[] sec, byte lf, byte rf,
        TraitFlag traits,
        (Attr Attr, int Val)[] attrs,
        Dictionary<PersonalityTrait, byte> pers,
        string surname, string[] heirFirstNames,
        string relVi, string relEn, string storyVi, string storyEn) =>
        new(key, name, era, nation, club, roleCode, archVi, archEn, heightCm,
            pos, sec, lf, rf, BuildAttrs(attrs), traits, pers,
            surname, heirFirstNames, relVi, relEn, storyVi, storyEn);

    static IReadOnlyList<LegendTemplate> BuildCatalog()
    {
        var modelCitizen = BuildPersonality(19, 17, 17, 19, 17, 17, 15, 2);
        var drivenIcon = BuildPersonality(19, 20, 14, 19, 14, 14, 16, 6);
        var flairArtist = BuildPersonality(15, 18, 14, 18, 14, 12, 16, 9);
        var warriorCaptain = BuildPersonality(18, 17, 18, 20, 13, 12, 14, 8);
        var maverickGenius = BuildPersonality(14, 19, 15, 18, 11, 10, 16, 13);

        return
        [
            // ==================== GOALKEEPERS ====================
            L("buffon", "Gianluigi Buffon", "1995–2023 · Parma / Juventus", "Italy", "Juventus", "GK (D)",
              "Thủ môn Đẳng cấp (Traditional Shot-Stopper)", "Iconic Shot-Stopper GK", 192,
              PositionSlot.Goalkeeper, [], 12, 20,
              TraitFlag.PossessesLongFlatThrow | TraitFlag.PlaysWayOutOfTrouble | TraitFlag.DoesNotDiveIntoTackles,
              [
                  (Attr.Reflexes, 20), (Attr.OneOnOnes, 19), (Attr.Handling, 19), (Attr.CommandOfArea, 20),
                  (Attr.Communication, 20), (Attr.Positioning, 20), (Attr.AerialReach, 18), (Attr.Decisions, 18),
                  (Attr.Anticipation, 19), (Attr.Composure, 19), (Attr.Concentration, 19), (Attr.Bravery, 19),
                  (Attr.Leadership, 20), (Attr.Determination, 19), (Attr.Agility, 17), (Attr.Consistency, 19),
                  (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Buffon", ["Louis Thomas", "Matteo", "Lorenzo", "Federico"],
              "Con trai của", "Son of",
              "Thừa hưởng phản xạ xuất thần và uy quyền chỉ huy hàng thủ từ người cha Gianluigi Buffon.",
              "Inherits world-class shot-stopping instincts and commanding box authority from father Gianluigi Buffon."),

            L("neuer", "Manuel Neuer", "2006– · Schalke / Bayern", "Germany", "FC Bayern", "SK (A)",
              "Thủ môn Quét Khai sinh (Sweeper Keeper)", "Revolutionary Sweeper Keeper", 193,
              PositionSlot.Goalkeeper, [], 16, 20,
              TraitFlag.PossessesLongFlatThrow | TraitFlag.PlaysShortSimplePasses | TraitFlag.TriesLongRangePasses | TraitFlag.PlaysWayOutOfTrouble,
              [
                  (Attr.RushingOut, 20), (Attr.OneOnOnes, 20), (Attr.Reflexes, 19), (Attr.Kicking, 19),
                  (Attr.Throwing, 19), (Attr.Passing, 17), (Attr.FirstTouch, 16), (Attr.CommandOfArea, 19),
                  (Attr.Communication, 19), (Attr.AerialReach, 18), (Attr.Decisions, 19), (Attr.Composure, 20),
                  (Attr.Anticipation, 19), (Attr.Bravery, 20), (Attr.Eccentricity, 16), (Attr.Leadership, 19),
                  (Attr.Consistency, 18), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Neuer", ["Lukas", "Felix", "Jonas", "Maximilian"],
              "Con trai của", "Son of",
              "Bản sao Sweeper Keeper hiện đại: băng ra cắt bóng ngoài vòng cấm và phát động tấn công như một libero.",
              "Modern Sweeper Keeper heir who rushes out bravely to sweep danger and launch rapid counter-attacks."),

            // ==================== DEFENDERS ====================
            L("maldini", "Paolo Maldini", "1985–2009 · AC Milan", "Italy", "Milan", "BPD / FB (D)",
              "Hậu vệ Hoàn hảo (Il Capitano)", "Complete Defender & Il Capitano", 186,
              PositionSlot.DefenderLeft, [PositionSlot.DefenderCentral, PositionSlot.WingBackLeft], 19, 19,
              TraitFlag.DoesNotDiveIntoTackles | TraitFlag.MarksOpponentTightly | TraitFlag.BringsBallOutOfDefence | TraitFlag.StaysBackAtAllTimes,
              [
                  (Attr.Tackling, 20), (Attr.Marking, 20), (Attr.Positioning, 20), (Attr.Anticipation, 20),
                  (Attr.Concentration, 20), (Attr.Decisions, 20), (Attr.Composure, 20), (Attr.Leadership, 20),
                  (Attr.Determination, 20), (Attr.Bravery, 19), (Attr.Heading, 18), (Attr.FirstTouch, 17),
                  (Attr.Passing, 17), (Attr.Crossing, 16), (Attr.Pace, 17), (Attr.Acceleration, 16),
                  (Attr.Stamina, 18), (Attr.NaturalFitness, 20), (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Maldini", ["Christian", "Daniel", "Nicolo", "Alessandro"],
              "Hậu duệ nhà", "Scion of the",
              "Dòng máu huyền thoại San Siro: đọc tình huống siêu phàm, xoạc bóng chính xác tuyệt đối và thủ lĩnh bẩm sinh.",
              "Carries the Maldini San Siro dynasty forward with immaculate timing, two-footed composure, and natural captaincy."),

            L("baresi", "Franco Baresi", "1977–1997 · AC Milan", "Italy", "Milan", "L (S) / BPD",
              "Libero Huyền thoại (Sweeper Captain)", "Classic Sweeper / Libero", 176,
              PositionSlot.DefenderCentral, [PositionSlot.DefensiveMidfielder], 15, 20,
              TraitFlag.BringsBallOutOfDefence | TraitFlag.DictatesTempo | TraitFlag.MarksOpponentTightly | TraitFlag.TriesLongRangePasses,
              [
                  (Attr.Positioning, 20), (Attr.Anticipation, 20), (Attr.Marking, 19), (Attr.Tackling, 19),
                  (Attr.Concentration, 20), (Attr.Decisions, 20), (Attr.Composure, 19), (Attr.Leadership, 20),
                  (Attr.Passing, 18), (Attr.Vision, 17), (Attr.FirstTouch, 18), (Attr.Pace, 16),
                  (Attr.JumpingReach, 16), (Attr.Balance, 18), (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Baresi", ["Marco", "Andrea", "Edoardo", "Simone"],
              "Cháu nội của", "Grandson of",
              "Hậu duệ của thủ lĩnh hàng thủ vĩ đại nhất lịch sử Milan: chỉ huy bẫy việt vị và phát động bóng từ tuyến dưới.",
              "Grandson of Milan's immortal #6 libero, combining razor-sharp offside-trap leadership with silky ball distribution."),

            L("nesta", "Alessandro Nesta", "1993–2014 · Lazio / AC Milan", "Italy", "Milan", "CD / BPD (D)",
              "Trung vệ Nghệ sĩ (Elegant Stopper)", "Elegant World-Class Stopper", 187,
              PositionSlot.DefenderCentral, [], 13, 20,
              TraitFlag.DoesNotDiveIntoTackles | TraitFlag.MarksOpponentTightly | TraitFlag.BringsBallOutOfDefence,
              [
                  (Attr.Tackling, 20), (Attr.Marking, 20), (Attr.Positioning, 19), (Attr.Anticipation, 20),
                  (Attr.Composure, 19), (Attr.Concentration, 19), (Attr.Decisions, 19), (Attr.Heading, 18),
                  (Attr.JumpingReach, 18), (Attr.FirstTouch, 17), (Attr.Passing, 16), (Attr.Technique, 17),
                  (Attr.Pace, 16), (Attr.Strength, 17), (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Nesta", ["Tommaso", "Sofia", "Lorenzo", "Davide"],
              "Con trai của", "Son of",
              "Phong thái phòng ngự thanh thoát chuẩn Ý: tắc bóng sạch như nghệ thuật, không bao giờ lao vào liều lĩnh.",
              "Embodies effortless Italian defending—surgical slide tackles, aerial dominance, and calm ball-playing poise."),

            L("ramos", "Sergio Ramos", "2004– · Sevilla / Real Madrid", "Spain", "Real Madrid", "BPD (St)",
              "Trung vệ Thép & Sát thủ Phút 90", "Aggressive Warrior Ball-Playing CB", 184,
              PositionSlot.DefenderCentral, [PositionSlot.DefenderRight], 14, 20,
              TraitFlag.DivesIntoTackles | TraitFlag.GetsForwardWheneverPossible | TraitFlag.GetsIntoOppositionArea | TraitFlag.WindsUpOpponents | TraitFlag.TriesLongRangePasses,
              [
                  (Attr.Heading, 20), (Attr.JumpingReach, 19), (Attr.Bravery, 20), (Attr.Aggression, 19),
                  (Attr.Tackling, 18), (Attr.Marking, 17), (Attr.Determination, 20), (Attr.Leadership, 20),
                  (Attr.ImportantMatches, 20), (Attr.PenaltyTaking, 18), (Attr.Passing, 16), (Attr.Strength, 18),
                  (Attr.Pace, 16), (Attr.Dirtiness, 15), (Attr.Consistency, 18),
              ],
              warriorCaptain, "Ramos", ["Sergio Jr.", "Marco", "Alejandro", "Maximo"],
              "Con trai của", "Son of",
              "Mang tinh thần chiến binh bất khuất của cựu đội trưởng Real Madrid, cực mạnh không chiến và ghi bàn ở những phút quyết định.",
              "Fierce aerial warrior and clutch big-match leader in the mould of Madrid's iconic goal-scoring captain."),

            L("rcarlos", "Roberto Carlos", "1991–2015 · Inter / Real Madrid", "Brazil", "Real Madrid", "CWB (A)",
              "Hậu vệ Trái Đại bác (Explosive Wing-Back)", "Explosive Overlapping Wing-Back", 168,
              PositionSlot.DefenderLeft, [PositionSlot.WingBackLeft, PositionSlot.MidfielderLeft], 20, 10,
              TraitFlag.HitsFreeKicksWithPower | TraitFlag.ShootsWithPower | TraitFlag.ShootsFromDistance | TraitFlag.TriesLongRangeFreeKicks | TraitFlag.RunsWithBallDownLeft | TraitFlag.GetsForwardWheneverPossible | TraitFlag.CurlsBall,
              [
                  (Attr.Pace, 20), (Attr.Acceleration, 20), (Attr.Stamina, 20), (Attr.FreeKicks, 20),
                  (Attr.LongShots, 20), (Attr.Crossing, 18), (Attr.Strength, 17), (Attr.Balance, 18),
                  (Attr.WorkRate, 18), (Attr.Dribbling, 16), (Attr.Technique, 17), (Attr.Determination, 17),
                  (Attr.NaturalFitness, 19), (Attr.ImportantMatches, 18),
              ],
              flairArtist, "Carlos", ["Lucas", "João", "Enzo", "Eduardo"],
              "Con trai của", "Son of",
              "Sở hữu đôi chân trái bùng nổ tốc độ và những cú sút phạt sấm sét trứ danh từng làm rúng động bóng đá thế giới.",
              "Blessed with blistering left-flank pace, tireless overlap stamina, and thunderbolt free-kick power."),

            L("cafu", "Cafu", "1989–2008 · Roma / AC Milan", "Brazil", "Milan", "WB (A)",
              "Hậu vệ Phải Vĩnh cửu (Il Pendolino)", "Tireless Complete Wing-Back", 176,
              PositionSlot.DefenderRight, [PositionSlot.WingBackRight, PositionSlot.MidfielderRight], 13, 20,
              TraitFlag.GetsForwardWheneverPossible | TraitFlag.HugsLine | TraitFlag.RunsWithBallDownRight | TraitFlag.PlaysOneTwos | TraitFlag.KnocksBallPastOpponent,
              [
                  (Attr.Stamina, 20), (Attr.WorkRate, 20), (Attr.NaturalFitness, 20), (Attr.Crossing, 18),
                  (Attr.Pace, 18), (Attr.Acceleration, 18), (Attr.Dribbling, 16), (Attr.Tackling, 17),
                  (Attr.Positioning, 17), (Attr.Teamwork, 19), (Attr.Leadership, 19), (Attr.Determination, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Cafu", ["Danilo", "Wellington", "Gabriel", "Rafael"],
              "Hậu duệ của", "Descendant of",
              "Động cơ vĩnh cửu bên hành lang phải: lên công về thủ suốt 90 phút với nguồn thể lực và tinh thần đồng đội vô tận.",
              "Non-stop right-flank express train pairing relentless stamina and pinpoint crossing with captain-grade mentality."),

            // ==================== MIDFIELDERS ====================
            L("pirlo", "Andrea Pirlo", "1995–2017 · Milan / Juventus", "Italy", "Milan", "DLP (D) / REG",
              "Nhạc trưởng Kiến trúc sư (Regista Tối thượng)", "Deep-Lying Regista Architect", 177,
              PositionSlot.DefensiveMidfielder, [PositionSlot.MidfielderCentral], 16, 20,
              TraitFlag.DictatesTempo | TraitFlag.TriesKillerBallsOften | TraitFlag.TriesLongRangePasses | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.ComesDeepToGetBall | TraitFlag.CurlsBall | TraitFlag.RunsWithBallRarely,
              [
                  (Attr.Passing, 20), (Attr.Vision, 20), (Attr.Technique, 20), (Attr.FirstTouch, 20),
                  (Attr.FreeKicks, 20), (Attr.Corners, 19), (Attr.Composure, 20), (Attr.Decisions, 20),
                  (Attr.Anticipation, 18), (Attr.LongShots, 17), (Attr.PenaltyTaking, 18), (Attr.Flair, 18),
                  (Attr.Leadership, 16), (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Pirlo", ["Nicolò", "Leonardo", "Matteo", "Tommaso"],
              "Con trai của", "Son of",
              "Thừa hưởng nhãn quan nghệ sĩ và những đường phất dài xé toang hàng thủ đối phương như dải lụa của Andrea Pirlo.",
              "Regista prodigy who bends time and space with pinpoint 50-yard diagonals, icy composure, and curled free kicks."),

            L("xavi", "Xavi Hernández", "1998–2019 · FC Barcelona", "Spain", "Barcelona", "DLP (S) / AP",
              "Bộ não Tiki-Taka (Master Tempo Controller)", "Tiki-Taka Tempo Master", 170,
              PositionSlot.MidfielderCentral, [PositionSlot.DefensiveMidfielder, PositionSlot.AttackingMidCentral], 14, 20,
              TraitFlag.DictatesTempo | TraitFlag.PlaysShortSimplePasses | TraitFlag.PlaysOneTwos | TraitFlag.PlaysWayOutOfTrouble | TraitFlag.ComesDeepToGetBall | TraitFlag.TriesKillerBallsOften,
              [
                  (Attr.Passing, 20), (Attr.Vision, 20), (Attr.FirstTouch, 20), (Attr.Decisions, 20),
                  (Attr.Composure, 20), (Attr.Teamwork, 20), (Attr.Anticipation, 19), (Attr.Concentration, 19),
                  (Attr.Technique, 19), (Attr.Agility, 18), (Attr.Balance, 18), (Attr.OffTheBall, 18),
                  (Attr.Leadership, 19), (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Hernández", ["Arnau", "Oriol", "Pol", "Marc"],
              "Hậu duệ của", "Heir to",
              "Làm chủ nhịp độ trận đấu tuyệt đối: xoay compa thoát pressing trong không gian hẹp và chuyền một chạm hoàn hảo.",
              "Clockwork midfield brain who turns out of tight traps effortlessly and controls every beat of possession."),

            L("iniesta", "Andrés Iniesta", "2002–2024 · FC Barcelona", "Spain", "Barcelona", "AP / MEZ (A)",
              "Ảo thuật gia Không gian hẹp (La Croqueta)", "El Ilusionista Playmaker", 171,
              PositionSlot.MidfielderCentral, [PositionSlot.AttackingMidCentral, PositionSlot.AttackingMidLeft], 16, 20,
              TraitFlag.PlaysOneTwos | TraitFlag.RunsWithBallThroughCentre | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.PlaysWayOutOfTrouble | TraitFlag.TriesKillerBallsOften | TraitFlag.PlacesShots,
              [
                  (Attr.FirstTouch, 20), (Attr.Dribbling, 20), (Attr.Technique, 20), (Attr.Balance, 20),
                  (Attr.Agility, 19), (Attr.Vision, 20), (Attr.Passing, 19), (Attr.Decisions, 19),
                  (Attr.Composure, 20), (Attr.Flair, 19), (Attr.OffTheBall, 19), (Attr.Teamwork, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Iniesta", ["Paolo Andrea", "Romeo", "Mateo", "Lucas"],
              "Con trai của", "Son of",
              "Lướt đi nhẹ nhàng giữa rừng hậu vệ đối phương, luôn tỏa sáng ở những trận chung kết nghẹt thở nhất.",
              "Glides past crowding markers with silk-touch balance and saves his purest magic for major finals."),

            L("modric", "Luka Modrić", "2003– · Real Madrid", "Croatia", "Real Madrid", "DLP / RPM (S)",
              "Quả Bóng Vàng Bền bỉ (Trivela Maestro)", "Trivela Maestro Midfielder", 172,
              PositionSlot.MidfielderCentral, [PositionSlot.DefensiveMidfielder, PositionSlot.AttackingMidCentral], 18, 20,
              TraitFlag.UsesOutsideOfBoot | TraitFlag.DictatesTempo | TraitFlag.TriesKillerBallsOften | TraitFlag.TriesLongRangePasses | TraitFlag.PlaysWayOutOfTrouble | TraitFlag.ShootsFromDistance,
              [
                  (Attr.Passing, 19), (Attr.Vision, 19), (Attr.FirstTouch, 20), (Attr.Technique, 20),
                  (Attr.Decisions, 19), (Attr.Composure, 19), (Attr.Balance, 19), (Attr.Agility, 18),
                  (Attr.WorkRate, 18), (Attr.Teamwork, 19), (Attr.NaturalFitness, 20), (Attr.Stamina, 18),
                  (Attr.LongShots, 17), (Attr.Leadership, 19), (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Modrić", ["Ivano", "Luka Jr.", "Matej", "Ante"],
              "Con trai của", "Son of",
              "Tuyệt kỹ vẩy má ngoài trivela thượng thừa cùng bộ phổi không biết mệt mỏi ở tuổi 38+.",
              "Unstoppable two-footed controller renowned for lethal outside-of-the-boot passes and ageless endurance."),

            L("gerrard", "Steven Gerrard", "1998–2016 · Liverpool", "England", "Liverpool", "BBM / MEZ (S)",
              "Tiền vệ Con thoi Toàn năng (Captain Fantastic)", "Box-to-Box Powerhouse Captain", 183,
              PositionSlot.MidfielderCentral, [PositionSlot.DefensiveMidfielder, PositionSlot.AttackingMidCentral, PositionSlot.MidfielderRight], 14, 20,
              TraitFlag.ShootsWithPower | TraitFlag.ShootsFromDistance | TraitFlag.TriesLongRangePasses | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.GetsForwardWheneverPossible | TraitFlag.DivesIntoTackles | TraitFlag.GetsCrowdGoing,
              [
                  (Attr.LongShots, 20), (Attr.Passing, 18), (Attr.Tackling, 17), (Attr.Stamina, 19),
                  (Attr.WorkRate, 20), (Attr.Determination, 20), (Attr.Leadership, 20), (Attr.Bravery, 19),
                  (Attr.ImportantMatches, 20), (Attr.Crossing, 17), (Attr.Finishing, 16), (Attr.Strength, 17),
                  (Attr.Teamwork, 18), (Attr.Consistency, 18),
              ],
              warriorCaptain, "Gerrard", ["Lio", "Harry", "Oliver", "George"],
              "Con trai của", "Son of",
              "Bản sao thủ lĩnh Anfield: tắc bóng nảy lửa, phất bóng 50m, sút xa đại bác và gồng gánh cả đội lúc nguy nan.",
              "Complete box-to-box inspiration capable of thunderbolt 30-yard strikes, lung-bursting tackles, and last-gasp comebacks."),

            L("vieira", "Patrick Vieira", "1993–2011 · Arsenal / Inter", "France", "Arsenal", "BWM / SV (S)",
              "Át chủ bài Khu trung tuyến (Invincible Enforcer)", "Invincible Box-to-Box Titan", 192,
              PositionSlot.DefensiveMidfielder, [PositionSlot.MidfielderCentral], 15, 20,
              TraitFlag.RunsWithBallThroughCentre | TraitFlag.GetsForwardWheneverPossible | TraitFlag.DivesIntoTackles | TraitFlag.WindsUpOpponents | TraitFlag.MarksOpponentTightly,
              [
                  (Attr.Tackling, 19), (Attr.Strength, 19), (Attr.Stamina, 19), (Attr.Bravery, 19),
                  (Attr.Aggression, 18), (Attr.Determination, 20), (Attr.Leadership, 20), (Attr.Passing, 17),
                  (Attr.Dribbling, 16), (Attr.FirstTouch, 17), (Attr.WorkRate, 19), (Attr.Positioning, 18),
                  (Attr.Anticipation, 18), (Attr.JumpingReach, 18), (Attr.ImportantMatches, 19),
              ],
              warriorCaptain, "Vieira", ["Mathis", "Kylian", "Ousmane", "Théo"],
              "Hậu duệ của", "Heir to",
              "Áp đảo hoàn toàn vòng tròn giữa sân với sải chân dài bất tận, tranh chấp thép và những pha dốc bóng xé tuyến.",
              "Towering midfield colossus who wins every duel, drives straight through the heart of presses, and leads by sheer presence."),

            L("makelele", "Claude Makélélé", "1991–2011 · Real Madrid / Chelsea", "France", "Chelsea", "A / DM (D)",
              "Máy quét Khuôn mẫu (The Makélélé Role)", "Anchor Man Blueprint", 174,
              PositionSlot.DefensiveMidfielder, [PositionSlot.MidfielderCentral], 14, 20,
              TraitFlag.StaysBackAtAllTimes | TraitFlag.PlaysShortSimplePasses | TraitFlag.MarksOpponentTightly | TraitFlag.RunsWithBallRarely | TraitFlag.DoesNotDiveIntoTackles,
              [
                  (Attr.Tackling, 20), (Attr.Positioning, 20), (Attr.Anticipation, 20), (Attr.WorkRate, 20),
                  (Attr.Stamina, 20), (Attr.Concentration, 19), (Attr.Teamwork, 20), (Attr.Decisions, 18),
                  (Attr.Marking, 19), (Attr.Bravery, 18), (Attr.Composure, 17), (Attr.Passing, 15),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Makélélé", ["Noah", "Sacha", "Moussa", "Léo"],
              "Con trai của", "Son of",
              "Định nghĩa chuẩn mực vị trí tiền vệ mỏ neo: đọc trước mọi đường phản công và luân chuyển bóng đơn giản cho tuyến trên.",
              "The gold-standard destroyer anchor who snuffs out counter-attacks before they begin and feeds nearby creators calmly."),

            // ==================== ATTACKING MIDFIELDERS & WINGERS ====================
            L("zidane", "Zinedine Zidane", "1989–2006 · Juventus / Real Madrid", "France", "Real Madrid", "AP (S/A) / ENG",
              "Bậc thầy Kiểm soát & Xoay compa (Zizou)", "Complete Playmaker & Zizou Maestro", 185,
              PositionSlot.AttackingMidCentral, [PositionSlot.MidfielderCentral, PositionSlot.AttackingMidLeft], 19, 20,
              TraitFlag.DictatesTempo | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.RunsWithBallThroughCentre | TraitFlag.TriesKillerBallsOften | TraitFlag.PlaysOneTwos | TraitFlag.StopsPlay,
              [
                  (Attr.FirstTouch, 20), (Attr.Technique, 20), (Attr.Dribbling, 20), (Attr.Passing, 19),
                  (Attr.Vision, 20), (Attr.Composure, 20), (Attr.Flair, 20), (Attr.Balance, 20),
                  (Attr.Decisions, 19), (Attr.Strength, 17), (Attr.Heading, 16), (Attr.LongShots, 17),
                  (Attr.ImportantMatches, 20), (Attr.Consistency, 18),
              ],
              drivenIcon, "Zidane", ["Enzo", "Luca", "Théo", "Elyaz"],
              "Hậu duệ nhà", "Scion of",
              "Đôi chân ma thuật xoay roulette giữa 3 cầu thủ, đỡ bóng dính như nam châm và luôn lên tiếng ở chung kết World Cup / C1.",
              "Silk-and-steel maestro combining magnetic two-footed first touch, Marseille turns, and big-final immortality."),

            L("ronaldinho", "Ronaldinho Gaúcho", "1998–2015 · PSG / FC Barcelona", "Brazil", "Barcelona", "AP / IF (A)",
              "Vũ công Samba (Elastico & Joga Bonito)", "Joga Bonito Playmaking Genius", 182,
              PositionSlot.AttackingMidLeft, [PositionSlot.AttackingMidCentral, PositionSlot.Striker], 16, 20,
              TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.TriesKillerBallsOften | TraitFlag.CurlsBall | TraitFlag.RunsWithBallOften | TraitFlag.GetsCrowdGoing | TraitFlag.CutsInsideFromLeftWing | TraitFlag.PlaysOneTwos,
              [
                  (Attr.Flair, 20), (Attr.Dribbling, 20), (Attr.Technique, 20), (Attr.FirstTouch, 20),
                  (Attr.Vision, 20), (Attr.Passing, 19), (Attr.FreeKicks, 19), (Attr.Agility, 19),
                  (Attr.Balance, 19), (Attr.Acceleration, 18), (Attr.Finishing, 17), (Attr.Composure, 18),
                  (Attr.ImportantMatches, 19),
              ],
              flairArtist, "de Assis", ["João Mendes", "Lucas", "Thiago", "Gabriel"],
              "Con trai của", "Son of",
              "Biến sân cỏ thành sàn diễn Joga Bonito với những pha lắc hông elastico, chuyền không cần nhìn và đá phạt vòng cung ma quái.",
              "Turns every touch into Joga Bonito artistry—no-look killer passes, rubber-ankled dribbles, and whipped top-corner free kicks."),

            L("kaka", "Ricardo Kaká", "2001–2017 · AC Milan / Real Madrid", "Brazil", "Milan", "SS / AM (A)",
              "Thiên thần Bứt tốc Trung lộ (Ball-Carrying #10)", "Explosive Counter-Attacking #10", 186,
              PositionSlot.AttackingMidCentral, [PositionSlot.MidfielderCentral, PositionSlot.Striker], 16, 20,
              TraitFlag.RunsWithBallThroughCentre | TraitFlag.KnocksBallPastOpponent | TraitFlag.GetsIntoOppositionArea | TraitFlag.ShootsFromDistance | TraitFlag.PlacesShots | TraitFlag.RunsWithBallOften,
              [
                  (Attr.Pace, 19), (Attr.Acceleration, 19), (Attr.Dribbling, 19), (Attr.Technique, 19),
                  (Attr.FirstTouch, 19), (Attr.Passing, 18), (Attr.Vision, 18), (Attr.Finishing, 18),
                  (Attr.LongShots, 18), (Attr.Composure, 19), (Attr.OffTheBall, 19), (Attr.Balance, 18),
                  (Attr.Determination, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Leite", ["Luca", "Rafael", "Mateus", "André"],
              "Con trai của", "Son of",
              "Sải bước thanh thoát xé toang hàng thủ từ giữa sân trong 3 giây và dứt điểm lạnh lùng như thời đỉnh cao San Siro 2007.",
              "Deceptively gliding straight-line acceleration from midfield into the box, finishing counter-attacks with clinical grace."),

            L("maradona", "Diego Maradona", "1976–1997 · Napoli / Argentina", "Argentina", "Napoli", "TREQ / AP (A)",
              "Số 10 Vĩ đại (El Pibe de Oro)", "El Pibe de Oro #10", 165,
              PositionSlot.AttackingMidCentral, [PositionSlot.Striker, PositionSlot.AttackingMidLeft], 20, 11,
              TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.RunsWithBallThroughCentre | TraitFlag.TriesKillerBallsOften | TraitFlag.CurlsBall | TraitFlag.LikesToLobKeeper | TraitFlag.AvoidsUsingWeakerFoot | TraitFlag.GetsCrowdGoing,
              [
                  (Attr.Dribbling, 20), (Attr.FirstTouch, 20), (Attr.Technique, 20), (Attr.Flair, 20),
                  (Attr.Vision, 20), (Attr.Balance, 20), (Attr.Agility, 20), (Attr.Acceleration, 19),
                  (Attr.Passing, 19), (Attr.FreeKicks, 20), (Attr.Finishing, 18), (Attr.Composure, 19),
                  (Attr.Leadership, 19), (Attr.ImportantMatches, 20),
              ],
              maverickGenius, "Maradona", ["Diego Fernando", "Mateo", "Valentín", "Santino"],
              "Cháu nội của", "Grandson of",
              "Trọng tâm thấp không thể quật ngã, cái chân trái thuần khiết bậc thầy và bản năng dẫn dắt cả tập thể vượt giới hạn.",
              "Unstoppable low-centre-of-gravity left-footed genius who can dribble past five defenders and lift an entire club to glory."),

            L("cruyff", "Johan Cruyff", "1964–1984 · Ajax / Barcelona", "Holland", "Ajax", "TREQ / F9 (S)",
              "Cha đẻ Bóng đá Tổng lực (Total Football #14)", "Total Football Visionary #14", 180,
              PositionSlot.AttackingMidCentral, [PositionSlot.Striker, PositionSlot.AttackingMidLeft], 17, 20,
              TraitFlag.ComesDeepToGetBall | TraitFlag.MovesIntoChannels | TraitFlag.DictatesTempo | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.TriesKillerBallsOften | TraitFlag.PlaysOneTwos,
              [
                  (Attr.Vision, 20), (Attr.Decisions, 20), (Attr.OffTheBall, 20), (Attr.Flair, 20),
                  (Attr.Technique, 20), (Attr.Dribbling, 19), (Attr.FirstTouch, 19), (Attr.Passing, 19),
                  (Attr.Acceleration, 19), (Attr.Agility, 19), (Attr.Anticipation, 19), (Attr.Leadership, 20),
                  (Attr.ImportantMatches, 20), (Attr.Versatility, 19),
              ],
              drivenIcon, "Cruyff", ["Jordi Jr.", "Sander", "Daan", "Luuk"],
              "Cháu nội của", "Grandson of",
              "Mang di sản Bóng đá Tổng lực và cú ngoặt Cruyff Turn bất hủ: chơi mọi vị trí trên hàng công với bộ óc siêu việt.",
              "Total Football architect blessed with the iconic Cruyff Turn, hyper-intelligent movement, and effortless two-footed craft."),

            L("beckham", "David Beckham", "1992–2013 · Man Utd / Real Madrid", "England", "Man Utd", "W / WP (S)",
              "Chân tạt Độc nhất Vô nhị (Golden Right Foot)", "Pinpoint Crossing & Set-Piece Icon", 183,
              PositionSlot.MidfielderRight, [PositionSlot.AttackingMidRight, PositionSlot.MidfielderCentral], 12, 20,
              TraitFlag.CurlsBall | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.TriesLongRangePasses | TraitFlag.HugsLine | TraitFlag.HitsFreeKicksWithPower | TraitFlag.AvoidsUsingWeakerFoot | TraitFlag.RunsWithBallRarely,
              [
                  (Attr.Crossing, 20), (Attr.FreeKicks, 20), (Attr.Corners, 20), (Attr.Passing, 19),
                  (Attr.Technique, 19), (Attr.Vision, 19), (Attr.Stamina, 19), (Attr.WorkRate, 20),
                  (Attr.Teamwork, 19), (Attr.Determination, 19), (Attr.PenaltyTaking, 18), (Attr.FirstTouch, 18),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 18),
              ],
              modelCitizen, "Beckham", ["Brooklyn", "Romeo", "Cruz", "Alfie"],
              "Con trai của", "Son of",
              "Những quả tạt cong như cầu vồng đặt bóng đúng trán đồng đội và tỷ lệ sút phạt trực tiếp hàng rào cực cao.",
              "Whipped trademark banana crosses from deep and lethal curling set pieces paired with non-stop tireless work rate."),

            L("bergkamp", "Dennis Bergkamp", "1986–2006 · Ajax / Arsenal", "Holland", "Arsenal", "DLF / TREQ (A)",
              "Nghệ sĩ Bước một Hoàng gia (The Iceman)", "The Iceman & First-Touch Artist", 183,
              PositionSlot.AttackingMidCentral, [PositionSlot.Striker], 14, 20,
              TraitFlag.PlacesShots | TraitFlag.LikesToLobKeeper | TraitFlag.TriesKillerBallsOften | TraitFlag.ComesDeepToGetBall | TraitFlag.PlaysOneTwos | TraitFlag.StopsPlay,
              [
                  (Attr.FirstTouch, 20), (Attr.Technique, 20), (Attr.Vision, 20), (Attr.Composure, 20),
                  (Attr.Flair, 19), (Attr.Passing, 19), (Attr.Finishing, 18), (Attr.Decisions, 19),
                  (Attr.Anticipation, 19), (Attr.Balance, 18), (Attr.OffTheBall, 18), (Attr.Strength, 16),
                  (Attr.Consistency, 18), (Attr.ImportantMatches, 18),
              ],
              modelCitizen, "Bergkamp", ["Mitchel", "Bram", "Koen", "Sem"],
              "Con trai của", "Son of",
              "Đỡ bước một biến ảo thành kiệt tác ngay trong vòng cấm, đặt lòng lốp bóng lạnh lùng như băng giá.",
              "Iceman creator whose velvet first touch turns impossible passes into immediate goals and razor-sharp assists."),

            L("messi", "Lionel Messi", "2004– · FC Barcelona / Inter Miami", "Argentina", "Barcelona", "IF (A) / F9",
              "Số 10 Toàn diện Nhất Lịch sử (La Pulga)", "All-Time Complete Playmaker-Scorer", 170,
              PositionSlot.AttackingMidRight, [PositionSlot.AttackingMidCentral, PositionSlot.Striker], 20, 12,
              TraitFlag.CutsInsideFromRightWing | TraitFlag.PlacesShots | TraitFlag.LikesToLobKeeper | TraitFlag.TriesKillerBallsOften | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.PlaysOneTwos | TraitFlag.CurlsBall | TraitFlag.ComesDeepToGetBall,
              [
                  (Attr.Dribbling, 20), (Attr.Finishing, 20), (Attr.FirstTouch, 20), (Attr.Passing, 20),
                  (Attr.Technique, 20), (Attr.Vision, 20), (Attr.Composure, 20), (Attr.Decisions, 20),
                  (Attr.OffTheBall, 20), (Attr.Flair, 20), (Attr.FreeKicks, 20), (Attr.Balance, 20),
                  (Attr.Agility, 20), (Attr.Acceleration, 19), (Attr.Anticipation, 20), (Attr.Consistency, 20),
                  (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Messi", ["Thiago", "Mateo", "Ciro", "Julián"],
              "Con trai của", "Son of",
              "Kỳ quan thiên tài mang cái chân trái vô song: đi bóng dính chân qua hàng loạt hậu vệ, kiến tạo thiên tài và cứa lòng hoàn mỹ.",
              "Generational left-footed phenomenon fusing 20/20 dribbling and playmaking vision with effortless top-corner finishing."),

            L("cristiano", "Cristiano Ronaldo", "2002– · Man Utd / Real Madrid", "Portugal", "Real Madrid", "IF (A) / CF",
              "Cỗ máy Ghi bàn Hoàn mỹ (CR7 Prime)", "Complete Physical Finisher & Icon", 187,
              PositionSlot.Striker, [PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidRight], 18, 20,
              TraitFlag.CutsInsideFromLeftWing | TraitFlag.ShootsWithPower | TraitFlag.ShootsFromDistance | TraitFlag.HitsFreeKicksWithPower | TraitFlag.TriesFirstTimeShots | TraitFlag.GetsIntoOppositionArea | TraitFlag.KnocksBallPastOpponent,
              [
                  (Attr.Finishing, 20), (Attr.OffTheBall, 20), (Attr.Heading, 20), (Attr.JumpingReach, 20),
                  (Attr.Pace, 19), (Attr.Acceleration, 19), (Attr.Strength, 18), (Attr.Stamina, 19),
                  (Attr.NaturalFitness, 20), (Attr.Determination, 20), (Attr.WorkRate, 18), (Attr.Composure, 19),
                  (Attr.LongShots, 19), (Attr.PenaltyTaking, 20), (Attr.Technique, 19), (Attr.Dribbling, 18),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              drivenIcon, "dos Santos Aveiro", ["Cristiano Jr.", "Mateo", "Rafael", "Diogo"],
              "Con trai của", "Son of",
              "Ý chí sắt đá 20/20 và thể chất siêu hạng: bật nhảy đánh đầu như máy bay, bứt tốc và dứt điểm đa dạng bằng cả hai chân.",
              "Relentless athletic machine combining towering aerial leaps, ferocious two-footed striking, and obsessive winning drive."),

            // ==================== STRIKERS ====================
            L("r9", "Ronaldo Nazário (R9)", "1993–2011 · Inter / Real Madrid", "Brazil", "Inter", "AF / CF (A)",
              "Người Ngoài Hành Tinh (El Fenômeno)", "El Fenômeno Complete Striker", 183,
              PositionSlot.Striker, [], 18, 20,
              TraitFlag.LikesToRoundKeeper | TraitFlag.RunsWithBallThroughCentre | TraitFlag.KnocksBallPastOpponent | TraitFlag.PlacesShots | TraitFlag.MovesIntoChannels | TraitFlag.LikesToBeatOpponentRepeatedly,
              [
                  (Attr.Pace, 20), (Attr.Acceleration, 20), (Attr.Dribbling, 20), (Attr.Finishing, 20),
                  (Attr.Composure, 20), (Attr.Balance, 20), (Attr.Strength, 18), (Attr.Agility, 19),
                  (Attr.FirstTouch, 19), (Attr.Technique, 20), (Attr.Flair, 19), (Attr.OffTheBall, 19),
                  (Attr.Anticipation, 19), (Attr.ImportantMatches, 20), (Attr.InjuryProneness, 12),
              ],
              flairArtist, "Nazário", ["Ronald", "Alex", "Cauã", "Vinícius"],
              "Con trai của", "Son of",
              "Sức mạnh kết hợp tốc độ ánh sáng và kỹ thuật đảo chân qua cả thủ môn khiến mọi hàng phòng ngự chỉ biết bất lực.",
              "Explosive power, blinding step-overs, and icy 1v1 composure that rounds goalkeepers effortlessly."),

            L("henry", "Thierry Henry", "1994–2014 · Arsenal / Barcelona", "France", "Arsenal", "CF / AF (A)",
              "Hoàng tử Highbury (Inside Forward -> #9)", "Vaulting Pace & Finesse Striker", 188,
              PositionSlot.Striker, [PositionSlot.AttackingMidLeft], 16, 20,
              TraitFlag.PlacesShots | TraitFlag.MovesIntoChannels | TraitFlag.RunsWithBallDownLeft | TraitFlag.CutsInsideFromLeftWing | TraitFlag.TriesFirstTimeShots | TraitFlag.KnocksBallPastOpponent,
              [
                  (Attr.Pace, 20), (Attr.Acceleration, 20), (Attr.Finishing, 19), (Attr.Composure, 20),
                  (Attr.OffTheBall, 19), (Attr.Dribbling, 19), (Attr.Technique, 19), (Attr.FirstTouch, 19),
                  (Attr.Passing, 18), (Attr.Vision, 17), (Attr.Flair, 18), (Attr.Balance, 18),
                  (Attr.Anticipation, 19), (Attr.Consistency, 19), (Attr.ImportantMatches, 18),
              ],
              drivenIcon, "Henry", ["Tristan", "Kilian", "Antoine", "Jules"],
              "Con trai của", "Son of",
              "Bứt tốc dạt biên trái rồi cứa lòng chân phải găm thẳng góc xa — thương hiệu bất diệt của Vua phá lưới Arsenal.",
              "Gliding channel runner who drifts left before opening his body to curl trademark far-post side-foot finishes."),

            L("vanbasten", "Marco van Basten", "1981–1995 · Ajax / AC Milan", "Holland", "Milan", "CF (A) / P",
              "Thiên nga Utrecht (Số 9 Hoàn hảo)", "Complete Technical & Aerial #9", 188,
              PositionSlot.Striker, [], 17, 20,
              TraitFlag.AttemptsOverheadKicks | TraitFlag.TriesFirstTimeShots | TraitFlag.PlacesShots | TraitFlag.LikesToLobKeeper | TraitFlag.GetsIntoOppositionArea,
              [
                  (Attr.Finishing, 20), (Attr.FirstTouch, 20), (Attr.Technique, 20), (Attr.Heading, 19),
                  (Attr.OffTheBall, 20), (Attr.Composure, 20), (Attr.Anticipation, 19), (Attr.Balance, 19),
                  (Attr.JumpingReach, 18), (Attr.Strength, 17), (Attr.Flair, 18), (Attr.Decisions, 19),
                  (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "van Basten", ["Siem", "Kasper", "Thijs", "Timo"],
              "Cháu nội của", "Grandson of",
              "Vô-lê không góc chết, dứt điểm một chạm bằng mọi tư thế và chọn vị trí hoàn hảo bậc thầy lịch sử.",
              "Poised aerial and acrobatic #9 capable of outrageous first-time volleys from impossible angles."),

            L("inzaghi", "Filippo Inzaghi", "1991–2012 · Juventus / AC Milan", "Italy", "Milan", "P (A)",
              "Vua Bẫy Việt vị (SuperPippo)", "Ultimate Poacher & Offside Hunter", 181,
              PositionSlot.Striker, [], 13, 20,
              TraitFlag.TriesFirstTimeShots | TraitFlag.GetsIntoOppositionArea | TraitFlag.MovesIntoChannels | TraitFlag.PlacesShots,
              [
                  (Attr.OffTheBall, 20), (Attr.Anticipation, 20), (Attr.Finishing, 19), (Attr.Composure, 19),
                  (Attr.Determination, 20), (Attr.WorkRate, 18), (Attr.Concentration, 19), (Attr.Bravery, 19),
                  (Attr.ImportantMatches, 20), (Attr.Decisions, 18), (Attr.Acceleration, 16), (Attr.Heading, 17),
                  (Attr.Consistency, 18),
              ],
              warriorCaptain, "Inzaghi", ["Edoardo", "Tommaso", "Federico", "Jacopo"],
              "Hậu duệ của", "Descendant of",
              "Sinh ra trên lằn ranh việt vị: chạm bóng một nhịp là lưới rung ở những trận cầu đinh Champions League.",
              "Lives permanently on the shoulder of the last defender—clinical one-touch finishes whenever the ball drops in the six-yard box."),
        ];
    }
}
