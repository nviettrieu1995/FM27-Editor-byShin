using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.DataHub;

public sealed record RadarAxisComparison(
    string AxisEn,
    string AxisVi,
    double TeamValue,
    double LeagueAvgValue);

public sealed record TeamRadarBlock(
    string TitleEn,
    string TitleVi,
    string VerdictEn,
    string VerdictVi,
    IReadOnlyList<RadarAxisComparison> Axes);

public sealed record LeagueClubScatterPoint(
    int ClubId,
    string ClubName,
    string ShortName,
    double AttackScore,
    double DefenceScore,
    double OverallScore,
    bool IsTargetClub,
    bool IsOpponentClub);

public sealed record PlayerStandoutCard(
    string CategoryEn,
    string CategoryVi,
    string PlayerName,
    string PosCode,
    string HeadlineEn,
    string HeadlineVi,
    IReadOnlyList<string> Axes,
    IReadOnlyList<double> PlayerValues,
    IReadOnlyList<double> LeagueAvgValues,
    int PlayerId = 0);

public sealed record DataHubLeagueReport(
    string LeagueName,
    int ClubCount,
    double AvgAttackScore,
    double AvgDefenceScore,
    TeamRadarBlock OverviewRadar,
    TeamRadarBlock AttackRadar,
    TeamRadarBlock DefenceRadar,
    IReadOnlyList<LeagueClubScatterPoint> ScatterClubs,
    IReadOnlyList<PlayerStandoutCard> PlayerStandouts);

