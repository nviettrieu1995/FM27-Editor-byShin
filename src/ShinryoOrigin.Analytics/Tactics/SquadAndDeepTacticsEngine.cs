using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Traits;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Tactics;

public sealed record SlotAssignment(
    FormationSlot Slot,
    RoleDefinition Role,
    PlayerEntity? Starter,
    double StarterScore,
    PlayerEntity? Backup,
    double BackupScore)
{
    public double Familiarity => Starter is null ? 0 : Starter.GetPos(Slot.Position);
    public string Grade => RoleEvaluator.GradeOf(StarterScore);
}

public sealed record TacticalReviewSummary(
    string FormationName,
    TacticalPresetKind Preset,
    TeamMentality Mentality,
    double OverallScore,
    double AttackScore,
    double MidfieldScore,
    double DefenceScore,
    double StyleFitScore,
    double BenchDepthScore,
    double XiTechnicalAvg,
    double XiMentalAvg,
    double XiPhysicalAvg,
    double XiPaceAerialAvg,
    IReadOnlyList<SlotAssignment> Picks,
    IReadOnlyList<string> KeyTakeawaysVi,
    IReadOnlyList<string> KeyTakeawaysEn)
{
    public string Grade => RoleEvaluator.GradeOf(OverallScore);
}

public sealed record CandidateRankItem(
    PlayerEntity Player,
    double Score,
    double DeltaVsStarter,
    string Grade,
    int Familiarity);

public sealed record AttributeComparisonRow(
    Attr Attribute,
    string LabelEn,
    string LabelVi,
    int StarterValue,
    int CandidateValue,
    bool IsPrimaryRoleAttr);

public sealed record CandidateComparisonReport(
    FormationSlot Slot,
    RoleDefinition Role,
    TacticalPresetKind Preset,
    PlayerEntity? Starter,
    double StarterScore,
    PlayerEntity Candidate,
    double CandidateScore,
    double DeltaScore,
    IReadOnlyList<AttributeComparisonRow> Rows,
    IReadOnlyList<string> RadarLabels,
    IReadOnlyList<double> StarterRadarValues,
    IReadOnlyList<double> CandidateRadarValues,
    TraitAuditReport StarterTraits,
    TraitAuditReport CandidateTraits,
    IReadOnlyList<PlayerRoleScore> CandidateTopRoles,
    IReadOnlyList<string> CandidateStrengths,
    IReadOnlyList<string> CandidateWarnings,
    string VerdictEn,
    string VerdictVi);

public enum InstructionVerdict { Recommended, Caution, Avoid }

public sealed record InstructionRecommendation(
    string NameEn,
    string NameVi,
    bool IsInPossession,
    InstructionVerdict Verdict,
    double FitScore,
    string ReasonEn,
    string ReasonVi,
    string ReplaceWithEn = "",
    string ReplaceWithVi = "",
    string ActionTipEn = "",
    string ActionTipVi = "",
    string? SuggestedAltKeyEn = null);

public sealed record PhaseReadiness(
    string PhaseEn,
    string PhaseVi,
    double Score,
    string SummaryEn,
    string SummaryVi);

public sealed record PlayerDiagnosticItem(
    string PlayerName,
    string SlotCode,
    string Severity,
    string MessageEn,
    string MessageVi);

public sealed record DeepTacticsAnalysisReport(
    IReadOnlyList<PhaseReadiness> Phases,
    IReadOnlyList<InstructionRecommendation> InPossessionInstructions,
    IReadOnlyList<InstructionRecommendation> OutOfPossessionInstructions,
    IReadOnlyList<PlayerDiagnosticItem> Diagnostics,
    IReadOnlyList<(TraitAuditReport Audit, PlayerEntity Player, SlotAssignment Assignment)> TeamTraitAudits,
    IReadOnlyList<(TacticalPresetKind Preset, double Score)> BestPresetsRanked);

