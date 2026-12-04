using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Traits;

public enum TraitFitLevel { Synergistic, Neutral, Conflict }

public sealed record TraitEvaluation(
    TraitFlag Trait,
    string NameEn,
    string NameVi,
    TraitFitLevel Fit,
    string ReasonEn,
    string ReasonVi);

public sealed record TraitAuditReport(
    IReadOnlyList<TraitEvaluation> Evaluations,
    int SynergisticCount,
    int NeutralCount,
    int ConflictCount)
{
    public string SummaryText(bool vi) => Evaluations.Count == 0
        ? (vi ? "Chưa sở hữu Trait đặc biệt nào" : "No special traits owned")
        : (vi
            ? $"{SynergisticCount} hợp vai trò · {NeutralCount} trung tính · {ConflictCount} xung đột"
            : $"{SynergisticCount} fit · {NeutralCount} neutral · {ConflictCount} conflict");
}

/// <summary>Analyzes every owned Player Trait against a tactical slot, role duty, and team preset.</summary>
public static class TraitFitEngine
{
    public static TraitAuditReport EvaluateForSlot(
        PlayerEntity player,
        PositionSlot slot,
        RoleDefinition role,
        TacticalPresetKind preset = TacticalPresetKind.Balanced)
    {
        var owned = player.OwnedTraits();
        if (owned.Count == 0)
            return new TraitAuditReport([], 0, 0, 0);

        var evals = new List<TraitEvaluation>(owned.Count);
        int syn = 0, neu = 0, con = 0;

        foreach (var trait in owned)
        {
            var (en, vi) = EnumCatalog.TraitName(trait);
            var (fit, reasonEn, reasonVi) = Classify(trait, slot, role, preset);
            if (fit == TraitFitLevel.Synergistic) syn++;
            else if (fit == TraitFitLevel.Conflict) con++;
            else neu++;
            evals.Add(new TraitEvaluation(trait, en, vi, fit, reasonEn, reasonVi));
        }

        // Order most actionable first: Conflict -> Synergistic -> Neutral
        evals.Sort((a, b) => OrderPriority(a.Fit).CompareTo(OrderPriority(b.Fit)));
        return new TraitAuditReport(evals, syn, neu, con);
    }

    static int OrderPriority(TraitFitLevel f) => f switch
    {
        TraitFitLevel.Synergistic => 0,
        TraitFitLevel.Conflict => 1,
        _ => 2,
    };

