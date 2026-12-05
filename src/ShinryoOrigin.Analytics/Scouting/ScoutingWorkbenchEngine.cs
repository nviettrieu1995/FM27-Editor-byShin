using System.Text.Json;
using System.Text.Json.Nodes;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Scouting;

public enum ContractFilterMode { Any, FreeAgentOnly, Bosman6Months, Expiring12Months }
public enum FootPreferenceMode { Any, LeftPreferred, RightPreferred, BothFeet }
public enum ScoutSortBy { GradeScore, CurrentRating, PotentialRating, Pa, Ca, Headroom, PriceAsc, AgeAsc }
public enum ScoutScatterPreset { AgeVsPa, PriceVsRoleScore, CaVsPa, ConsistencyVsBigMatches }

public sealed record AttrFilterRule(Attr Attribute, int MinValue, int MaxValue = 20);

/// <summary>Multi-condition FM27 scout search & recruitment focus filter specification with JSON round-trip.</summary>
public sealed class ScoutFilterSpec
{
    public string NameOrClubQuery { get; set; } = "";
    public string NationalityExact { get; set; } = "";
    public PositionSlot? Position { get; set; }
    public string? RoleKey { get; set; }
    public double MinRoleScore { get; set; }
    public int MinAge { get; set; } = 15;
    public int MaxAge { get; set; } = 40;
    public int MinCa { get; set; } = 1;
    public int MaxCa { get; set; } = 200;
    public int MinPa { get; set; } = 1;
    public int MaxPa { get; set; } = 200;
    public int MinHeadroom { get; set; }
    public long? MaxPriceEur { get; set; }
    public int? MaxWageWeeklyEur { get; set; }
    public ContractFilterMode ContractMode { get; set; } = ContractFilterMode.Any;
    public FootPreferenceMode FootMode { get; set; } = FootPreferenceMode.Any;
    public bool ExcludeUserClub { get; set; } = true;
    public int MinConsistency { get; set; }
    public int MinImportantMatches { get; set; }
    public int MaxInjuryProneness { get; set; } = 20;
    public int MinProfessionalism { get; set; }
    public int MinDetermination { get; set; }
    public List<AttrFilterRule> AttrRules { get; set; } = [];
    public TraitFlag RequiredTraits { get; set; } = TraitFlag.None;
    public ScoutSortBy SortBy { get; set; } = ScoutSortBy.GradeScore;
    public int Limit { get; set; } = 150;

    public ScoutFilterSpec Clone() => new()
    {
        NameOrClubQuery = NameOrClubQuery,
        NationalityExact = NationalityExact,
        Position = Position,
        RoleKey = RoleKey,
        MinRoleScore = MinRoleScore,
        MinAge = MinAge,
        MaxAge = MaxAge,
        MinCa = MinCa,
        MaxCa = MaxCa,
        MinPa = MinPa,
        MaxPa = MaxPa,
        MinHeadroom = MinHeadroom,
        MaxPriceEur = MaxPriceEur,
        MaxWageWeeklyEur = MaxWageWeeklyEur,
        ContractMode = ContractMode,
        FootMode = FootMode,
        ExcludeUserClub = ExcludeUserClub,
        MinConsistency = MinConsistency,
        MinImportantMatches = MinImportantMatches,
        MaxInjuryProneness = MaxInjuryProneness,
        MinProfessionalism = MinProfessionalism,
        MinDetermination = MinDetermination,
        AttrRules = [.. AttrRules],
        RequiredTraits = RequiredTraits,
        SortBy = SortBy,
        Limit = Limit,
    };

    public string ToJson()
    {
        var attrsArr = new JsonArray();
        foreach (var r in AttrRules)
        {
            attrsArr.Add((JsonNode)new JsonObject
            {
                ["attr"] = r.Attribute.ToString(),
                ["min"] = r.MinValue,
                ["max"] = r.MaxValue,
            });
        }

        var obj = new JsonObject
        {
            ["query"] = NameOrClubQuery,
            ["nationalityExact"] = NationalityExact,
            ["position"] = Position?.ToString(),
            ["roleKey"] = RoleKey,
            ["minRoleScore"] = MinRoleScore,
            ["minAge"] = MinAge,
            ["maxAge"] = MaxAge,
            ["minCa"] = MinCa,
            ["maxCa"] = MaxCa,
            ["minPa"] = MinPa,
            ["maxPa"] = MaxPa,
            ["minHeadroom"] = MinHeadroom,
            ["maxPriceEur"] = MaxPriceEur,
            ["maxWageWeeklyEur"] = MaxWageWeeklyEur,
            ["contractMode"] = ContractMode.ToString(),
            ["footMode"] = FootMode.ToString(),
            ["excludeUserClub"] = ExcludeUserClub,
            ["minConsistency"] = MinConsistency,
            ["minImportantMatches"] = MinImportantMatches,
            ["maxInjuryProneness"] = MaxInjuryProneness,
            ["minProfessionalism"] = MinProfessionalism,
            ["minDetermination"] = MinDetermination,
            ["requiredTraits"] = ((ulong)RequiredTraits).ToString(),
            ["sortBy"] = SortBy.ToString(),
            ["limit"] = Limit,
            ["attrRules"] = attrsArr,
        };
        return obj.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }

    public static ScoutFilterSpec FromJson(string? json)
    {
        var spec = new ScoutFilterSpec();
        if (string.IsNullOrWhiteSpace(json)) return spec;
        try
        {
            var o = JsonNode.Parse(json)?.AsObject();
            if (o is null) return spec;

            spec.NameOrClubQuery = o["query"]?.GetValue<string>() ?? "";
            spec.NationalityExact = o["nationalityExact"]?.GetValue<string>() ?? "";
            if (o["position"]?.GetValue<string>() is { Length: > 0 } posStr && Enum.TryParse<PositionSlot>(posStr, out var pos))
                spec.Position = pos;
            spec.RoleKey = o["roleKey"]?.GetValue<string>();
            if (o["minRoleScore"] is { } mrs) spec.MinRoleScore = mrs.GetValue<double>();
            if (o["minAge"] is { } mina) spec.MinAge = mina.GetValue<int>();
            if (o["maxAge"] is { } maxa) spec.MaxAge = maxa.GetValue<int>();
            if (o["minCa"] is { } minc) spec.MinCa = minc.GetValue<int>();
            if (o["maxCa"] is { } maxc) spec.MaxCa = maxc.GetValue<int>();
            if (o["minPa"] is { } minp) spec.MinPa = minp.GetValue<int>();
            if (o["maxPa"] is { } maxp) spec.MaxPa = maxp.GetValue<int>();
            if (o["minHeadroom"] is { } mh) spec.MinHeadroom = mh.GetValue<int>();
            if (o["maxPriceEur"] is { } mp) spec.MaxPriceEur = mp.GetValue<long>();
            if (o["maxWageWeeklyEur"] is { } mw) spec.MaxWageWeeklyEur = mw.GetValue<int>();
            if (o["contractMode"]?.GetValue<string>() is { } cm && Enum.TryParse<ContractFilterMode>(cm, out var cMode))
                spec.ContractMode = cMode;
            if (o["footMode"]?.GetValue<string>() is { } fm && Enum.TryParse<FootPreferenceMode>(fm, out var fMode))
                spec.FootMode = fMode;
            if (o["excludeUserClub"] is { } exc) spec.ExcludeUserClub = exc.GetValue<bool>();
            if (o["minConsistency"] is { } mcon) spec.MinConsistency = mcon.GetValue<int>();
            if (o["minImportantMatches"] is { } mimp) spec.MinImportantMatches = mimp.GetValue<int>();
            if (o["maxInjuryProneness"] is { } minj) spec.MaxInjuryProneness = minj.GetValue<int>();
            if (o["minProfessionalism"] is { } mpro) spec.MinProfessionalism = mpro.GetValue<int>();
            if (o["minDetermination"] is { } mdet) spec.MinDetermination = mdet.GetValue<int>();
            if (o["requiredTraits"]?.GetValue<string>() is { } rt && ulong.TryParse(rt, out ulong mask))
                spec.RequiredTraits = (TraitFlag)mask;
            if (o["sortBy"]?.GetValue<string>() is { } sb && Enum.TryParse<ScoutSortBy>(sb, out var sort))
                spec.SortBy = sort;
            if (o["limit"] is { } lim) spec.Limit = Math.Clamp(lim.GetValue<int>(), 10, 400);

            if (o["attrRules"] is JsonArray arr)
            {
                foreach (var item in arr.OfType<JsonObject>())
                {
                    if (item["attr"]?.GetValue<string>() is { } aStr && Enum.TryParse<Attr>(aStr, out var attr))
                    {
                        int minV = item["min"]?.GetValue<int>() ?? 1;
                        int maxV = item["max"]?.GetValue<int>() ?? 20;
                        spec.AttrRules.Add(new AttrFilterRule(attr, minV, maxV));
                    }
                }
            }
        }
        catch { /* ignore malformed JSON */ }
        return spec;
    }
}

public sealed record ScoutFocusPreset(
    string Key,
    string NameVi,
    string NameEn,
    string SummaryVi,
    string SummaryEn,
    ScoutFilterSpec Spec);

public sealed record ScoutBullet(bool IsMajor, string TextVi, string TextEn);

public sealed record ScoutReport(
    PlayerEntity Player,
    string Grade,
    int GradeScore,
    double CurrentStars,
    double PotentialStars,
    double CurrentRatingPct,
    double PotentialRatingPct,
    PositionSlot BestSlot,
    RoleDefinition BestRole,
    double BestRoleScore,
    PlayerEntity? ClubStarter,
    string? MatchedSlotLabel,
    double StarterScoreDelta,
    long IndicativePriceEur,
    string PriceLabel,
    int MonthsLeft,
    string ContractSummaryVi,
    string ContractSummaryEn,
    string PersonalityVi,
    string PersonalityEn,
    IReadOnlyList<ScoutBullet> Pros,
    IReadOnlyList<ScoutBullet> Cons);

public sealed record SquadPlannerSlot(
    FormationSlot Slot,
    RoleDefinition Role,
    PlayerEntity? Starter,
    double StarterScore,
    int StarterAge,
    int StarterMonthsLeft,
    PlayerEntity? Backup,
    double BackupScore,
    PlayerEntity? YouthSuccessor,
    int YouthAge,
    string HealthStatus,
    string StatusVi,
    string StatusEn);

public sealed record PlayerCompareMetric(
    string LabelVi,
    string LabelEn,
    int ValueA,
    int ValueB,
    bool LowerIsBetter = false);

public sealed record PlayerComparisonReport(
    PlayerEntity PlayerA,
    PlayerEntity PlayerB,
    PositionSlot Slot,
    RoleDefinition Role,
    double RoleScoreA,
    double RoleScoreB,
    IReadOnlyList<string> RadarAxesVi,
    IReadOnlyList<string> RadarAxesEn,
    IReadOnlyList<double> RadarValuesA,
    IReadOnlyList<double> RadarValuesB,
    IReadOnlyList<PlayerCompareMetric> RoleAttributes,
    IReadOnlyList<PlayerCompareMetric> HiddenAttributes,
    IReadOnlyList<TraitFlag> OnlyATraits,
    IReadOnlyList<TraitFlag> SharedTraits,
    IReadOnlyList<TraitFlag> OnlyBTraits,
    long PriceA,
    long PriceB);

public sealed record ScoutScatterPoint(
    PlayerEntity Player,
    double X,
    double Y,
    string Grade,
    int GradeScore,
    double RoleScore,
    bool IsHighlight);

public sealed record ScoutScatterSummary(
    ScoutScatterPreset Preset,
    IReadOnlyList<ScoutScatterPoint> Points,
    string XAxisVi,
    string XAxisEn,
    string YAxisVi,
    string YAxisEn,
    string GoldenCornerVi,
    string GoldenCornerEn,
    double AvgX,
    double AvgY,
    bool LowerXIsBetter);