/// <summary>Squad optimizer, candidate comparison engine, and deep 4-phase / 23-instruction FM27 analyzer.</summary>
public static class TacticsEngine
{
    public static TacticalReviewSummary EvaluateSquad(
        IReadOnlyList<PlayerEntity> squad,
        FormationTemplate formation,
        TacticalPresetKind preset = TacticalPresetKind.Balanced,
        TeamMentality mentality = TeamMentality.Positive,
        bool optimizeRolePerSlot = false,
        IReadOnlyDictionary<int, RoleDefinition>? customRoles = null,
        IReadOnlyDictionary<int, PlayerEntity>? pinnedPlayers = null)
    {
        var usedIds = new HashSet<int>();
        if (pinnedPlayers is not null)
            foreach (var p in pinnedPlayers.Values) usedIds.Add(p.Id);

        var picks = new SlotAssignment[formation.Slots.Count];
        // Pass 1: honor pinned players first
        for (int i = 0; i < formation.Slots.Count; i++)
        {
            var slot = formation.Slots[i];
            if (pinnedPlayers is not null && pinnedPlayers.TryGetValue(i, out var pinned))
            {
                RoleDefinition role = ResolveRole(slot, pinned, optimizeRolePerSlot, customRoles);
                double sc = RoleEvaluator.ScoreForSlot(pinned, slot.Position, role);
                picks[i] = new SlotAssignment(slot, role, pinned, sc, null, 0);
            }
        }

        // Pass 2: greedily assign strongest available fit for remaining slots (GK first so outfielders never steal GK slot)
        var order = Enumerable.Range(0, formation.Slots.Count)
            .OrderBy(i => formation.Slots[i].Position == PositionSlot.Goalkeeper ? 0 : 1)
            .ThenBy(i => i);

        foreach (int i in order)
        {
            if (picks[i] is not null) continue;
            var slot = formation.Slots[i];
            RoleDefinition baseRole = customRoles is not null && customRoles.TryGetValue(i, out var r) ? r : slot.DefaultRole;

            PlayerEntity? best = null;
            double bestScore = -1;
            RoleDefinition bestRole = baseRole;

            foreach (var p in squad)
            {
                if (usedIds.Contains(p.Id)) continue;
                RoleDefinition candidateRole = optimizeRolePerSlot && customRoles?.ContainsKey(i) != true
                    ? RoleEvaluator.BestRoleForSlot(p, slot.Position)
                    : baseRole;
                double s = RoleEvaluator.ScoreForSlot(p, slot.Position, candidateRole);
                if (s > bestScore)
                {
                    bestScore = s;
                    best = p;
                    bestRole = candidateRole;
                }
            }

            if (best is not null)
            {
                usedIds.Add(best.Id);
                picks[i] = new SlotAssignment(slot, bestRole, best, bestScore, null, 0);
            }
            else
            {
                picks[i] = new SlotAssignment(slot, baseRole, null, 0, null, 0);
            }
        }

        // Pass 3: find best bench backup outside Starting XI for every slot (enforce positional fit)
        var backupUsed = new HashSet<int>();
        for (int i = 0; i < picks.Length; i++)
        {
            var pick = picks[i];
            int minPos = pick.Slot.Position == PositionSlot.Goalkeeper ? 14 : 12;
            PlayerEntity? bkp = null;
            double bkpScore = 0;
            foreach (var p in squad)
            {
                if (usedIds.Contains(p.Id) || backupUsed.Contains(p.Id)) continue;
                if (p.GetPos(pick.Slot.Position) < minPos) continue;
                double s = RoleEvaluator.ScoreForSlot(p, pick.Slot.Position, pick.Role);
                if (s > bkpScore) { bkpScore = s; bkp = p; }
            }
            if (bkp is not null) backupUsed.Add(bkp.Id);
            picks[i] = pick with { Backup = bkp, BackupScore = Math.Round(bkpScore, 1) };
        }

        double overall = Math.Round(picks.Average(x => x.StarterScore), 1);
        double atk = LineAvg(picks, PitchLine.Attack);
        double mid = LineAvg(picks, PitchLine.Midfield);
        double def = LineAvg(picks, PitchLine.Defence, includeGk: true);
        var xi = picks.Where(x => x.Starter is not null).Select(x => x.Starter!).ToArray();
        double bench = xi.Length == 0 ? 0 : Math.Round(picks.Average(x => x.BackupScore > 0 ? x.BackupScore : Math.Max(40, x.StarterScore - 18)), 1);
        double styleFit = xi.Length == 0 ? 0 : Math.Round(xi.Average(p => TacticalPresets.ScorePlayerForPreset(p, preset)), 1);

        double techAvg = xi.Length == 0 ? 10 : Math.Round(xi.Average(p => (p.GetAttr(Attr.Passing) + p.GetAttr(Attr.FirstTouch) + p.GetAttr(Attr.Technique) + p.GetAttr(Attr.Dribbling)) / 4.0), 1);
        double mentalAvg = xi.Length == 0 ? 10 : Math.Round(xi.Average(p => (p.GetAttr(Attr.Decisions) + p.GetAttr(Attr.Composure) + p.GetAttr(Attr.Anticipation) + p.GetAttr(Attr.WorkRate)) / 4.0), 1);
        double physAvg = xi.Length == 0 ? 10 : Math.Round(xi.Average(p => (p.GetAttr(Attr.Stamina) + p.GetAttr(Attr.Strength) + p.GetAttr(Attr.Agility) + p.GetAttr(Attr.Balance)) / 4.0), 1);
        double paceAerAvg = xi.Length == 0 ? 10 : Math.Round(xi.Average(p => (p.GetAttr(Attr.Pace) + p.GetAttr(Attr.Acceleration) + p.GetAttr(Attr.JumpingReach) + p.GetAttr(Attr.Heading)) / 4.0), 1);

        var (viNotes, enNotes) = BuildTakeaways(picks, atk, mid, def, styleFit, bench, preset);

        return new TacticalReviewSummary(
            formation.Name, preset, mentality,
            overall, atk, mid, def, styleFit, bench,
            techAvg, mentalAvg, physAvg, paceAerAvg,
            picks, viNotes, enNotes);
    }

    static RoleDefinition ResolveRole(FormationSlot slot, PlayerEntity p, bool optimize, IReadOnlyDictionary<int, RoleDefinition>? custom)
    {
        if (custom is not null && custom.TryGetValue(slot.Index, out var r)) return r;
        return optimize ? RoleEvaluator.BestRoleForSlot(p, slot.Position) : slot.DefaultRole;
    }

    static double LineAvg(SlotAssignment[] picks, PitchLine line, bool includeGk = false)
    {
        var list = picks.Where(p => p.Slot.Line == line || (includeGk && p.Slot.Line == PitchLine.Goalkeeper)).ToArray();
        return list.Length == 0 ? 0 : Math.Round(list.Average(x => x.StarterScore), 1);
    }