/// <summary>Computes FM27 Data Hub league benchmarks, 3 team hexagonal radars, Attack-vs-Defence scatter plot, and 5 player outlier cards.</summary>
public static class LeagueDataHubEngine
{
    public static DataHubLeagueReport AnalyzeLeague(
        WorldSnapshot world,
        ClubEntity targetClub,
        ClubEntity? opponentClub,
        FormationTemplate formation,
        TacticalPresetKind preset,
        TeamMentality mentality = TeamMentality.Balanced,
        IReadOnlyList<PlayerEntity>? targetClubSquadOverride = null,
        IReadOnlyDictionary<int, PlayerEntity>? pinnedStarters = null,
        IReadOnlyDictionary<int, RoleDefinition>? customSlotRoles = null,
        bool optimizeRolesPerSlot = false)
    {
        string leagueName = string.IsNullOrWhiteSpace(targetClub.CompetitionName) ? "League" : targetClub.CompetitionName;
        var leagueClubs = targetClub.CompetitionId > 0
            ? world.Clubs
                .Where(c => c.CompetitionId == targetClub.CompetitionId)
                .OrderByDescending(c => c.Reputation)
                .Take(24)
                .ToList()
            : [];
        if (leagueClubs.Count < 2 && !string.IsNullOrWhiteSpace(targetClub.CompetitionName))
        {
            leagueClubs = world.Clubs
                .Where(c => string.Equals(c.CompetitionName, targetClub.CompetitionName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => c.Reputation)
                .Take(24)
                .ToList();
        }
        if (leagueClubs.Count == 0)
            leagueClubs = world.Clubs.OrderByDescending(c => c.Reputation).Take(20).ToList();
        if (!leagueClubs.Any(c => c.Id == targetClub.Id))
            leagueClubs.Insert(0, targetClub);

        var targetClubIds = leagueClubs.Select(c => c.Id).ToHashSet();
        var playersByClub = world.Players
            .Where(p => targetClubIds.Contains(p.ClubId))
            .GroupBy(p => p.ClubId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<PlayerEntity>)g.ToArray());

        var clubSummaries = new Dictionary<int, TacticalReviewSummary>();
        var clubVectors = new List<(ClubEntity Club, double[] Overview, double[] Attack, double[] Defence)>();

        foreach (var c in leagueClubs)
        {
            IReadOnlyList<PlayerEntity>? squad = c.Id == targetClub.Id && targetClubSquadOverride is { Count: > 0 }
                ? targetClubSquadOverride
                : (playersByClub.TryGetValue(c.Id, out var clubSquad) ? clubSquad : null);
            if (squad is null || squad.Count == 0) continue;

            var summary = c.Id == targetClub.Id
                ? TacticsEngine.EvaluateSquad(squad, formation, preset, mentality, optimizeRolesPerSlot, customSlotRoles, pinnedStarters)
                : TacticsEngine.EvaluateSquad(squad, formation, preset);
            clubSummaries[c.Id] = summary;

            var xi = summary.Picks.Where(x => x.Starter is not null).Select(x => x.Starter!).ToArray();
            double Avg(Func<PlayerEntity, double> sel) => xi.Length == 0 ? 50 : Math.Round(xi.Average(sel) * 5.0, 1);

            double[] ov =
            [
                summary.AttackScore,
                summary.MidfieldScore,
                summary.DefenceScore,
                Avg(p => p.GetAttr(Attr.Passing)),
                Avg(p => (p.GetAttr(Attr.WorkRate) + p.GetAttr(Attr.Stamina)) / 2.0),
                summary.BenchDepthScore,
            ];
            double[] atk =
            [
                Avg(p => p.GetAttr(Attr.Finishing)),
                Avg(p => p.GetAttr(Attr.OffTheBall)),
                Avg(p => p.GetAttr(Attr.Dribbling)),
                Avg(p => p.GetAttr(Attr.Vision)),
                Avg(p => p.GetAttr(Attr.Crossing)),
                Avg(p => (p.GetAttr(Attr.Pace) + p.GetAttr(Attr.Acceleration)) / 2.0),
            ];
            double[] def =
            [
                Avg(p => p.GetAttr(Attr.Tackling)),
                Avg(p => p.GetAttr(Attr.Marking)),
                Avg(p => p.GetAttr(Attr.Positioning)),
                Avg(p => p.GetAttr(Attr.Anticipation)),
                Avg(p => (p.GetAttr(Attr.JumpingReach) + p.GetAttr(Attr.Heading)) / 2.0),
                Avg(p => p.GetAttr(Attr.Concentration)),
            ];
            clubVectors.Add((c, ov, atk, def));
        }

        double[] MeanVector(Func<(ClubEntity, double[], double[], double[]), double[]> pick)
        {
            if (clubVectors.Count == 0) return [65, 65, 65, 65, 65, 65];
            var sums = new double[6];
            foreach (var v in clubVectors)
            {
                var arr = pick(v);
                for (int i = 0; i < 6; i++) sums[i] += arr[i];
            }
            for (int i = 0; i < 6; i++) sums[i] = Math.Round(sums[i] / clubVectors.Count, 1);
            return sums;
        }

        var ovAvg = MeanVector(x => x.Item2);
        var atkAvg = MeanVector(x => x.Item3);
        var defAvg = MeanVector(x => x.Item4);

        var mineVec = clubVectors.FirstOrDefault(v => v.Club.Id == targetClub.Id);
        double[] myOv = mineVec.Club is null ? ovAvg : mineVec.Overview;
        double[] myAtk = mineVec.Club is null ? atkAvg : mineVec.Attack;
        double[] myDef = mineVec.Club is null ? defAvg : mineVec.Defence;

        var overviewRadar = BuildBlock(
            "Team Overview", "Màn trình diễn tổng thể",
            ["Attack", "Midfield", "Defence", "Passing", "Pressing", "Depth"],
            ["Tấn công", "Tuyến giữa", "Phòng ngự", "Chuyền bóng", "Pressing", "Chiều sâu"],
            myOv, ovAvg);

        var attackRadar = BuildBlock(
            "Team Attack", "Sức mạnh tấn công",
            ["Finishing", "Off-Ball", "Dribbling", "Vision", "Crossing", "Pace"],
            ["Dứt điểm", "Chạy chỗ", "Rê bóng", "Tầm nhìn", "Tạt cánh", "Tốc độ"],
            myAtk, atkAvg);

        var defenceRadar = BuildBlock(
            "Team Defence", "Hệ thống phòng ngự",
            ["Tackling", "Marking", "Position", "Anticip.", "Aerial", "Concentr."],
            ["Tắc bóng", "Kèm người", "Chọn vị trí", "Phán đoán", "Không chiến", "Tập trung"],
            myDef, defAvg);

        var scatter = clubSummaries
            .Select(kv =>
            {
                var c = leagueClubs.First(x => x.Id == kv.Key);
                var sum = kv.Value;
                return new LeagueClubScatterPoint(
                    c.Id, c.Name, c.ShortName,
                    sum.AttackScore, sum.DefenceScore, sum.OverallScore,
                    c.Id == targetClub.Id, opponentClub is not null && c.Id == opponentClub.Id);
            })
            .OrderByDescending(p => p.OverallScore)
            .ToArray();

        double avgAtk = scatter.Length == 0 ? 70 : Math.Round(scatter.Average(s => s.AttackScore), 1);
        double avgDef = scatter.Length == 0 ? 70 : Math.Round(scatter.Average(s => s.DefenceScore), 1);

        var mySquad = targetClubSquadOverride is { Count: > 0 }
            ? targetClubSquadOverride.ToArray()
            : (playersByClub.GetValueOrDefault(targetClub.Id) as PlayerEntity[]
                ?? (playersByClub.TryGetValue(targetClub.Id, out var ms) ? ms.ToArray() : []));
        var leaguePlayers = world.Players.Where(p => targetClubIds.Contains(p.ClubId)).ToArray();
        var standouts = BuildStandouts(mySquad, leaguePlayers);

        return new DataHubLeagueReport(
            leagueName, scatter.Length, avgAtk, avgDef,
            overviewRadar, attackRadar, defenceRadar,
            scatter, standouts);
    }