/// <summary>Core FM27 Recruitment & Analytics engine powering multi-condition scouting, Grade A+..E reports, Squad Planner, 1v1 Comparison, and Scatter Data Hub.</summary>
public static class ScoutingWorkbenchEngine
{
    public static IReadOnlyList<ScoutFocusPreset> BuiltInFocusPresets { get; } =
    [
        new("wonderkid_u21", "Thần đồng U21", "U21 Wonderkids", "Tuổi ≤ 21, PA ≥ 155, ít chấn thương", "Age ≤ 21, PA ≥ 155, low injury risk",
            new ScoutFilterSpec { MaxAge = 21, MinPa = 155, MaxInjuryProneness = 13, SortBy = ScoutSortBy.Pa }),
        new("bosman_6m", "Chờ ký Bosman ≤6th", "Bosman ≤6m", "Hết HĐ ≤ 6 tháng hoặc Tự do, CA ≥ 125", "≤6m contract or Free Agent, CA ≥ 125",
            new ScoutFilterSpec { ContractMode = ContractFilterMode.Bosman6Months, MinCa = 125, MaxAge = 32, SortBy = ScoutSortBy.GradeScore }),
        new("big_match", "Sao Trận cầu lớn", "Big-Match Stars", "Ổn định ≥ 15, Trận lớn ≥ 15, Chuyên nghiệp ≥ 13", "Consistency ≥ 15, Imp. Matches ≥ 15, Pro ≥ 13",
            new ScoutFilterSpec { MinConsistency = 15, MinImportantMatches = 15, MinProfessionalism = 13, MinCa = 140, SortBy = ScoutSortBy.GradeScore }),
        new("gegenpress", "Quái vật Pressing", "Pressing Monsters", "Chăm chỉ ≥ 15, Thể lực ≥ 15, Tăng tốc ≥ 14", "Work Rate ≥ 15, Stamina ≥ 15, Accel ≥ 14",
            new ScoutFilterSpec
            {
                MaxAge = 28, MinCa = 130, MaxInjuryProneness = 12,
                AttrRules = [new(Attr.WorkRate, 15), new(Attr.Stamina, 15), new(Attr.Acceleration, 14)],
                SortBy = ScoutSortBy.CurrentRating,
            }),
        new("playmaker", "Nhạc trưởng Kiến tạo", "Playmaker Maestros", "Chuyền ≥ 15, Tầm nhìn ≥ 15, Bước một ≥ 14", "Passing ≥ 15, Vision ≥ 15, First Touch ≥ 14",
            new ScoutFilterSpec
            {
                MinCa = 132,
                AttrRules = [new(Attr.Passing, 15), new(Attr.Vision, 15), new(Attr.FirstTouch, 14)],
                SortBy = ScoutSortBy.CurrentRating,
            }),
        new("aerial_cb", "Trung vệ Không chiến", "Aerial Stopper CBs", "DC tự nhiên, Sức bật ≥ 15, Đánh đầu ≥ 14, Kèm ≥ 14", "Natural DC, Jumping ≥ 15, Heading ≥ 14, Marking ≥ 14",
            new ScoutFilterSpec
            {
                Position = PositionSlot.DefenderCentral, MinCa = 130,
                AttrRules = [new(Attr.JumpingReach, 15), new(Attr.Heading, 14), new(Attr.Marking, 14)],
                SortBy = ScoutSortBy.GradeScore,
            }),
        new("clinical_st", "Sát thủ Vòng cấm", "Clinical Box Strikers", "ST tự nhiên, Dứt điểm ≥ 15, Chạy chỗ ≥ 15, Bình tĩnh ≥ 14", "Natural ST, Finishing ≥ 15, Off The Ball ≥ 15, Composure ≥ 14",
            new ScoutFilterSpec
            {
                Position = PositionSlot.Striker, MinCa = 135,
                AttrRules = [new(Attr.Finishing, 15), new(Attr.OffTheBall, 15), new(Attr.Composure, 14)],
                SortBy = ScoutSortBy.GradeScore,
            }),
        new("u18_gem", "Ngọc thô U18 Giá hời", "U18 Bargain Gems", "Tuổi ≤ 18, PA ≥ 145, Giá ≤ €15M", "Age ≤ 18, PA ≥ 145, Price ≤ €15M",
            new ScoutFilterSpec { MaxAge = 18, MinPa = 145, MaxPriceEur = 15_000_000, SortBy = ScoutSortBy.Headroom }),
    ];

    public static double ComputeClubBenchmarkCa(IReadOnlyList<PlayerEntity> clubSquad)
    {
        if (clubSquad.Count == 0) return 145.0;
        return clubSquad.OrderByDescending(p => p.Ca).Take(15).Average(p => (double)p.Ca);
    }

    public static double ComputeStarRating(int ability, double clubBenchmarkCa)
    {
        double diff = ability - clubBenchmarkCa;
        double raw = 3.5 + diff / 14.0;
        double clamped = Math.Clamp(raw, 1.0, 5.0);
        return Math.Round(clamped * 2.0, MidpointRounding.AwayFromZero) / 2.0;
    }

    public static string FormatStars(double stars)
    {
        int full = (int)Math.Floor(stars);
        bool half = (stars - full) >= 0.49;
        int empty = Math.Max(0, 5 - full - (half ? 1 : 0));
        return $"{new string('★', full)}{(half ? "½" : "")}{new string('☆', empty)}";
    }