    static (IReadOnlyList<string> Vi, IReadOnlyList<string> En) BuildTakeaways(
        SlotAssignment[] picks, double atk, double mid, double def, double styleFit, double bench, TacticalPresetKind preset)
    {
        var vi = new List<string>();
        var en = new List<string>();

        var lines = new[] { ("Tấn công", "Attack", atk), ("Tuyến giữa", "Midfield", mid), ("Phòng ngự", "Defence", def) };
        var strongest = lines.MaxBy(l => l.Item3);
        var weakest = lines.MinBy(l => l.Item3);

        vi.Add($"Tuyến mạnh nhất: {strongest.Item1} ({strongest.Item3:0.0}).");
        en.Add($"Strongest unit: {strongest.Item2} ({strongest.Item3:0.0}).");

        vi.Add($"Tuyến cần gia cố: {weakest.Item1} ({weakest.Item3:0.0}).");
        en.Add($"Area to reinforce: {weakest.Item2} ({weakest.Item3:0.0}).");

        vi.Add($"Độ hợp lối đá {TacticalPresets.NameOf(preset, true)}: {styleFit:0.0}/100.");
        en.Add($"Suitability for {TacticalPresets.NameOf(preset, false)}: {styleFit:0.0}/100.");

        vi.Add($"Chiều sâu dự bị đạt {bench:0.0}/100.");
        en.Add($"Bench depth rated at {bench:0.0}/100.");

        var lowestSlot = picks.MinBy(p => p.StarterScore);
        if (lowestSlot?.Starter is not null)
        {
            vi.Add($"Mắt xích thấp điểm nhất: {lowestSlot.Starter.DisplayName} ({lowestSlot.Role.ShortLabel} · {lowestSlot.StarterScore:0.0}).");
            en.Add($"Lowest-rated starter: {lowestSlot.Starter.DisplayName} ({lowestSlot.Role.ShortLabel} · {lowestSlot.StarterScore:0.0}).");
        }
        return (vi, en);
    }

    public static IReadOnlyList<CandidateRankItem> RankCandidatesForSlot(
        IEnumerable<PlayerEntity> pool,
        FormationSlot slot,
        RoleDefinition role,
        double starterScore,
        int limit = 100)
    {
        return pool
            .Select(p =>
            {
                double s = RoleEvaluator.ScoreForSlot(p, slot.Position, role);
                return new CandidateRankItem(p, s, Math.Round(s - starterScore, 1), RoleEvaluator.GradeOf(s), p.GetPos(slot.Position));
            })
            .OrderByDescending(c => c.Score)
            .ThenByDescending(c => c.Player.Ca)
            .Take(limit)
            .ToArray();
    }

    public static CandidateComparisonReport BuildCandidateComparison(
        FormationSlot slot,
        RoleDefinition role,
        TacticalPresetKind preset,
        PlayerEntity? starter,
        PlayerEntity candidate,
        bool vi)
    {
        double starterScore = starter is null ? 0 : RoleEvaluator.ScoreForSlot(starter, slot.Position, role);
        double candidateScore = RoleEvaluator.ScoreForSlot(candidate, slot.Position, role);
        double delta = Math.Round(candidateScore - starterScore, 1);

        var rows = new List<AttributeComparisonRow>();
        foreach (Attr a in role.Primary.Concat(role.Secondary))
        {
            var (enLabel, viLabel) = EnumCatalog.AttrName(a);
            rows.Add(new AttributeComparisonRow(
                a, enLabel, viLabel,
                starter?.GetAttr(a) ?? 0,
                candidate.GetAttr(a),
                role.Primary.Contains(a)));
        }

        // Synced 6-axis radar uses the top 6 primary/secondary attributes of the role
        var radarAttrs = role.Primary.Concat(role.Secondary).Distinct().Take(6).ToArray();
        var radarLabels = radarAttrs.Select(a => vi ? EnumCatalog.AttrName(a).Vi : EnumCatalog.AttrName(a).En).ToArray();
        var starterRadar = radarAttrs.Select(a => (double)(starter?.GetAttr(a) ?? 0)).ToArray();
        var candRadar = radarAttrs.Select(a => (double)candidate.GetAttr(a)).ToArray();

        var starterTraits = starter is null
            ? new TraitAuditReport([], 0, 0, 0)
            : TraitFitEngine.EvaluateForSlot(starter, slot.Position, role, preset);
        var candidateTraits = TraitFitEngine.EvaluateForSlot(candidate, slot.Position, role, preset);
        var topRoles = RoleEvaluator.TopRoles(candidate, 3);

        var strengths = role.Primary.Concat(role.Secondary)
            .Distinct()
            .Where(a => candidate.GetAttr(a) >= 15)
            .OrderByDescending(candidate.GetAttr)
            .Take(6)
            .Select(a => $"{(vi ? EnumCatalog.AttrName(a).Vi : EnumCatalog.AttrName(a).En)} ({candidate.GetAttr(a)})")
            .ToArray();

        var warnings = role.Primary
            .Where(a => candidate.GetAttr(a) <= 10)
            .Select(a => $"{(vi ? EnumCatalog.AttrName(a).Vi : EnumCatalog.AttrName(a).En)} ({candidate.GetAttr(a)})")
            .ToList();
        if (candidateTraits.ConflictCount > 0)
            warnings.Add(vi ? $"{candidateTraits.ConflictCount} Trait xung đột vai trò {role.ShortLabel}" : $"{candidateTraits.ConflictCount} trait(s) conflict with {role.ShortLabel}");

        string verdictEn = delta >= 3.0
            ? $"Clear upgrade (+{delta:0.0} pts) for {role.ShortLabel}. Prioritize replacing starter."
            : delta >= 0.5
                ? $"Slight improvement (+{delta:0.0} pts) in {role.ShortLabel}."
                : $"Lateral or downgrade ({delta:0.0} pts) relative to current starter.";
        string verdictVi = delta >= 3.0
            ? $"{candidate.DisplayName} vượt trội hơn (+{delta:0.0} điểm). Nên ưu tiên thay thế cho vai trò {role.ShortLabel}."
            : delta >= 0.5
                ? $"{candidate.DisplayName} nhỉnh hơn nhẹ (+{delta:0.0} điểm) ở vai trò {role.ShortLabel}."
                : $"Chưa vượt qua cầu thủ đá chính ({delta:0.0} điểm) ở vai trò {role.ShortLabel}.";

        return new CandidateComparisonReport(
            slot, role, preset, starter, starterScore, candidate, candidateScore, delta,
            rows, radarLabels, starterRadar, candRadar, starterTraits, candidateTraits,
            topRoles, strengths, warnings, verdictEn, verdictVi);
    }