    static TeamRadarBlock BuildBlock(string titleEn, string titleVi, string[] enAxes, string[] viAxes, double[] mine, double[] avg)
    {
        var list = new RadarAxisComparison[6];
        for (int i = 0; i < 6; i++)
            list[i] = new RadarAxisComparison(enAxes[i], viAxes[i], mine[i], avg[i]);

        double diff = mine.Average() - avg.Average();
        string vEn = diff >= 3.0 ? $"+{diff:0.0} pts well above league average"
            : diff >= 0 ? $"+{diff:0.0} pts slightly above league average"
            : $"{diff:0.0} pts below league average";
        string vVi = diff >= 3.0 ? $"Vượt trội (+{diff:0.0}đ) so với trung bình giải"
            : diff >= 0 ? $"Nhỉnh hơn (+{diff:0.0}đ) trung bình giải"
            : $"Thấp hơn ({diff:0.0}đ) so với mặt bằng giải";

        return new TeamRadarBlock(titleEn, titleVi, vEn, vVi, list);
    }

    static IReadOnlyList<PlayerStandoutCard> BuildStandouts(PlayerEntity[] mySquad, PlayerEntity[] leaguePlayers)
    {
        if (mySquad.Length == 0) return [];

        PlayerStandoutCard Card(string catEn, string catVi, PlayerEntity p, string[] axes, Attr[] attrs, string hlEn, string hlVi)
        {
            var pVals = attrs.Select(a => Math.Round(p.GetAttr(a) * 5.0, 1)).ToArray();
            var avgVals = attrs.Select(a =>
                leaguePlayers.Length == 0 ? 60.0 : Math.Round(leaguePlayers.Average(lp => lp.GetAttr(a)) * 5.0, 1)).ToArray();
            return new PlayerStandoutCard(catEn, catVi, p.DisplayName, p.PrimaryPositionCode(), hlEn, hlVi, axes, pVals, avgVals, p.Id);
        }

        var finBest = mySquad.MaxBy(p => p.GetAttr(Attr.Finishing) * 2 + p.GetAttr(Attr.OffTheBall) + p.GetAttr(Attr.Composure))!;
        var creBest = mySquad.MaxBy(p => p.GetAttr(Attr.Vision) * 2 + p.GetAttr(Attr.Passing) + p.GetAttr(Attr.Technique))!;
        var engBest = mySquad.MaxBy(p => p.GetAttr(Attr.Stamina) + p.GetAttr(Attr.WorkRate) + p.GetAttr(Attr.Tackling))!;
        var aerBest = mySquad.MaxBy(p => p.GetAttr(Attr.JumpingReach) * 2 + p.GetAttr(Attr.Heading) + p.GetAttr(Attr.Strength))!;
        var defBest = mySquad.Where(p => p.GetPos(PositionSlot.Goalkeeper) < 15).DefaultIfEmpty(mySquad[0])
            .MaxBy(p => p.GetAttr(Attr.Tackling) + p.GetAttr(Attr.Marking) + p.GetAttr(Attr.Positioning))!;

        return
        [
            Card("Goalscoring Edge", "Hiệu suất săn bàn", finBest,
                ["Fin", "OffB", "Comp", "Acc", "Drib"],
                [Attr.Finishing, Attr.OffTheBall, Attr.Composure, Attr.Acceleration, Attr.Dribbling],
                $"Top finishing threat ({finBest.GetAttr(Attr.Finishing)}/20 Finishing).",
                $"Mũi nhọn dứt điểm hàng đầu ({finBest.GetAttr(Attr.Finishing)}/20 Dứt điểm)."),
            Card("Creativity & Playmaking", "Sáng tạo & Kiến thiết", creBest,
                ["Vis", "Pas", "Tech", "Dec", "Flair"],
                [Attr.Vision, Attr.Passing, Attr.Technique, Attr.Decisions, Attr.Flair],
                $"Primary chance creator ({creBest.GetAttr(Attr.Vision)} Vision, {creBest.GetAttr(Attr.Passing)} Passing).",
                $"Nguồn sáng tạo chính ({creBest.GetAttr(Attr.Vision)} Tầm nhìn, {creBest.GetAttr(Attr.Passing)} Chuyền)."),
            Card("Pressing Engine", "Động cơ tuyến giữa", engBest,
                ["Work", "Stam", "Tck", "Pace", "Agg"],
                [Attr.WorkRate, Attr.Stamina, Attr.Tackling, Attr.Pace, Attr.Aggression],
                $"Relentless intensity ({engBest.GetAttr(Attr.WorkRate)} Work Rate, {engBest.GetAttr(Attr.Stamina)} Stamina).",
                $"Cỗ máy pressing bền bỉ ({engBest.GetAttr(Attr.WorkRate)} Chăm chỉ, {engBest.GetAttr(Attr.Stamina)} Thể lực)."),
            Card("Aerial Dominance", "Ưu thế không chiến", aerBest,
                ["Jump", "Head", "Str", "Brav", "Pos"],
                [Attr.JumpingReach, Attr.Heading, Attr.Strength, Attr.Bravery, Attr.Positioning],
                $"Aerial tower ({aerBest.GetAttr(Attr.JumpingReach)} Jumping, {aerBest.GetAttr(Attr.Heading)} Heading).",
                $"Điểm tựa không chiến ({aerBest.GetAttr(Attr.JumpingReach)} Sức bật, {aerBest.GetAttr(Attr.Heading)} Đánh đầu)."),
            Card("Defensive Wall", "Chốt chặn phòng ngự", defBest,
                ["Tck", "Mark", "Pos", "Conc", "Ant"],
                [Attr.Tackling, Attr.Marking, Attr.Positioning, Attr.Concentration, Attr.Anticipation],
                $"Defensive cornerstone ({defBest.GetAttr(Attr.Tackling)} Tackling, {defBest.GetAttr(Attr.Marking)} Marking).",
                $"Hòn đá tảng phòng ngự ({defBest.GetAttr(Attr.Tackling)} Tắc bóng, {defBest.GetAttr(Attr.Marking)} Kèm người)."),
        ];
    }
}