    public static ScoutReport GenerateScoutReport(
        PlayerEntity player,
        ClubEntity? targetClub,
        IReadOnlyList<PlayerEntity> clubSquad,
        FormationTemplate formation,
        DateOnly refDate,
        PositionSlot? focusSlot = null,
        RoleDefinition? focusRole = null,
        double? precomputedBenchmarkCa = null,
        TacticalReviewSummary? precomputedClubSum = null)
    {
        double benchmarkCa = precomputedBenchmarkCa ?? ComputeClubBenchmarkCa(clubSquad);
        double curStars = ComputeStarRating(player.Ca, benchmarkCa);
        double potStars = ComputeStarRating(Math.Max(player.Ca, player.Pa), benchmarkCa);

        PositionSlot bestSlot = focusSlot ?? Enum.GetValues<PositionSlot>().OrderByDescending(sl => player.GetPos(sl)).FirstOrDefault();
        RoleDefinition bestRole = focusRole
            ?? (focusSlot.HasValue
                ? RoleEvaluator.BestRoleForSlot(player, bestSlot)
                : RoleEvaluator.TopRoles(player, 1).FirstOrDefault()?.Role ?? RoleCatalog.DefaultForSlot(bestSlot));
        double roleScore = RoleEvaluator.ScoreForSlot(player, bestSlot, bestRole);

        int age = player.AgeAt(refDate);
        int headroom = Math.Max(0, player.Pa - player.Ca);
        double curPct = Math.Clamp(player.Ca * 0.34 + roleScore * 0.34, 15.0, 99.5);
        double potBoost = headroom * 0.38 * (age <= 21 ? 1.1 : age <= 24 ? 0.9 : 0.65);
        double potPct = Math.Clamp(Math.Max(curPct, curPct + potBoost), 15.0, 99.5);

        // Compare against current club starter in matching slot
        var clubSum = precomputedClubSum ?? TacticsEngine.EvaluateSquad(clubSquad, formation, TacticalPresetKind.Balanced, TeamMentality.Positive, optimizeRolePerSlot: false);
        var matchedPick = clubSum.Picks
            .Where(pk => pk.Slot.Position == bestSlot)
            .OrderBy(pk => pk.StarterScore)
            .FirstOrDefault();
        PlayerEntity? starter = matchedPick?.Starter;
        double starterScore = matchedPick?.StarterScore ?? 0;
        double delta = starter is not null && starter.Id != player.Id ? Math.Round(roleScore - starterScore, 1) : 0;

        int consistency = player.GetAttr(Attr.Consistency);
        int impMatches = player.GetAttr(Attr.ImportantMatches);
        int injury = player.GetAttr(Attr.InjuryProneness);
        int dirtiness = player.GetAttr(Attr.Dirtiness);
        int versatility = player.GetAttr(Attr.Versatility);
        int determination = player.GetAttr(Attr.Determination);
        int pro = player.Personality[(int)PersonalityTrait.Professionalism];
        int temperament = player.Personality[(int)PersonalityTrait.Temperament];
        int leftFoot = player.GetAttr(Attr.LeftFoot);
        int rightFoot = player.GetAttr(Attr.RightFoot);

        long priceEur = ScoutingAnalytics.EstimateIndicativePriceEur(player, refDate);
        string priceLabelVi = ScoutingAnalytics.FormatPriceLabel(player, refDate, vi: true);
        string priceLabelEn = ScoutingAnalytics.FormatPriceLabel(player, refDate, vi: false);
        int monthsLeft = player.ClubId == 0 ? 0 : ScoutingAnalytics.MonthsRemaining(player.ContractExpiry, refDate);

        string cVi = player.ClubId == 0
            ? "Tự do (Phí 0€)"
            : monthsLeft <= 6
                ? $"Có thể ký Bosman ({monthsLeft} tháng)"
                : $"Dự kiến {priceLabelVi} · HĐ {player.ContractExpiry:MM/yyyy}";
        string cEn = player.ClubId == 0
            ? "Free Agent (€0 fee)"
            : monthsLeft <= 6
                ? $"Bosman Ready ({monthsLeft}m left)"
                : $"Est. {priceLabelEn} · Exp {player.ContractExpiry:MM/yyyy}";

        var arch = PersonalityClassifier.Classify(player);
        var traitAudit = TraitFitEngine.EvaluateForSlot(player, bestSlot, bestRole);

        // Hidden attribute & market Grade Score (0..100)
        double rawScore = 44.0
            + (curStars - 2.5) * 8.0
            + (potStars - curStars) * 6.5
            + Math.Clamp(delta, -8, 12) * 0.95
            + (consistency - 11) * 1.15
            + (impMatches - 11) * 1.05
            + (pro - 11) * 0.85
            - Math.Max(0, injury - 10) * 1.65
            + (player.ClubId == 0 ? 6.0 : monthsLeft <= 6 ? 5.0 : 0.0)
            + Math.Min(4.0, traitAudit.SynergisticCount * 1.5)
            - Math.Min(4.0, traitAudit.ConflictCount * 1.5);
        int gradeScore = Math.Clamp((int)Math.Round(rawScore), 15, 99);
        string grade = gradeScore switch
        {
            >= 86 => "A+",
            >= 75 => "A",
            >= 62 => "B",
            >= 48 => "C",
            >= 34 => "D",
            _ => "E",
        };

        var pros = new List<ScoutBullet>();
        var cons = new List<ScoutBullet>();

        if (starter is not null && starter.Id != player.Id && delta >= 3.0)
            pros.Add(new(true, $"Nâng cấp trực tiếp +{delta:0.0}đ so với {starter.LastName} ({matchedPick!.Slot.Label})", $"Clear +{delta:0.0} upgrade over {starter.LastName} ({matchedPick!.Slot.Label})"));
        else if (curStars >= 4.0)
            pros.Add(new(true, $"Đẳng cấp trụ cột đội hình ({curStars:0.0}★ · CA {player.Ca})", $"First-team star quality ({curStars:0.0}★ · CA {player.Ca})"));

        if (headroom >= 18 && age <= 22)
            pros.Add(new(true, $"Tiềm năng phát triển vượt bậc (+{headroom} PA ở tuổi {age})", $"Huge ceiling (+{headroom} PA headroom at {age})"));

        if (consistency >= 15)
            pros.Add(new(consistency >= 16, $"Phong độ cực ổn định (Ổn định {consistency}/20)", $"Highly consistent performer (Consistency {consistency}/20)"));
        if (impMatches >= 15)
            pros.Add(new(impMatches >= 16, $"Bản lĩnh trận cầu lớn xuất sắc ({impMatches}/20)", $"Thrives in big matches ({impMatches}/20)"));
        if (pro >= 15 && determination >= 14)
            pros.Add(new(pro >= 16, $"Thái độ tập luyện chuyên nghiệp ({pro}/20 · Quyết tâm {determination})", $"Model training mindset (Pro {pro}/20 · Det {determination})"));
        if (injury <= 5)
            pros.Add(new(false, $"Thể chất bền bỉ, hiếm chấn thương (Rủi ro {injury}/20)", $"Durable frame, rarely injured (Injury Proneness {injury}/20)"));
        if (leftFoot >= 15 && rightFoot >= 15)
            pros.Add(new(false, $"Chơi tốt hai chân ({leftFoot}/{rightFoot})", $"Two-footed ({leftFoot}/{rightFoot})"));
        if (player.ClubId == 0)
            pros.Add(new(true, "Cầu thủ tự do — ký ngay với phí chuyển nhượng 0€", "Free Agent — available immediately on €0 transfer fee"));
        else if (monthsLeft <= 6)
            pros.Add(new(true, $"Sắp hết hợp đồng (còn {monthsLeft} tháng) — ký trước Bosman", $"Contract expiring in {monthsLeft}m — Bosman bargain"));
        if (traitAudit.SynergisticCount >= 2)
            pros.Add(new(false, $"Sở hữu {traitAudit.SynergisticCount} tuyệt kỹ rất hợp vai trò {bestRole.ShortLabel}", $"{traitAudit.SynergisticCount} traits strongly fit {bestRole.ShortLabel}"));
        if (versatility >= 15)
            pros.Add(new(false, $"Đa năng, thích nghi nhiều vị trí ({versatility}/20)", $"Highly versatile squad utility ({versatility}/20)"));

        // Cons
        if (injury >= 13)
            cons.Add(new(injury >= 15, $"Nguy cơ chấn thương cao ({injury}/20)", $"Injury-prone ({injury}/20)"));
        if (consistency <= 8)
            cons.Add(new(consistency <= 6, $"Phong độ phập phù giữa các trận ({consistency}/20)", $"Inconsistent from match to match ({consistency}/20)"));
        if (impMatches <= 8)
            cons.Add(new(impMatches <= 6, $"Dễ khớp tâm lý ở trận cầu lớn ({impMatches}/20)", $"Struggles in big matches ({impMatches}/20)"));
        if (dirtiness >= 15)
            cons.Add(new(false, $"Hay phạm lỗi tiểu xảo, dễ ăn thẻ ({dirtiness}/20)", $"Dirty play & high card risk ({dirtiness}/20)"));
        if (pro <= 8 || temperament <= 7)
            cons.Add(new(pro <= 6, $"Tâm lý / kỷ luật tập luyện chưa cao (CN {pro} · Kiềm chế {temperament})", $"Low professionalism or temper ({pro}/{temperament})"));
        if (age >= 30 && headroom <= 2)
            cons.Add(new(false, $"Đã {age} tuổi, đã chạm trần và sắp suy giảm thể chất", $"At {age}, physical decline window approaching"));
        if (starter is not null && starter.Id != player.Id && delta <= -4.5)
            cons.Add(new(false, $"Thấp hơn đá chính {starter.LastName} ({delta:0.0}đ)", $"Below current starter {starter.LastName} ({delta:0.0})"));
        if (traitAudit.ConflictCount > 0)
            cons.Add(new(false, $"Có {traitAudit.ConflictCount} tuyệt kỹ xung đột với vai trò {bestRole.ShortLabel}", $"{traitAudit.ConflictCount} trait conflicts with {bestRole.ShortLabel}"));

        if (pros.Count == 0)
            pros.Add(new(false, $"Đáp ứng tròn vai {bestRole.ShortLabel} ({roleScore:0.0}đ)", $"Solid {bestRole.ShortLabel} profile ({roleScore:0.0})"));
        if (cons.Count == 0)
            cons.Add(new(false, "Không có nhược điểm ẩn hay rủi ro đáng ngại", "No major hidden flaws or injury red flags"));

        return new ScoutReport(
            player,
            grade,
            gradeScore,
            curStars,
            potStars,
            Math.Round(curPct, 1),
            Math.Round(potPct, 1),
            bestSlot,
            bestRole,
            roleScore,
            starter,
            matchedPick?.Slot.Label,
            delta,
            priceEur,
            priceLabelVi,
            monthsLeft,
            cVi,
            cEn,
            arch.NameVi,
            arch.NameEn,
            pros.Take(5).ToArray(),
            cons.Take(5).ToArray());
    }