    /// <summary>Produces the full FM27 Deep Tactical Dossier (4 phases, 14 In-Possession, 9 Out-of-Possession, player diagnostics, team traits).</summary>
    public static DeepTacticsAnalysisReport AnalyzeDeep(TacticalReviewSummary summary)
    {
        var xi = summary.Picks.Where(p => p.Starter is not null).ToArray();
        double Avg(Func<PlayerEntity, double> sel) => xi.Length == 0 ? 10 : xi.Average(x => sel(x.Starter!));

        double buildup = Math.Round(Math.Clamp(Avg(p => (p.GetAttr(Attr.Passing) + p.GetAttr(Attr.Composure) + p.GetAttr(Attr.FirstTouch) + p.GetAttr(Attr.Decisions)) / 4.0) * 5.0, 0, 100), 1);
        double progression = Math.Round(Math.Clamp(Avg(p => (p.GetAttr(Attr.Vision) + p.GetAttr(Attr.Dribbling) + p.GetAttr(Attr.OffTheBall) + p.GetAttr(Attr.Technique)) / 4.0) * 5.0, 0, 100), 1);
        double finalThird = Math.Round(Math.Clamp((summary.AttackScore * 0.65 + Avg(p => (p.GetAttr(Attr.Finishing) + p.GetAttr(Attr.Composure) + p.GetAttr(Attr.Acceleration)) / 3.0) * 5.0 * 0.35), 0, 100), 1);
        double outOfPoss = Math.Round(Math.Clamp((summary.DefenceScore * 0.55 + Avg(p => (p.GetAttr(Attr.WorkRate) + p.GetAttr(Attr.Stamina) + p.GetAttr(Attr.Positioning) + p.GetAttr(Attr.Tackling)) / 4.0) * 5.0 * 0.45), 0, 100), 1);

        var phases = new[]
        {
            new PhaseReadiness("Build-up Play", "Triển khai bóng", buildup,
                buildup >= 72 ? "Compose under press from back line." : "Vulnerable to aggressive high presses.",
                buildup >= 72 ? "Thoát pressing & triển khai tuyến dưới ổn định." : "Dễ lúng túng trước pressing rát từ tuyến đầu đối phương."),
            new PhaseReadiness("Progression & Midfield", "Chuyển tiếp trung tuyến", progression,
                progression >= 72 ? "Fluid passing lanes and ball carrying." : "Needs cleaner line-breaking passes.",
                progression >= 72 ? "Luân chuyển và kéo bóng xuyên tuyến mượt." : "Thiếu mũi chuyền xuyên tuyến hoặc khả năng cầm bóng."),
            new PhaseReadiness("Final Third Penetration", "1/3 cuối sân & dứt điểm", finalThird,
                finalThird >= 72 ? "Sharp off-ball movement and clinical finishing." : "Chance creation relies heavily on moments of flair.",
                finalThird >= 72 ? "Xâm nhập vòng cấm sắc bén, đầu ra bàn thắng cao." : "Tạo cơ hội và dứt điểm 1/3 cuối sân còn thiếu ổn định."),
            new PhaseReadiness("Out of Possession", "Phòng ngự & Không bóng", outOfPoss,
                outOfPoss >= 72 ? "Compact shape with strong recovery speed." : "Transitions and rest-defence gaps need management.",
                outOfPoss >= 72 ? "Cự ly khối thủ chặt và tốc độ bọc lót tốt." : "Dễ hổng khoảng trống khi mất bóng chuyển trạng thái."),
        };

        var inPoss = BuildInPossessionInstructions(summary, buildup, progression, finalThird);
        var outPoss = BuildOutOfPossessionInstructions(summary, outOfPoss);

        var diags = new List<PlayerDiagnosticItem>();
        foreach (var pick in xi)
        {
            var p = pick.Starter!;
            if (p.GetAttr(Attr.Stamina) < 12 && summary.Preset is TacticalPresetKind.Gegenpress or TacticalPresetKind.VerticalTikiTaka)
                diags.Add(new(p.DisplayName, pick.Role.ShortLabel, "Warn",
                    $"Stamina {p.GetAttr(Attr.Stamina)} may fade after 65' in high-press.",
                    $"Thể lực {p.GetAttr(Attr.Stamina)} có nguy cơ hụt hơi sau phút 65 khi đá pressing rát."));
            if (p.GetAttr(Attr.Composure) < 12 && pick.Role.Code is "BPD" or "DLP" or "SK" or "REG")
                diags.Add(new(p.DisplayName, pick.Role.ShortLabel, "Warn",
                    $"Low Composure ({p.GetAttr(Attr.Composure)}) under press in pivotal role.",
                    $"Bình tĩnh thấp ({p.GetAttr(Attr.Composure)}) trong vai trò giữ bóng trọng yếu."));
            if (pick.Familiarity < 15)
                diags.Add(new(p.DisplayName, pick.Role.ShortLabel, "Danger",
                    $"Out-of-position familiarity ({pick.Familiarity}/20) penalizes {pick.Role.ShortLabel}.",
                    $"Độ quen vị trí chỉ {pick.Familiarity}/20, làm giảm hiệu quả {pick.Role.ShortLabel}."));
        }

        var traitAudits = xi
            .Select(pick => (TraitFitEngine.EvaluateForSlot(pick.Starter!, pick.Slot.Position, pick.Role, summary.Preset), pick.Starter!, pick))
            .ToArray();

        foreach (var (audit, player, assign) in traitAudits)
        {
            if (audit.ConflictCount > 0)
            {
                var firstConflict = audit.Evaluations.First(e => e.Fit == TraitFitLevel.Conflict);
                diags.Add(new(player.DisplayName, assign.Role.ShortLabel, "Warn",
                    $"Trait '{firstConflict.NameEn}': {firstConflict.ReasonEn}",
                    $"Trait '{firstConflict.NameVi}': {firstConflict.ReasonVi}"));
            }
        }

        var xiPlayers = xi.Select(x => x.Starter!).ToArray();
        var bestPresets = TacticalPresets.OfficialTen
            .Select(pr => (pr.Kind, Math.Round(xiPlayers.Length == 0 ? 50.0 : xiPlayers.Average(pl => TacticalPresets.ScorePlayerForPreset(pl, pr.Kind)), 1)))
            .OrderByDescending(x => x.Item2)
            .ToArray();

        return new DeepTacticsAnalysisReport(phases, inPoss, outPoss, diags, traitAudits, bestPresets);
    }

