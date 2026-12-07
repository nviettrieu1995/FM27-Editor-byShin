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
    string AccentHex)
{
    public string SubtitleEn => Tier switch
    {
        WonderkidTier.C => "PA 145–155 · Mid-tier league starter / big club backup",
        WonderkidTier.B => "PA 156–167 · Top-5 league regular starter",
        WonderkidTier.A => "PA 168–178 · Champions League star",
        WonderkidTier.S => "PA 179–189 · Future Ballon d'Or contender",
        _ => "PA 190–200 · Generational All-Time Legend tier",
    };
}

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

/// <summary>Catalog of 64 iconic Football Legends across all 5 lines with prime FM27 attributes, 63-bit traits, and descendant naming.</summary>
public static class LegendCatalog
{
    public static readonly IReadOnlyList<LegendTemplate> All = BuildCatalog();

    public static LegendTemplate? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(l => string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase));

    public static string LineCodeOf(PositionSlot pos) => pos switch
    {
        PositionSlot.Goalkeeper => "GK",
        PositionSlot.DefenderLeft or PositionSlot.DefenderCentral or PositionSlot.DefenderRight
            or PositionSlot.WingBackLeft or PositionSlot.WingBackRight => "DEF",
        PositionSlot.DefensiveMidfielder or PositionSlot.MidfielderLeft
            or PositionSlot.MidfielderCentral or PositionSlot.MidfielderRight => "MID",
        PositionSlot.AttackingMidLeft or PositionSlot.AttackingMidCentral
            or PositionSlot.AttackingMidRight => "AM",
        PositionSlot.Striker => "ST",
        _ => "MID",
    };

    public static int PositionMatchTier(LegendTemplate legend, PlayerEntity? player)
    {
        if (player is null) return 4;
        PositionSlot primarySlot = WonderkidForge.DeterminePrimarySlot(player);
        if (legend.PrimaryPosition == primarySlot) return 0;
        if (player.GetPos(legend.PrimaryPosition) >= 15) return 1;
        if (legend.SecondaryPositions.Any(sp => sp == primarySlot || player.GetPos(sp) >= 15)) return 2;
        if (LineCodeOf(legend.PrimaryPosition) == LineCodeOf(primarySlot)) return 3;
        return 4;
    }

    public static IReadOnlyList<LegendTemplate> RecommendForPlayer(PlayerEntity? player, bool strictPositionOnly = false)
    {
        if (player is null) return All;
        var ordered = All
            .Select((legend, idx) => (legend, idx, tier: PositionMatchTier(legend, player), posScore: player.GetPos(legend.PrimaryPosition)))
            .OrderBy(x => x.tier)
            .ThenByDescending(x => x.posScore)
            .ThenBy(x => x.idx)
            .Select(x => x.legend)
            .ToArray();
        if (!strictPositionOnly) return ordered;

        var strongMatches = ordered.Where(l => PositionMatchTier(l, player) <= 2).ToArray();
        if (strongMatches.Length > 0) return strongMatches;

        var lineMatches = ordered.Where(l => PositionMatchTier(l, player) <= 3).ToArray();
        return lineMatches.Length > 0 ? lineMatches : ordered;
    }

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
              TraitFlag.PlaysBallWithFeet | TraitFlag.UsesLongThrowToStartCounterAttacks | TraitFlag.PossessesLongFlatThrow | TraitFlag.PlaysShortSimplePasses | TraitFlag.TriesLongRangePasses | TraitFlag.PlaysWayOutOfTrouble,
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

            L("casillas", "Iker Casillas", "1999–2015 · Real Madrid", "Spain", "Real Madrid", "SK (D)",
              "Thánh Iker Phản xạ Thần sầu", "Saint Iker Lightning Reflexes", 185,
              PositionSlot.Goalkeeper, [], 20, 12,
              TraitFlag.PlaysWayOutOfTrouble | TraitFlag.UsesLongThrowToStartCounterAttacks | TraitFlag.DoesNotDiveIntoTackles,
              [
                  (Attr.Reflexes, 20), (Attr.OneOnOnes, 20), (Attr.Agility, 19), (Attr.Handling, 18),
                  (Attr.Positioning, 19), (Attr.Anticipation, 19), (Attr.Composure, 19), (Attr.Decisions, 18),
                  (Attr.Leadership, 19), (Attr.Determination, 20), (Attr.RushingOut, 17), (Attr.Throwing, 18),
                  (Attr.Concentration, 18), (Attr.Consistency, 18), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Casillas", ["Martín", "Lucas", "Hugo", "Iker"],
              "Con trai của", "Son of",
              "Phản xạ siêu nhiên trong những pha đối mặt chung kết C1 và World Cup mang thương hiệu 'Thánh Iker'.",
              "Blessed with cat-like 1v1 reflexes and fearless final-winning stops like Madrid's legendary San Iker."),

            L("kahn", "Oliver Kahn", "1994–2008 · FC Bayern", "Germany", "FC Bayern", "GK (D)",
              "Mãnh hổ Khung thành (Der Titan)", "Der Titan Fearless Shot-Stopper", 188,
              PositionSlot.Goalkeeper, [], 12, 20,
              TraitFlag.WindsUpOpponents | TraitFlag.GetsCrowdGoing | TraitFlag.PossessesLongFlatThrow,
              [
                  (Attr.CommandOfArea, 20), (Attr.Communication, 20), (Attr.Bravery, 20), (Attr.Determination, 20),
                  (Attr.Leadership, 20), (Attr.Aggression, 19), (Attr.Reflexes, 19), (Attr.OneOnOnes, 19),
                  (Attr.Handling, 19), (Attr.Positioning, 19), (Attr.Concentration, 19), (Attr.AerialReach, 18),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              warriorCaptain, "Kahn", ["David", "Julian", "Leon", "Tobias"],
              "Con trai của", "Son of",
              "Uy lực áp đảo và tinh thần thép không bao giờ khuất phục trong mọi loạt sút luân lưu.",
              "Ferocious vocal organizer and intimidating 1v1 wall forged in Bavaria's golden European nights."),

            L("schmeichel", "Peter Schmeichel", "1991–2001 · Man Utd / Denmark", "Denmark", "Man Utd", "SK (D)",
              "Người Khổng lồ Đan Mạch (Starfish Save)", "Great Dane Commanding Keeper", 191,
              PositionSlot.Goalkeeper, [], 13, 20,
              TraitFlag.UsesLongThrowToStartCounterAttacks | TraitFlag.PossessesLongFlatThrow | TraitFlag.GetsCrowdGoing,
              [
                  (Attr.Throwing, 20), (Attr.OneOnOnes, 20), (Attr.Reflexes, 19), (Attr.CommandOfArea, 20),
                  (Attr.Communication, 20), (Attr.AerialReach, 19), (Attr.Strength, 19), (Attr.Bravery, 20),
                  (Attr.Leadership, 20), (Attr.Determination, 20), (Attr.Handling, 18), (Attr.Kicking, 17),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              warriorCaptain, "Schmeichel", ["Kasper", "Mikkel", "Christian", "Rasmus"],
              "Hậu duệ nhà", "Scion of",
              "Ném bóng tay vượt nửa sân châm ngòi phản công và bung người chữ thập cản phá mọi cú sút cận thành.",
              "Iconic star-jump shot-stopper whose javelin throws ignite instant counter-attacks from the box."),

            L("yashin", "Lev Yashin", "1954–1970 · Dynamo Moscow / USSR", "Russia", "Arsenal", "SK (D)",
              "Nhện Đen Quả Bóng Vàng (Black Spider)", "Black Spider Ballon d'Or GK", 189,
              PositionSlot.Goalkeeper, [], 15, 20,
              TraitFlag.PlaysWayOutOfTrouble | TraitFlag.UsesLongThrowToStartCounterAttacks | TraitFlag.DoesNotDiveIntoTackles,
              [
                  (Attr.Reflexes, 20), (Attr.Handling, 20), (Attr.Positioning, 20), (Attr.OneOnOnes, 20),
                  (Attr.CommandOfArea, 20), (Attr.Communication, 19), (Attr.AerialReach, 19), (Attr.Anticipation, 20),
                  (Attr.Agility, 18), (Attr.RushingOut, 18), (Attr.Composure, 20), (Attr.Leadership, 20),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Yashin", ["Alexei", "Dmitri", "Nikita", "Sergei"],
              "Hậu duệ của", "Heir to",
              "Thủ môn duy nhất từng giành Quả Bóng Vàng: chọn vị trí tuyệt đối và bắt dính mọi cú sút hiểm hóc.",
              "The only goalkeeper to win the Ballon d'Or—immaculate positioning, acrobatic reach, and sticky glove handling."),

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
              warriorCaptain, "Ramos", ["Marco", "Alejandro", "Máximo", "Adrián"],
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

            L("beckenbauer", "Franz Beckenbauer", "1966–1977 · FC Bayern / Germany", "Germany", "FC Bayern", "LIB (S)",
              "Hoàng đế Libero (Der Kaiser)", "Der Kaiser Complete Libero", 181,
              PositionSlot.DefenderCentral, [PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderCentral], 16, 20,
              TraitFlag.BringsBallOutOfDefence | TraitFlag.DictatesTempo | TraitFlag.TriesLongRangePasses | TraitFlag.TriesKillerBallsOften | TraitFlag.UsesOutsideOfBoot,
              [
                  (Attr.Anticipation, 20), (Attr.Decisions, 20), (Attr.Composure, 20), (Attr.Passing, 19),
                  (Attr.Vision, 19), (Attr.FirstTouch, 19), (Attr.Technique, 19), (Attr.Positioning, 20),
                  (Attr.Tackling, 18), (Attr.Marking, 18), (Attr.Leadership, 20), (Attr.Dribbling, 17),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Beckenbauer", ["Lukas", "Jonas", "Stefan", "Florian"],
              "Cháu nội của", "Grandson of",
              "Khai sinh vai trò libero dâng cao: phòng ngự thanh lịch như khiêu vũ và mở bóng dài bằng má ngoài trứ danh.",
              "Inventor of the modern attacking sweeper—glides out of defence with effortless poise and orchestrates play."),

            L("cannavaro", "Fabio Cannavaro", "1998–2008 · Parma / Real Madrid", "Italy", "Juventus", "CD (C)",
              "Bức tường Quả Bóng Vàng (Il Muro)", "Ballon d'Or Aerial Stopper", 176,
              PositionSlot.DefenderCentral, [], 13, 20,
              TraitFlag.MarksOpponentTightly | TraitFlag.DivesIntoTackles | TraitFlag.BringsBallOutOfDefence,
              [
                  (Attr.JumpingReach, 19), (Attr.Heading, 19), (Attr.Tackling, 20), (Attr.Marking, 20),
                  (Attr.Anticipation, 20), (Attr.Positioning, 20), (Attr.Bravery, 20), (Attr.Determination, 20),
                  (Attr.Leadership, 19), (Attr.Agility, 18), (Attr.Pace, 17), (Attr.Concentration, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              warriorCaptain, "Cannavaro", ["Christian", "Andrea", "Mattia", "Nicolò"],
              "Con trai của", "Son of",
              "Trung vệ đoạt Quả Bóng Vàng 2006: sức bật phi thường đánh bại mọi tiền đạo cao to hơn mình.",
              "2006 World Cup & Ballon d'Or captain whose explosive vertical leap and fierce anticipation shut down giants."),

            L("puyol", "Carles Puyol", "2002–2012 · FC Barcelona", "Spain", "Barcelona", "NCB (D)",
              "Trái tim Sư tử (El Tiburón)", "Lionheart Warrior Captain", 178,
              PositionSlot.DefenderCentral, [PositionSlot.DefenderRight], 13, 20,
              TraitFlag.MarksOpponentTightly | TraitFlag.DivesIntoTackles | TraitFlag.GetsCrowdGoing | TraitFlag.StaysBackAtAllTimes,
              [
                  (Attr.Bravery, 20), (Attr.Determination, 20), (Attr.Leadership, 20), (Attr.Aggression, 19),
                  (Attr.Tackling, 19), (Attr.Marking, 19), (Attr.Positioning, 19), (Attr.WorkRate, 20),
                  (Attr.Concentration, 19), (Attr.Heading, 18), (Attr.Strength, 18), (Attr.Pace, 16),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              warriorCaptain, "Puyol", ["Oriol", "Arnau", "Marc", "Pol"],
              "Hậu duệ của", "Heir to",
              "Chiến binh bất khuất sẵn sàng lấy mặt cản bóng để giữ sạch lưới và bảo vệ tinh thần đồng đội.",
              "Selfless warrior captain who throws himself into every block and sets unbreakable dressing-room standards."),

            L("ferdinand", "Rio Ferdinand", "2002–2013 · Man Utd / England", "England", "Man Utd", "BPD (C)",
              "Trung vệ Thanh thoát Đọc bài (Rolls-Royce CB)", "Rolls-Royce Ball-Playing CB", 189,
              PositionSlot.DefenderCentral, [], 14, 20,
              TraitFlag.BringsBallOutOfDefence | TraitFlag.DoesNotDiveIntoTackles | TraitFlag.PlaysShortSimplePasses | TraitFlag.MarksOpponentTightly,
              [
                  (Attr.Pace, 18), (Attr.Anticipation, 19), (Attr.Positioning, 19), (Attr.Composure, 19),
                  (Attr.Tackling, 19), (Attr.Marking, 18), (Attr.Concentration, 18), (Attr.Passing, 17),
                  (Attr.FirstTouch, 17), (Attr.Heading, 18), (Attr.JumpingReach, 19), (Attr.Decisions, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Ferdinand", ["Lorenz", "Tate", "Jude", "Kieran"],
              "Con trai của", "Son of",
              "Chiều cao lý tưởng cùng sải chân tốc độ và tư duy phát bóng bình tĩnh từ hàng thủ.",
              "Sweeping pace, commanding height, and calm two-touch composure building play from the back line."),

            L("lahm", "Philipp Lahm", "2006–2017 · FC Bayern", "Germany", "FC Bayern", "IWB (S) / FB",
              "Bộ não Hậu vệ Biên (Magic Dwarf)", "Two-Flank Tactical Genius FB/DM", 170,
              PositionSlot.DefenderRight, [PositionSlot.DefenderLeft, PositionSlot.DefensiveMidfielder], 18, 20,
              TraitFlag.DoesNotDiveIntoTackles | TraitFlag.PlaysShortSimplePasses | TraitFlag.CutsInsideFromBothWings | TraitFlag.DictatesTempo,
              [
                  (Attr.Decisions, 20), (Attr.Positioning, 20), (Attr.Anticipation, 20), (Attr.Tackling, 19),
                  (Attr.Concentration, 20), (Attr.Teamwork, 20), (Attr.WorkRate, 19), (Attr.Composure, 19),
                  (Attr.Passing, 18), (Attr.Crossing, 18), (Attr.Leadership, 19), (Attr.Stamina, 19),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Lahm", ["Julian", "Felix", "Maximilian", "Tim"],
              "Con trai của", "Son of",
              "Chưa từng nhận thẻ đỏ suốt sự nghiệp: cắt bóng sạch sẽ tuyệt đối và bó vào giữa điều tiết như tiền vệ trung tâm.",
              "Tactically flawless two-footed full-back and inverted pivot famous for spotless timing and zero red cards."),

            L("zanetti", "Javier Zanetti", "1995–2014 · Inter", "Argentina", "Inter", "WB (S)",
              "Đầu tàu Vĩnh cửu (Il Trattore)", "Il Trattore Ageless Iron Captain", 178,
              PositionSlot.DefenderRight, [PositionSlot.DefensiveMidfielder, PositionSlot.MidfielderRight], 15, 20,
              TraitFlag.RunsWithBallDownRight | TraitFlag.PlayFootballForAsLongAsPossible | TraitFlag.DoesNotDiveIntoTackles | TraitFlag.StaysBackAtAllTimes,
              [
                  (Attr.NaturalFitness, 20), (Attr.Stamina, 20), (Attr.WorkRate, 20), (Attr.Determination, 20),
                  (Attr.Leadership, 20), (Attr.Teamwork, 19), (Attr.Tackling, 18), (Attr.Positioning, 19),
                  (Attr.Dribbling, 17), (Attr.Balance, 19), (Attr.Strength, 17), (Attr.Composure, 18),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Zanetti", ["Ignacio", "Tomás", "Mateo", "Nicolás"],
              "Con trai của", "Son of",
              "Đôi chân không biết mỏi qua 2 thập kỷ tại San Siro: đột phá dũng mãnh hành lang phải và giữ nhịp phòng thay đồ.",
              "Iron-lunged captain who charges past midfield lines on the dribble and plays deep into his late 30s."),

            L("danialves", "Dani Alves", "2006–2017 · Sevilla / Barcelona", "Brazil", "Barcelona", "CWB (A)",
              "Hậu vệ Kiến tạo Tiki-Taka", "Playmaking Complete Wing-Back", 172,
              PositionSlot.DefenderRight, [PositionSlot.WingBackRight, PositionSlot.MidfielderRight], 14, 20,
              TraitFlag.GetsForwardWheneverPossible | TraitFlag.PlaysOneTwos | TraitFlag.CrossesEarly | TraitFlag.RunsWithBallDownRight | TraitFlag.TriesKillerBallsOften,
              [
                  (Attr.Crossing, 19), (Attr.Passing, 18), (Attr.Technique, 19), (Attr.FirstTouch, 18),
                  (Attr.Stamina, 19), (Attr.WorkRate, 19), (Attr.Acceleration, 18), (Attr.Pace, 18),
                  (Attr.OffTheBall, 18), (Attr.Flair, 18), (Attr.LongShots, 17), (Attr.Dribbling, 17),
                  (Attr.Consistency, 18), (Attr.ImportantMatches, 19),
              ],
              flairArtist, "Alves", ["Daniel", "Lucas", "Pedro", "Matheus"],
              "Hậu duệ của", "Heir to",
              "Biến biên phải thành cầu nối bật nhả 1-2 và căng ngang sát thủ vào vòng cấm.",
              "High-tempo overlap creator who pairs winger-grade technique with telepathic one-touch combinations."),

            L("marcelo", "Marcelo Vieira", "2010–2020 · Real Madrid", "Brazil", "Real Madrid", "CWB (A)",
              "Nghệ sĩ Hành lang Trái (El Flaco)", "Flair Playmaking Left-Back", 174,
              PositionSlot.DefenderLeft, [PositionSlot.WingBackLeft, PositionSlot.AttackingMidLeft], 20, 14,
              TraitFlag.GetsForwardWheneverPossible | TraitFlag.TriesTricks | TraitFlag.PlaysOneTwos | TraitFlag.RunsWithBallDownLeft | TraitFlag.LikesToBeatOpponentRepeatedly,
              [
                  (Attr.FirstTouch, 20), (Attr.Technique, 20), (Attr.Dribbling, 19), (Attr.Flair, 20),
                  (Attr.Crossing, 19), (Attr.Passing, 18), (Attr.OffTheBall, 18), (Attr.Vision, 17),
                  (Attr.Agility, 18), (Attr.Balance, 18), (Attr.Pace, 17), (Attr.Acceleration, 17),
                  (Attr.ImportantMatches, 19), (Attr.Consistency, 17),
              ],
              flairArtist, "Vieira", ["Enzo Alves", "Liam", "Gabriel", "Thiago"],
              "Con trai của", "Son of",
              "Đỡ bóng dính như kẹo và xử lý như một số 10 chơi ở vị trí hậu vệ trái trong những đêm C1 huyền thoại.",
              "Left-back with the touch, flair, and cheek of a Brazilian street #10 unlocking parked buses at will."),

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
              modelCitizen, "Modrić", ["Ivano", "Matej", "Ante", "Marko"],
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

            L("scholes", "Paul Scholes", "1997–2011 · Man Utd", "England", "Man Utd", "DLP (S)",
              "Bậc thầy Chuyển cánh & Nã đại bác", "Pinpoint Switcher & Long-Shot Maestro", 168,
              PositionSlot.MidfielderCentral, [PositionSlot.DefensiveMidfielder, PositionSlot.AttackingMidCentral], 15, 20,
              TraitFlag.DictatesTempo | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.TriesLongRangePasses | TraitFlag.ShootsFromDistance | TraitFlag.ShootsWithPower | TraitFlag.ArrivesLateInOppositionArea,
              [
                  (Attr.Passing, 20), (Attr.Vision, 20), (Attr.Technique, 20), (Attr.FirstTouch, 19),
                  (Attr.LongShots, 20), (Attr.Decisions, 20), (Attr.Composure, 19), (Attr.Finishing, 17),
                  (Attr.OffTheBall, 19), (Attr.Balance, 18), (Attr.WorkRate, 17), (Attr.Anticipation, 18),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Scholes", ["Arron", "Harry", "Oliver", "Jack"],
              "Con trai của", "Son of",
              "Vũ khí mở cánh 50m chuẩn từng centimet và những cú bắt vô-lê tuyến hai găm thẳng góc chữ A.",
              "Unmatched spatial range—effortless first-time diagonals and thunderous late-arriving half-volleys."),

            L("lampard", "Frank Lampard", "2003–2013 · Chelsea", "England", "Chelsea", "CM (A)",
              "Cỗ máy Băng tuyến hai (20+ Bàn/Mùa)", "Goal-Scoring Midfield Engine", 184,
              PositionSlot.MidfielderCentral, [PositionSlot.AttackingMidCentral], 16, 20,
              TraitFlag.ArrivesLateInOppositionArea | TraitFlag.ShootsFromDistance | TraitFlag.ShootsWithPower | TraitFlag.GetsIntoOppositionArea | TraitFlag.DemandsToTakePenalties,
              [
                  (Attr.OffTheBall, 20), (Attr.Finishing, 19), (Attr.LongShots, 19), (Attr.PenaltyTaking, 20),
                  (Attr.Stamina, 20), (Attr.WorkRate, 20), (Attr.Determination, 20), (Attr.Decisions, 19),
                  (Attr.Passing, 18), (Attr.Anticipation, 19), (Attr.Composure, 19), (Attr.NaturalFitness, 20),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Lampard", ["Freddie", "Charlie", "George", "Ethan"],
              "Con trai của", "Son of",
              "Chọn thời điểm xâm nhập vòng cấm hoàn hảo như một tiền đạo ẩn cộng thêm sức bền 160 trận liên tiếp.",
              "Tireless midfield goal machine whose late surges into the penalty spot produce striker-level returns."),

            L("keane", "Roy Keane", "1994–2005 · Man Utd", "Ireland", "Man Utd", "BWM (D)",
              "Thủ lĩnh Chiến binh (Iron Midfield General)", "Relentless Midfield General", 180,
              PositionSlot.DefensiveMidfielder, [PositionSlot.MidfielderCentral], 13, 20,
              TraitFlag.DivesIntoTackles | TraitFlag.WindsUpOpponents | TraitFlag.ArguesWithOfficials | TraitFlag.PlaysShortSimplePasses | TraitFlag.MarksOpponentTightly,
              [
                  (Attr.Determination, 20), (Attr.Leadership, 20), (Attr.Bravery, 20), (Attr.Aggression, 20),
                  (Attr.WorkRate, 20), (Attr.Tackling, 19), (Attr.Stamina, 19), (Attr.Positioning, 19),
                  (Attr.Anticipation, 18), (Attr.Teamwork, 18), (Attr.Passing, 17), (Attr.Decisions, 18),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              warriorCaptain, "Keane", ["Aidan", "Callum", "Cillian", "Declan"],
              "Con trai của", "Son of",
              "Đặt tiêu chuẩn chiến đấu cao nhất ở khu trung tuyến, áp bức đối thủ bằng khí phách Turin 1999.",
              "Uncompromising midfield general who sets ferocious tempo, wins every 50/50 duel, and demands total commitment."),

            L("busquets", "Sergio Busquets", "2009–2022 · FC Barcelona", "Spain", "Barcelona", "HB (D) / DM",
              "Mỏ neo Thoát Pressing (La Pausa Pivot)", "Press-Proof Holding Pivot", 189,
              PositionSlot.DefensiveMidfielder, [PositionSlot.MidfielderCentral], 14, 20,
              TraitFlag.DictatesTempo | TraitFlag.PlaysShortSimplePasses | TraitFlag.PlaysWayOutOfTrouble | TraitFlag.DoesNotDiveIntoTackles | TraitFlag.LooksForPassRatherThanAttemptingToScore,
              [
                  (Attr.Decisions, 20), (Attr.Composure, 20), (Attr.Anticipation, 20), (Attr.Positioning, 20),
                  (Attr.FirstTouch, 19), (Attr.Passing, 19), (Attr.Vision, 19), (Attr.Concentration, 19),
                  (Attr.Teamwork, 20), (Attr.Tackling, 18), (Attr.Balance, 17), (Attr.Agility, 16),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Busquets", ["Enzo", "Levi", "Pau", "Gavi"],
              "Con trai của", "Son of",
              "Chỉ cần một nhịp kéo gầm giày là loại bỏ cả hai tiền đạo pressing, luôn đứng đúng điểm nóng phòng ngự.",
              "Effortless press-resistant holding pivot who reads passing lanes three moves ahead and never panics."),

            L("kroos", "Toni Kroos", "2013–2024 · Bayern / Real Madrid", "Germany", "Real Madrid", "DLP (S)",
              "Máy đếm nhịp Độ chính xác 96% (Metronome)", "96%-Accuracy Diagonal Metronome", 183,
              PositionSlot.MidfielderCentral, [PositionSlot.DefensiveMidfielder], 18, 20,
              TraitFlag.DictatesTempo | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.TriesLongRangePasses | TraitFlag.CurlsBall | TraitFlag.RunsWithBallRarely,
              [
                  (Attr.Passing, 20), (Attr.Vision, 20), (Attr.FirstTouch, 20), (Attr.Composure, 20),
                  (Attr.Decisions, 20), (Attr.Technique, 20), (Attr.Corners, 19), (Attr.FreeKicks, 18),
                  (Attr.LongShots, 18), (Attr.Concentration, 19), (Attr.Teamwork, 19), (Attr.Anticipation, 18),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Kroos", ["Leon", "Fin", "Jonas", "Lukas"],
              "Con trai của", "Son of",
              "Đôi giày trắng huyền thoại với tỷ lệ chuyền chính xác tuyệt đối và những pha cứa lòng phẳng lì.",
              "Ice-cool midfield metronome who dismantles low blocks with surgical switches and precision set-pieces."),

            L("seedorf", "Clarence Seedorf", "1995–2011 · Ajax / Real / Milan", "Holland", "Milan", "BBM (S)",
              "Đa năng Vô địch C1 Ba CLB (El Presidente)", "Three-Club UCL Powerhouse", 176,
              PositionSlot.MidfielderCentral, [PositionSlot.AttackingMidCentral, PositionSlot.MidfielderLeft], 17, 20,
              TraitFlag.ShootsFromDistance | TraitFlag.ShootsWithPower | TraitFlag.DictatesTempo | TraitFlag.PlaysOneTwos | TraitFlag.PlaysWayOutOfTrouble,
              [
                  (Attr.Strength, 19), (Attr.Balance, 20), (Attr.LongShots, 19), (Attr.Passing, 18),
                  (Attr.Technique, 19), (Attr.FirstTouch, 19), (Attr.Vision, 18), (Attr.Stamina, 19),
                  (Attr.Composure, 19), (Attr.Decisions, 19), (Attr.Dribbling, 18), (Attr.Leadership, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Seedorf", ["Denzel", "Jaden", "Sander", "Koen"],
              "Con trai của", "Son of",
              "Thân hình vạm vỡ giữ bóng không ai lấy nổi cùng uy lực sút xa búa bổ ở đẳng cấp Champions League.",
              "Physically unshakeable midfield technician built for Champions League knockout battles."),

            L("matthaus", "Lothar Matthäus", "1984–1998 · Inter / FC Bayern", "Germany", "Inter", "BBM (S) / LIB",
              "Cỗ xe tăng Toàn năng Thế hệ (Weltmeister)", "Complete Box-to-Box & Sweeper", 174,
              PositionSlot.MidfielderCentral, [PositionSlot.DefensiveMidfielder, PositionSlot.DefenderCentral], 16, 20,
              TraitFlag.ShootsWithPower | TraitFlag.ShootsFromDistance | TraitFlag.GetsForwardWheneverPossible | TraitFlag.BringsBallOutOfDefence | TraitFlag.DivesIntoTackles,
              [
                  (Attr.WorkRate, 20), (Attr.Stamina, 20), (Attr.Leadership, 20), (Attr.Determination, 20),
                  (Attr.LongShots, 19), (Attr.Tackling, 18), (Attr.Passing, 18), (Attr.Pace, 18),
                  (Attr.Acceleration, 18), (Attr.Bravery, 19), (Attr.Decisions, 19), (Attr.ImportantMatches, 20),
                  (Attr.Consistency, 19),
              ],
              warriorCaptain, "Matthäus", ["Milan", "Loris", "Maximilian", "Felix"],
              "Cháu nội của", "Grandson of",
              "Độc chiếm mọi mét vuông mặt cỏ từ vòng cấm nhà tới khung thành đối phương với cú sút nã đại bác.",
              "Dynamic engine room who can marshal a defence or thunder 30-yard winners past World Cup opponents."),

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
              TraitFlag.TriesTricks | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.TriesKillerBallsOften | TraitFlag.CurlsBall | TraitFlag.RunsWithBallOften | TraitFlag.GetsCrowdGoing | TraitFlag.CutsInsideFromLeftWing | TraitFlag.PlaysOneTwos,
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
              drivenIcon, "Cruyff", ["Jordi", "Sander", "Daan", "Luuk"],
              "Cháu nội của", "Grandson of",
              "Mang di sản Bóng đá Tổng lực và cú ngoặt Cruyff Turn bất hủ: chơi mọi vị trí trên hàng công với bộ óc siêu việt.",
              "Total Football architect blessed with the iconic Cruyff Turn, hyper-intelligent movement, and effortless two-footed craft."),

            L("beckham", "David Beckham", "1992–2013 · Man Utd / Real Madrid", "England", "Man Utd", "W / WP (S)",
              "Chân tạt Độc nhất Vô nhị (Golden Right Foot)", "Pinpoint Crossing & Set-Piece Icon", 183,
              PositionSlot.MidfielderRight, [PositionSlot.AttackingMidRight, PositionSlot.MidfielderCentral], 12, 20,
              TraitFlag.CrossesEarly | TraitFlag.CurlsBall | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.TriesLongRangePasses | TraitFlag.HugsLine | TraitFlag.HitsFreeKicksWithPower | TraitFlag.AvoidsUsingWeakerFoot | TraitFlag.RunsWithBallRarely,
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
              TraitFlag.CutsInsideFromRightWing | TraitFlag.PlacesShots | TraitFlag.LikesToLobKeeper | TraitFlag.TriesKillerBallsOften | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.PlaysOneTwos | TraitFlag.CurlsBall | TraitFlag.ComesDeepToGetBall | TraitFlag.PlayFootballForAsLongAsPossible,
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
              TraitFlag.CutsInsideFromLeftWing | TraitFlag.ShootsWithPower | TraitFlag.ShootsFromDistance | TraitFlag.HitsFreeKicksWithPower | TraitFlag.TriesFirstTimeShots | TraitFlag.GetsIntoOppositionArea | TraitFlag.KnocksBallPastOpponent | TraitFlag.DemandsToTakeFreeKicks | TraitFlag.DemandsToTakePenalties,
              [
                  (Attr.Finishing, 20), (Attr.OffTheBall, 20), (Attr.Heading, 20), (Attr.JumpingReach, 20),
                  (Attr.Pace, 19), (Attr.Acceleration, 19), (Attr.Strength, 18), (Attr.Stamina, 19),
                  (Attr.NaturalFitness, 20), (Attr.Determination, 20), (Attr.WorkRate, 18), (Attr.Composure, 19),
                  (Attr.LongShots, 19), (Attr.PenaltyTaking, 20), (Attr.Technique, 19), (Attr.Dribbling, 18),
                  (Attr.Consistency, 20), (Attr.ImportantMatches, 20),
              ],
              drivenIcon, "dos Santos Aveiro", ["Mateo", "Rafael", "Diogo", "Tiago"],
              "Con trai của", "Son of",
              "Ý chí sắt đá 20/20 và thể chất siêu hạng: bật nhảy đánh đầu như máy bay, bứt tốc và dứt điểm đa dạng bằng cả hai chân.",
              "Relentless athletic machine combining towering aerial leaps, ferocious two-footed striking, and obsessive winning drive."),

            L("pele", "Pelé", "1958–1970 · Santos / Brazil", "Brazil", "Santos", "SS (A) / AM",
              "Vua Bóng đá Thế kỷ (O Rei)", "O Rei Complete Number 10", 173,
              PositionSlot.AttackingMidCentral, [PositionSlot.Striker, PositionSlot.AttackingMidLeft], 18, 20,
              TraitFlag.PlacesShots | TraitFlag.TriesTricks | TraitFlag.PlaysOneTwos | TraitFlag.RunsWithBallThroughCentre | TraitFlag.LikesToBeatOpponentRepeatedly,
              [
                  (Attr.Finishing, 20), (Attr.Dribbling, 20), (Attr.FirstTouch, 20), (Attr.Technique, 20),
                  (Attr.Flair, 20), (Attr.Balance, 20), (Attr.Agility, 19), (Attr.Acceleration, 19),
                  (Attr.Pace, 19), (Attr.JumpingReach, 19), (Attr.Heading, 19), (Attr.Vision, 19),
                  (Attr.Passing, 18), (Attr.Composure, 20), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Arantes do Nascimento", ["Edinho", "Gabriel", "Rafael", "Arthur"],
              "Cháu nội của", "Grandson of",
              "Toàn diện tuyệt đối từ bật nhảy đánh đầu, rê bóng hoa mỹ tới sút hai chân như một của vị Vua 3 cúp vàng World Cup.",
              "Three-time World Cup King uniting lethal two-footed finishing, explosive leap, and dazzling Santos flair."),

            L("totti", "Francesco Totti", "1998–2014 · AS Roma", "Italy", "AS Roma", "T (A) / F9",
              "Hoàng tử Thành Rome (Er Pupone)", "Il Capitano One-Club Trequartista", 180,
              PositionSlot.AttackingMidCentral, [PositionSlot.Striker], 17, 20,
              TraitFlag.TriesKillerBallsOften | TraitFlag.LikesToLobKeeper | TraitFlag.TriesFirstTimeShots | TraitFlag.PlaysOneTwos | TraitFlag.PlayFootballForAsLongAsPossible,
              [
                  (Attr.Vision, 20), (Attr.Passing, 20), (Attr.FirstTouch, 20), (Attr.Technique, 20),
                  (Attr.Flair, 19), (Attr.Finishing, 19), (Attr.Composure, 20), (Attr.LongShots, 19),
                  (Attr.Strength, 17), (Attr.Decisions, 19), (Attr.Leadership, 19), (Attr.PenaltyTaking, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              modelCitizen, "Totti", ["Cristian", "Lorenzo", "Federico", "Andrea"],
              "Con trai của", "Son of",
              "Trung thành tuyệt đối 25 năm màu áo bã trầu cùng những cú chạm gót một chạm và cú lốp cucchiaio trứ danh.",
              "Eternal Olimpico #10 renowned for no-look backheel flicks, audacious chipped penalties, and one-club devotion."),

            L("delpiero", "Alessandro Del Piero", "1995–2011 · Juventus", "Italy", "Juventus", "T (A) / IF",
              "Nghệ sĩ Vùng Del Piero Zone", "Del Piero Zone Curling Maestro", 174,
              PositionSlot.AttackingMidCentral, [PositionSlot.AttackingMidLeft, PositionSlot.Striker], 17, 20,
              TraitFlag.CurlsBall | TraitFlag.PlacesShots | TraitFlag.CutsInsideFromLeftWing | TraitFlag.TriesLongRangeFreeKicks,
              [
                  (Attr.FreeKicks, 20), (Attr.Technique, 20), (Attr.FirstTouch, 20), (Attr.Finishing, 19),
                  (Attr.Dribbling, 19), (Attr.Composure, 19), (Attr.Flair, 19), (Attr.Vision, 19),
                  (Attr.Passing, 18), (Attr.PenaltyTaking, 19), (Attr.Agility, 18), (Attr.Balance, 18),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Del Piero", ["Tobias", "Matteo", "Alessandro", "Davide"],
              "Con trai của", "Son of",
              "Cứ ngoặt bóng ở góc trái vòng cấm là vẽ đường cong găm thẳng góc cao xa khung thành thủ môn.",
              "Silky trequartista whose trademark left-corner curlers and dipped free kicks defined Juventus greatness."),

            L("baggio", "Roberto Baggio", "1990–2000 · Juventus / Brescia", "Italy", "Juventus", "T (A)",
              "Đuôi Ngựa Thần thánh (Il Divin Codino)", "Il Divin Codino Genius #10", 174,
              PositionSlot.AttackingMidCentral, [PositionSlot.Striker], 16, 20,
              TraitFlag.CurlsBall | TraitFlag.PlacesShots | TraitFlag.LikesToRoundKeeper | TraitFlag.TriesKillerBallsOften | TraitFlag.TriesTricks,
              [
                  (Attr.Dribbling, 20), (Attr.FirstTouch, 20), (Attr.Technique, 20), (Attr.Flair, 20),
                  (Attr.Vision, 20), (Attr.FreeKicks, 19), (Attr.Composure, 19), (Attr.Finishing, 19),
                  (Attr.Agility, 19), (Attr.Balance, 19), (Attr.Passing, 19), (Attr.OffTheBall, 19),
                  (Attr.ImportantMatches, 20), (Attr.Consistency, 18),
              ],
              flairArtist, "Baggio", ["Mattia", "Leonardo", "Riccardo", "Tommaso"],
              "Con trai của", "Son of",
              "Pha khống chế bằng gót qua thủ môn và nghệ thuật rê bóng mềm mại nhất lịch sử bóng đá Ý.",
              "Italy's pure footballing poet—velvet first-touch feints that leave keepers stranded and defenders dizzy."),

            L("gullit", "Ruud Gullit", "1987–1994 · AC Milan / Holland", "Holland", "Milan", "AM (A) / BBM",
              "Bông Tulip Đen Toàn năng (Total Athlete #10)", "Physical Total-Football #10", 191,
              PositionSlot.AttackingMidCentral, [PositionSlot.MidfielderCentral, PositionSlot.Striker], 16, 20,
              TraitFlag.GetsForwardWheneverPossible | TraitFlag.RunsWithBallThroughCentre | TraitFlag.ShootsWithPower | TraitFlag.GetsIntoOppositionArea,
              [
                  (Attr.Strength, 19), (Attr.JumpingReach, 19), (Attr.Heading, 19), (Attr.Pace, 19),
                  (Attr.Acceleration, 18), (Attr.Dribbling, 18), (Attr.Technique, 19), (Attr.Vision, 18),
                  (Attr.Passing, 18), (Attr.LongShots, 18), (Attr.Stamina, 19), (Attr.Leadership, 19),
                  (Attr.Versatility, 20), (Attr.ImportantMatches, 20),
              ],
              drivenIcon, "Gullit", ["Maxim", "Quincy", "Sander", "Bram"],
              "Con trai của", "Son of",
              "Thể hình khổng lồ, tốc độ bứt phá cùng kỹ thuật bậc thầy có thể đá đỉnh cao từ trung vệ tới tiền đạo.",
              "Towering Total-Football powerhouse fusing speed, aerial thunder, and graceful San Siro playmaking."),

            L("robben", "Arjen Robben", "2005–2018 · Chelsea / FC Bayern", "Holland", "FC Bayern", "IF (A)",
              "Cái chân trái Độc diễn (Le Cut Inside Man)", "Trademark Right-Wing Cut-Inside IF", 180,
              PositionSlot.AttackingMidRight, [PositionSlot.AttackingMidLeft], 20, 8,
              TraitFlag.CutsInsideFromRightWing | TraitFlag.CurlsBall | TraitFlag.RunsWithBallOften | TraitFlag.AvoidsUsingWeakerFoot | TraitFlag.MovesBallToLeftFootBeforeDribbleAttempt,
              [
                  (Attr.Pace, 20), (Attr.Acceleration, 20), (Attr.Dribbling, 19), (Attr.Technique, 19),
                  (Attr.Finishing, 18), (Attr.LongShots, 18), (Attr.Agility, 19), (Attr.Balance, 18),
                  (Attr.Flair, 18), (Attr.OffTheBall, 19), (Attr.Composure, 18), (Attr.Crossing, 17),
                  (Attr.ImportantMatches, 20), (Attr.InjuryProneness, 14),
              ],
              drivenIcon, "Robben", ["Luka", "Kai", "Daan", "Thijs"],
              "Con trai của", "Son of",
              "Cả sân biết anh sẽ ngoặt vào trong bằng chân trái rồi cứa lòng góc xa, nhưng không hậu vệ nào cản nổi.",
              "Unstoppable signature move: blistering pace down the right before whipping a curled left-foot rocket inside."),

            L("figo", "Luís Figo", "1996–2006 · Barcelona / Real Madrid", "Portugal", "Real Madrid", "W (A)",
              "Quả Bóng Vàng Bám biên Đẳng cấp", "Classic Ballon d'Or Flair Winger", 180,
              PositionSlot.AttackingMidRight, [PositionSlot.AttackingMidLeft, PositionSlot.AttackingMidCentral], 15, 20,
              TraitFlag.HugsLine | TraitFlag.KnocksBallPastOpponent | TraitFlag.CrossesEarly | TraitFlag.LikesToBeatOpponentRepeatedly | TraitFlag.RunsWithBallOften,
              [
                  (Attr.Dribbling, 20), (Attr.Crossing, 19), (Attr.Technique, 20), (Attr.FirstTouch, 19),
                  (Attr.Flair, 19), (Attr.Passing, 19), (Attr.Vision, 19), (Attr.Balance, 18),
                  (Attr.Pace, 18), (Attr.Acceleration, 18), (Attr.Corners, 19), (Attr.Determination, 18),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 19),
              ],
              flairArtist, "Figo", ["Diogo", "Martim", "Rodrigo", "Tiago"],
              "Hậu duệ của", "Heir to",
              "Đảo bóng đánh lừa hậu vệ biên ở cự ly gần rồi tạt sớm chuẩn xác từng milimet cho tiền đạo băng cắt.",
              "Old-school touchline Ballon d'Or winger beating markers 1v1 cleanly before whipping deadly early crosses."),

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
              TraitFlag.LikesToBeatOffsideTrap | TraitFlag.PlacesShots | TraitFlag.MovesIntoChannels | TraitFlag.RunsWithBallDownLeft | TraitFlag.CutsInsideFromLeftWing | TraitFlag.TriesFirstTimeShots | TraitFlag.KnocksBallPastOpponent,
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
              TraitFlag.LikesToBeatOffsideTrap | TraitFlag.TriesFirstTimeShots | TraitFlag.GetsIntoOppositionArea | TraitFlag.MovesIntoChannels | TraitFlag.PlacesShots,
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

            L("ibrahimovic", "Zlatan Ibrahimović", "2004–2020 · Inter / PSG / Milan", "Sweden", "Milan", "CF (A) / TF",
              "Thần Ngạo nghễ Taekwondo #9 (Ibracadabra)", "Acrobatic Giant Complete Striker", 195,
              PositionSlot.Striker, [PositionSlot.AttackingMidCentral], 16, 20,
              TraitFlag.AttemptsOverheadKicks | TraitFlag.PlaysWithBackToGoal | TraitFlag.ShootsWithPower | TraitFlag.TriesTricks | TraitFlag.DemandsToTakePenalties,
              [
                  (Attr.Strength, 20), (Attr.Balance, 20), (Attr.Technique, 20), (Attr.FirstTouch, 20),
                  (Attr.Flair, 20), (Attr.Finishing, 19), (Attr.LongShots, 19), (Attr.Heading, 18),
                  (Attr.JumpingReach, 19), (Attr.Composure, 19), (Attr.PenaltyTaking, 19), (Attr.Determination, 19),
                  (Attr.Aggression, 18), (Attr.Leadership, 19),
              ],
              maverickGenius, "Ibrahimović", ["Maximilian", "Vincent", "Viktor", "Alexander"],
              "Con trai của", "Son of",
              "Cao 1m95 nhưng dẻo dai như võ sĩ Taekwondo: xoay người móc bóng 30m và giữ bóng bất khả xâm phạm.",
              "6ft5 martial-arts finisher combining unstoppable back-to-goal strength with audacious overhead-kick flair."),

            L("drogba", "Didier Drogba", "2004–2012 · Chelsea", "Ivory Coast", "Chelsea", "TF (A) / PF",
              "Voi rừng Chung kết (Big-Match Target Striker)", "Finals-Winning Physical #9", 189,
              PositionSlot.Striker, [], 15, 20,
              TraitFlag.PlaysWithBackToGoal | TraitFlag.ShootsWithPower | TraitFlag.HitsFreeKicksWithPower | TraitFlag.GetsCrowdGoing | TraitFlag.WindsUpOpponents,
              [
                  (Attr.Strength, 20), (Attr.Heading, 20), (Attr.JumpingReach, 19), (Attr.Bravery, 20),
                  (Attr.ImportantMatches, 20), (Attr.Determination, 20), (Attr.Finishing, 18), (Attr.FreeKicks, 18),
                  (Attr.LongShots, 18), (Attr.Balance, 19), (Attr.WorkRate, 18), (Attr.Leadership, 19),
                  (Attr.Composure, 18),
              ],
              warriorCaptain, "Drogba", ["Isaac", "Kieran", "Yann", "Franck"],
              "Con trai của", "Son of",
              "Một mình áp đảo cặp trung vệ đối phương và luôn ghi bàn quyết định tại Wembley hay Munich 2012.",
              "Unplayable physical focal point who bullies centre-backs alone and delivers clutch cup-final headers."),

            L("rooney", "Wayne Rooney", "2004–2016 · Everton / Man Utd", "England", "Man Utd", "DLF (S) / CF",
              "Quỷ Đầu Đàn Bền bỉ (White Pelé)", "Relentless Street-Fighter #9/#10", 176,
              PositionSlot.Striker, [PositionSlot.AttackingMidCentral, PositionSlot.MidfielderCentral], 15, 20,
              TraitFlag.ComesDeepToGetBall | TraitFlag.ShootsWithPower | TraitFlag.SwitchesBallToOtherFlank | TraitFlag.WindsUpOpponents | TraitFlag.AttemptsOverheadKicks,
              [
                  (Attr.WorkRate, 20), (Attr.Determination, 20), (Attr.Aggression, 19), (Attr.Bravery, 19),
                  (Attr.Stamina, 19), (Attr.Finishing, 18), (Attr.LongShots, 19), (Attr.Passing, 18),
                  (Attr.Vision, 18), (Attr.FirstTouch, 18), (Attr.Strength, 18), (Attr.Leadership, 19),
                  (Attr.ImportantMatches, 19),
              ],
              warriorCaptain, "Rooney", ["Kai", "Klay", "Kit", "Harry"],
              "Con trai của", "Son of",
              "Sức mạnh đường phố bùng nổ kết hợp nhãn quan mở cánh, lùi sâu làm bóng và móc bóng xe đạp chổng ngược.",
              "Furious street-fighter work rate paired with sweeping 40-yard switches and explosive half-volley strikes."),

            L("shevchenko", "Andriy Shevchenko", "1999–2006 · Dynamo Kyiv / AC Milan", "Ukraine", "Milan", "AF (A)",
              "Mũi tên Phương Đông (Sheva)", "Two-Footed San Siro Arrow", 183,
              PositionSlot.Striker, [], 18, 20,
              TraitFlag.LikesToBeatOffsideTrap | TraitFlag.PlacesShots | TraitFlag.ShootsWithPower | TraitFlag.MovesIntoChannels,
              [
                  (Attr.Finishing, 20), (Attr.Pace, 19), (Attr.Acceleration, 19), (Attr.OffTheBall, 19),
                  (Attr.Composure, 19), (Attr.FirstTouch, 18), (Attr.Technique, 19), (Attr.LongShots, 18),
                  (Attr.Heading, 18), (Attr.Anticipation, 19), (Attr.Determination, 19), (Attr.FreeKicks, 18),
                  (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Shevchenko", ["Jordan", "Kristian", "Oleksandr", "Artem"],
              "Con trai của", "Son of",
              "Sút uy lực bằng cả hai chân từ mọi góc độ cùng tốc độ thoát xuống sau lưng hàng thủ chuẩn mực Milan.",
              "Complete Ballon d'Or striker who breaks the offside line cleanly and fires cannonballs with either boot."),

            L("batistuta", "Gabriel Batistuta", "1991–2002 · Fiorentina / Roma", "Argentina", "Fiorentina", "AF (A)",
              "Vua Sư tử Batigol (Canonazo)", "Batigol Thunder-Shot Striker", 185,
              PositionSlot.Striker, [], 15, 20,
              TraitFlag.ShootsWithPower | TraitFlag.HitsFreeKicksWithPower | TraitFlag.TriesFirstTimeShots | TraitFlag.ShootsFromDistance,
              [
                  (Attr.Finishing, 20), (Attr.LongShots, 20), (Attr.Heading, 19), (Attr.JumpingReach, 19),
                  (Attr.Strength, 19), (Attr.Bravery, 20), (Attr.Determination, 20), (Attr.OffTheBall, 19),
                  (Attr.FreeKicks, 18), (Attr.Composure, 19), (Attr.Technique, 18), (Attr.Leadership, 19),
                  (Attr.ImportantMatches, 19),
              ],
              warriorCaptain, "Batistuta", ["Thiago", "Lucas", "Mateo", "Joaquín"],
              "Con trai của", "Son of",
              "Những cú nã đại bác xé toang khung thành từ khoảng cách 25m khiến thủ môn không kịp đổ người.",
              "Ferocious Serie A lion king unleashing blistering shots that threaten to tear the goal net off its frame."),

            L("raul", "Raúl González", "1996–2009 · Real Madrid", "Spain", "Real Madrid", "DLF (A)",
              "Chúa nhẫn Bernabéu (El Ángel)", "Raúl Bernabéu Poacher-Creator", 180,
              PositionSlot.Striker, [PositionSlot.AttackingMidCentral], 20, 14,
              TraitFlag.LikesToLobKeeper | TraitFlag.PlacesShots | TraitFlag.MovesIntoChannels | TraitFlag.PlaysOneTwos,
              [
                  (Attr.OffTheBall, 20), (Attr.Anticipation, 20), (Attr.Composure, 20), (Attr.Finishing, 19),
                  (Attr.FirstTouch, 19), (Attr.Decisions, 19), (Attr.Teamwork, 19), (Attr.WorkRate, 19),
                  (Attr.Leadership, 20), (Attr.Determination, 20), (Attr.Technique, 18), (Attr.Heading, 17),
                  (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "González", ["Jorge", "Hugo", "Héctor", "Mateo"],
              "Con trai của", "Son of",
              "Hoàng tử chân trái Bernabéu: thông minh bậc thầy trong vòng cấm và chuyên gia lốp bóng tinh tế.",
              "Ultra-intelligent Madrid icon gliding quietly into pockets before chipping keepers with velvet touch."),

            L("etoo", "Samuel Eto'o", "2004–2011 · Barcelona / Inter", "Cameroon", "Barcelona", "AF (A)",
              "Báo Đen Ba Cúp C1 (Triple-Treble Speed #9)", "Blistering Press & Counter AF", 180,
              PositionSlot.Striker, [PositionSlot.AttackingMidRight, PositionSlot.AttackingMidLeft], 15, 20,
              TraitFlag.LikesToBeatOffsideTrap | TraitFlag.PlacesShots | TraitFlag.RunsWithBallOften | TraitFlag.MovesIntoChannels,
              [
                  (Attr.Pace, 20), (Attr.Acceleration, 20), (Attr.Finishing, 19), (Attr.OffTheBall, 19),
                  (Attr.WorkRate, 19), (Attr.Anticipation, 19), (Attr.Composure, 19), (Attr.Dribbling, 18),
                  (Attr.FirstTouch, 18), (Attr.Stamina, 18), (Attr.Determination, 20), (Attr.Consistency, 19),
                  (Attr.ImportantMatches, 20),
              ],
              drivenIcon, "Eto'o", ["Etienne", "André", "Bryan", "Carlos"],
              "Con trai của", "Son of",
              "Tốc độ tia chớp phá bẫy việt vị cùng tinh thần hy sinh pressing không biết mệt ở cả Barcelona lẫn Inter.",
              "Relentless treble-winning predator combining track-star bursts in behind with icy big-final finishing."),

            L("suarez", "Luis Suárez", "2011–2021 · Liverpool / Barcelona", "Uruguay", "Barcelona", "CF (A) / PF",
              "Sát thủ Hoang dã (El Pistolero)", "El Pistolero Unpredictable #9", 182,
              PositionSlot.Striker, [], 16, 20,
              TraitFlag.WindsUpOpponents | TraitFlag.ArguesWithOfficials | TraitFlag.TriesFirstTimeShots | TraitFlag.MovesIntoChannels | TraitFlag.PlacesShots | TraitFlag.AttemptsOverheadKicks,
              [
                  (Attr.Finishing, 20), (Attr.OffTheBall, 20), (Attr.Anticipation, 19), (Attr.Aggression, 19),
                  (Attr.Determination, 20), (Attr.WorkRate, 19), (Attr.Technique, 19), (Attr.Dribbling, 18),
                  (Attr.Flair, 19), (Attr.Balance, 19), (Attr.LongShots, 18), (Attr.Vision, 17),
                  (Attr.ImportantMatches, 19),
              ],
              maverickGenius, "Suárez", ["Benjamín", "Lautaro", "Federico", "Rodrigo"],
              "Con trai của", "Son of",
              "Bản năng săn bàn quái kiệt: xoay sở qua kẽ chân hậu vệ và tung vô-lê từ mọi góc hẹp không tưởng.",
              "Fiercely competitive street predator who nutmegs centre-backs in tight spaces and scores absurd volleys."),

            L("benzema", "Karim Benzema", "2011–2023 · Lyon / Real Madrid", "France", "Real Madrid", "DLF (S) / CF",
              "Số 9 Mang Hồn Số 10 (KB9 Ballon d'Or)", "Link-Up Ballon d'Or #9/#10", 185,
              PositionSlot.Striker, [PositionSlot.AttackingMidCentral], 17, 20,
              TraitFlag.ComesDeepToGetBall | TraitFlag.PlaysOneTwos | TraitFlag.PlacesShots | TraitFlag.LikesBallPlayedIntoFeet,
              [
                  (Attr.FirstTouch, 20), (Attr.Technique, 19), (Attr.Composure, 20), (Attr.Decisions, 19),
                  (Attr.Vision, 19), (Attr.Passing, 18), (Attr.OffTheBall, 19), (Attr.Finishing, 19),
                  (Attr.Heading, 18), (Attr.Anticipation, 19), (Attr.Teamwork, 19),
                  (Attr.Consistency, 19), (Attr.ImportantMatches, 20),
              ],
              modelCitizen, "Benzema", ["Ibrahim", "Nouri", "Kylian", "Mathis"],
              "Con trai của", "Son of",
              "Lùi xuống kết nối như một số 10 mượt mà trước khi bất ngờ xuất hiện dứt điểm lạnh lùng ở vòng 5m50.",
              "Ballon d'Or link-up craftsman who drops between lines to combine seamlessly before arriving to bury chances."),

            L("romario", "Romário de Souza", "1988–2000 · PSV / Barcelona / Brazil", "Brazil", "Barcelona", "P (A)",
              "Quỷ lùn Vòng cấm (Baixinho 1,000 Bàn)", "Six-Yard Box Samba Assassin", 167,
              PositionSlot.Striker, [], 15, 20,
              TraitFlag.LikesToBeatOffsideTrap | TraitFlag.LikesToLobKeeper | TraitFlag.PlacesShots | TraitFlag.TriesFirstTimeShots | TraitFlag.LikesBallPlayedIntoFeet,
              [
                  (Attr.Finishing, 20), (Attr.Composure, 20), (Attr.Anticipation, 20), (Attr.OffTheBall, 20),
                  (Attr.FirstTouch, 20), (Attr.Balance, 20), (Attr.Agility, 19), (Attr.Acceleration, 19),
                  (Attr.Flair, 19), (Attr.Technique, 19), (Attr.Decisions, 19), (Attr.ImportantMatches, 20),
              ],
              maverickGenius, "Faria", ["Romarinho", "Matheus", "Gabriel", "Rafael"],
              "Con trai của", "Son of",
              "Vua vòng cấm địa đúng nghĩa: chỉ cần nửa bước tách người là chích mũi giày hoặc lốp qua thủ môn.",
              "Deadly penalty-box magician whose rapid hip-swivel and toe-poke precision stunned European defences."),
        ];
    }
}
