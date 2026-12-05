using System.Text.RegularExpressions;
using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Scouting;

/// <summary>Parses power-user player filter queries like "st u21 ca>140 pa>=170 arsenal".</summary>
public static partial class QueryParser
{
    [GeneratedRegex(@"^(ca|pa|age|value|wage)(<=|>=|<|>|=)(\d+(?:\.\d+)?)(m|k)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RangeTokenRegex();

    public static IReadOnlyList<PlayerEntity> Filter(
        IEnumerable<PlayerEntity> players,
        string? queryText,
        DateOnly referenceDate,
        PositionSlot? requiredPosition = null,
        string? clubFilter = null,
        string? nationFilter = null,
        int? minCa = null,
        int? maxAge = null)
    {
        var result = players;

        if (requiredPosition.HasValue)
            result = result.Where(p => p.GetPos(requiredPosition.Value) >= 15);
        if (!string.IsNullOrWhiteSpace(clubFilter))
            result = result.Where(p => p.ClubName.Equals(clubFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(nationFilter))
            result = result.Where(p => p.NationalityName.Equals(nationFilter, StringComparison.OrdinalIgnoreCase));
        if (minCa.HasValue)
            result = result.Where(p => p.Ca >= minCa.Value);
        if (maxAge.HasValue)
            result = result.Where(p => p.AgeAt(referenceDate) <= maxAge.Value);

        if (string.IsNullOrWhiteSpace(queryText))
            return result.ToArray();

        string[] tokens = queryText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string tok in tokens)
        {
            string lower = tok.ToLowerInvariant();
            if (lower is "u18" or "u19" or "u20" or "u21" or "u23")
            {
                int cap = int.Parse(lower[1..]);
                result = result.Where(p => p.AgeAt(referenceDate) <= cap);
                continue;
            }
            if (TryMapPositionToken(lower, out var pos))
            {
                result = result.Where(p => p.GetPos(pos) >= 15);
                continue;
            }
            var m = RangeTokenRegex().Match(lower);
            if (m.Success)
            {
                string field = m.Groups[1].Value;
                string op = m.Groups[2].Value;
                double num = double.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture);
                string suffix = m.Groups[4].Value;
                if (suffix == "m") num *= 1_000_000;
                else if (suffix == "k") num *= 1_000;

                result = result.Where(p =>
                {
                    double actual = field switch
                    {
                        "ca" => p.Ca,
                        "pa" => p.Pa,
                        "age" => p.AgeAt(referenceDate),
                        "value" => p.AskingPriceEur > 0 ? p.AskingPriceEur : ScoutingAnalytics.EstimateIndicativePriceEur(p, referenceDate),
                        "wage" => p.WageWeeklyEur,
                        _ => 0,
                    };
                    return op switch
                    {
                        ">" => actual > num,
                        ">=" => actual >= num,
                        "<" => actual < num,
                        "<=" => actual <= num,
                        _ => Math.Abs(actual - num) < 0.001,
                    };
                });
                continue;
            }

            result = result.Where(p =>
                p.DisplayName.Contains(tok, StringComparison.OrdinalIgnoreCase)
                || p.ClubName.Contains(tok, StringComparison.OrdinalIgnoreCase)
                || p.NationalityName.Contains(tok, StringComparison.OrdinalIgnoreCase)
                || p.Id.ToString().Equals(tok, StringComparison.Ordinal));
        }

        return result.ToArray();
    }

    static bool TryMapPositionToken(string lower, out PositionSlot pos)
    {
        pos = PositionSlot.MidfielderCentral;
        switch (lower)
        {
            case "gk": pos = PositionSlot.Goalkeeper; return true;
            case "dl" or "lb": pos = PositionSlot.DefenderLeft; return true;
            case "dc" or "cb": pos = PositionSlot.DefenderCentral; return true;
            case "dr" or "rb": pos = PositionSlot.DefenderRight; return true;
            case "wbl" or "lwb": pos = PositionSlot.WingBackLeft; return true;
            case "wbr" or "rwb": pos = PositionSlot.WingBackRight; return true;
            case "dm" or "cdm": pos = PositionSlot.DefensiveMidfielder; return true;
            case "ml" or "lm": pos = PositionSlot.MidfielderLeft; return true;
            case "mc" or "cm": pos = PositionSlot.MidfielderCentral; return true;
            case "mr" or "rm": pos = PositionSlot.MidfielderRight; return true;
            case "aml" or "lw": pos = PositionSlot.AttackingMidLeft; return true;
            case "amc" or "cam": pos = PositionSlot.AttackingMidCentral; return true;
            case "amr" or "rw": pos = PositionSlot.AttackingMidRight; return true;
            case "st" or "cf": pos = PositionSlot.Striker; return true;
            default: return false;
        }
    }
}

public sealed record WonderkidCandidate(
    PlayerEntity Player,
    int Age,
    int Headroom,
    string TopRole,
    double TopRoleScore,
    string ValueLabel);

public sealed record MoneyballTarget(
    PlayerEntity Player,
    string RoleCode,
    double RoleScore,
    double CostPerPointEur,
    string PriceLabel,
    string VerdictVi,
    string VerdictEn);

public sealed record UpgradeTarget(
    PlayerEntity Candidate,
    double CandidateRoleScore,
    double StarterRoleScore,
    double ScoreDelta,
    int Age,
    long IndicativePriceEur,
    string PriceLabel,
    int MonthsLeft,
    string VerdictVi,
    string VerdictEn);

public sealed record ContractMarketTarget(
    PlayerEntity Player,
    int Age,
    int MonthsLeft,
    bool IsFreeAgent,
    string TopRole,
    double TopRoleScore,
    string PersonalityVi,
    string PersonalityEn,
    string StatusLabelVi,
    string StatusLabelEn);

public sealed record SimilarPlayerTarget(
    PlayerEntity Candidate,
    double SimilarityPct,
    double RoleScore,
    int Age,
    long IndicativePriceEur,
    string PriceLabel,
    string HighlightVi,
    string HighlightEn);

public sealed record SquadRiskAlert(
    string Severity,
    string TitleEn,
    string TitleVi,
    string DetailEn,
    string DetailVi);

public static class ScoutingAnalytics
{
    public static int MonthsRemaining(DateOnly expiry, DateOnly refDate) =>
        Math.Max(0, (expiry.Year - refDate.Year) * 12 + (expiry.Month - refDate.Month));