    static IReadOnlyList<InstructionRecommendation> BuildInPossessionInstructions(TacticalReviewSummary s, double buildup, double progression, double finalThird)
    {
        double avgPace = s.XiPaceAerialAvg;
        double avgTech = s.XiTechnicalAvg;
        InstructionVerdict V(double score) => score >= 73 ? InstructionVerdict.Recommended : score >= 63 ? InstructionVerdict.Caution : InstructionVerdict.Avoid;

        InstructionRecommendation Item(
            string en, string vi, double score,
            string okEn, string okVi,
            string warnEn, string warnVi,
            string repEn, string repVi,
            string tipEn, string tipVi,
            string? altKeyEn = null)
        {
            var v = V(score);
            return new(
                en, vi, true, v, Math.Round(score, 1),
                v == InstructionVerdict.Recommended ? okEn : warnEn,
                v == InstructionVerdict.Recommended ? okVi : warnVi,
                repEn, repVi, tipEn, tipVi, altKeyEn);
        }

        double passBias = s.Preset is TacticalPresetKind.TikiTaka or TacticalPresetKind.ControlPossession ? 8 : 0;
        double directBias = s.Preset is TacticalPresetKind.RouteOne or TacticalPresetKind.DirectCounterAttack ? 10 : 0;

        return
        [
            Item("Shorter Passing", "Chuyền ngắn", buildup + passBias,
                "XI First Touch/Passing supports crisp short triangles.", "Bước một và chuyền của XI đủ mượt để đá ngắn.",
                "Risky turnovers without higher composure.", "Thiếu bình tĩnh dễ mất bóng khi bị áp sát.",
                "Switch Passing Directness to Standard or More Direct Passing", "Đổi sang Chuyền tiêu chuẩn (Standard) hoặc Chuyền trực diện",
                "Move the Passing slider 1 notch right and enable Distribute to Flanks if CBs get pressed.", "Kéo thanh chuyền lên 1 nấc sang phải hoặc bật Phát bóng ra biên để tránh mất bóng sân nhà.",
                "Direct Passing"),

            Item("Direct Passing", "Chuyền trực diện", avgPace * 4.9 + directBias,
                "Quick forwards exploit channels behind.", "Tiền đạo tốc độ khai thác tốt khoảng trống sau lưng.",
                "Low off-ball timing reduces direct accuracy.", "Chạy chỗ chưa đủ bén để phất dài hiệu quả.",
                "Shorter Passing or Pass Into Space with Work Ball Into Box", "Tắt Chuyền trực diện → dùng Chuyền ngắn hoặc Chọc khe vào khoảng trống",
                "Bring Passing Directness back to Standard/Shorter and set Tempo higher only in transition.", "Giảm thanh Cự ly chuyền về mức Tiêu chuẩn/Ngắn hơn để giữ quyền kiểm soát bóng thay vì phất bổng mất bóng.",
                "Shorter Passing"),

            Item("Slightly Higher Tempo", "Nhịp độ cao", progression * 0.92 + avgPace * 0.6,
                "Strong technical & athletic tempo match.", "Kỹ thuật và tốc độ đủ đáp ứng nhịp cao.",
                "High fatigue & sloppy passes possible.", "Có thể hụt hơi và chuyền hỏng ở cuối trận.",
                "Standard Tempo + Work Ball Into Box", "Giảm về Nhịp độ tiêu chuẩn + kết hợp Phối hợp vào vòng cấm",
                "Drop Tempo 1 notch after minute 60 to preserve Stamina and pass completion.", "Kéo thanh Tempo về giữa (hoặc giảm từ phút 60) giúp giữ sức và giảm chuyền hỏng.",
                "Work Ball Into Box"),

            Item("Play Out of Defence", "Triển khai từ tuyến dưới", buildup + 2,
                "Centre-backs/GK comfortable under pressure.", "Hàng thủ & GK đủ bình tĩnh thoát pressing.",
                "Backline composure may struggle against high press.", "Hàng thủ dễ bị bóp nghẹt nếu đối thủ pressing cao.",
                "Turn OFF Play Out of Defence → Distribute Quickly to Flanks", "Tắt Triển khai từ tuyến dưới → chuyển sang Phát bóng nhanh ra biên",
                "Drop one DM deeper (DLP/HB) or clear long to wingers when facing 4-2-3-1 Gegenpress.", "Kéo 1 DM lùi về nhận bóng hoặc cho GK phát thẳng ra biên khi đối thủ áp sát gắt.",
                "Distribute Quickly to Flanks"),

            Item("Pass Into Space", "Chọc khe vào khoảng trống", avgPace * 4.8 + progression * 0.15,
                "Pace upfront rewards through balls.", "Hàng công giàu tốc độ rất hợp chọc khe.",
                "Lack of pace reduces value.", "Thiếu mũi nhọn bứt tốc.",
                "Turn OFF Pass Into Space → Work Ball Into Box", "Tắt Chọc khe vào khoảng trống → bật Phối hợp vào vòng cấm",
                "Use player-to-feet combinations instead of blind through balls against low blocks.", "Ưu tiên ban bật vào chân thay vì chọc khe ra sau lưng khi tiền đạo không quá nhanh.",
                "Work Ball Into Box"),

            Item("Work Ball Into Box", "Phối hợp vào vòng cấm", avgTech * 5.0 + 3,
                "Patient box combinations suit technical squad.", "Đội hình giàu kỹ thuật phối hợp vòng cấm tốt.",
                "May slow attacks unnecessarily.", "Dễ làm chậm nhịp phản công.",
                "Turn OFF Work Ball Into Box → Pass Into Space", "Tắt Phối hợp vào vòng cấm → bật Chọc khe vào khoảng trống",
                "Let forwards shoot earlier or attack space quickly instead of over-passing outside the box.", "Cho phép dứt điểm sớm hơn hoặc chọc khe nhanh khi gặp hàng thủ lùi sâu.",
                "Pass Into Space"),

            Item("Be More Expressive", "Chơi sáng tạo tự do", progression + 1,
                "High Vision & Flair unlock tight defences.", "Tầm nhìn và ngẫu hứng tốt cho sáng tạo tự do.",
                "Preserve structure until better creators arrive.", "Nên giữ kỷ luật chiến thuật trước.",
                "Switch Creative Freedom to Balanced or More Disciplined", "Chuyển về Sáng tạo cân bằng (Balanced) hoặc Kỷ luật hơn",
                "Remove Expressive until your AMC/MC reach Vision & Flair 14+.", "Giữ cự ly đội hình chặt chẽ cho đến khi có nhạc trưởng Tầm nhìn/Ngẫu hứng cao hơn.",
                "Shorter Passing"),

            Item("Fairly Wide Attacking Width", "Kéo giãn bề ngang rộng", progression * 0.96,
                "Wide threats stretch opponent backline.", "Biên mạnh giúp kéo giãn khối thủ đối phương.",
                "Central-heavy XI prefers narrower shape.", "Đội hình mạnh trung lộ hơn là đá quá rộng.",
                "Set Attacking Width to Standard or Fairly Narrow", "Thu hẹp Bề ngang tấn công về Tiêu chuẩn (Standard) hoặc Hẹp vừa",
                "Pull width 1–2 notches narrower so CM/AMC stay close enough for 1-2s and counter-pressing.", "Kéo thanh bề ngang vào 1–2 nấc để tuyến giữa liên kết 1-2 gần nhau và thu hồi bóng nhanh hơn.",
                "Work Ball Into Box"),

            Item("Overlap Left & Right", "Chồng biên hai cánh", avgPace * 4.6 + s.XiPhysicalAvg * 0.6,
                "Wing-backs have the engine to overlap relentlessly.", "Hậu vệ cánh đủ thể lực dâng chồng biên liên tục.",
                "Watch counter space left behind.", "Cần chú ý bọc lót khoảng trống sau lưng cánh.",
                "Turn OFF forced Overlap → Standard or Underlap", "Tắt Chồng biên bắt buộc → để Mặc định hoặc Đâm nách (Underlap)",
                "Let WB/FB overlap naturally only when open instead of forcing wingers to wait every attack.", "Để hậu vệ cánh tự dâng khi thoáng thay vì bắt tiền đạo cánh luôn giữ bóng chờ chồng biên.",
                "Shorter Passing"),

            Item("Low Crosses", "Tạt sệt tầm thấp", finalThird + 1,
                "Agile attackers attack near-post cutbacks.", "Tiền đạo khéo léo hợp các pha căng ngang sệt.",
                "Match cross type to striker height.", "Cân đối theo chiều cao tiền đạo.",
                "Mixed Crosses or Floated Crosses", "Chuyển sang Tạt hỗn hợp (Mixed) hoặc Tạt bóng bổng",
                "Switch to Floated Crosses if your striker has Jumping Reach & Heading >= 15.", "Đổi sang tạt bổng nếu tiền đạo cắm cao to đánh đầu tốt.",
                "Floated Crosses"),

            Item("Floated Crosses", "Tạt bóng bổng", avgPace * 4.5,
                "Aerial presence attacks back-post deliveries.", "Có ưu thế không chiến ở cột xa.",
                "Low team Heading/Jumping lowers payoff.", "Điểm bật nhảy & đánh đầu của đội chưa vượt trội.",
                "Low Crosses or Work Ball Into Box", "Tắt Tạt bóng bổng → chuyển sang Tạt sệt tầm thấp",
                "Set Crosses to Low Crosses (or Mixed) so agile strikers attack ground cutbacks into the 6-yard box.", "Chuyển kiểu tạt sang Tạt sệt tầm thấp để tận dụng tốc độ băng cắt thay vì treo bổng dễ mất bóng.",
                "Low Crosses"),

            Item("Hit Early Crosses", "Tạt sớm từ xa", avgPace * 4.6 + directBias * 0.5,
                "Runners attack early balls behind defence.", "Tiền đạo chạy chỗ tốt để đón bóng tạt sớm.",
                "Hold ball longer unless counter-attacking.", "Chỉ nên bật khi chuyển sang phản công.",
                "Turn OFF Hit Early Crosses → Work Ball Into Box + Low Crosses", "Tắt Tạt sớm từ xa → để wingers cầm bóng xuống đáy biên + Tạt sệt tầm thấp",
                "Untick Hit Early Crosses so wingers drive to the byline before cutting back high-xG passes.", "Bỏ tích Tạt sớm để cầu thủ biên đi xuống gần đường biên ngang rồi căng ngang hiệu quả hơn.",
                "Low Crosses"),

            Item("Run At Defence", "Cầm bóng đột phá hàng thủ", progression + 2,
                "1v1 dribblers can beat markers directly.", "Nhiều cá nhân rê bóng 1v1 tốt.",
                "Pass combinations may be safer.", "Nên ưu tiên chuyền phối hợp nhóm.",
                "Turn OFF Run At Defence → Shorter Passing / Play One-Twos", "Tắt Cầm bóng đột phá → ưu tiên Chuyền ngắn & Phối hợp nhóm",
                "Reduce individual dribbling risk against disciplined low-block defences.", "Hạn chế rê dắt đơn lẻ trước hàng thủ đông người để tránh mất bóng phản công.",
                "Shorter Passing"),

            Item("Distribute Quickly to Flanks", "Phát bóng nhanh ra biên", buildup * 0.95 + 2,
                "GK/Defence launch clean wide outlets.", "Phát động phản công biên nhanh hiệu quả.",
                "Needs sharper GK distribution.", "Cần cải thiện phát bóng của thủ môn.",
                "Distribute to Centre-Backs / Play Out of Defence", "Cho GK chuyền ngắn cho Trung vệ / Triển khai từ tuyến dưới",
                "Roll out to CB/DM instead of long flank kicks that risk 50/50 aerial duels.", "Ưu tiên ném/chuyền sệt cho cặp trung vệ khi thủ môn phát bóng biên chưa chuẩn.",
                "Play Out of Defence"),
        ];
    }

