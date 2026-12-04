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
                        "value" => p.AskingPriceEur,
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
    string VerdictVi,
    string VerdictEn);

public sealed record SquadRiskAlert(
    string Severity,
    string TitleEn,
    string TitleVi,
    string DetailEn,
    string DetailVi);

public static class ScoutingAnalytics
{
    public static IReadOnlyList<WonderkidCandidate> FindWonderkids(
        IEnumerable<PlayerEntity> players,
        DateOnly refDate,
        int maxAge = 21,
        int minPa = 155,
        int limit = 120)
    {
        return players
            .Where(p => p.AgeAt(refDate) <= maxAge && p.Pa >= minPa)
            .Select(p =>
            {
                var top = RoleEvaluator.TopRoles(p, 1).FirstOrDefault();
                return new WonderkidCandidate(
                    p,
                    p.AgeAt(refDate),
                    p.Pa - p.Ca,
                    top?.Role.ShortLabel ?? p.PrimaryPositionCode(),
                    top?.Score ?? 0,
                    $"€{p.AskingPriceEur / 1_000_000.0:0.0}M");
            })
            .OrderByDescending(w => w.Player.Pa)
            .ThenByDescending(w => w.Headroom)
            .Take(limit)
            .ToArray();
    }

    public static IReadOnlyList<MoneyballTarget> FindMoneyballTargets(
        IEnumerable<PlayerEntity> players,
        PositionSlot slot,
        RoleDefinition role,
        double maxPriceEur = 40_000_000,
        int limit = 60)
    {
        return players
            .Where(p => p.GetPos(slot) >= 15 && p.AskingPriceEur <= maxPriceEur)
            .Select(p =>
            {
                double score = RoleEvaluator.ScoreForSlot(p, slot, role);
                double costPerPt = score <= 0 ? 99_999_999 : p.AskingPriceEur / score;
                string vi = score >= 74 ? "Mục tiêu Moneyball giá trị rất cao" : "Phương án xoay tua tiết kiệm";
                string en = score >= 74 ? "High-ROI Moneyball target" : "Budget rotation value";
                return new MoneyballTarget(p, role.ShortLabel, score, costPerPt, vi, en);
            })
            .Where(x => x.RoleScore >= 64)
            .OrderByDescending(x => x.RoleScore - (x.Player.AskingPriceEur / 4_000_000.0))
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