    public static long EstimateIndicativePriceEur(PlayerEntity p, DateOnly refDate)
    {
        if (p.ClubId == 0) return 0;
        if (p.AskingPriceEur > 0) return p.AskingPriceEur;

        int age = p.AgeAt(refDate);
        double effAbility = p.Ca * 0.78 + p.Pa * 0.22;
        double baseEur = effAbility switch
        {
            <= 100 => 400_000,
            <= 120 => 400_000 + (effAbility - 100) * 280_000,
            <= 140 => 6_000_000 + (effAbility - 120) * 900_000,
            <= 160 => 24_000_000 + (effAbility - 140) * 2_100_000,
            <= 180 => 66_000_000 + (effAbility - 160) * 3_200_000,
            _ => 130_000_000 + (effAbility - 180) * 4_500_000,
        };
        double ageFactor = age <= 21 ? 1.25 : age <= 25 ? 1.12 : age <= 28 ? 0.95 : age <= 31 ? 0.60 : 0.28;
        int monthsLeft = MonthsRemaining(p.ContractExpiry, refDate);
        double contractFactor = monthsLeft <= 6 ? 0.15 : monthsLeft <= 12 ? 0.50 : monthsLeft <= 24 ? 0.85 : 1.0;
        return Math.Max(100_000L, (long)Math.Round(baseEur * ageFactor * contractFactor / 100_000.0) * 100_000L);
    }

    public static string FormatPriceLabel(PlayerEntity p, DateOnly refDate, bool vi = true)
    {
        if (p.ClubId == 0) return vi ? "Tự do (0€)" : "Free Agent";
        if (p.AskingPriceEur > 0) return $"€{p.AskingPriceEur / 1_000_000.0:0.0}M";
        long est = EstimateIndicativePriceEur(p, refDate);
        return $"~€{est / 1_000_000.0:0.0}M";
    }

    public static IReadOnlyList<WonderkidCandidate> FindWonderkids(
        IEnumerable<PlayerEntity> players,
        DateOnly refDate,
        int maxAge = 21,
        int minPa = 155,
        int limit = 120)
    {
        return players
            .Where(p => p.AgeAt(refDate) <= maxAge && p.Pa >= minPa)
            .OrderByDescending(p => p.Pa)
            .ThenByDescending(p => p.Pa - p.Ca)
            .Take(limit)
            .Select(p =>
            {
                var top = RoleEvaluator.TopRoles(p, 1).FirstOrDefault();
                return new WonderkidCandidate(
                    p,
                    p.AgeAt(refDate),
                    p.Pa - p.Ca,
                    top?.Role.ShortLabel ?? p.PrimaryPositionCode(),
                    top?.Score ?? 0,
                    FormatPriceLabel(p, refDate));
            })
            .ToArray();
    }

