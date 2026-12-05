using ShinryoOrigin.Analytics.Roles;
using ShinryoOrigin.Analytics.Tactics;
using ShinryoOrigin.Core.Domain;

namespace ShinryoOrigin.Analytics.Traits;

public enum TraitFitLevel { Synergistic, Neutral, Conflict }

public enum TraitCategory
{
    Movement,
    Finishing,
    Passing,
    DribblingAndWide,
    Defending,
    MentalAndSetPiece,
}

public sealed record TraitEvaluation(
    TraitFlag Trait,
    string NameEn,
    string NameVi,
    TraitFitLevel Fit,
    string ReasonEn,
    string ReasonVi);

public sealed record TraitRecommendation(
    TraitFlag Trait,
    string NameEn,
    string NameVi,
    TraitCategory Category,
    TraitFitLevel Fit,
    string ReasonEn,
    string ReasonVi,
    bool IsOwned,
    TraitFlag? ClashesWithOwned,
    string? AttrNoteEn = null,
    string? AttrNoteVi = null);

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

/// <summary>Analyzes all 63 Player Traits against tactical slot, specific role duty, preset, and attributes.</summary>
public static class TraitFitEngine
{
    public static TraitCategory CategoryOf(TraitFlag trait) => trait switch
    {
        TraitFlag.GetsIntoOppositionArea or TraitFlag.ArrivesLateInOppositionArea or TraitFlag.MovesIntoChannels
            or TraitFlag.GetsForwardWheneverPossible or TraitFlag.StaysBackAtAllTimes or TraitFlag.ComesDeepToGetBall
            or TraitFlag.HugsLine or TraitFlag.CutsInsideFromBothWings or TraitFlag.CutsInsideFromLeftWing
            or TraitFlag.CutsInsideFromRightWing or TraitFlag.BringsBallOutOfDefence
            or TraitFlag.LikesToBeatOffsideTrap or TraitFlag.PlaysWithBackToGoal
            or TraitFlag.DoesNotMoveIntoChannels => TraitCategory.Movement,

        TraitFlag.ShootsFromDistance or TraitFlag.ShootsWithPower or TraitFlag.PlacesShots or TraitFlag.CurlsBall
            or TraitFlag.LikesToRoundKeeper or TraitFlag.LikesToLobKeeper or TraitFlag.AttemptsOverheadKicks
            or TraitFlag.LooksForPassRatherThanAttemptingToScore or TraitFlag.TriesFirstTimeShots
            or TraitFlag.RefrainsFromTakingLongShots => TraitCategory.Finishing,

        TraitFlag.PlaysShortSimplePasses or TraitFlag.TriesKillerBallsOften or TraitFlag.PlaysOneTwos
            or TraitFlag.DictatesTempo or TraitFlag.StopsPlay or TraitFlag.PlaysNoThroughBalls
            or TraitFlag.TriesLongRangePasses or TraitFlag.SwitchesBallToOtherFlank or TraitFlag.PlaysWayOutOfTrouble
            or TraitFlag.UsesOutsideOfBoot or TraitFlag.LikesBallPlayedIntoFeet or TraitFlag.CrossesEarly
            or TraitFlag.UsesLongThrowToStartCounterAttacks or TraitFlag.PlaysBallWithFeet => TraitCategory.Passing,

        TraitFlag.RunsWithBallDownLeft or TraitFlag.RunsWithBallDownRight or TraitFlag.RunsWithBallThroughCentre
            or TraitFlag.LikesToBeatOpponentRepeatedly or TraitFlag.KnocksBallPastOpponent or TraitFlag.RunsWithBallOften
            or TraitFlag.RunsWithBallRarely or TraitFlag.MovesBallToRightFootBeforeDribbleAttempt
            or TraitFlag.MovesBallToLeftFootBeforeDribbleAttempt or TraitFlag.DwellsOnBall
            or TraitFlag.TriesTricks => TraitCategory.DribblingAndWide,

        TraitFlag.DivesIntoTackles or TraitFlag.DoesNotDiveIntoTackles or TraitFlag.MarksOpponentTightly => TraitCategory.Defending,

        _ => TraitCategory.MentalAndSetPiece,
    };

    public static string CategoryLabel(TraitCategory cat, bool vi) => cat switch
    {
        TraitCategory.Movement => vi ? "Di chuyển & Vị trí" : "Movement & Positioning",
        TraitCategory.Finishing => vi ? "Dứt điểm" : "Finishing",
        TraitCategory.Passing => vi ? "Chuyền & Nhịp độ" : "Passing & Tempo",
        TraitCategory.DribblingAndWide => vi ? "Rê dắt & Chạy cánh" : "Dribbling & Carrying",
        TraitCategory.Defending => vi ? "Phòng ngự" : "Defending",
        _ => vi ? "Tâm lý & Cố định" : "Mental & Set Pieces",
    };

    public static IReadOnlyList<TraitFlag> MutuallyExclusivePartners(TraitFlag trait) => trait switch
    {
        TraitFlag.GetsForwardWheneverPossible => [TraitFlag.StaysBackAtAllTimes, TraitFlag.PlaysWithBackToGoal],
        TraitFlag.StaysBackAtAllTimes => [TraitFlag.GetsForwardWheneverPossible],
        TraitFlag.RunsWithBallOften => [TraitFlag.RunsWithBallRarely],
        TraitFlag.RunsWithBallRarely => [TraitFlag.RunsWithBallOften],
        TraitFlag.DivesIntoTackles => [TraitFlag.DoesNotDiveIntoTackles],
        TraitFlag.DoesNotDiveIntoTackles => [TraitFlag.DivesIntoTackles],
        TraitFlag.TriesKillerBallsOften => [TraitFlag.PlaysNoThroughBalls],
        TraitFlag.PlaysNoThroughBalls => [TraitFlag.TriesKillerBallsOften],
        TraitFlag.PlaysShortSimplePasses => [TraitFlag.TriesLongRangePasses],
        TraitFlag.TriesLongRangePasses => [TraitFlag.PlaysShortSimplePasses],
        TraitFlag.PlacesShots => [TraitFlag.ShootsWithPower],
        TraitFlag.ShootsWithPower => [TraitFlag.PlacesShots],
        TraitFlag.CutsInsideFromLeftWing => [TraitFlag.HugsLine],
        TraitFlag.CutsInsideFromRightWing => [TraitFlag.HugsLine],
        TraitFlag.CutsInsideFromBothWings => [TraitFlag.HugsLine],
        TraitFlag.HugsLine => [TraitFlag.CutsInsideFromLeftWing, TraitFlag.CutsInsideFromRightWing, TraitFlag.CutsInsideFromBothWings],
        TraitFlag.AvoidsUsingWeakerFoot => [TraitFlag.AttemptsToDevelopWeakerFoot],
        TraitFlag.AttemptsToDevelopWeakerFoot => [TraitFlag.AvoidsUsingWeakerFoot],
        TraitFlag.MovesIntoChannels => [TraitFlag.DoesNotMoveIntoChannels],
        TraitFlag.DoesNotMoveIntoChannels => [TraitFlag.MovesIntoChannels],
        TraitFlag.ShootsFromDistance => [TraitFlag.RefrainsFromTakingLongShots],
        TraitFlag.RefrainsFromTakingLongShots => [TraitFlag.ShootsFromDistance],
        TraitFlag.MovesBallToRightFootBeforeDribbleAttempt => [TraitFlag.MovesBallToLeftFootBeforeDribbleAttempt],
        TraitFlag.MovesBallToLeftFootBeforeDribbleAttempt => [TraitFlag.MovesBallToRightFootBeforeDribbleAttempt],
        TraitFlag.LikesToBeatOffsideTrap => [TraitFlag.ComesDeepToGetBall],
        TraitFlag.ComesDeepToGetBall => [TraitFlag.LikesToBeatOffsideTrap],
        TraitFlag.PlaysWithBackToGoal => [TraitFlag.GetsForwardWheneverPossible],
        _ => [],
    };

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