    public static IReadOnlyList<ScoutReport> Search(
        IEnumerable<PlayerEntity> allPlayers,
        ScoutFilterSpec spec,
        ClubEntity? targetClub,
        IReadOnlyList<PlayerEntity> clubSquad,
        FormationTemplate formation,
        DateOnly refDate)
    {
        int clubId = targetClub?.Id ?? 0;
        double benchmarkCa = ComputeClubBenchmarkCa(clubSquad);
        var clubSum = TacticsEngine.EvaluateSquad(clubSquad, formation, TacticalPresetKind.Balanced, TeamMentality.Positive, optimizeRolePerSlot: false);
        RoleDefinition? explicitRole = !string.IsNullOrWhiteSpace(spec.RoleKey) ? RoleCatalog.Find(spec.RoleKey) : null;
        string q = (spec.NameOrClubQuery ?? "").Trim();

        // Pass 1: Fast attribute, hidden, trait, age, contract, and price filter over full database (37k+)
        var candidates = new List<(PlayerEntity Player, long Price, double PreScore)>(512);
        foreach (var p in allPlayers)
        {
            if (spec.ExcludeUserClub && clubId > 0 && p.ClubId == clubId) continue;
            if (p.Ca < spec.MinCa || p.Ca > spec.MaxCa) continue;
            if (p.Pa < spec.MinPa || p.Pa > spec.MaxPa) continue;
            if (p.Pa - p.Ca < spec.MinHeadroom) continue;

            int age = p.AgeAt(refDate);
            if (age < spec.MinAge || age > spec.MaxAge) continue;

            if (spec.Position.HasValue && p.GetPos(spec.Position.Value) < 15) continue;

            if (!string.IsNullOrWhiteSpace(spec.NationalityExact)
                && !string.Equals(p.NationalityName, spec.NationalityExact.Trim(), StringComparison.OrdinalIgnoreCase))
                continue;

            if (q.Length > 0 && !p.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                             && !p.ClubName.Contains(q, StringComparison.OrdinalIgnoreCase)
                             && !p.NationalityName.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;

            // Hidden & Mental gates
            if (spec.MinConsistency > 0 && p.GetAttr(Attr.Consistency) < spec.MinConsistency) continue;
            if (spec.MinImportantMatches > 0 && p.GetAttr(Attr.ImportantMatches) < spec.MinImportantMatches) continue;
            if (spec.MaxInjuryProneness < 20 && p.GetAttr(Attr.InjuryProneness) > spec.MaxInjuryProneness) continue;
            if (spec.MinProfessionalism > 0 && p.Personality[(int)PersonalityTrait.Professionalism] < spec.MinProfessionalism) continue;
            if (spec.MinDetermination > 0 && p.GetAttr(Attr.Determination) < spec.MinDetermination) continue;

            // Foot preference
            if (spec.FootMode == FootPreferenceMode.LeftPreferred && p.GetAttr(Attr.LeftFoot) < 15) continue;
            if (spec.FootMode == FootPreferenceMode.RightPreferred && p.GetAttr(Attr.RightFoot) < 15) continue;
            if (spec.FootMode == FootPreferenceMode.BothFeet && (p.GetAttr(Attr.LeftFoot) < 15 || p.GetAttr(Attr.RightFoot) < 15)) continue;

            // Required Traits (all checked flags)
            if (spec.RequiredTraits != TraitFlag.None && (p.Traits & spec.RequiredTraits) != spec.RequiredTraits) continue;

            // Dynamic multi-attribute rules
            bool attrOk = true;
            foreach (var rule in spec.AttrRules)
            {
                int val = p.GetAttr(rule.Attribute);
                if (val < rule.MinValue || val > rule.MaxValue) { attrOk = false; break; }
            }
            if (!attrOk) continue;

            // Contract & wage & price gates
            if (spec.MaxWageWeeklyEur.HasValue && p.WageWeeklyEur > spec.MaxWageWeeklyEur.Value) continue;
            if (spec.ContractMode != ContractFilterMode.Any)
            {
                bool isFree = p.ClubId == 0;
                int mLeft = isFree ? 0 : ScoutingAnalytics.MonthsRemaining(p.ContractExpiry, refDate);
                if (spec.ContractMode == ContractFilterMode.FreeAgentOnly && !isFree) continue;
                if (spec.ContractMode == ContractFilterMode.Bosman6Months && !(isFree || mLeft <= 6)) continue;
                if (spec.ContractMode == ContractFilterMode.Expiring12Months && !(isFree || mLeft <= 12)) continue;
            }

            long price = ScoutingAnalytics.EstimateIndicativePriceEur(p, refDate);
            if (spec.MaxPriceEur.HasValue && price > spec.MaxPriceEur.Value) continue;

            double preScore = spec.SortBy switch
            {
                ScoutSortBy.CurrentRating => p.Ca * 1.1 + (p.GetAttr(Attr.Determination) + p.GetAttr(Attr.WorkRate)) * 0.4,
                ScoutSortBy.PotentialRating => p.Pa * 1.1 + p.Ca * 0.25,
                ScoutSortBy.Pa => p.Pa * 10.0 + p.Ca,
                ScoutSortBy.Ca => p.Ca * 10.0 + p.Pa,
                ScoutSortBy.Headroom => (p.Pa - p.Ca) * 12.0 + p.Pa,
                ScoutSortBy.PriceAsc => -price / 100_000.0 + p.Ca * 0.05,
                ScoutSortBy.AgeAsc => -age * 20.0 + p.Pa * 0.5,
                _ => p.Ca * 0.65 + p.Pa * 0.45 + (p.GetAttr(Attr.Consistency) + p.GetAttr(Attr.ImportantMatches)) * 0.6 - Math.Max(0, p.GetAttr(Attr.InjuryProneness) - 10) * 1.2,
            };
            candidates.Add((p, price, preScore));
        }

        // Keep top 600 for full FM27 RoleEvaluator + ScoutReport generation (keeps UI fast while preventing niche role stars/bargains from truncation)
        var topPool = candidates
            .OrderByDescending(c => c.PreScore)
            .Take(600);

        var reports = new List<ScoutReport>(600);
        foreach (var item in topPool)
        {
            PositionSlot slotForReport = spec.Position ?? Enum.GetValues<PositionSlot>().OrderByDescending(sl => item.Player.GetPos(sl)).FirstOrDefault();
            RoleDefinition? roleForReport = explicitRole is not null && explicitRole.ValidSlots.Contains(slotForReport) ? explicitRole : null;
            var rep = GenerateScoutReport(
                item.Player, targetClub, clubSquad, formation, refDate,
                focusSlot: spec.Position,
                focusRole: roleForReport,
                precomputedBenchmarkCa: benchmarkCa,
                precomputedClubSum: clubSum);
            if (spec.MinRoleScore > 0 && rep.BestRoleScore < spec.MinRoleScore) continue;
            reports.Add(rep);
        }

        IEnumerable<ScoutReport> ordered = spec.SortBy switch
        {
            ScoutSortBy.CurrentRating => reports.OrderByDescending(r => r.CurrentRatingPct).ThenByDescending(r => r.GradeScore),
            ScoutSortBy.PotentialRating => reports.OrderByDescending(r => r.PotentialRatingPct).ThenByDescending(r => r.GradeScore),
            ScoutSortBy.Pa => reports.OrderByDescending(r => r.Player.Pa).ThenByDescending(r => r.GradeScore),
            ScoutSortBy.Ca => reports.OrderByDescending(r => r.Player.Ca).ThenByDescending(r => r.GradeScore),
            ScoutSortBy.Headroom => reports.OrderByDescending(r => r.Player.Pa - r.Player.Ca).ThenByDescending(r => r.Player.Pa),
            ScoutSortBy.PriceAsc => reports.OrderBy(r => r.IndicativePriceEur).ThenByDescending(r => r.GradeScore),
            ScoutSortBy.AgeAsc => reports.OrderBy(r => r.Player.AgeAt(refDate)).ThenByDescending(r => r.Player.Pa),
            _ => reports.OrderByDescending(r => r.GradeScore).ThenByDescending(r => r.PotentialRatingPct),
        };

        return ordered.Take(spec.Limit).ToArray();
    }

    public static IReadOnlyList<SquadPlannerSlot> BuildSquadPlanner(
        IReadOnlyList<PlayerEntity> clubSquad,
        FormationTemplate formation,
        DateOnly refDate)
    {
        var summary = TacticsEngine.EvaluateSquad(clubSquad, formation, TacticalPresetKind.Balanced, TeamMentality.Positive, optimizeRolePerSlot: false);
        var starterIds = summary.Picks.Where(p => p.Starter is not null).Select(p => p.Starter!.Id).ToHashSet();

        var result = new List<SquadPlannerSlot>(summary.Picks.Count);
        foreach (var pick in summary.Picks)
        {
            int starterAge = pick.Starter is { } s ? s.AgeAt(refDate) : 0;
            int starterMonths = pick.Starter is { } st ? ScoutingAnalytics.MonthsRemaining(st.ContractExpiry, refDate) : 0;

            int minPos = pick.Slot.Position == PositionSlot.Goalkeeper ? 14 : 12;
            PlayerEntity? backup = pick.Backup;
            double backupScore = pick.BackupScore;
            if (backup is not null && backup.GetPos(pick.Slot.Position) < minPos)
            {
                backup = null;
                backupScore = 0;
            }
            if (backup is null)
            {
                var alt = clubSquad
                    .Where(p => !starterIds.Contains(p.Id) && p.GetPos(pick.Slot.Position) >= minPos)
                    .Select(p => (Player: p, Score: RoleEvaluator.ScoreForSlot(p, pick.Slot.Position, pick.Role)))
                    .OrderByDescending(x => x.Score)
                    .FirstOrDefault();
                if (alt.Player is not null)
                {
                    backup = alt.Player;
                    backupScore = alt.Score;
                }
            }

            var youth = clubSquad
                .Where(p => p.Id != pick.Starter?.Id
                            && p.Id != backup?.Id
                            && p.AgeAt(refDate) <= 21
                            && p.GetPos(pick.Slot.Position) >= minPos)
                .OrderByDescending(p => p.Pa)
                .ThenByDescending(p => p.Ca)
                .FirstOrDefault();

            int youthAge = youth is not null ? youth.AgeAt(refDate) : 0;

            string health;
            string sVi;
            string sEn;
            if (pick.Starter is null || (backup is null && youth is null))
            {
                health = "Critical";
                sVi = pick.Starter is null ? "Thiếu đá chính" : "Không có dự bị & kế cận";
                sEn = pick.Starter is null ? "No starter" : "No backup or U21";
            }
            else if (starterMonths <= 12)
            {
                health = "Expiring";
                sVi = $"HĐ trụ cột còn {starterMonths}th";
                sEn = $"Starter contract {starterMonths}m";
            }
            else if (starterAge >= 30 && youth is null)
            {
                health = "Aging";
                sVi = $"Trụ cột {starterAge}t · Thiếu U21 kế cận";
                sEn = $"Starter {starterAge}y · Needs U21";
            }
            else if (pick.StarterScore < 72 || backup is null)
            {
                health = "Aging";
                sVi = backup is null ? "Mỏng chiều sâu dự bị" : "Cần nâng cấp chất lượng";
                sEn = backup is null ? "Thin backup depth" : "Upgrade recommended";
            }
            else
            {
                health = "Healthy";
                sVi = "Ổn định 3 tuyến";
                sEn = "Well-stocked 3-year depth";
            }

            result.Add(new SquadPlannerSlot(
                pick.Slot,
                pick.Role,
                pick.Starter,
                pick.StarterScore,
                starterAge,
                starterMonths,
                backup,
                backupScore,
                youth,
                youthAge,
                health,
                sVi,
                sEn));
        }
        return result;
    }

    public static PlayerComparisonReport CompareTwoPlayers(
        PlayerEntity a,
        PlayerEntity b,
        PositionSlot slot,
        RoleDefinition role,
        DateOnly refDate)
    {
        bool isGk = slot == PositionSlot.Goalkeeper;
        double Avg(PlayerEntity p, params Attr[] attrs) => attrs.Average(at => (double)p.GetAttr(at));

        IReadOnlyList<string> axesEn = isGk
            ? ["Shot Stop", "Aerial", "Distribute", "Sweeping", "Mental", "Physical"]
            : ["Attacking", "Vision/Pass", "Technical", "Defending", "Physical", "Mental"];
        IReadOnlyList<string> axesVi = isGk
            ? ["Phản xạ/1v1", "Không chiến", "Phân phối", "Băng ra", "Tinh thần", "Thể chất"]
            : ["Tấn công", "Kiến tạo", "Kỹ thuật", "Phòng ngự", "Thể chất", "Tinh thần"];

        double[] Series(PlayerEntity p) => isGk
            ? [
                Avg(p, Attr.Reflexes, Attr.Handling, Attr.OneOnOnes),
                Avg(p, Attr.AerialReach, Attr.CommandOfArea, Attr.JumpingReach),
                Avg(p, Attr.Kicking, Attr.Throwing, Attr.Passing),
                Avg(p, Attr.RushingOut, Attr.FirstTouch, Attr.Acceleration),
                Avg(p, Attr.Decisions, Attr.Concentration, Attr.Composure, Attr.Positioning),
                Avg(p, Attr.Agility, Attr.Balance, Attr.Strength, Attr.NaturalFitness),
            ]
            : [
                Avg(p, Attr.Finishing, Attr.OffTheBall, Attr.LongShots, Attr.Heading),
                Avg(p, Attr.Passing, Attr.Vision, Attr.Crossing, Attr.Flair),
                Avg(p, Attr.FirstTouch, Attr.Dribbling, Attr.Technique, Attr.Composure),
                Avg(p, Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Anticipation),
                Avg(p, Attr.Pace, Attr.Acceleration, Attr.Stamina, Attr.Strength),
                Avg(p, Attr.Decisions, Attr.WorkRate, Attr.Determination, Attr.Concentration),
            ];

        var roleAttrs = role.Primary.Concat(role.Secondary).Distinct().Take(10)
            .Select(attr =>
            {
                var (en, vi) = EnumCatalog.AttrName(attr);
                return new PlayerCompareMetric(vi, en, a.GetAttr(attr), b.GetAttr(attr));
            })
            .ToArray();

        PlayerCompareMetric HiddenAttr(string vi, string en, Attr attr, bool lowerBetter = false) =>
            new(vi, en, a.GetAttr(attr), b.GetAttr(attr), lowerBetter);

        PlayerCompareMetric HiddenPers(string vi, string en, PersonalityTrait pt) =>
            new(vi, en, a.Personality[(int)pt], b.Personality[(int)pt], false);

        var hidden = new PlayerCompareMetric[]
        {
            HiddenAttr("Ổn định (Consistency)", "Consistency", Attr.Consistency),
            HiddenAttr("Trận lớn (Important Matches)", "Important Matches", Attr.ImportantMatches),
            HiddenAttr("Dễ chấn thương ↓", "Injury Proneness ↓", Attr.InjuryProneness, lowerBetter: true),
            HiddenAttr("Tiểu xảo ↓", "Dirtiness ↓", Attr.Dirtiness, lowerBetter: true),
            HiddenAttr("Đa năng (Versatility)", "Versatility", Attr.Versatility),
            HiddenPers("Chuyên nghiệp (Professionalism)", "Professionalism", PersonalityTrait.Professionalism),
            HiddenAttr("Quyết tâm (Determination)", "Determination", Attr.Determination),
            HiddenPers("Bản lĩnh áp lực (Pressure)", "Pressure", PersonalityTrait.Pressure),
        };

        var aSet = a.OwnedTraits().ToHashSet();
        var bSet = b.OwnedTraits().ToHashSet();
        var shared = EnumCatalog.AllTraits.Where(t => aSet.Contains(t) && bSet.Contains(t)).ToArray();
        var onlyA = EnumCatalog.AllTraits.Where(t => aSet.Contains(t) && !bSet.Contains(t)).ToArray();
        var onlyB = EnumCatalog.AllTraits.Where(t => !aSet.Contains(t) && bSet.Contains(t)).ToArray();

        return new PlayerComparisonReport(
            a,
            b,
            slot,
            role,
            RoleEvaluator.ScoreForSlot(a, slot, role),
            RoleEvaluator.ScoreForSlot(b, slot, role),
            axesVi,
            axesEn,
            Series(a),
            Series(b),
            roleAttrs,
            hidden,
            onlyA,
            shared,
            onlyB,
            ScoutingAnalytics.EstimateIndicativePriceEur(a, refDate),
            ScoutingAnalytics.EstimateIndicativePriceEur(b, refDate));
    }

    public static ScoutScatterSummary BuildScatterPoints(
        IReadOnlyList<ScoutReport> reports,
        ScoutScatterPreset preset,
        DateOnly refDate)
    {
        if (reports.Count == 0)
        {
            return new ScoutScatterSummary(
                preset, [], "X", "X", "Y", "Y", "Góc Vàng", "Golden Zone", 0, 0, false);
        }

        double MapX(ScoutReport r) => preset switch
        {
            ScoutScatterPreset.AgeVsPa => r.Player.AgeAt(refDate),
            ScoutScatterPreset.PriceVsRoleScore => Math.Round(r.IndicativePriceEur / 1_000_000.0, 1),
            ScoutScatterPreset.CaVsPa => r.Player.Ca,
            ScoutScatterPreset.ConsistencyVsBigMatches => r.Player.GetAttr(Attr.Consistency),
            _ => r.Player.AgeAt(refDate),
        };

        double MapY(ScoutReport r) => preset switch
        {
            ScoutScatterPreset.AgeVsPa => r.Player.Pa,
            ScoutScatterPreset.PriceVsRoleScore => r.BestRoleScore,
            ScoutScatterPreset.CaVsPa => r.Player.Pa,
            ScoutScatterPreset.ConsistencyVsBigMatches => r.Player.GetAttr(Attr.ImportantMatches),
            _ => r.Player.Pa,
        };

        var mapped = reports.Take(120).Select(r => (Report: r, X: MapX(r), Y: MapY(r))).ToArray();
        double avgX = mapped.Average(m => m.X);
        double avgY = mapped.Average(m => m.Y);
        bool lowerXIsBetter = preset is ScoutScatterPreset.AgeVsPa or ScoutScatterPreset.PriceVsRoleScore;

        var points = mapped.Select(m =>
        {
            bool golden = lowerXIsBetter ? (m.X <= avgX && m.Y >= avgY) : (m.X >= avgX && m.Y >= avgY);
            return new ScoutScatterPoint(m.Report.Player, m.X, m.Y, m.Report.Grade, m.Report.GradeScore, m.Report.BestRoleScore, golden || m.Report.Grade is "A+" or "A");
        }).ToArray();

        return preset switch
        {
            ScoutScatterPreset.AgeVsPa => new(preset, points, "Tuổi (trẻ hơn ←)", "Age (younger ←)", "PA Tiềm năng ↑", "PA Potential ↑", "Trẻ · PA Cao (Góc Vàng)", "Young · High PA", avgX, avgY, true),
            ScoutScatterPreset.PriceVsRoleScore => new(preset, points, "Giá dự kiến €M (rẻ hơn ←)", "Est. Price €M (cheaper ←)", "Điểm Vai trò ↑", "Role Score ↑", "Hàng hời Moneyball (Góc Vàng)", "Moneyball Bargains", avgX, avgY, true),
            ScoutScatterPreset.CaVsPa => new(preset, points, "CA Hiện tại →", "Current CA →", "PA Tiềm năng ↑", "Potential PA ↑", "Sao Đẳng cấp Cao", "Elite Stars", avgX, avgY, false),
            _ => new(preset, points, "Ổn định (Consistency) →", "Consistency →", "Trận cầu lớn ↑", "Important Matches ↑", "Bản lĩnh Vàng", "Big-Game Performers", avgX, avgY, false),
        };
    }
}