    public static IReadOnlyList<MoneyballTarget> FindMoneyballTargets(
        IEnumerable<PlayerEntity> players,
        PositionSlot slot,
        RoleDefinition role,
        double maxPriceEur = 40_000_000,
        int limit = 60,
        int excludeClubId = 0,
        DateOnly? refDate = null,
        int maxAge = 32)
    {
        DateOnly effDate = refDate ?? new DateOnly(2028, 7, 1);
        return players
            .Where(p =>
                (excludeClubId == 0 || p.ClubId != excludeClubId)
                && p.GetPos(slot) >= 15
                && p.AgeAt(effDate) <= maxAge)
            .Select(p =>
            {
                long price = EstimateIndicativePriceEur(p, effDate);
                return (Player: p, Price: price);
            })
            .Where(x => x.Price <= maxPriceEur)
            .OrderByDescending(x => x.Player.Ca)
            .ThenByDescending(x => x.Player.Pa)
            .Take(400)
            .Select(x =>
            {
                double score = RoleEvaluator.ScoreForSlot(x.Player, slot, role);
                double costPerPt = score <= 0 ? 99_999_999 : x.Price / score;
                string pLabel = FormatPriceLabel(x.Player, effDate);
                string vi = score >= 74 ? "Mục tiêu Moneyball giá trị rất cao" : "Phương án xoay tua tiết kiệm";
                string en = score >= 74 ? "High-ROI Moneyball target" : "Budget rotation value";
                return new MoneyballTarget(x.Player, role.ShortLabel, score, costPerPt, pLabel, vi, en);
            })
            .Where(x => x.RoleScore >= 64)
            .OrderByDescending(x => x.RoleScore - (EstimateIndicativePriceEur(x.Player, effDate) / 4_000_000.0))
            .Take(limit)
            .ToArray();
    }

    public static IReadOnlyList<UpgradeTarget> FindSlotUpgrades(
        IEnumerable<PlayerEntity> allPlayers,
        int excludeClubId,
        PositionSlot slot,
        RoleDefinition role,
        PlayerEntity? currentStarter,
        DateOnly refDate,
        double? maxPriceEur = null,
        int? maxAge = null,
        bool expiringOnly = false,
        int limit = 60)
    {
        double starterScore = currentStarter is not null ? RoleEvaluator.ScoreForSlot(currentStarter, slot, role) : 60.0;
        int starterCa = currentStarter?.Ca ?? 135;

        // Pre-filter fast using position & age/CA before full RoleEvaluator scoring (handles 37k players cleanly)
        var shortlist = new List<(PlayerEntity Player, long Price, int Age, int MonthsLeft)>();
        foreach (var p in allPlayers)
        {
            if (excludeClubId > 0 && p.ClubId == excludeClubId) continue;
            if (p.GetPos(slot) < 15) continue;
            int age = p.AgeAt(refDate);
            if (maxAge.HasValue && age > maxAge.Value) continue;
            int mLeft = p.ClubId == 0 ? 0 : MonthsRemaining(p.ContractExpiry, refDate);
            if (expiringOnly && p.ClubId != 0 && mLeft > 12) continue;
            if (p.Ca < starterCa - 16 && !(age <= 22 && p.Pa >= starterCa + 4)) continue;

            long price = EstimateIndicativePriceEur(p, refDate);
            if (maxPriceEur.HasValue && price > maxPriceEur.Value) continue;

            shortlist.Add((p, price, age, mLeft));
        }

        return shortlist
            .OrderByDescending(x => x.Player.Ca + (x.Age <= 22 ? Math.Max(0, x.Player.Pa - x.Player.Ca) * 0.45 : 0))
            .Take(350)
            .Select(x =>
            {
                double score = RoleEvaluator.ScoreForSlot(x.Player, slot, role);
                double delta = Math.Round(score - starterScore, 1);
                string verdictVi = delta >= 4.0
                    ? "Nâng cấp tức thì vượt trội"
                    : delta > 0
                        ? "Tốt hơn đá chính hiện tại"
                        : x.Age <= 22 && x.Player.Pa >= starterCa + 5
                            ? "Kế cận dài hạn (PA cao)"
                            : "Xoay tua ngang tầm";
                string verdictEn = delta >= 4.0
                    ? "Major instant upgrade"
                    : delta > 0
                        ? "Upgrade over current starter"
                        : x.Age <= 22 && x.Player.Pa >= starterCa + 5
                            ? "High-upside successor"
                            : "Equal-tier rotation";
                return new UpgradeTarget(
                    x.Player, score, starterScore, delta, x.Age, x.Price,
                    FormatPriceLabel(x.Player, refDate), x.MonthsLeft, verdictVi, verdictEn);
            })
            .Where(t => t.CandidateRoleScore >= starterScore - 2.5 || (t.Age <= 22 && t.Candidate.Pa >= starterCa + 5))
            .OrderByDescending(t => t.ScoreDelta)
            .ThenByDescending(t => t.Candidate.Pa)
            .Take(limit)
            .ToArray();
    }