    static (TraitFitLevel Fit, string En, string Vi) Classify(
        TraitFlag trait, PositionSlot slot, RoleDefinition role, TacticalPresetKind preset)
    {
        bool isGk = slot == PositionSlot.Goalkeeper;
        bool isCb = slot == PositionSlot.DefenderCentral;
        bool isFullOrWingBack = slot is PositionSlot.DefenderLeft or PositionSlot.DefenderRight or PositionSlot.WingBackLeft or PositionSlot.WingBackRight;
        bool isAttackingRole = role.Duty == RoleDuty.Attack;
        bool isDefendRole = role.Duty == RoleDuty.Defend;
        bool isPlaymaker = role.Code is "DLP" or "AP" or "WP" or "REG" or "RPM" or "EG" or "T" or "FRP";
        bool isPressingPreset = preset is TacticalPresetKind.Gegenpress or TacticalPresetKind.FluidCounterAttack;
        bool isPossessionPreset = preset is TacticalPresetKind.TikiTaka or TacticalPresetKind.ControlPossession or TacticalPresetKind.VerticalTikiTaka;

        switch (trait)
        {
            case TraitFlag.DivesIntoTackles:
                if (role.Code is "BWM" or "CD" && role.Duty == RoleDuty.Stopper)
                    return (TraitFitLevel.Synergistic, "Boosts aggressive ball-winning in pressing traps.", "Tăng độ rát và hiệu quả thu hồi bóng cho vai trò áp sát.");
                if (isDefendRole && (isCb || role.Code is "A" or "HB"))
                    return (TraitFitLevel.Conflict, "Risky for holding defenders—diving in opens space behind.", "Xung đột vị trí giữ cự ly—xoạc liều dễ hổng lưng & dính thẻ.");
                return (TraitFitLevel.Neutral, "Aggressive tackling; watch foul risk against quick dribblers.", "Áp sát quyết liệt, cần lưu ý rủi ro phạm lỗi.");

            case TraitFlag.DoesNotDiveIntoTackles:
                if (isCb || isFullOrWingBack || role.Code is "A" or "HB" or "DLP" or "DM")
                    return (TraitFitLevel.Synergistic, "Ideal disciplined defending—delays attackers and avoids fouls.", "Rất hợp bọc lót kỷ luật—giữ vị trí và hạn chế thẻ phạt.");
                if (role.Code == "BWM")
                    return (TraitFitLevel.Conflict, "Reduces ball-winning urgency required by BWM.", "Làm giảm độ quyết liệt cần có của tiền vệ đánh chặn.");
                return (TraitFitLevel.Neutral, "Measured defending.", "Kèm người an toàn, ít phạm lỗi.");

            case TraitFlag.MarksOpponentTightly:
                if (isCb || role.Code is "DM" or "BWM" or "A" or "FB")
                    return (TraitFitLevel.Synergistic, "Strengthens close marking in defensive blocks.", "Tăng khả năng đeo bám chặt trong hệ thống phòng ngự.");
                return (TraitFitLevel.Neutral, "Tight off-ball tracking.", "Theo kèm sát cầu thủ đối phương.");

            case TraitFlag.BringsBallOutOfDefence:
                if (role.Code is "BPD" or "LIB" or "WCB")
                    return (TraitFitLevel.Synergistic, "Signature trait for Ball-Playing Defender / Libero progression.", "Trait hoàn hảo cho Trung vệ phát động bóng / Libero.");
                if (role.Code == "NCB")
                    return (TraitFitLevel.Conflict, "Clashes with No-Nonsense clearance focus.", "Xung đột nhiệm vụ phá bóng an toàn của NCB.");
                return (TraitFitLevel.Neutral, "Steps into midfield when space opens.", "Chủ động dâng bóng khi có khoảng trống.");

            case TraitFlag.PlaysShortSimplePasses:
                if (isPossessionPreset || role.Code is "BPD" or "A" or "HB" or "CM" or "DM" or "SK" or "BPK")
                    return (TraitFitLevel.Synergistic, "Protects ball retention in short-passing buildup.", "Rất hợp triển khai ngắn kiểm soát bóng chắc chắn.");
                if (isPlaymaker || preset == TacticalPresetKind.RouteOne)
                    return (TraitFitLevel.Conflict, "Can limit killer vertical passes expected from a playmaker or Route One.", "Có thể kìm hãm các đường chọc khe đột biến hoặc bóng dài trực diện.");
                return (TraitFitLevel.Neutral, "Safe ball circulation.", "Chuyền bóng an toàn.");

            case TraitFlag.TriesKillerBallsOften:
                if (isPlaymaker || role.Code is "MEZ" or "CM" or "DLF" or "F9" or "W" or "IW")
                    return (TraitFitLevel.Synergistic, "Creates high-value through balls for runners.", "Phát huy tối đa nhãn quan chọc khe xé toang hàng thủ.");
                if (role.Code is "NCB" or "A" or "HB")
                    return (TraitFitLevel.Conflict, "Too risky for defensive anchor roles.", "Quá mạo hiểm đối với vai trò mỏ neo giữ an toàn.");
                return (TraitFitLevel.Neutral, "Vertical passing ambition.", "Tích cực tung đường chuyền xuyên tuyến.");

            case TraitFlag.DictatesTempo:
                if (role.Code is "DLP" or "REG" or "RPM" or "AP" or "EG" or "CM")
                    return (TraitFitLevel.Synergistic, "Natural match—controls rhythm and buildup speed.", "Cực hợp nhạc trưởng—điều phối nhịp độ toàn đội.");
                return (TraitFitLevel.Neutral, "Slows/speeds game around him.", "Chủ động điều chỉnh nhịp cầm bóng.");

            case TraitFlag.GetsForwardWheneverPossible:
                if (isAttackingRole || role.Code is "WB" or "CWB" or "BBM" or "MEZ" or "VOL" or "BCM")
                    return (TraitFitLevel.Synergistic, "Drives relentless forward runs into dangerous zones.", "Rất hợp vai trò dâng cao công kích khoảng trống.");
                if (isDefendRole && (isCb || role.Code is "A" or "HB" or "IFB" or "NFB"))
                    return (TraitFitLevel.Conflict, "Leaves defensive zone exposed on transitions.", "Xung đột vai trò phòng thủ—dâng cao dễ hở sườn khi mất bóng.");
                return (TraitFitLevel.Neutral, "Aggressive forward positioning.", "Tích cực tham gia tấn công.");

            case TraitFlag.StaysBackAtAllTimes:
                if (isDefendRole || isCb || role.Code is "A" or "HB" or "IFB" or "NFB")
                    return (TraitFitLevel.Synergistic, "Locks down rest defence against counter-attacks.", "Giữ chốt an toàn tuyệt đối chống phản công.");
                if (isAttackingRole || role.Code is "CWB" or "WB" or "BBM" or "MEZ")
                    return (TraitFitLevel.Conflict, "Severe clash—blocks forward overlap/attacking support.", "Xung đột nặng—không chịu dâng lên hỗ trợ tấn công.");
                return (TraitFitLevel.Neutral, "Conservative positioning.", "Ưu tiên giữ vị trí lùi sâu.");

            case TraitFlag.GetsIntoOppositionArea:
            case TraitFlag.ArrivesLateInOppositionArea:
                if (slot == PositionSlot.Striker || role.Code is "SS" or "IF" or "MEZ" or "BBM" or "BCM" or "VOL" or "AM")
                    return (TraitFitLevel.Synergistic, "Boosts box presence and goal-scoring output.", "Tăng mạnh hiện diện vòng cấm và cơ hội ghi bàn.");
                if (isDefendRole)
                    return (TraitFitLevel.Conflict, "Pulls a holding player too far upfield.", "Kéo cầu thủ thủ lên quá cao.");
                return (TraitFitLevel.Neutral, "Late box threat.", "Thường xuyên băng vào vòng cấm.");

            case TraitFlag.MovesIntoChannels:
            case TraitFlag.RunsWithBallThroughCentre:
                if (slot == PositionSlot.Striker || role.Code is "AF" or "CF" or "PF" or "IF" or "MEZ" or "SS" or "SSP")
                    return (TraitFitLevel.Synergistic, "Stretches centre-backs and attacks half-spaces.", "Kéo giãn trung vệ đối phương và khai thác nách cực tốt.");
                return (TraitFitLevel.Neutral, "Dynamic off-ball / carrying movement.", "Di chuyển & đột phá linh hoạt.");

            case TraitFlag.CutsInsideFromLeftWing:
            case TraitFlag.CutsInsideFromRightWing:
            case TraitFlag.CutsInsideFromBothWings:
                if (role.Code is "IF" or "IW" or "T" or "WP" or "RMD" or "IWB")
                    return (TraitFitLevel.Synergistic, "Amplifies inside-cutting shooting & combination angles.", "Cộng hưởng hoàn hảo với vai trò cắt vào trung lộ.");
                if (role.Code == "W")
                    return (TraitFitLevel.Conflict, "Clashes with traditional touchline Winger duty.", "Xung đột nhẹ với Winger thuần bám biên tạt cánh.");
                return (TraitFitLevel.Neutral, "Inside dribbling preference.", "Xu hướng đi bóng bó vào trong.");

            case TraitFlag.HugsLine:
                if (role.Code is "W" or "WB" or "CWB" or "WM")
                    return (TraitFitLevel.Synergistic, "Maintains maximum pitch width for crosses & switches.", "Giữ biên cực rộng để kéo giãn đội hình & tạt bóng.");
                if (role.Code is "IF" or "IW" or "IWB")
                    return (TraitFitLevel.Conflict, "Prevents inverted wingers/full-backs from drifting inside.", "Gây cản trở nhiệm vụ bó vào half-space.");
                return (TraitFitLevel.Neutral, "Touchline width.", "Bám sát đường biên.");

            case TraitFlag.PlacesShots:
            case TraitFlag.TriesFirstTimeShots:
            case TraitFlag.LikesToRoundKeeper:
                if (slot == PositionSlot.Striker || role.Code is "IF" or "SS" or "T" or "RMD" or "AM")
                    return (TraitFitLevel.Synergistic, "Clinical finishing edge inside the penalty area.", "Nâng tầm khả năng dứt điểm lạnh lùng trong vòng cấm.");
                return (TraitFitLevel.Neutral, "Sharper finishing technique.", "Kỹ năng dứt điểm tinh tế.");

            case TraitFlag.RunsWithBallOften:
            case TraitFlag.LikesToBeatOpponentRepeatedly:
            case TraitFlag.KnocksBallPastOpponent:
                if (role.Code is "W" or "IF" or "IW" or "AF" or "CWB" or "MEZ" or "T")
                    return (TraitFitLevel.Synergistic, "Breaks low blocks via 1v1 ball carrying.", "Xuyên phá khối thủ thấp nhờ đột phá 1v1.");
                if (isPossessionPreset && (isCb || role.Code == "A"))
                    return (TraitFitLevel.Conflict, "Excessive dribbling risks turnovers deep in buildup.", "Rê bóng quá nhiều ở tuyến dưới dễ mất bóng nguy hiểm.");
                return (TraitFitLevel.Neutral, "1v1 ball progression.", "Thích cầm bóng đột phá.");

            case TraitFlag.RunsWithBallRarely:
                if (role.Code is "DLP" or "A" or "CD" or "EG" or "CM" && isPossessionPreset)
                    return (TraitFitLevel.Synergistic, "Keeps tempo crisp by passing immediately.", "Luân chuyển bóng nhanh, ít rườm rà.");
                if (role.Code is "W" or "IF" or "IW" or "CWB")
                    return (TraitFitLevel.Conflict, "Limits dynamic wing carrying expected in wide roles.", "Giảm đột biến khi đá cánh.");
                return (TraitFitLevel.Neutral, "Pass-first habit.", "Ưu tiên chuyền thay vì rê.");

            case TraitFlag.PlaysOneTwos:
            case TraitFlag.PlaysWayOutOfTrouble:
                if (isPossessionPreset || isPressingPreset || isPlaymaker || role.Code is "DLF" or "F9" or "BPD")
                    return (TraitFitLevel.Synergistic, "Press-resistant quick combinations.", "Thoát pressing mượt nhờ bật nhả nhanh.");
                return (TraitFitLevel.Neutral, "Clean combination play.", "Phối hợp nhóm tốt.");

            case TraitFlag.AvoidsUsingWeakerFoot:
                if (isGk || role.Code is "IF" or "IW")
                    return (TraitFitLevel.Neutral, "Predictable onto strong foot; fine when cutting onto strong side.", "Ưu tiên chân thuận; ổn nếu đá cánh nghịch chân thuận.");
                return (TraitFitLevel.Conflict, "Limits passing angles under heavy pressing.", "Bị hạn chế góc chuyền khi đối phương ép sát chân thuận.");

            case TraitFlag.ArguesWithOfficials:
            case TraitFlag.WindsUpOpponents:
                return (TraitFitLevel.Conflict, "Disciplinary risk (yellow cards / suspensions).", "Dễ nhận thẻ phạt không đáng có.");

            case TraitFlag.TriesLongRangePasses:
            case TraitFlag.SwitchesBallToOtherFlank:
                if (role.Code is "DLP" or "BPD" or "REG" or "WB" or "FB" or "AP")
                    return (TraitFitLevel.Synergistic, "Unlocks weak-side overloads with diagonal switches.", "Mở biên nhanh bằng những đường chuyền vượt tuyến chuẩn xác.");
                return (TraitFitLevel.Neutral, "Long distribution.", "Chủ động phất dài đổi cánh.");

            default:
                return (TraitFitLevel.Neutral, "Situational tactical habit.", "Thói quen thi đấu tùy tình huống.");
        }
    }
}