        evals.Sort((a, b) => OrderPriority(a.Fit).CompareTo(OrderPriority(b.Fit)));
        return new TraitAuditReport(evals, syn, neu, con);
    }

    public static IReadOnlyList<TraitRecommendation> EvaluateAllTraits(
        PlayerEntity player,
        PositionSlot slot,
        RoleDefinition role,
        TacticalPresetKind preset = TacticalPresetKind.Balanced)
    {
        var recs = new List<TraitRecommendation>(EnumCatalog.AllTraits.Count);
        foreach (TraitFlag trait in EnumCatalog.AllTraits)
        {
            var (en, vi) = EnumCatalog.TraitName(trait);
            var (fit, reasonEn, reasonVi) = Classify(trait, slot, role, preset);
            bool isOwned = (player.Traits & trait) == trait;
            TraitFlag? clash = null;
            foreach (TraitFlag partner in MutuallyExclusivePartners(trait))
            {
                if ((player.Traits & partner) == partner)
                {
                    clash = partner;
                    break;
                }
            }
            var (attrEn, attrVi) = EvaluateAttributeReadiness(player, trait);
            recs.Add(new TraitRecommendation(trait, en, vi, CategoryOf(trait), fit, reasonEn, reasonVi, isOwned, clash, attrEn, attrVi));
        }

        recs.Sort((a, b) =>
        {
            int c = FitSortOrder(a.Fit).CompareTo(FitSortOrder(b.Fit));
            if (c != 0) return c;
            if (a.IsOwned != b.IsOwned) return b.IsOwned.CompareTo(a.IsOwned);
            return string.Compare(a.NameEn, b.NameEn, StringComparison.Ordinal);
        });
        return recs;
    }

    static int OrderPriority(TraitFitLevel f) => f switch
    {
        TraitFitLevel.Synergistic => 0,
        TraitFitLevel.Conflict => 1,
        _ => 2,
    };

    static int FitSortOrder(TraitFitLevel f) => f switch
    {
        TraitFitLevel.Synergistic => 0,
        TraitFitLevel.Neutral => 1,
        _ => 2,
    };

    static (string? En, string? Vi) EvaluateAttributeReadiness(PlayerEntity player, TraitFlag trait)
    {
        bool Ready(params Attr[] attrs) => attrs.All(a => player.GetAttr(a) >= 14);
        bool Weak(params Attr[] attrs) => attrs.All(a => player.GetAttr(a) < 10);

        return trait switch
        {
            TraitFlag.PlacesShots => Ready(Attr.Finishing, Attr.Composure)
                ? ("Supported by high Finishing/Composure", "Chỉ số Dứt điểm & Bình tĩnh cao rất hợp")
                : Weak(Attr.Finishing, Attr.Composure) ? ("Low Finishing/Composure", "Dứt điểm & Bình tĩnh còn thấp") : (null, null),
            TraitFlag.TriesKillerBallsOften => Ready(Attr.Vision, Attr.Passing)
                ? ("Elite Vision & Passing backing", "Tầm nhìn & Chuyền bóng rất tốt để chọc khe")
                : Weak(Attr.Vision, Attr.Passing) ? ("Low Vision/Passing", "Tầm nhìn & Chuyền bóng còn hạn chế") : (null, null),
            TraitFlag.ShootsFromDistance or TraitFlag.HitsFreeKicksWithPower => Ready(Attr.LongShots, Attr.Technique)
                ? ("Strong Long Shots & Technique", "Sút xa & Kỹ thuật tốt")
                : player.GetAttr(Attr.LongShots) <= 9 ? ("Low Long Shots attribute", "Chỉ số Sút xa còn thấp") : (null, null),
            TraitFlag.KnocksBallPastOpponent => Ready(Attr.Pace, Attr.Acceleration)
                ? ("Explosive Pace/Accel synergy", "Tốc độ & Tăng tốc cao rất hợp đẩy bóng")
                : Weak(Attr.Pace, Attr.Acceleration) ? ("Needs higher Pace/Accel", "Thiếu Tốc độ & Tăng tốc") : (null, null),
            TraitFlag.PossessesLongFlatThrow => player.GetAttr(Attr.LongThrows) >= 14
                ? ("Backed by high Long Throws", "Ném biên dài cao phát huy tối đa")
                : player.GetAttr(Attr.LongThrows) <= 9 ? ("Low Long Throws attribute", "Chỉ số Ném biên dài thấp") : (null, null),
            TraitFlag.LikesToBeatOffsideTrap => Ready(Attr.OffTheBall, Attr.Anticipation, Attr.Pace)
                ? ("Elite Off the Ball, Anticipation & Pace", "Chạy chỗ, Phán đoán & Tốc độ cực hợp phá bẫy")
                : Weak(Attr.OffTheBall, Attr.Anticipation) ? ("Needs higher Off the Ball/Anticipation", "Chạy chỗ & Phán đoán còn thấp") : (null, null),
            TraitFlag.CrossesEarly => player.GetAttr(Attr.Crossing) >= 14
                ? ("Strong Crossing quality", "Chỉ số Tạt bóng tốt để tạt sớm")
                : player.GetAttr(Attr.Crossing) <= 9 ? ("Low Crossing attribute", "Chỉ số Tạt bóng còn thấp") : (null, null),
            TraitFlag.UsesLongThrowToStartCounterAttacks => player.GetAttr(Attr.Throwing) >= 14
                ? ("High GK Throwing backs counter launches", "Ném bóng TM cao, phát động phản công rất chuẩn")
                : player.GetAttr(Attr.Throwing) <= 9 ? ("Low GK Throwing attribute", "Chỉ số Ném bóng TM còn thấp") : (null, null),
            TraitFlag.PlaysBallWithFeet => Ready(Attr.FirstTouch, Attr.Passing, Attr.Kicking)
                ? ("Calm First Touch, Passing & Kicking", "Bước một, Chuyền & Phát bóng tốt")
                : Weak(Attr.FirstTouch, Attr.Passing) ? ("Risky footwork attributes", "Bước một & Chuyền bóng còn hạn chế") : (null, null),
            TraitFlag.DemandsToTakeFreeKicks => player.GetAttr(Attr.FreeKicks) >= 14
                ? ("Backed by strong Free Kick Taking", "Đá phạt tốt, xứng đáng nhận sút phạt")
                : player.GetAttr(Attr.FreeKicks) <= 9 ? ("Low Free Kick accuracy", "Chỉ số Đá phạt thấp") : (null, null),
            TraitFlag.DemandsToTakePenalties => player.GetAttr(Attr.PenaltyTaking) >= 14
                ? ("Backed by high Penalty Taking", "Phạt đền cao, đáng tin cậy trên chấm 11m")
                : player.GetAttr(Attr.PenaltyTaking) <= 9 ? ("Low Penalty Taking", "Chỉ số Phạt đền còn thấp") : (null, null),
            TraitFlag.TriesTricks => Ready(Attr.Flair, Attr.Dribbling)
                ? ("High Flair & Dribbling supports tricks", "Ngẫu hứng & Rê bóng cao tạo đột biến")
                : Weak(Attr.Flair, Attr.Dribbling) ? ("Needs higher Flair/Dribbling", "Ngẫu hứng & Rê bóng còn thấp") : (null, null),
            _ => (null, null),
        };
    }

    static (TraitFitLevel Fit, string En, string Vi) Classify(
        TraitFlag trait, PositionSlot slot, RoleDefinition role, TacticalPresetKind preset)
    {
        bool isGk = slot == PositionSlot.Goalkeeper;
        bool isCb = slot == PositionSlot.DefenderCentral;
        bool isLeftFlank = slot is PositionSlot.DefenderLeft or PositionSlot.WingBackLeft or PositionSlot.MidfielderLeft or PositionSlot.AttackingMidLeft;
        bool isRightFlank = slot is PositionSlot.DefenderRight or PositionSlot.WingBackRight or PositionSlot.MidfielderRight or PositionSlot.AttackingMidRight;
        bool isWide = isLeftFlank || isRightFlank;
        bool isDmOrCm = slot is PositionSlot.DefensiveMidfielder or PositionSlot.MidfielderCentral;
        bool isAmc = slot == PositionSlot.AttackingMidCentral;
        bool isSt = slot == PositionSlot.Striker;
        bool isAttackingRole = role.Duty == RoleDuty.Attack;
        bool isDefendRole = role.Duty == RoleDuty.Defend || role.Duty is RoleDuty.Cover or RoleDuty.Stopper;
        bool isPlaymaker = role.Code is "DLP" or "AP" or "WP" or "REG" or "RPM" or "EG" or "T" or "FRP";
        bool isPressingPreset = preset is TacticalPresetKind.Gegenpress or TacticalPresetKind.FluidCounterAttack;
        bool isFastCounter = preset is TacticalPresetKind.DirectCounterAttack or TacticalPresetKind.FluidCounterAttack or TacticalPresetKind.Gegenpress;
        bool isPossessionPreset = preset is TacticalPresetKind.TikiTaka or TacticalPresetKind.ControlPossession or TacticalPresetKind.VerticalTikiTaka;

        bool isSpearheadSt = isSt && role.Code is "AF" or "P" or "SSP";
        bool isLinkSt = isSt && role.Code is "DLF" or "F9" or "T";
        bool isTargetSt = isSt && role.Code == "TF";
        bool isPressSt = isSt && role.Code == "PF";
        bool isCompleteSt = isSt && role.Code == "CF";

        if (isGk)
        {
            return trait switch
            {
                TraitFlag.PlaysShortSimplePasses or TraitFlag.PlaysBallWithFeet when role.Code is "SK" or "BPK" =>
                    (TraitFitLevel.Synergistic, "Clean short distribution & footwork for Sweeper/Ball-Playing Keeper.", "Rất hợp Thủ môn quét / Thủ môn kiến tạo triển khai bóng bằng chân."),
                TraitFlag.PlaysBallWithFeet =>
                    (TraitFitLevel.Neutral, "Comfortable distributing with feet under light pressure.", "Chủ động xử lý bóng bằng chân."),
                TraitFlag.PlaysWayOutOfTrouble when role.Code is "SK" or "BPK" =>
                    (TraitFitLevel.Synergistic, "Calm under striker press when playing from the back.", "Bình tĩnh phối hợp thoát pressing từ vòng cấm."),
                TraitFlag.TriesLongRangePasses or TraitFlag.SwitchesBallToOtherFlank or TraitFlag.UsesLongThrowToStartCounterAttacks
                    when trait == TraitFlag.UsesLongThrowToStartCounterAttacks || role.Code == "BPK" || (role.Code == "SK" && role.Duty != RoleDuty.Defend) =>
                    (TraitFitLevel.Synergistic, "Launches accurate long counters or diagonal switches.", "Phát bóng / ném bóng dài chuyển trạng thái cực tốt cho TM."),
                TraitFlag.AvoidsUsingWeakerFoot or TraitFlag.AttemptsToDevelopWeakerFoot or TraitFlag.DictatesTempo
                    or TraitFlag.GetsCrowdGoing or TraitFlag.PlayFootballForAsLongAsPossible =>
                    (TraitFitLevel.Neutral, "Workable keeper habit.", "Thói quen chấp nhận được với thủ môn."),
                TraitFlag.ArguesWithOfficials or TraitFlag.WindsUpOpponents =>
                    (TraitFitLevel.Conflict, "Disciplinary card risk in the penalty area.", "Rủi ro thẻ phạt / tâm lý không cần thiết trong vòng cấm."),
                TraitFlag.DoesNotDiveIntoTackles =>
                    (TraitFitLevel.Neutral, "Avoids reckless sweeps outside the box.", "Hạn chế lao ra xoạc liều lĩnh."),
                _ => (TraitFitLevel.Conflict, "Outfield movement/shooting/dribbling trait—unsuitable for Goalkeeper.", "Không phù hợp với vị trí Thủ môn (Trait của cầu thủ tuyến trên)."),
            };
        }

        switch (trait)
        {
            case TraitFlag.DivesIntoTackles:
                if (role.Code is "BWM" or "PF" && (role.Code != "PF" || role.Duty == RoleDuty.Defend) || (role.Code == "CD" && role.Duty == RoleDuty.Stopper))
                    return (TraitFitLevel.Synergistic, "Boosts aggressive ball-winning in pressing traps.", "Tăng độ rát và hiệu quả thu hồi bóng cho vai trò áp sát.");
                if (isSt || isAmc || isCb || role.Code is "A" or "HB")
                    return (TraitFitLevel.Conflict, "Risky tackling for strikers or holding defenders—cards and gaps.", "Dễ mất vị trí & ăn thẻ khi xoạc bóng liều ở tuyến trên hoặc chốt chặn.");
                return (TraitFitLevel.Neutral, "Aggressive tackling; watch foul risk against quick dribblers.", "Áp sát quyết liệt, cần lưu ý rủi ro phạm lỗi.");

            case TraitFlag.DoesNotDiveIntoTackles:
                if (isCb || slot is PositionSlot.DefenderLeft or PositionSlot.DefenderRight or PositionSlot.WingBackLeft or PositionSlot.WingBackRight || role.Code is "A" or "HB" or "DLP" or "DM")
                    return (TraitFitLevel.Synergistic, "Ideal disciplined defending—delays attackers and avoids fouls.", "Rất hợp bọc lót kỷ luật—giữ vị trí và hạn chế thẻ phạt.");
                if (role.Code == "BWM" || (isPressSt && role.Duty == RoleDuty.Defend))
                    return (TraitFitLevel.Conflict, "Reduces ball-winning urgency required by BWM / PF(D).", "Làm giảm độ quyết liệt thu hồi bóng cần có.");
                return (TraitFitLevel.Neutral, "Measured defending.", "Kèm người an toàn, ít phạm lỗi.");

            case TraitFlag.MarksOpponentTightly:
                if (isCb || role.Code is "DM" or "BWM" or "A" or "FB" || (isPressSt && role.Duty != RoleDuty.Attack))
                    return (TraitFitLevel.Synergistic, "Strengthens close marking in defensive blocks.", "Tăng khả năng đeo bám chặt trong hệ thống phòng ngự.");
                if (isSpearheadSt || role.Code is "F9" or "T" or "AP" or "RMD")
                    return (TraitFitLevel.Conflict, "Wastes attacker energy tracking markers instead of finding space.", "Làm tiền đạo / số 10 mất sức bám người thay vì tìm khoảng trống.");
                return (TraitFitLevel.Neutral, "Tight off-ball tracking.", "Theo kèm sát cầu thủ đối phương.");

            case TraitFlag.BringsBallOutOfDefence:
                if (role.Code is "BPD" or "LIB" or "WCB")
                    return (TraitFitLevel.Synergistic, "Signature trait for Ball-Playing Defender / Libero progression.", "Trait hoàn hảo cho Trung vệ phát động bóng / Libero.");
                if (role.Code == "NCB" || isAmc || isSt)
                    return (TraitFitLevel.Conflict, "Only useful for deep defenders—clashes with NCB clearances or forward duties.", "Chỉ hợp trung vệ/hậu vệ triển khai bóng; không hợp tuyến trên hoặc NCB.");
                return (TraitFitLevel.Neutral, "Steps into midfield when space opens.", "Chủ động dâng bóng khi có khoảng trống.");

            case TraitFlag.PlaysShortSimplePasses:
                if (isPossessionPreset || role.Code is "BPD" or "A" or "HB" or "CM" or "DM")
                    return (TraitFitLevel.Synergistic, "Protects ball retention in short-passing buildup.", "Rất hợp triển khai ngắn kiểm soát bóng chắc chắn.");
                if (isPlaymaker || role.Code is "F9" or "DLF" && role.Duty == RoleDuty.Support || preset == TacticalPresetKind.RouteOne)
                    return (TraitFitLevel.Conflict, "Restricts creative killer balls expected from this playmaking role.", "Kìm hãm những đường chọc khe sáng tạo cần có của vai trò này.");
                return (TraitFitLevel.Neutral, "Safe ball circulation.", "Chuyền bóng an toàn.");

            case TraitFlag.TriesKillerBallsOften:
                if (isPlaymaker || isLinkSt || isCompleteSt && role.Duty == RoleDuty.Support || role.Code is "MEZ" or "CM" or "W" or "IW")
                    return (TraitFitLevel.Synergistic, "Unlocks defences with high-value through balls for runners.", "Phát huy tối đa nhãn quan chọc khe xé toang hàng thủ.");
                if (role.Code is "NCB" or "A" or "HB" or "P" || isTargetSt)
                    return (TraitFitLevel.Conflict, "Too risky for anchors or finishers expected to hold/shoot.", "Quá mạo hiểm với mỏ neo phòng ngự hoặc tiền đạo cắm thuần dứt điểm.");
                return (TraitFitLevel.Neutral, "Vertical passing ambition.", "Tích cực tung đường chuyền xuyên tuyến.");

            case TraitFlag.PlaysNoThroughBalls:
                if (role.Code is "NCB" or "A" or "HB" or "IFB")
                    return (TraitFitLevel.Synergistic, "Keeps defensive pivots ultra-safe with zero risky turnovers.", "Giữ chốt tuyến dưới cực kỳ an toàn, không mạo hiểm mất bóng.");
                if (isPlaymaker || isAmc || isLinkSt || isDmOrCm)
                    return (TraitFitLevel.Conflict, "Blocks creative through passes expected in midfield / creator roles.", "Bóp nghẹt khả năng tung đường chọc khe đột biến.");
                return (TraitFitLevel.Neutral, "Low-risk passing profile.", "Ít tung đường chuyền mạo hiểm.");

            case TraitFlag.DictatesTempo:
                if (role.Code is "DLP" or "REG" or "RPM" or "AP" or "EG" or "CM" or "F9" or "T")
                    return (TraitFitLevel.Synergistic, "Natural match—controls rhythm and buildup speed.", "Cực hợp nhạc trưởng—điều phối nhịp độ lên bóng.");
                if (isSpearheadSt || isTargetSt || role.Code is "NCB" or "RMD")
                    return (TraitFitLevel.Conflict, "Slows direct runs expected from vertical strikers / NCB.", "Dễ làm chậm nhịp công trực diện ở vai trò mũi nhọn.");
                return (TraitFitLevel.Neutral, "Controls tempo around him.", "Chủ động điều chỉnh nhịp cầm bóng.");

            case TraitFlag.StopsPlay:
                if (role.Code is "EG" or "DLP" or "REG" || (isSt && role.Code == "DLF" && role.Duty == RoleDuty.Support))
                    return (TraitFitLevel.Synergistic, "Draws press and lets teammates overlap around playmakers.", "Hút pressing rồi nhả bóng đúng nhịp cho đồng đội băng lên.");
                if (isFastCounter || isSpearheadSt || isPressSt || role.Code is "W" or "IF" or "WB" or "CWB" or "RMD")
                    return (TraitFitLevel.Conflict, "Kills counter-attacking speed and direct forward momentum.", "Làm gãy nhịp phản công nhanh và tốc độ dâng cao của vai trò.");
                return (TraitFitLevel.Neutral, "Pauses on the ball before releasing.", "Giữ nhịp quan sát trước khi chuyền.");

            case TraitFlag.ComesDeepToGetBall:
                if (role.Code is "DLF" or "F9" or "T" or "DLP" or "REG" or "EG" or "AP" or "WP")
                    return (TraitFitLevel.Synergistic, "Links midfield and final third seamlessly by dropping into pockets.", "Lùi về nhận bóng giữa tuyến giúp kết nối và kéo hậu vệ cực tốt.");
                if (isSpearheadSt || role.Code is "SS" or "RMD" or "CD" or "NCB" || (isTargetSt && role.Duty == RoleDuty.Attack) || (isPressSt && role.Duty == RoleDuty.Attack))
                    return (TraitFitLevel.Conflict, "Pulls spearhead forwards away from the last shoulder/penalty box.", "Kéo tiền đạo mục tiêu/cắm lùi quá sâu, làm trống vòng cấm.");
                return (TraitFitLevel.Neutral, "Drops between lines to receive.", "Thỉnh thoảng lùi giữa hai tuyến nhận bóng.");

            case TraitFlag.GetsForwardWheneverPossible:
                if (isAttackingRole || role.Code is "WB" or "CWB" or "BBM" or "MEZ" or "VOL" or "BCM" || isSpearheadSt || isPressSt)
                    return (TraitFitLevel.Synergistic, "Drives relentless forward runs into dangerous attacking zones.", "Rất hợp vai trò dâng cao công kích khoảng trống.");
                if (isDefendRole && (isCb || role.Code is "A" or "HB" or "IFB" or "NFB" or "DLP" or "REG"))
                    return (TraitFitLevel.Conflict, "Leaves defensive zone exposed on transitions.", "Xung đột vai trò giữ vị trí—dâng cao dễ hở sườn khi mất bóng.");
                return (TraitFitLevel.Neutral, "Aggressive forward positioning.", "Tích cực tham gia tấn công.");

            case TraitFlag.StaysBackAtAllTimes:
                if (isDefendRole && (isCb || isWide || isDmOrCm) || role.Code is "A" or "HB" or "IFB" or "NFB")
                    return (TraitFitLevel.Synergistic, "Locks down rest defence against counter-attacks.", "Giữ chốt an toàn tuyệt đối chống phản công.");
                if (isSt || isAmc || isAttackingRole || role.Code is "CWB" or "WB" or "BBM" or "MEZ")
                    return (TraitFitLevel.Conflict, "Severe clash—blocks forward runs and box/overlap support.", "Xung đột nặng—không chịu dâng cao hỗ trợ tấn công / vòng cấm.");
                return (TraitFitLevel.Neutral, "Conservative positioning.", "Ưu tiên giữ vị trí lùi sâu.");

            case TraitFlag.GetsIntoOppositionArea:
            case TraitFlag.ArrivesLateInOppositionArea:
                if (isSt && trait == TraitFlag.GetsIntoOppositionArea && !isLinkSt)
                    return (TraitFitLevel.Synergistic, "Maximizes penalty-box goal presence for your striker.", "Tăng tối đa độ nguy hiểm và tần suất chiếm lĩnh vòng cấm.");
                if (trait == TraitFlag.ArrivesLateInOppositionArea && role.Code is "SS" or "IF" or "MEZ" or "BBM" or "BCM" or "VOL" or "AM" or "DLF" or "F9")
                    return (TraitFitLevel.Synergistic, "Times second-wave runs into the box behind defences.", "Băng tuyến hai đúng nhịp gây bất ngờ cho hàng thủ.");
                if (isSt && trait == TraitFlag.ArrivesLateInOppositionArea)
                    return isLinkSt
                        ? (TraitFitLevel.Synergistic, "Drops to link, then arrives late as a dangerous spare finisher.", "Phù hợp số 9 lùi/số 9 ảo lùi làm bóng rồi băng vào dứt điểm muộn.")
                        : (TraitFitLevel.Neutral, "Usually already on the last line; better suited to deeper runners.", "Tiền đạo cắm thường đứng sẵn ở tuyến cuối.");
                if (isDefendRole || isCb)
                    return (TraitFitLevel.Conflict, "Pulls a holding defender/pivot too far upfield.", "Kéo cầu thủ phòng ngự lên quá cao.");
                return (TraitFitLevel.Neutral, "Extra box presence.", "Tích cực xâm nhập vòng cấm.");

            case TraitFlag.MovesIntoChannels:
                if (role.Code is "AF" or "CF" or "PF" or "SSP" or "MEZ" or "SS" || (isSt && role.Code != "P"))
                    return (TraitFitLevel.Synergistic, "Stretches centre-backs and attacks half-spaces relentlessly.", "Kéo giãn trung vệ đối phương và khai thác hành lang nách cực tốt.");
                if (isCb || role.Code is "A" or "HB" or "DLP")
                    return (TraitFitLevel.Conflict, "Drifts out of central defensive structure.", "Kéo cầu thủ trục giữa lệch khỏi chốt chặn.");
                return (TraitFitLevel.Neutral, "Dynamic lateral movement.", "Di chuyển dạt nách tìm khoảng trống.");

            case TraitFlag.RunsWithBallDownLeft:
                if (isLeftFlank && role.Code is "W" or "WB" or "CWB" or "FB" or "WM" or "DW" or "IW")
                    return (TraitFitLevel.Synergistic, "Natural left-flank carrying threat.", "Cực hợp cầu thủ bám biên / hậu vệ biên trái dốc bóng.");
                if (isRightFlank || isCb || isDmOrCm)
                    return (TraitFitLevel.Conflict, "Wrong flank/zone—conflicts with right-side or central duties.", "Sai hành lang / vị trí—không phù hợp cánh phải hoặc trục trung tâm.");
                return (TraitFitLevel.Neutral, "Left-channel carrying tendency.", "Xu hướng dốc bóng lệch sang trái.");

            case TraitFlag.RunsWithBallDownRight:
                if (isRightFlank && role.Code is "W" or "WB" or "CWB" or "FB" or "WM" or "DW" or "IW")
                    return (TraitFitLevel.Synergistic, "Natural right-flank carrying threat.", "Cực hợp cầu thủ bám biên / hậu vệ biên phải dốc bóng.");
                if (isLeftFlank || isCb || isDmOrCm)
                    return (TraitFitLevel.Conflict, "Wrong flank/zone—conflicts with left-side or central duties.", "Sai hành lang / vị trí—không phù hợp cánh trái hoặc trục trung tâm.");
                return (TraitFitLevel.Neutral, "Right-channel carrying tendency.", "Xu hướng dốc bóng lệch sang phải.");

            case TraitFlag.RunsWithBallThroughCentre:
                if (role.Code is "AF" or "CF" or "F9" or "T" or "MEZ" or "RPM" or "SS" or "AM" or "FRP" or "BCM" or "VOL")
                    return (TraitFitLevel.Synergistic, "Breaks midfield lines directly through central zones.", "Đột phá trực diện xuyên trung lộ xé toang khối phòng ngự.");
                if (isTargetSt || role.Code is "W" or "WB" or "NCB" or "A")
                    return (TraitFitLevel.Conflict, "Doesn't match touchline wingers, Target Forwards, or conservative anchors.", "Xung đột nhiệm vụ giữ biên, làm tường tĩnh hoặc mỏ neo an toàn.");
                return (TraitFitLevel.Neutral, "Central ball carrying.", "Có xu hướng dẫn bóng vào trung lộ.");

            case TraitFlag.CutsInsideFromLeftWing:
                if (isLeftFlank && role.Code is "IF" or "IW" or "RMD" or "WP" or "T" or "IWB")
                    return (TraitFitLevel.Synergistic, "Amplifies inverted left-wing inside cuts & shooting lanes.", "Cộng hưởng hoàn hảo cho cầu thủ cánh trái bó vào trong dứt điểm/kiến tạo.");
                if (isRightFlank || role.Code == "W" || isCb || isDmOrCm || isSt)
                    return (TraitFitLevel.Conflict, "Only fits left-flank inverted roles—clashes with touchline wingers/right flank.", "Chỉ hợp cánh trái nghịch chân; xung đột Winger bám biên hoặc vị trí khác.");
                return (TraitFitLevel.Neutral, "Left inside-cutting drift.", "Xu hướng cắt từ cánh trái vào trong.");

            case TraitFlag.CutsInsideFromRightWing:
                if (isRightFlank && role.Code is "IF" or "IW" or "RMD" or "WP" or "T" or "IWB")
                    return (TraitFitLevel.Synergistic, "Amplifies inverted right-wing inside cuts & shooting lanes.", "Cộng hưởng hoàn hảo cho cầu thủ cánh phải bó vào trong dứt điểm/kiến tạo.");
                if (isLeftFlank || role.Code == "W" || isCb || isDmOrCm || isSt)
                    return (TraitFitLevel.Conflict, "Only fits right-flank inverted roles—clashes with touchline wingers/left flank.", "Chỉ hợp cánh phải nghịch chân; xung đột Winger bám biên hoặc vị trí khác.");
                return (TraitFitLevel.Neutral, "Right inside-cutting drift.", "Xu hướng cắt từ cánh phải vào trong.");

            case TraitFlag.CutsInsideFromBothWings:
                if (isWide && role.Code is "IF" or "IW" or "T" or "WP" or "RMD" or "IWB")
                    return (TraitFitLevel.Synergistic, "Lets player cut inside effectively from either flank.", "Cắt vào trong tốt từ cả hai hành lang cánh.");
                if (role.Code == "W" || isCb || isDmOrCm)
                    return (TraitFitLevel.Conflict, "Clashes with traditional touchline Winger width or defensive blocks.", "Xung đột với Winger thuần bám biên hoặc tuyến phòng ngự.");
                return (TraitFitLevel.Neutral, "Inside dribbling preference.", "Xu hướng đi bóng bó vào trong.");

            case TraitFlag.HugsLine:
                if (isWide && role.Code is "W" or "WB" or "CWB" or "WM" or "DW")
                    return (TraitFitLevel.Synergistic, "Maintains maximum pitch width for crosses & switches.", "Giữ biên cực rộng để kéo giãn đội hình & tạt bóng.");
                if (role.Code is "IF" or "IW" or "IWB" || isSt || isAmc || isCb || isDmOrCm)
                    return (TraitFitLevel.Conflict, "Prevents inside forwards/strikers/midfielders from occupying central zones.", "Cản trở bó vào trong; không phù hợp vị trí trung tâm hay ST.");
                return (TraitFitLevel.Neutral, "Touchline width.", "Bám sát đường biên.");

            case TraitFlag.PlacesShots:
                if (isSt || role.Code is "IF" or "SS" or "T" or "RMD" or "AM" || (role.Code is "MEZ" or "IW" && isAttackingRole))
                    return (TraitFitLevel.Synergistic, "Clinical corner placement inside the penalty area.", "Cứa lòng vào góc hiểm cực bén trong vòng cấm.");
                if (isCb || role.Code is "A" or "HB")
                    return (TraitFitLevel.Neutral, "Rarely takes shots in holding roles.", "Vai trò lùi sâu ít có cơ hội dứt điểm.");
                return (TraitFitLevel.Neutral, "Composed finishing placement.", "Dứt điểm đặt lòng chuẩn xác.");

            case TraitFlag.ShootsWithPower:
                if (isSpearheadSt || isTargetSt || isCompleteSt || isPressSt || role.Code is "SS" or "AM" or "IF" or "IW" or "MEZ")
                    return (TraitFitLevel.Synergistic, "Generates blistering velocity past keepers from half-chances.", "Sút bóng uy lực khuất phục thủ môn ở góc hẹp hoặc cự ly trung bình.");
                if (isCb || role.Code is "A" or "HB")
                    return (TraitFitLevel.Neutral, "Rarely shoots in defensive roles.", "Ít dứt điểm ở vai trò giữ chốt.");
                return (TraitFitLevel.Neutral, "High shot power.", "Dứt điểm thiên về lực sút mạnh.");

            case TraitFlag.CurlsBall:
                if (isSt && !isTargetSt || role.Code is "IF" or "IW" or "AP" or "WP" or "AM" or "T" or "MEZ" or "WB" or "CWB")
                    return (TraitFitLevel.Synergistic, "Enhances whipped crosses, curved through balls, and far-post finesses.", "Tăng độ xoáy cho cả cứa lòng lẫn tạt bóng vòng cung.");
                return (TraitFitLevel.Neutral, "Added curve on passes and shots.", "Tăng độ xoáy khi chuyền và sút.");

            case TraitFlag.TriesFirstTimeShots:
                if (isSt || role.Code is "SS" or "IF" or "RMD" or "AM")
                    return (TraitFitLevel.Synergistic, "Punishes cutbacks and rebounds before defenders recover.", "Dứt điểm một chạm kết liễu nhanh các pha căng ngang.");
                if (isCb || role.Code is "A" or "HB" or "DLP")
                    return (TraitFitLevel.Conflict, "Wastes possession with rushed long-range snaps.", "Dễ mất bóng vì sút vội từ tuyến dưới.");
                return (TraitFitLevel.Neutral, "Quick first-time finishing instinct.", "Sẵn sàng sút ngay khi bóng tới chân.");

            case TraitFlag.LikesToRoundKeeper or TraitFlag.LikesToLobKeeper:
                if (isSt && !isTargetSt || role.Code is "IF" or "SS" or "T" or "RMD")
                    return (TraitFitLevel.Synergistic, "Sharp 1v1 composure against rushing goalkeepers.", "Cực bén trong các pha đối mặt 1v1 thủ môn.");
                if (isCb || role.Code is "A" or "HB")
                    return (TraitFitLevel.Neutral, "Rarely gets 1v1 with keeper.", "Hiếm khi đối mặt thủ môn.");
                return (TraitFitLevel.Neutral, "Technical 1v1 finishing flair.", "Kỹ năng xử lý tinh tế khi đối mặt.");

            case TraitFlag.AttemptsOverheadKicks:
                if (isSt || role.Code is "IF" or "SS" or "RMD")
                    return (TraitFitLevel.Synergistic, "Turns awkward crosses into acrobatic goals.", "Tận dụng tốt các đường tạt bổng khó trong vòng cấm.");
                if (isCb)
                    return (TraitFitLevel.Conflict, "Too risky inside your own defensive box.", "Quá mạo hiểm nếu xử lý kiểu này gần vòng cấm nhà.");
                return (TraitFitLevel.Neutral, "Spectacular aerial flair.", "Ngẫu hứng dứt điểm trên không.");

            case TraitFlag.ShootsFromDistance:
                if (role.Code is "AM" or "MEZ" or "CM" or "AP" or "VOL" or "IF" or "IW" or "RPM" || (isLinkSt && role.Code != "DLF"))
                    return (TraitFitLevel.Synergistic, "Punishes deep low blocks when space closes inside the box.", "Phá vỡ khối thủ lùi sâu bằng những cú nã đại bác.");
                if (isCb || role.Code is "A" or "HB" or "P" || (isSt && role.Code == "P"))
                    return (TraitFitLevel.Conflict, "Wastes attacks shooting far out—Poachers/defenders belong in-role.", "Phí cơ hội lên bóng hoặc sai phạm vi dứt điểm của Poacher/Trung vệ.");
                return (TraitFitLevel.Neutral, "Tests keepers from range.", "Sẵn sàng sút xa khi có khoảng trống.");

            case TraitFlag.LooksForPassRatherThanAttemptingToScore:
                if (role.Code is "DLF" && role.Duty == RoleDuty.Support || role.Code is "F9" or "AP" or "EG" or "WP" or "DLP" or "REG")
                    return (TraitFitLevel.Synergistic, "Creates higher-xG tap-ins by feeding runners instead of forced shots.", "Ưu tiên dọn cỗ cho đồng đội dứt điểm ở góc thoáng hơn.");
                if (isSpearheadSt || role.Code is "SS" or "RMD" || (isTargetSt && role.Duty == RoleDuty.Attack) || (isPressSt && role.Duty == RoleDuty.Attack))
                    return (TraitFitLevel.Conflict, "Hesitates on golden chances—kills primary goalscorer ruthlessness.", "Xung đột nặng với tiền đạo săn bàn—hay chần chừ chuyền thay vì kết liễu.");
                return (TraitFitLevel.Neutral, "Unselfish final-third decision making.", "Chơi đồng đội, ưu tiên kiến tạo.");

            case TraitFlag.RunsWithBallOften:
            case TraitFlag.LikesToBeatOpponentRepeatedly:
            case TraitFlag.KnocksBallPastOpponent:
                if (isTargetSt)
                    return (TraitFitLevel.Conflict, "Target Forwards should lay off quickly rather than dribbling into packs.", "Tiền đạo mục tiêu nên làm tường nhanh thay vì ham rê dắt.");
                if (role.Code is "W" or "IF" or "IW" or "AF" or "CF" or "SSP" or "CWB" or "MEZ" or "T" or "FRP")
                    return (TraitFitLevel.Synergistic, "Breaks low blocks via 1v1 ball carrying.", "Xuyên phá khối thủ thấp nhờ đột phá 1v1.");
                if (isCb || role.Code is "A" or "HB" or "NCB" or "DLP")
                    return (TraitFitLevel.Conflict, "Excessive dribbling risks catastrophic turnovers in deep zones.", "Rê bóng nhiều ở chốt chặn dưới rất dễ mất bóng nguy hiểm.");
                return (TraitFitLevel.Neutral, "1v1 ball progression.", "Thích cầm bóng đột phá.");

            case TraitFlag.RunsWithBallRarely:
                if (role.Code is "DLP" or "A" or "HB" or "CD" or "NCB" or "EG" or "TF")
                    return (TraitFitLevel.Synergistic, "Moves the ball crisply with 1-2 touches, zero unnecessary risk.", "Chuyền nhanh ít chạm, giữ cấu trúc và làm tường gọn gàng.");
                if (role.Code is "W" or "IF" or "IW" or "CWB" or "AF" or "SSP" or "T")
                    return (TraitFitLevel.Conflict, "Limits dynamic 1v1 carrying expected in attacking/wide roles.", "Làm giảm độ đột biến khi cần đột phá.");
                return (TraitFitLevel.Neutral, "Pass-first habit.", "Ưu tiên chuyền thay vì rê.");

            case TraitFlag.PlaysOneTwos:
            case TraitFlag.PlaysWayOutOfTrouble:
                if (isPossessionPreset || isPressingPreset || isPlaymaker || isLinkSt || isCompleteSt || role.Code is "BPD" or "AM" or "SS" or "IW" or "IF")
                    return (TraitFitLevel.Synergistic, "Press-resistant quick combinations and wall passes.", "Thoát pressing và phối hợp bật nhả tam giác cực mượt.");
                return (TraitFitLevel.Neutral, "Clean combination play.", "Phối hợp nhóm tốt.");

            case TraitFlag.UsesOutsideOfBoot:
                if (isSt || isAmc || isWide || isPlaymaker)
                    return (TraitFitLevel.Synergistic, "Opens unexpected trivela passes and finishes without shifting onto weak foot.", "Vẩy má ngoài tạo góc chuyền/sút bất ngờ.");
                return (TraitFitLevel.Neutral, "Creative passing/shooting technique.", "Kỹ thuật xử lý má ngoài linh hoạt.");

            case TraitFlag.AvoidsUsingWeakerFoot:
                if (role.Code is "IF" or "IW")
                    return (TraitFitLevel.Neutral, "Fine when cutting onto dominant inside foot; slightly predictable.", "Chấp nhận được khi đá nghịch chân cắt vào trong.");
                if (isSt || isDmOrCm || isCb)
                    return (TraitFitLevel.Conflict, "Predictable finishing & restricted passing angles under pressing.", "Hạn chế góc dứt điểm và chuyền bóng khi bị ép chân thuận.");
                return (TraitFitLevel.Conflict, "Limits passing angles under heavy pressing.", "Bị hạn chế góc chuyền khi đối phương ép sát.");

            case TraitFlag.AttemptsToDevelopWeakerFoot:
                if (isSt || isAmc || isDmOrCm || isPlaymaker)
                    return (TraitFitLevel.Synergistic, "Great mindset—improves two-footed finishing and press resistance.", "Tư duy phát triển tốt giúp sút và chuyền bằng cả hai chân.");
                return (TraitFitLevel.Neutral, "Gradually widens weak-foot reliability.", "Chủ động hoàn thiện chân không thuận.");

            case TraitFlag.ArguesWithOfficials:
            case TraitFlag.WindsUpOpponents:
                return (TraitFitLevel.Conflict, "High disciplinary risk (yellow/red cards and bans).", "Rủi ro thẻ phạt & án treo giò cao.");

            case TraitFlag.TriesLongRangePasses:
            case TraitFlag.SwitchesBallToOtherFlank:
                if (role.Code is "DLP" or "BPD" or "REG" or "WB" or "FB" or "AP" or "WP" or "CM")
                    return (TraitFitLevel.Synergistic, "Unlocks weak-side overloads with diagonal switches & counter launches.", "Mở biên nhanh bằng những đường chuyền vượt tuyến chuẩn xác.");
                if (isSpearheadSt || role.Code == "P")
                    return (TraitFitLevel.Neutral, "Strikers rarely dictate long switches.", "Tiền đạo cắm ít khi tung đường chuyển dài.");
                return (TraitFitLevel.Neutral, "Long distribution.", "Chủ động phất dài đổi cánh.");

            case TraitFlag.HitsFreeKicksWithPower or TraitFlag.TriesLongRangeFreeKicks:
                if (isSt || isAmc || isDmOrCm || isWide)
                    return (TraitFitLevel.Neutral, "Set-piece option—effectiveness depends on Free Kicks & Long Shots.", "Phương án đá phạt—hiệu quả tùy chỉ số Đá phạt & Sút xa.");
                return (TraitFitLevel.Neutral, "Long-range dead-ball habit.", "Thường chọn sút thẳng ở cự ly đá phạt.");

            case TraitFlag.PossessesLongFlatThrow:
                if (slot is PositionSlot.DefenderLeft or PositionSlot.DefenderRight or PositionSlot.WingBackLeft or PositionSlot.WingBackRight or PositionSlot.MidfielderLeft or PositionSlot.MidfielderRight)
                    return (TraitFitLevel.Synergistic, "Turns touchline throws in final third into dangerous set-pieces.", "Biến ném biên ở 1/3 cuối sân thành vũ khí cố định lợi hại cho hậu vệ biên.");
                if (isSt || isCb)
                    return (TraitFitLevel.Neutral, "Normally wide players take throws while ST/DC attack the box.", "Thường để hậu vệ biên ném còn ST/DC vào vòng cấm đón bóng.");
                return (TraitFitLevel.Neutral, "Useful long throw-in weapon.", "Vũ khí ném biên xa uy lực.");

            case TraitFlag.GetsCrowdGoing:
                return (TraitFitLevel.Neutral, "Positive mentality boost during key home moments.", "Khích lệ tinh thần đội và khán giả sân nhà.");

            case TraitFlag.LikesToBeatOffsideTrap:
                if (isSpearheadSt || isPressSt || isCompleteSt || role.Code is "IF" or "RMD")
                    return (TraitFitLevel.Synergistic, "Times runs onto the last defender's shoulder to spring through on goal.", "Căn nhịp phá bẫy việt vị cực bén cho mũi nhọn tốc độ.");
                if (isCb || role.Code is "A" or "HB" or "DLP" or "DLF" or "F9")
                    return (TraitFitLevel.Conflict, "Clashes with deep-lying buildup or defensive holding positioning.", "Xung đột nhiệm vụ lùi sâu làm bóng hoặc giữ chốt phòng ngự.");
                return (TraitFitLevel.Neutral, "Looks to time runs behind defensive high lines.", "Chủ động rình rập thoát xuống sau lưng hàng thủ.");

            case TraitFlag.PlaysWithBackToGoal:
                if (isTargetSt || (isLinkSt && role.Code == "DLF"))
                    return (TraitFitLevel.Synergistic, "Shields the ball upfield and brings runners into play effectively.", "Tì đè quay lưng làm tường cực tốt cho đồng đội băng lên.");
                if (isSpearheadSt || role.Code is "W" or "WB" or "CWB" or "IF" or "RMD")
                    return (TraitFitLevel.Conflict, "Slows forward turns and breaks vertical runs behind defences.", "Làm chậm nhịp xoay người dứt điểm và bứt tốc sau lưng hàng thủ.");
                return (TraitFitLevel.Neutral, "Hold-up link play under pressure.", "Ưu tiên giữ bóng làm tường.");

            case TraitFlag.DoesNotMoveIntoChannels:
                if (role.Code is "P" or "TF")
                    return (TraitFitLevel.Synergistic, "Keeps striker locked between the goalposts as central focal point.", "Giữ vị trí cắm trung tâm, luôn túc trực trong vòng cấm.");
                if (role.Code is "AF" or "CF" or "PF" or "MEZ" or "SS")
                    return (TraitFitLevel.Conflict, "Prevents drifting into half-spaces expected of mobile forwards/Mezzalas.", "Hạn chế khả năng dạt nách tìm khoảng trống của vai trò cơ động.");
                return (TraitFitLevel.Neutral, "Stays central rather than drifting wide.", "Ít dạt biên, giữ trục trung tâm.");

            case TraitFlag.UsesLongThrowToStartCounterAttacks:
            case TraitFlag.PlaysBallWithFeet:
                return (TraitFitLevel.Conflict, "Goalkeeper-only distribution trait—no benefit for outfield players.", "Trait chuyên biệt cho Thủ môn, không hợp cầu thủ tuyến trên.");

            case TraitFlag.RefrainsFromTakingLongShots:
                if (isCb || role.Code is "A" or "HB" or "P" or "CD" or "NCB" or "BPD")
                    return (TraitFitLevel.Synergistic, "Prevents low-xG speculative blasts and keeps attacks patient.", "Giữ kỷ luật, tránh sút xa cầu may làm mất nhịp lên bóng.");
                if (role.Code is "AM" or "AP" or "MEZ" or "RPM")
                    return (TraitFitLevel.Conflict, "May pass up open 20-yard shooting lanes outside deep blocks.", "Có thể bỏ lỡ cơ hội nã đại bác khi gặp khối thủ lùi sâu.");
                return (TraitFitLevel.Neutral, "Prefers working closer before shooting.", "Ưu tiên đưa bóng áp sát vòng cấm trước khi sút.");

            case TraitFlag.CrossesEarly:
                if (isWide && role.Code is "FB" or "WB" or "CWB" or "W" or "WM")
                    return (TraitFitLevel.Synergistic, "Whips early deliveries into channels before opposition defence sets.", "Tạt sớm ngay khi có góc mở, cực hợp tấn công chuyển trạng thái.");
                if (isCb || isSt || isAmc)
                    return (TraitFitLevel.Conflict, "Central zone players rarely benefit from rushing wide early crosses.", "Cầu thủ trục giữa ít có góc tạt sớm hiệu quả.");
                return (TraitFitLevel.Neutral, "Early delivery from wide areas.", "Tích cực tạt bóng sớm từ biên.");

            case TraitFlag.LikesBallPlayedIntoFeet:
                if (isLinkSt || isPlaymaker || role.Code is "AM" or "IW" or "IF")
                    return (TraitFitLevel.Synergistic, "Receives crisp passes into feet to combine or turn inside tight pockets.", "Nhận bóng thẳng vào chân rất hợp lối chơi phối hợp kiểm soát.");
                if (isSpearheadSt || role.Code == "RMD")
                    return (TraitFitLevel.Conflict, "Reduces hunger for through-balls into space behind the back line.", "Làm giảm xu hướng bứt tốc đón chọc khe sau lưng hậu vệ.");
                return (TraitFitLevel.Neutral, "Shows to feet rather than space.", "Thích nhận bóng sệt vào chân.");

            case TraitFlag.TriesTricks:
                if (role.Code is "W" or "IF" or "IW" or "T" or "AM" or "SS" or "CF")
                    return (TraitFitLevel.Synergistic, "Adds unpredictable 1v1 flair to unlock compact low blocks.", "Tăng độ đột biến 1v1 để khoan phá hàng thủ dày đặc.");
                if (isCb || role.Code is "A" or "HB" or "NCB")
                    return (TraitFitLevel.Conflict, "Unnecessary showboating in deep defensive zones risks turnover goals.", "Quá mạo hiểm khi biểu diễn kỹ thuật ở chốt chặn tuyến dưới.");
                return (TraitFitLevel.Neutral, "High-flair skill moves.", "Hay sử dụng động tác kỹ thuật.");

            case TraitFlag.DwellsOnBall:
                if (isFastCounter || isCb || isSpearheadSt || role.Code is "A" or "HB")
                    return (TraitFitLevel.Conflict, "Delays release—raises dispossession risk under high pressing.", "Giữ bóng quá lâu dễ làm lỡ nhịp phản công và bị cướp bóng.");
                return (TraitFitLevel.Neutral, "Slows release to hold possession.", "Giữ bóng đợi phương án chuyền.");

            case TraitFlag.MovesBallToRightFootBeforeDribbleAttempt:
            case TraitFlag.MovesBallToLeftFootBeforeDribbleAttempt:
            case TraitFlag.DemandsToTakeFreeKicks:
            case TraitFlag.DemandsToTakePenalties:
            case TraitFlag.PlayFootballForAsLongAsPossible:
                return (TraitFitLevel.Neutral, "Personal technical/career habit.", "Thói quen kỹ thuật / nghề nghiệp cá nhân.");

            default:
                return (TraitFitLevel.Neutral, "Situational tactical habit.", "Thói quen thi đấu tùy tình huống.");
        }
    }
}
