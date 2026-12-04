using System.Text;
using ShinryoOrigin.Analytics.DataHub;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Tactics;

/// <summary>Exports a full bilingual Markdown Matchday Tactical Dossier from Tactics Rating + Deep FM27 + Data Hub reports.</summary>
public static class TacticsDossierExporter
{
    public static string ExportMarkdown(
        ClubEntity club,
        TacticalReviewSummary summary,
        DeepTacticsAnalysisReport deep,
        DataHubLeagueReport? dataHub,
        bool vi)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {(vi ? "Báo cáo Chiến thuật" : "Matchday Tactical Dossier")}: {club.Name}");
        sb.AppendLine();
        sb.AppendLine($"- **{(vi ? "Sơ đồ" : "Formation")}:** {summary.FormationName}");
        sb.AppendLine($"- **{(vi ? "Lối đá FM27" : "Preset")}:** {TacticalPresets.NameOf(summary.Preset, vi)}");
        sb.AppendLine($"- **{(vi ? "Tâm lý" : "Mentality")}:** {TacticalPresets.MentalityName(summary.Mentality, vi)}");
        sb.AppendLine($"- **{(vi ? "Điểm tổng thể" : "Overall Rating")}:** **{summary.OverallScore:0.0} ({summary.Grade})** — {(vi ? "Công" : "Atk")} {summary.AttackScore:0.0} | {(vi ? "Giữa" : "Mid")} {summary.MidfieldScore:0.0} | {(vi ? "Thủ" : "Def")} {summary.DefenceScore:0.0} | {(vi ? "Hợp lối" : "Style")} {summary.StyleFitScore:0.0}");
        sb.AppendLine();

        sb.AppendLine($"## {(vi ? "Đội hình chính & Vai trò" : "Starting XI & Roles")}");
        sb.AppendLine($"| {(vi ? "Vị trí" : "Slot")} | {(vi ? "Cầu thủ" : "Player")} | {(vi ? "Vai trò" : "Role")} | {(vi ? "Điểm" : "Score")} | {(vi ? "Dự bị" : "Backup")} |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var pick in summary.Picks)
        {
            sb.AppendLine($"| {pick.Slot.Label} | {pick.Starter?.DisplayName ?? "-"} | {pick.Role.ShortLabel} | {pick.StarterScore:0.0} ({pick.Grade}) | {pick.Backup?.DisplayName ?? "-"} ({pick.BackupScore:0.0}) |");
        }
        sb.AppendLine();

        sb.AppendLine($"## {(vi ? "4 Giai đoạn vận hành FM27" : "FM27 4-Phase Readiness")}");
        foreach (var ph in deep.Phases)
            sb.AppendLine($"- **{(vi ? ph.PhaseVi : ph.PhaseEn)}:** {ph.Score:0.0}/100 — {(vi ? ph.SummaryVi : ph.SummaryEn)}");
        sb.AppendLine();

        sb.AppendLine($"## {(vi ? "Chỉ đạo khuyến nghị (Khi có bóng)" : "In-Possession Recommendations")}");
        foreach (var i in deep.InPossessionInstructions.Where(x => x.Verdict == InstructionVerdict.Recommended))
            sb.AppendLine($"- ✓ **{(vi ? i.NameVi : i.NameEn)}** ({i.FitScore:0}): {(vi ? i.ReasonVi : i.ReasonEn)}");
        sb.AppendLine();

        sb.AppendLine($"## {(vi ? "Chỉ đạo khuyến nghị (Khi không có bóng)" : "Out-of-Possession Recommendations")}");
        foreach (var i in deep.OutOfPossessionInstructions.Where(x => x.Verdict == InstructionVerdict.Recommended))
            sb.AppendLine($"- ✓ **{(vi ? i.NameVi : i.NameEn)}** ({i.FitScore:0}): {(vi ? i.ReasonVi : i.ReasonEn)}");
        sb.AppendLine();

        if (deep.Diagnostics.Count > 0)
        {
            sb.AppendLine($"## {(vi ? "Chẩn đoán rủi ro & Traits" : "Player Diagnostics & Trait Warnings")}");
            foreach (var d in deep.Diagnostics)
                sb.AppendLine($"- [{d.PlayerName} · {d.SlotCode}] {(vi ? d.MessageVi : d.MessageEn)}");
            sb.AppendLine();
        }

        if (dataHub is not null)
        {
            sb.AppendLine($"## Data Hub · {dataHub.LeagueName} ({dataHub.ClubCount} {(vi ? "CLB" : "clubs")})");
            sb.AppendLine($"- {(vi ? dataHub.OverviewRadar.VerdictVi : dataHub.OverviewRadar.VerdictEn)}");
            sb.AppendLine($"- {(vi ? dataHub.AttackRadar.VerdictVi : dataHub.AttackRadar.VerdictEn)}");
            sb.AppendLine($"- {(vi ? dataHub.DefenceRadar.VerdictVi : dataHub.DefenceRadar.VerdictEn)}");
        }
        return sb.ToString();
    }
}