    public static IReadOnlyList<ContractMarketTarget> FindBosmanAndFreeAgents(
        IEnumerable<PlayerEntity> allPlayers,
        int excludeClubId,
        DateOnly refDate,
        int maxMonthsLeft = 12,
        PositionSlot? pos = null,
        int minCa = 125,
        int maxAge = 34,
        bool freeAgentsOnly = false,
        int limit = 100)
    {
        return allPlayers
            .Where(p =>
            {
                if (excludeClubId > 0 && p.ClubId == excludeClubId) return false;
                if (p.Ca < minCa || p.AgeAt(refDate) > maxAge) return false;
                if (pos.HasValue && p.GetPos(pos.Value) < 15) return false;
                bool isFree = p.ClubId == 0;
                if (freeAgentsOnly) return isFree;
                return isFree || MonthsRemaining(p.ContractExpiry, refDate) <= maxMonthsLeft;
            })
            .OrderByDescending(p => p.Ca)
            .ThenByDescending(p => p.Pa)
            .Take(limit)
            .Select(p =>
            {
                bool isFree = p.ClubId == 0;
                int mLeft = isFree ? 0 : MonthsRemaining(p.ContractExpiry, refDate);
                var top = RoleEvaluator.TopRoles(p, 1).FirstOrDefault();
                var arch = PersonalityClassifier.Classify(p);
                string sVi = isFree ? "Tự do (0€)" : mLeft <= 6 ? $"Bosman miễn phí ({mLeft}th)" : $"Còn {mLeft} tháng (Ép giá)";
                string sEn = isFree ? "Free Agent (€0)" : mLeft <= 6 ? $"Free Bosman ({mLeft}m)" : $"{mLeft}m left (Cut-price)";
                return new ContractMarketTarget(
                    p, p.AgeAt(refDate), mLeft, isFree,
                    top?.Role.ShortLabel ?? p.PrimaryPositionCode(),
                    top?.Score ?? 0,
                    arch.NameVi, arch.NameEn,
                    sVi, sEn);
            })
            .ToArray();
    }