    static IReadOnlyList<InstructionRecommendation> BuildOutOfPossessionInstructions(TacticalReviewSummary s, double outOfPoss)
    {
        double engine = (s.XiPhysicalAvg + s.XiMentalAvg) * 2.5;
        InstructionVerdict V(double score) => score >= 73 ? InstructionVerdict.Recommended : score >= 63 ? InstructionVerdict.Caution : InstructionVerdict.Avoid;
        InstructionRecommendation Item(
            string en, string vi, double score,
            string okEn, string okVi,
            string warnEn, string warnVi,
            string repEn, string repVi,
            string tipEn, string tipVi,
            string? altKeyEn = null)
        {
            var v = V(score);
            return new(
                en, vi, false, v, Math.Round(score, 1),
                v == InstructionVerdict.Recommended ? okEn : warnEn,
                v == InstructionVerdict.Recommended ? okVi : warnVi,
                repEn, repVi, tipEn, tipVi, altKeyEn);
        }

        double pressBoost = s.Preset is TacticalPresetKind.Gegenpress or TacticalPresetKind.TikiTaka ? 7 : 0;

        return
        [
            Item("High Defensive Line", "Dâng cao hàng phòng ngự", s.DefenceScore * 0.6 + s.XiPaceAerialAvg * 2.2,
                "Quick CBs compress space between lines.", "Trung vệ đủ tốc độ bọc lót để dâng line cao.",
                "Risk of balls over the top against pacey strikers.", "Dễ bị chọc khe sau lưng nếu trung vệ chậm.",
                "Standard Defensive Line + Trap Inside / Force Outside", "Hạ xuống Hàng thủ tiêu chuẩn (Standard) + Ép biên đối phương",
                "Drop Defensive Line 1 notch when facing fast AF strikers (Pace 16+).", "Hạ line thủ 1 nấc khi gặp tiền đạo tốc độ cao để tránh bị khoét sau lưng.",
                "Trap Inside / Force Outside"),

            Item("High Pressing Trigger", "Pressing tuyến đầu cao", engine + pressBoost,
                "High Work Rate & Stamina sustain high press.", "Thể lực & chăm chỉ đáp ứng cường độ pressing cao.",
                "Press drains stamina rapidly after 65'.", "Dễ đuối thể lực từ phút 65 trở đi.",
                "Mid Block + Regroup on Transition", "Lùi sang khối Mid Block + Lùi về tái tổ chức đội hình",
                "Lower Trigger Press 1 notch or use Standard intensity to avoid second-half collapse.", "Giảm mức pressing về Cân bằng ở hiệp 2 hoặc khi lịch thi đấu dày.",
                "Regroup on Transition"),

            Item("Counter-Press", "Phản pressing ngay khi mất bóng", outOfPoss + pressBoost * 0.8,
                "Win second balls rapidly in opponent half.", "Đoạt lại bóng ngay trên phần sân đối phương.",
                "Can expose central midfield if bypassed.", "Nếu bị thoát press sẽ hổng trung lộ.",
                "Regroup (Hold Shape on Transition)", "Đổi sang Lùi về tái tổ chức đội hình (Regroup)",
                "Switch to Regroup against elite technical midfields or when defending a 1-goal lead.", "Bật Regroup khi giữ tỷ số hoặc gặp đối thủ thoát pressing cực tốt.",
                "Regroup on Transition"),

            Item("Prevent Short GK Distribution", "Chặn thủ môn phát bóng ngắn", engine + 2,
                "Forwards disrupt opponent buildup.", "Hàng công áp sát tốt, buộc đối thủ phá dài.",
                "Save energy unless high-pressing.", "Hạn chế dùng nếu ưu tiên lùi đội hình.",
                "Turn OFF Prevent Short GK → Trap Inside / Force Outside", "Tắt Chặn GK phát ngắn → chuyển sang Ép biên đối phương",
                "Let opponent CBs have the first pass into midfield traps instead of chasing the goalkeeper.", "Nhường trung vệ đối phương cầm bóng rồi giăng bẫy pressing ở giữa sân sẽ tiết kiệm sức hơn.",
                "Trap Inside / Force Outside"),

            Item("Step Up More (Offside Trap)", "Bẫy việt vị chủ động", s.DefenceScore + 1,
                "Disciplined backline positioning holds trap cleanly.", "Hàng thủ chọn vị trí đồng bộ để giăng bẫy việt vị.",
                "Requires higher Concentration across back four.", "Cần chỉ số Tập trung đồng đều hơn ở hàng thủ.",
                "Default Backline Step Up (Neutral) / Drop Off", "Để Mặc định (Neutral) thay vì bật Step Up More",
                "Keep default defensive positioning if any defender has Concentration or Anticipation < 13.", "Không bật Step Up quá gắt nếu hàng thủ có cầu thủ Tập trung / Phán đoán dưới 13.",
                "Regroup on Transition"),

            Item("Get Stuck In", "Tranh chấp quyết liệt", s.XiPhysicalAvg * 4.9,
                "Physical squad wins 50/50 duels cleanly.", "Thể chất tốt giúp thắng các pha tay đôi.",
                "Monitor yellow-card accumulation.", "Lưu ý rủi ro ăn nhiều thẻ phạt.",
                "Turn OFF Get Stuck In → Standard Tackling or Stay On Feet", "Tắt Tranh chấp quyết liệt → để Tắc bóng mặc định (hoặc Giữ trụ Stay On Feet)",
                "Untick Get Stuck In and rely on pressing shape (Trap Outside + Counter-Press) to win balls without fouls.", "Bỏ tích Get Stuck In, thay bằng Ép biên + Phản pressing để đoạt bóng bằng thế trận thay vì phạm lỗi ăn thẻ.",
                "Trap Inside / Force Outside"),

            Item("Trap Inside / Force Outside", "Ép biên đối phương", outOfPoss + 2,
                "Funnel attacks away from dangerous zone 14.", "Đẩy bóng ra biên an toàn, bịt trung lộ.",
                "Watch back-post crosses if wing-backs tire.", "Cẩn trọng các quả tạt vào cột xa.",
                "Default Pressing Trap + Step Up More", "Để bẫy pressing mặc định + Bẫy việt vị chủ động",
                "Remove Force Outside if your full-backs struggle to stop crosses against top wingers.", "Tắt Ép biên nếu cánh thủ yếu và đối phương chơi tạt bóng nguy hiểm.",
                "Step Up More (Offside Trap)"),

            Item("Regroup on Transition", "Lùi về tái tổ chức đội hình", s.DefenceScore * 0.9 + 4,
                "Locks down low/mid block when outnumbered.", "Giữ cự ly khối thủ an toàn khi mất bóng.",
                "Better suited to Counter / Catenaccio styles.", "Hợp nhất với lối đá phản công hoặc phòng ngự.",
                "Counter-Press", "Đổi sang Phản pressing ngay khi mất bóng (Counter-Press)",
                "If your preset is Gegenpress/High Press, keep Counter-Press on instead of Regroup.", "Nếu đang đá Gegenpress, hãy dùng Phản pressing thay cho lùi về thụ động.",
                "Counter-Press"),

            Item("Drop Off More", "Giữ khoảng cách bọc lót sâu", s.Preset is TacticalPresetKind.Catenaccio or TacticalPresetKind.ParkTheBus ? 82 : 64,
                "Protects space behind slower centre-backs.", "Che chắn an toàn khoảng trống sau lưng hàng thủ.",
                "Invites opponent shots from range.", "Dễ nhường thế trận kiểm soát cho đối thủ.",
                "Turn OFF Drop Off More → Step Up More + High Defensive Line", "Tắt Bọc lót sâu → chuyển sang Bẫy việt vị chủ động / Dâng cao hàng phòng ngự",
                "Leave Drop Off unticked in pressing tactics so CBs push up and choke the space between lines.", "Trong lối đá Gegenpress/4-2-3-1 dâng cao, tắt Drop Off More giúp bóp nghẹt khoảng trống trước vòng cấm.",
                "Step Up More (Offside Trap)"),
        ];
    }
}