    public static IReadOnlyList<SimilarPlayerTarget> FindSimilarPlayers(
        PlayerEntity template,
        IEnumerable<PlayerEntity> allPlayers,
        DateOnly refDate,
        bool excludeSameClub = true,
        int? maxAge = null,
        double? maxPriceEur = null,
        int limit = 50)
    {
        var topRoleScore = RoleEvaluator.TopRoles(template, 1).FirstOrDefault();
        PositionSlot slot = Enum.GetValues<PositionSlot>().OrderByDescending(sl => template.GetPos(sl)).FirstOrDefault();
        RoleDefinition role = topRoleScore?.Role ?? RoleCatalog.DefaultForSlot(slot);
        bool isGk = slot == PositionSlot.Goalkeeper;
        IReadOnlyList<Attr> attrs = isGk ? EnumCatalog.GoalkeeperAttrs : EnumCatalog.StandardPlayerAttrs;
        var priSet = role.Primary.ToHashSet();
        var secSet = role.Secondary.ToHashSet();

        // Precompute weights once
        double totalWeight = 0;
        var weights = new double[attrs.Count];
        for (int i = 0; i < attrs.Count; i++)
        {
            Attr a = attrs[i];
            double w = priSet.Contains(a) ? 2.5 : (secSet.Contains(a) ? 1.5 : 1.0);
            weights[i] = w;
            totalWeight += w;
        }

        int templateAge = template.AgeAt(refDate);
        var results = new List<SimilarPlayerTarget>();

        foreach (var p in allPlayers)
        {
            if (p.Id == template.Id) continue;
            if (excludeSameClub && template.ClubId > 0 && p.ClubId == template.ClubId) continue;
            if (p.GetPos(slot) < 13) continue;
            int age = p.AgeAt(refDate);
            if (maxAge.HasValue && age > maxAge.Value) continue;
            if (p.Ca < Math.Max(105, template.Ca - 28)) continue;

            long price = EstimateIndicativePriceEur(p, refDate);
            if (maxPriceEur.HasValue && price > maxPriceEur.Value) continue;

            double weightedDiff = 0;
            for (int i = 0; i < attrs.Count; i++)
            {
                Attr a = attrs[i];
                weightedDiff += weights[i] * Math.Abs(p.GetAttr(a) - template.GetAttr(a));
            }
            double meanAbsDiff = totalWeight > 0 ? weightedDiff / totalWeight : 0;
            double sim = Math.Clamp(100.0 * (1.0 - meanAbsDiff / 19.0) + (p.GetPos(slot) >= 18 ? 1.5 : -2.5), 0, 99.5);
            double roleScore = RoleEvaluator.ScoreForSlot(p, slot, role);

            int ageDiff = templateAge - age;
            string hiVi = ageDiff >= 2
                ? $"Trẻ hơn {ageDiff} tuổi · PA {(p.Pa >= template.Pa ? $"+{p.Pa - template.Pa}" : $"{p.Pa}")}"
                : $"Cùng DNA vai trò {role.ShortLabel}";
            string hiEn = ageDiff >= 2
                ? $"{ageDiff}y younger · PA {(p.Pa >= template.Pa ? $"+{p.Pa - template.Pa}" : $"{p.Pa}")}"
                : $"Matches {role.ShortLabel} DNA";

            results.Add(new SimilarPlayerTarget(p, Math.Round(sim, 1), roleScore, age, price, FormatPriceLabel(p, refDate), hiVi, hiEn));
        }

        return results
            .OrderByDescending(r => r.SimilarityPct)
            .ThenByDescending(r => r.RoleScore)
            .Take(limit)
            .ToArray();
    }

    public static IReadOnlyList<SquadRiskAlert> AuditClubSquad(IReadOnlyList<PlayerEntity> squad, DateOnly refDate)
    {
        var alerts = new List<SquadRiskAlert>();
        var expiring = squad.Where(p => p.ContractExpiry <= refDate.AddMonths(12)).ToArray();
        if (expiring.Length > 0)
            alerts.Add(new("Warn",
                $"{expiring.Length} contracts expiring within 12 months",
                $"{expiring.Length} cầu thủ sắp hết hạn hợp đồng (<12 tháng)",
                string.Join(", ", expiring.Take(5).Select(p => p.DisplayName)),
                string.Join(", ", expiring.Take(5).Select(p => p.DisplayName))));

        var agingCore = squad.Where(p => p.AgeAt(refDate) >= 31 && p.Ca >= 145).ToArray();
        if (agingCore.Length >= 3)
            alerts.Add(new("Warn",
                $"{agingCore.Length} key starters aged 31+",
                $"{agingCore.Length} trụ cột đã bước sang tuổi 31+",
                "Plan succession for high-CA veterans.",
                "Cần lên kế hoạch trẻ hóa thay thế lớp trụ cột."));

        var gks = squad.Count(p => p.GetPos(PositionSlot.Goalkeeper) >= 18);
        if (gks < 2)
            alerts.Add(new("Danger",
                "Goalkeeper depth below 2 natural options",
                "Thiếu chiều sâu Thủ môn (dưới 2 GK thuần)",
                "Sign or promote a backup goalkeeper.",
                "Nên bổ sung ngay ít nhất 1 thủ môn dự phòng."));

        if (alerts.Count == 0)
            alerts.Add(new("Ok",
                "Squad structure healthy",
                "Cơ cấu đội hình & hợp đồng ổn định",
                "No urgent age or contract cliffs detected.",
                "Chưa phát hiện rủi ro lớn về tuổi tác hoặc hợp đồng."));

        return alerts;
    }
}
