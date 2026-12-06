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
    string ReasonVi,
    int FitScore = 50);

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
    string? AttrNoteVi = null,
    int FitScore = 50,
    bool DemotedByAttributes = false,
    string? StyleNoteEn = null,
    string? StyleNoteVi = null);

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

/// <summary>Analyzes all 63 Player Traits against tactical slot, role duty, preset, mentality, and actual player attributes.</summary>
public static class TraitFitEngine
{
    readonly record struct AttributeFitResult(int ScoreDelta, TraitFitLevel? OverrideFit, bool Demoted, string? NoteEn, string? NoteVi);

    readonly record struct StyleFitResult(int ScoreDelta, TraitFitLevel? OverrideFit, string? NoteEn, string? NoteVi);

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
        TacticalPresetKind preset = TacticalPresetKind.Balanced,
        TeamMentality mentality = TeamMentality.Balanced)
    {
        var owned = player.OwnedTraits();
        if (owned.Count == 0)
            return new TraitAuditReport([], 0, 0, 0);

        bool hasAttrs = HasPopulatedAttributes(player);
        var evals = new List<TraitEvaluation>(owned.Count);
        int syn = 0, neu = 0, con = 0;

        foreach (var trait in owned)
        {
            var r = EvaluateSingleTrait(player, trait, slot, role, preset, mentality, hasAttrs);
            if (r.Fit == TraitFitLevel.Synergistic) syn++;
            else if (r.Fit == TraitFitLevel.Conflict) con++;
            else neu++;
            string reasonEn = r.ReasonEn;
            string reasonVi = r.ReasonVi;
            if (r.DemotedByAttributes && !string.IsNullOrEmpty(r.AttrNoteEn))
                reasonEn = $"{reasonEn} · {r.AttrNoteEn}";
            if (r.DemotedByAttributes && !string.IsNullOrEmpty(r.AttrNoteVi))
                reasonVi = $"{reasonVi} · {r.AttrNoteVi}";
            evals.Add(new TraitEvaluation(trait, r.NameEn, r.NameVi, r.Fit, reasonEn, reasonVi, r.FitScore));
        }

        evals.Sort((a, b) =>
        {
            int c = OrderPriority(a.Fit).CompareTo(OrderPriority(b.Fit));
            return c != 0 ? c : b.FitScore.CompareTo(a.FitScore);
        });
        return new TraitAuditReport(evals, syn, neu, con);
    }

    public static IReadOnlyList<TraitRecommendation> EvaluateAllTraits(
        PlayerEntity player,
        PositionSlot slot,
        RoleDefinition role,
        TacticalPresetKind preset = TacticalPresetKind.Balanced,
        TeamMentality mentality = TeamMentality.Balanced)
    {
        bool hasAttrs = HasPopulatedAttributes(player);
        var recs = new List<TraitRecommendation>(EnumCatalog.AllTraits.Count);
        foreach (TraitFlag trait in EnumCatalog.AllTraits)
        {
            recs.Add(EvaluateSingleTrait(player, trait, slot, role, preset, mentality, hasAttrs));
        }

        recs.Sort((a, b) =>
        {
            int c = FitSortOrder(a.Fit).CompareTo(FitSortOrder(b.Fit));
            if (c != 0) return c;
            int s = b.FitScore.CompareTo(a.FitScore);
            if (s != 0) return s;
            if (a.IsOwned != b.IsOwned) return b.IsOwned.CompareTo(a.IsOwned);
            return string.Compare(a.NameEn, b.NameEn, StringComparison.Ordinal);
        });
        return recs;
    }

    static TraitRecommendation EvaluateSingleTrait(
        PlayerEntity player,
        TraitFlag trait,
        PositionSlot slot,
        RoleDefinition role,
        TacticalPresetKind preset,
        TeamMentality mentality,
        bool hasAttrs)
    {
        var (en, vi) = EnumCatalog.TraitName(trait);
        var (baseFit, reasonEn, reasonVi) = Classify(trait, slot, role, preset);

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

        var attrRes = hasAttrs
            ? EvaluateAttributeFit(player, trait, slot, baseFit)
            : default;

        var styleRes = EvaluateTacticalStyle(trait, slot, role, preset, mentality, baseFit);

        TraitFitLevel fit = baseFit;
        bool demoted = false;

        // Style modifier adjusts fit before attribute gates (never promotes inherent slot conflicts like GK/wrong-flank)
        if (styleRes.OverrideFit is { } styleOverride)
        {
            if (styleOverride == TraitFitLevel.Conflict)
                fit = TraitFitLevel.Conflict;
            else if (styleOverride == TraitFitLevel.Neutral && fit == TraitFitLevel.Synergistic)
                fit = TraitFitLevel.Neutral;
            else if (styleOverride == TraitFitLevel.Synergistic && fit == TraitFitLevel.Neutral)
                fit = TraitFitLevel.Synergistic;
        }

        // Player attribute gate overrides (weak core attributes block/demote incompatible recommendations)
        var preAttrFit = fit;
        if (attrRes.OverrideFit is { } attrOverride)
        {
            if (attrOverride == TraitFitLevel.Conflict)
                fit = TraitFitLevel.Conflict;
            else if (attrOverride == TraitFitLevel.Neutral && fit == TraitFitLevel.Synergistic)
                fit = TraitFitLevel.Neutral;
        }
        demoted = attrRes.Demoted && fit != preAttrFit;

        int baseScore = fit switch
        {
            TraitFitLevel.Synergistic => 74,
            TraitFitLevel.Neutral => 46,
            _ => 16,
        };
        int fitScore = Math.Clamp(baseScore + attrRes.ScoreDelta + styleRes.ScoreDelta + (demoted ? -8 : 0), 0, 99);

        return new TraitRecommendation(
            trait,
            en,
            vi,
            CategoryOf(trait),
            fit,
            reasonEn,
            reasonVi,
            isOwned,
            clash,
            attrRes.NoteEn,
            attrRes.NoteVi,
            fitScore,
            demoted,
            styleRes.NoteEn,
            styleRes.NoteVi);
    }

    static bool HasPopulatedAttributes(PlayerEntity player)
    {
        for (int i = 0; i < player.Attributes.Length; i++)
        {
            if (player.Attributes[i] > 0)
                return true;
        }
        return false;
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

    static AttributeFitResult EvaluateAttributeFit(
        PlayerEntity player,
        TraitFlag trait,
        PositionSlot slot,
        TraitFitLevel baseFit)
    {
        double Avg(params Attr[] attrs)
        {
            int sum = 0;
            foreach (var a in attrs) sum += player.GetAttr(a);
            return (double)sum / attrs.Length;
        }
        int Delta(double avg, double baseline = 12.5) =>
            (int)Math.Clamp(Math.Round((avg - baseline) * 3.0), -18, 18);

        int lf = player.GetAttr(Attr.LeftFoot);
        int rf = player.GetAttr(Attr.RightFoot);
        bool hasFootData = lf > 0 && rf > 0;
        bool isLeftFlank = slot is PositionSlot.DefenderLeft or PositionSlot.WingBackLeft or PositionSlot.MidfielderLeft or PositionSlot.AttackingMidLeft;
        bool isRightFlank = slot is PositionSlot.DefenderRight or PositionSlot.WingBackRight or PositionSlot.MidfielderRight or PositionSlot.AttackingMidRight;

        // Inherent slot/GK/outfield mismatch keeps focus on positional conflict
        if (baseFit == TraitFitLevel.Conflict)
            return default;

        switch (trait)
        {
            case TraitFlag.PossessesLongFlatThrow:
            {
                int lt = player.GetAttr(Attr.LongThrows);
                int d = Delta(lt, 13.0);
                if (lt < 13)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Long Throws {lt}/20 (needs ≥13)", $"Ném biên dài chỉ {lt}/20 (cần ≥13)");
                if (lt >= 15)
                    return new(d + 4, null, false, $"Backed by Long Throws {lt}/20", $"Ném biên dài {lt}/20 phát huy tối đa");
                return new(d, null, false, $"Long Throws {lt}/20", $"Ném biên dài {lt}/20");
            }

            case TraitFlag.CrossesEarly:
            {
                int cr = player.GetAttr(Attr.Crossing);
                int tech = player.GetAttr(Attr.Technique);
                int flankFoot = isLeftFlank ? lf : isRightFlank ? rf : Math.Max(lf, rf);
                int d = Delta((cr * 2.0 + tech) / 3.0, 12.5) + (hasFootData && flankFoot >= 15 ? 4 : 0);
                if (cr < 11)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Crossing {cr}/20 too low for early crosses", $"Tạt bóng {cr}/20 còn thấp để tạt sớm");
                if (cr >= 14)
                    return new(d, null, false, $"Strong Crossing {cr}/20", $"Chỉ số Tạt bóng {cr}/20 rất tốt để tạt sớm");
                return new(d, null, false, null, null);
            }

            case TraitFlag.TriesLongRangePasses:
            case TraitFlag.SwitchesBallToOtherFlank:
            {
                int pas = player.GetAttr(Attr.Passing);
                int vis = player.GetAttr(Attr.Vision);
                double avg = Avg(Attr.Passing, Attr.Vision, Attr.Technique);
                int d = Delta(avg, 12.5);
                if (pas < 11 || vis < 10 || avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Passing {pas}/Vision {vis} too low for long switches", $"Chuyền {pas}/Tầm nhìn {vis} còn yếu để phất dài");
                if (pas >= 14 && vis >= 14)
                    return new(d, null, false, $"Elite Passing {pas} & Vision {vis}", $"Chuyền {pas} & Tầm nhìn {vis} rất chuẩn xác");
                return new(d, null, false, null, null);
            }

            case TraitFlag.TriesKillerBallsOften:
            {
                int vis = player.GetAttr(Attr.Vision);
                int pas = player.GetAttr(Attr.Passing);
                double avg = Avg(Attr.Vision, Attr.Passing, Attr.Decisions);
                int d = Delta(avg, 12.5);
                if (vis < 11 || avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Vision {vis}/Passing {pas} limits through balls", $"Tầm nhìn {vis}/Chuyền {pas} chưa đủ sắc để chọc khe");
                if (vis >= 14 && pas >= 14)
                    return new(d, null, false, $"Elite Vision {vis} & Passing {pas}", $"Tầm nhìn {vis} & Chuyền {pas} cực hợp chọc khe");
                return new(d, null, false, null, null);
            }

            case TraitFlag.PlaysOneTwos:
            {
                double avg = Avg(Attr.Passing, Attr.FirstTouch, Attr.OffTheBall, Attr.Decisions);
                int d = Delta(avg, 12.0);
                if (avg < 11.0)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Low Passing/First Touch/Off the Ball for one-twos", "Chuyền/Bước một/Chạy chỗ chưa đủ mượt để bật nhả");
                if (avg >= 14.5)
                    return new(d, null, false, "Crisp combination attributes", "Chuyền, Bước một & Chạy chỗ cao bật nhả rất mượt");
                return new(d, null, false, null, null);
            }

            case TraitFlag.PlaysWayOutOfTrouble:
            {
                int comp = player.GetAttr(Attr.Composure);
                int dec = player.GetAttr(Attr.Decisions);
                double avg = Avg(Attr.Composure, Attr.FirstTouch, Attr.Decisions, Attr.Technique);
                int d = Delta(avg, 12.5);
                if (comp <= 8 || dec <= 8)
                    return new(d - 6, TraitFitLevel.Conflict, true,
                        $"Low Composure {comp}/Decisions {dec} risks turnovers", $"Bình tĩnh {comp}/Quyết định {dec} thấp — dễ mất bóng nguy hiểm");
                if (avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Composure & First Touch under press", "Cần Bình tĩnh & Bước một cao hơn để thoát pressing");
                if (avg >= 14.5)
                    return new(d, null, false, $"Calm Composure {comp} under press", $"Bình tĩnh {comp} & Kỹ thuật cao thoát pressing rất tốt");
                return new(d, null, false, null, null);
            }

            case TraitFlag.DictatesTempo:
            {
                double avg = Avg(Attr.Decisions, Attr.Composure, Attr.Passing, Attr.Vision);
                int d = Delta(avg, 12.5);
                if (avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Decisions & Composure to dictate tempo", "Quyết định & Bình tĩnh chưa đủ để cầm nhịp");
                if (avg >= 14.5)
                    return new(d, null, false, "Elite mental & passing control", "Tư duy & Chuyền bóng đẳng cấp để điều phối nhịp");
                return new(d, null, false, null, null);
            }

            case TraitFlag.PlaysShortSimplePasses:
            {
                double avg = Avg(Attr.Passing, Attr.Decisions, Attr.FirstTouch);
                return new(Delta(avg, 12.0), null, false,
                    avg >= 14 ? "Clean short passing & Decisions" : null,
                    avg >= 14 ? "Chuyền & Quyết định tốt giữ nhịp an toàn" : null);
            }

            case TraitFlag.UsesOutsideOfBoot:
            {
                int tech = player.GetAttr(Attr.Technique);
                int flair = player.GetAttr(Attr.Flair);
                int footBonus = hasFootData && Math.Min(lf, rf) <= 11 && tech >= 13 ? 5 : 0;
                int d = Delta((tech + flair) / 2.0, 12.5) + footBonus;
                if (tech < 12 && flair < 12)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Technique {tech}/Flair {flair} low for outside-of-boot", $"Kỹ thuật {tech}/Ngẫu hứng {flair} chưa đủ vẩy má ngoài");
                if (footBonus > 0)
                    return new(d, null, false, $"Technique {tech}/20 compensates for weak foot", $"Kỹ thuật {tech}/20 bù đắp tốt cho chân không thuận");
                return new(d, null, false, null, null);
            }

            case TraitFlag.RunsWithBallDownLeft:
            case TraitFlag.RunsWithBallDownRight:
            case TraitFlag.RunsWithBallThroughCentre:
            case TraitFlag.RunsWithBallOften:
            case TraitFlag.LikesToBeatOpponentRepeatedly:
            {
                int drib = player.GetAttr(Attr.Dribbling);
                double avg = Avg(Attr.Dribbling, Attr.Pace, Attr.Acceleration, Attr.Agility);
                int d = Delta(avg, 12.5);
                if (drib < 11 || avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Dribbling {drib}/Pace avg {avg:0.0} too low for frequent carrying", $"Rê bóng {drib}/Tốc độ chưa đủ tốt để dốc bóng nhiều");
                if (avg >= 14.5)
                    return new(d, null, false, $"High Dribbling {drib} & Carrying burst", $"Rê bóng {drib} & tốc độ cao rất hợp cầm bóng đột phá");
                return new(d, null, false, null, null);
            }

            case TraitFlag.KnocksBallPastOpponent:
            {
                int pace = player.GetAttr(Attr.Pace);
                int acc = player.GetAttr(Attr.Acceleration);
                double avg = (pace + acc) / 2.0;
                int d = Delta(avg, 13.0);
                if (pace < 13 && acc < 13)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Pace {pace}/Accel {acc} below speed threshold", $"Tốc độ {pace}/Tăng tốc {acc} chưa đủ bứt phá đẩy bóng");
                if (avg >= 14.5)
                    return new(d, null, false, "Explosive Pace/Accel synergy", "Tốc độ & Tăng tốc cao rất hợp đẩy bóng");
                return new(d, null, false, null, null);
            }

            case TraitFlag.BringsBallOutOfDefence:
            {
                int drib = player.GetAttr(Attr.Dribbling);
                double avg = Avg(Attr.Dribbling, Attr.Composure, Attr.Passing);
                int d = Delta(avg, 12.0);
                if (drib < 10 || avg < 11.0)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Dribbling/Composure to carry out of defence", "Rê bóng & Bình tĩnh còn thấp để dẫn bóng tuyến dưới");
                return new(d, null, false, null, null);
            }

            case TraitFlag.GetsForwardWheneverPossible:
            {
                int stam = player.GetAttr(Attr.Stamina);
                int pace = player.GetAttr(Attr.Pace);
                double avg = Avg(Attr.Stamina, Attr.WorkRate, Attr.OffTheBall, Attr.Pace);
                int d = Delta(avg, 12.5);
                if (stam < 10 && pace < 10)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Low Stamina {stam}/Pace {pace} for relentless overlaps", $"Thể lực {stam}/Tốc độ {pace} thấp, khó dâng cao liên tục");
                if (avg >= 14.5)
                    return new(d, null, false, $"Engine Stamina {stam} & Off the Ball support overlaps", $"Thể lực {stam} & Chạy chỗ tốt hỗ trợ dâng cao hiệu quả");
                return new(d, null, false, null, null);
            }

            case TraitFlag.GetsIntoOppositionArea:
            case TraitFlag.ArrivesLateInOppositionArea:
            {
                int otb = player.GetAttr(Attr.OffTheBall);
                double avg = Avg(Attr.OffTheBall, Attr.Anticipation, Attr.Finishing);
                int d = Delta(avg, 12.0);
                if (otb < 11)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Off the Ball {otb}/20 low for box runs", $"Di chuyển không bóng {otb}/20 thấp cho xâm nhập vòng cấm");
                return new(d, null, false, null, null);
            }

            case TraitFlag.MovesIntoChannels:
            {
                double avg = Avg(Attr.OffTheBall, Attr.Pace, Attr.Acceleration, Attr.WorkRate);
                int d = Delta(avg, 12.0);
                if (avg < 11.0)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Off the Ball/Pace to stretch channels", "Chạy chỗ & Tốc độ còn hạn chế để dạt nách");
                return new(d, null, false, null, null);
            }

            case TraitFlag.LikesToBeatOffsideTrap:
            {
                int otb = player.GetAttr(Attr.OffTheBall);
                double avg = Avg(Attr.OffTheBall, Attr.Anticipation, Attr.Pace);
                int d = Delta(avg, 12.5);
                if (otb < 11 || avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Off the Ball, Anticipation & Pace", "Chạy chỗ, Phán đoán & Tốc độ còn thấp để phá bẫy việt vị");
                if (avg >= 14.0)
                    return new(d, null, false, "Elite Off the Ball, Anticipation & Pace", "Chạy chỗ, Phán đoán & Tốc độ cực hợp phá bẫy");
                return new(d, null, false, null, null);
            }

            case TraitFlag.PlaysWithBackToGoal:
            {
                int str = player.GetAttr(Attr.Strength);
                int bal = player.GetAttr(Attr.Balance);
                double avg = Avg(Attr.Strength, Attr.Balance, Attr.FirstTouch);
                int d = Delta(avg, 12.5);
                if (str < 12 && bal < 12)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Strength {str}/Balance {bal} too light for hold-up play", $"Sức mạnh {str}/Thăng bằng {bal} yếu để tì đè làm tường");
                return new(d, null, false, null, null);
            }

            case TraitFlag.PlacesShots:
            {
                int fin = player.GetAttr(Attr.Finishing);
                double avg = Avg(Attr.Finishing, Attr.Composure, Attr.Technique);
                int d = Delta(avg, 12.5);
                if (fin < 11 || avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Finishing & Composure too low for placed shots", "Dứt điểm & Bình tĩnh còn thấp để đặt lòng hiểm");
                if (avg >= 14.0)
                    return new(d, null, false, "Supported by high Finishing/Composure", "Chỉ số Dứt điểm & Bình tĩnh cao rất hợp");
                return new(d, null, false, null, null);
            }

            case TraitFlag.ShootsWithPower:
            {
                int fin = player.GetAttr(Attr.Finishing);
                int ls = player.GetAttr(Attr.LongShots);
                double avg = Avg(Attr.Finishing, Attr.LongShots, Attr.Strength);
                int d = Delta(avg, 12.0);
                if (fin < 10 && ls < 11)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Low Finishing/Long Shots for power shots", "Dứt điểm & Sút xa còn thấp");
                return new(d, null, false, null, null);
            }

            case TraitFlag.CurlsBall:
            {
                int tech = player.GetAttr(Attr.Technique);
                double avg = Avg(Attr.Technique, Attr.Flair, Attr.Crossing, Attr.Finishing);
                int d = Delta(avg, 12.0);
                if (tech < 12)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Technique {tech}/20 low for curling ball", $"Kỹ thuật {tech}/20 còn hạn chế để cứa bóng xoáy");
                return new(d, null, false, null, null);
            }

            case TraitFlag.TriesFirstTimeShots:
            {
                double avg = Avg(Attr.Finishing, Attr.Anticipation, Attr.FirstTouch, Attr.Composure);
                int d = Delta(avg, 12.5);
                if (avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs sharper First Touch & Finishing for 1-touch shots", "Bước một & Dứt điểm chưa đủ bén để sút 1 chạm");
                return new(d, null, false, null, null);
            }

            case TraitFlag.LikesToRoundKeeper:
            case TraitFlag.LikesToLobKeeper:
            {
                double avg = Avg(Attr.Composure, Attr.Technique, Attr.Finishing);
                int d = Delta(avg, 12.5);
                if (avg < 11.5)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Composure & Technique for 1v1 keeper finishes", "Bình tĩnh & Kỹ thuật chưa đủ cao để qua/lốp thủ môn");
                return new(d, null, false, null, null);
            }

            case TraitFlag.AttemptsOverheadKicks:
            {
                int agi = player.GetAttr(Attr.Agility);
                int flair = player.GetAttr(Attr.Flair);
                int d = Delta((agi + flair) / 2.0, 12.5);
                if (agi < 12 || flair < 12)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Low Agility/Flair for acrobatic finishes", "Khéo léo/Ngẫu hứng còn thấp để móc bóng");
                return new(d, null, false, null, null);
            }

            case TraitFlag.ShootsFromDistance:
            {
                int ls = player.GetAttr(Attr.LongShots);
                int tech = player.GetAttr(Attr.Technique);
                int d = Delta((ls * 2.0 + tech) / 3.0, 12.5);
                if (ls <= 8)
                    return new(d - 6, TraitFitLevel.Conflict, true,
                        $"Long Shots {ls}/20 wastes possessions", $"Sút xa chỉ {ls}/20 — dễ phí bóng khi bắn xa");
                if (ls < 12)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Long Shots {ls}/20 below ideal threshold", $"Chỉ số Sút xa {ls}/20 chưa đủ uy lực");
                if (ls >= 14 && tech >= 13)
                    return new(d, null, false, $"Strong Long Shots {ls} & Technique {tech}", $"Sút xa {ls} & Kỹ thuật {tech} rất tốt");
                return new(d, null, false, null, null);
            }

            case TraitFlag.TriesTricks:
            {
                int flair = player.GetAttr(Attr.Flair);
                int drib = player.GetAttr(Attr.Dribbling);
                int d = Delta((flair + drib) / 2.0, 12.5);
                if (flair <= 8 || drib <= 8)
                    return new(d - 6, TraitFitLevel.Conflict, true,
                        $"Flair {flair}/Dribbling {drib} too weak for tricks", $"Ngẫu hứng {flair}/Rê bóng {drib} yếu — dễ mất bóng khi làm màu");
                if (flair < 12 || drib < 12)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Needs higher Flair & Dribbling", "Ngẫu hứng & Rê bóng còn thấp");
                if (flair >= 14 && drib >= 14)
                    return new(d, null, false, $"High Flair {flair} & Dribbling {drib}", $"Ngẫu hứng {flair} & Rê bóng {drib} tạo đột biến");
                return new(d, null, false, null, null);
            }

            case TraitFlag.DivesIntoTackles:
            {
                int tack = player.GetAttr(Attr.Tackling);
                int dec = player.GetAttr(Attr.Decisions);
                double avg = Avg(Attr.Tackling, Attr.Decisions, Attr.Anticipation);
                int d = Delta(avg, 12.5);
                if (tack <= 9 || dec <= 9)
                    return new(d - 6, TraitFitLevel.Conflict, true,
                        $"Tackling {tack}/Decisions {dec} risks cards & fouls", $"Tắc bóng {tack}/Quyết định {dec} thấp — xoạc liều dễ ăn thẻ");
                return new(d, null, false, null, null);
            }

            case TraitFlag.DoesNotDiveIntoTackles:
            {
                if (slot == PositionSlot.Goalkeeper)
                {
                    double gkAvg = Avg(Attr.Positioning, Attr.Concentration, Attr.Decisions);
                    return new(Delta(gkAvg, 12.0), null, false,
                        gkAvg >= 14 ? $"Calm GK Positioning {player.GetAttr(Attr.Positioning)} & Decisions" : null,
                        gkAvg >= 14 ? $"Chọn vị trí {player.GetAttr(Attr.Positioning)} & Quyết định tốt khi xử lý ngoài vòng cấm" : null);
                }
                double avg = Avg(Attr.Positioning, Attr.Tackling, Attr.Concentration);
                return new(Delta(avg, 12.0), null, false,
                    avg >= 14 ? $"Smart Positioning {player.GetAttr(Attr.Positioning)} & Tackling backing" : null,
                    avg >= 14 ? $"Chọn vị trí {player.GetAttr(Attr.Positioning)} & Tắc bóng tốt để giữ cự ly" : null);
            }

            case TraitFlag.MarksOpponentTightly:
            {
                int mark = player.GetAttr(Attr.Marking);
                double avg = Avg(Attr.Marking, Attr.Positioning, Attr.Concentration);
                int d = Delta(avg, 12.0);
                if (mark < 11)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Marking {mark}/20 low for tight marking", $"Kèm người chỉ {mark}/20, khó đeo bám chặt");
                if (avg >= 14)
                    return new(d, null, false, $"Sharp Marking {mark} & Positioning", $"Kèm người {mark} & Chọn vị trí rất chắc");
                return new(d, null, false, null, null);
            }

            case TraitFlag.LikesBallPlayedIntoFeet:
            {
                int ft = player.GetAttr(Attr.FirstTouch);
                double avg = Avg(Attr.FirstTouch, Attr.Technique, Attr.Balance);
                int d = Delta(avg, 12.0);
                if (ft < 11)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"First Touch {ft}/20 too loose for tight feet service", $"Bước một {ft}/20 chưa đủ gọn để đỡ bóng sệt");
                return new(d, null, false, null, null);
            }

            case TraitFlag.UsesLongThrowToStartCounterAttacks:
            {
                int thr = player.GetAttr(Attr.Throwing);
                int d = Delta(thr, 12.5);
                if (thr < 11)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Low GK Throwing {thr}/20", $"Ném bóng TM chỉ {thr}/20");
                if (thr >= 14)
                    return new(d, null, false, $"High GK Throwing {thr}/20 backs counters", $"Ném bóng TM {thr}/20, phát động phản công rất chuẩn");
                return new(d, null, false, null, null);
            }

            case TraitFlag.PlaysBallWithFeet:
            {
                int ft = player.GetAttr(Attr.FirstTouch);
                int pas = player.GetAttr(Attr.Passing);
                double avg = Avg(Attr.FirstTouch, Attr.Passing, Attr.Kicking, Attr.Composure);
                int d = Delta(avg, 11.5);
                if (ft < 10 && pas < 10)
                    return new(d, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        "Risky First Touch & Passing for sweeping/buildup", "Bước một & Chuyền bóng còn hạn chế");
                if (avg >= 13.5)
                    return new(d, null, false, "Calm First Touch, Passing & Kicking", "Bước một, Chuyền & Phát bóng tốt");
                return new(d, null, false, null, null);
            }

            case TraitFlag.DemandsToTakeFreeKicks:
            {
                int fk = player.GetAttr(Attr.FreeKicks);
                int d = Delta(fk, 13.0);
                if (fk <= 9)
                    return new(d - 6, TraitFitLevel.Conflict, true,
                        $"Low Free Kick Taking ({fk}/20)", $"Chỉ số Đá phạt thấp ({fk}/20)");
                if (fk >= 14)
                    return new(d + 4, null, false, $"Strong Free Kick Taking ({fk}/20)", $"Đá phạt tốt ({fk}/20), xứng đáng nhận sút phạt");
                return new(d, null, false, null, null);
            }

            case TraitFlag.HitsFreeKicksWithPower:
            case TraitFlag.TriesLongRangeFreeKicks:
            {
                int fk = player.GetAttr(Attr.FreeKicks);
                int ls = player.GetAttr(Attr.LongShots);
                double avg = (fk + ls) / 2.0;
                int d = Delta(avg, 13.0);
                if (fk <= 9 || ls <= 9)
                    return new(d, TraitFitLevel.Conflict, true,
                        $"Low Free Kicks ({fk})/Long Shots ({ls})", $"Đá phạt ({fk})/Sút xa ({ls}) còn thấp");
                if (avg >= 14)
                    return new(d, null, false, $"Strong Free Kicks ({fk}) & Long Shots ({ls})", $"Đá phạt ({fk}) & Sút xa ({ls}) uy lực");
                return new(d, null, false, null, null);
            }

            case TraitFlag.DemandsToTakePenalties:
            {
                int pen = player.GetAttr(Attr.PenaltyTaking);
                int comp = player.GetAttr(Attr.Composure);
                double avg = (pen * 2.0 + comp) / 3.0;
                int d = Delta(avg, 13.0);
                if (pen <= 9)
                    return new(d - 6, TraitFitLevel.Conflict, true,
                        $"Low Penalty Taking ({pen}/20)", $"Chỉ số Phạt đền còn thấp ({pen}/20)");
                if (pen >= 14)
                    return new(d + 4, null, false, $"Reliable Penalty Taking ({pen}/20)", $"Phạt đền cao ({pen}/20), đáng tin trên chấm 11m");
                return new(d, null, false, null, null);
            }

            // Foot-familiarity aware traits
            case TraitFlag.CutsInsideFromLeftWing when hasFootData:
            {
                if (rf >= 15 && rf > lf)
                    return new(10, null, false,
                        $"Strong Right foot ({rf}/20) ideal for left-wing cut-ins",
                        $"Chân phải {rf}/20 rất hợp cắt từ cánh trái vào trong");
                if (lf >= 15 && rf <= 10)
                    return new(-10, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Weak Right foot ({rf}/20) limits left cut-ins",
                        $"Chân phải yếu ({rf}/20), cắt vào trong từ cánh trái kém hiệu quả");
                return default;
            }

            case TraitFlag.CutsInsideFromRightWing when hasFootData:
            {
                if (lf >= 15 && lf > rf)
                    return new(10, null, false,
                        $"Strong Left foot ({lf}/20) ideal for right-wing cut-ins",
                        $"Chân trái {lf}/20 rất hợp cắt từ cánh phải vào trong");
                if (rf >= 15 && lf <= 10)
                    return new(-10, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Weak Left foot ({lf}/20) limits right cut-ins",
                        $"Chân trái yếu ({lf}/20), cắt vào trong từ cánh phải kém hiệu quả");
                return default;
            }

            case TraitFlag.CutsInsideFromBothWings when hasFootData:
            {
                int minFoot = Math.Min(lf, rf);
                if (minFoot >= 13)
                    return new(10, null, false,
                        $"Two-footed ({lf}/{rf}) enables cuts from either wing",
                        $"Thuận 2 chân ({lf}/{rf}) rất lợi hại khi bó từ hai cánh");
                if (minFoot <= 8)
                    return new(-10, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"One-footed ({lf}/{rf}) limits cutting inside from both flanks",
                        $"Chân phụ yếu ({lf}/{rf}), khó cắt vào hiệu quả từ cả hai cánh");
                return default;
            }

            case TraitFlag.HugsLine when hasFootData:
            {
                int flankFoot = isLeftFlank ? lf : isRightFlank ? rf : 0;
                if (flankFoot >= 15)
                    return new(5, null, false,
                        $"Natural flank foot ({flankFoot}/20) suits staying wide",
                        $"Thuận chân cùng cánh ({flankFoot}/20) rất hợp bám biên");
                if (flankFoot > 0 && flankFoot <= 10)
                    return new(-5, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Same-side foot weak ({flankFoot}/20) for touchline crosses",
                        $"Chân cùng cánh yếu ({flankFoot}/20) khi bám biên tạt bóng");
                return default;
            }

            case TraitFlag.AvoidsUsingWeakerFoot when hasFootData:
            {
                int minFoot = Math.Min(lf, rf);
                if (minFoot >= 15)
                    return new(-14, TraitFitLevel.Conflict, true,
                        $"Already two-footed ({lf}/{rf}) — never restrict weaker foot",
                        $"Đã thuận cả 2 chân ({lf}/{rf}) — không nên hạn chế chân phụ");
                return default;
            }

            case TraitFlag.AttemptsToDevelopWeakerFoot when hasFootData:
            {
                int minFoot = Math.Min(lf, rf);
                if (minFoot >= 16)
                    return new(-8, TraitFitLevel.Neutral, baseFit == TraitFitLevel.Synergistic,
                        $"Weaker foot already strong ({lf}/{rf})",
                        $"Chân không thuận đã rất tốt ({lf}/{rf})");
                if (minFoot <= 10)
                    return new(10, null, false,
                        $"Weak foot ({minFoot}/20) benefits strongly from training",
                        $"Chân phụ chỉ {minFoot}/20 — rất nên rèn thêm");
                return default;
            }

            case TraitFlag.MovesBallToRightFootBeforeDribbleAttempt when hasFootData:
                if (rf + 3 < lf)
                    return new(-10, TraitFitLevel.Conflict, true,
                        $"Left-footed ({lf} vs {rf}) — shifting right wastes momentum",
                        $"Thuận chân trái ({lf} vs {rf}) — đảo sang chân phải bị sượng nhịp");
                return default;

            case TraitFlag.MovesBallToLeftFootBeforeDribbleAttempt when hasFootData:
                if (lf + 3 < rf)
                    return new(-10, TraitFitLevel.Conflict, true,
                        $"Right-footed ({rf} vs {lf}) — shifting left wastes momentum",
                        $"Thuận chân phải ({rf} vs {lf}) — đảo sang chân trái bị sượng nhịp");
                return default;

            default:
                return default;
        }
    }

    static StyleFitResult EvaluateTacticalStyle(
        TraitFlag trait,
        PositionSlot slot,
        RoleDefinition role,
        TacticalPresetKind preset,
        TeamMentality mentality,
        TraitFitLevel baseFit)
    {
        if (slot == PositionSlot.Goalkeeper)
            return default;

        bool isDefendRole = role.Duty is RoleDuty.Defend or RoleDuty.Cover or RoleDuty.Stopper;
        bool isAttackingRole = role.Duty == RoleDuty.Attack;
        bool isBacklineOrDm = slot is PositionSlot.DefenderCentral or PositionSlot.DefenderLeft or PositionSlot.DefenderRight
            or PositionSlot.WingBackLeft or PositionSlot.WingBackRight or PositionSlot.DefensiveMidfielder;
        bool isWide = slot is PositionSlot.DefenderLeft or PositionSlot.DefenderRight or PositionSlot.WingBackLeft
            or PositionSlot.WingBackRight or PositionSlot.MidfielderLeft or PositionSlot.MidfielderRight
            or PositionSlot.AttackingMidLeft or PositionSlot.AttackingMidRight;

        int delta = 0;
        TraitFitLevel? ov = null;
        string? noteEn = null;
        string? noteVi = null;

        switch (preset)
        {
            case TacticalPresetKind.TikiTaka:
                if (trait is TraitFlag.PlaysShortSimplePasses or TraitFlag.PlaysOneTwos or TraitFlag.PlaysWayOutOfTrouble or TraitFlag.LikesBallPlayedIntoFeet)
                    (delta, noteEn, noteVi) = (10, "Core Tiki-Taka short-combination DNA", "Chuẩn DNA phối hợp ngắn Tiki-Taka");
                else if (trait is TraitFlag.DictatesTempo or TraitFlag.RefrainsFromTakingLongShots)
                    (delta, noteEn, noteVi) = (6, "Sustains patient Tiki-Taka circulation", "Giữ nhịp luân chuyển bóng kiên nhẫn cho Tiki-Taka");
                else if (trait == TraitFlag.CrossesEarly)
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Neutral, "Tiki-Taka prefers short cutbacks over early crosses", "Tiki-Taka ưu tiên ban bật ngắn hơn tạt sớm");
                else if (trait == TraitFlag.TriesLongRangePasses && role.Code is not ("DLP" or "BPD" or "REG"))
                    (delta, ov, noteEn, noteVi) = (-8, TraitFitLevel.Neutral, "Long balls bypass Tiki-Taka triangles", "Phất dài bỏ qua tam giác phối hợp Tiki-Taka");
                else if (trait == TraitFlag.ShootsFromDistance)
                    (delta, ov, noteEn, noteVi) = (-6, TraitFitLevel.Neutral, "Tiki-Taka works the ball inside the box", "Tiki-Taka ưu tiên đan lát vào vòng cấm");
                else if (trait == TraitFlag.RunsWithBallOften)
                    delta -= 6;
                break;

            case TacticalPresetKind.ControlPossession:
                if (trait is TraitFlag.PlaysShortSimplePasses or TraitFlag.PlaysOneTwos or TraitFlag.PlaysWayOutOfTrouble or TraitFlag.DictatesTempo or TraitFlag.LikesBallPlayedIntoFeet)
                    (delta, noteEn, noteVi) = (8, "Supports high-retention Control Possession", "Hỗ trợ giữ bóng & kiểm soát thế trận rất tốt");
                else if (trait == TraitFlag.CrossesEarly)
                    delta -= 4;
                else if (trait == TraitFlag.DwellsOnBall)
                    delta -= 4;
                break;

            case TacticalPresetKind.VerticalTikiTaka:
                if (trait is TraitFlag.PlaysOneTwos or TraitFlag.TriesKillerBallsOften or TraitFlag.PlaysWayOutOfTrouble or TraitFlag.MovesIntoChannels or TraitFlag.RunsWithBallThroughCentre)
                    (delta, noteEn, noteVi) = (9, "Drives sharp vertical triangles", "Tăng tốc độ ban bật xuyên tuyến Tiki-Taka dọc");
                else if (trait is TraitFlag.LikesToBeatOffsideTrap && slot == PositionSlot.Striker)
                    delta += 6;
                else if (trait is TraitFlag.StopsPlay or TraitFlag.DwellsOnBall or TraitFlag.PlaysNoThroughBalls)
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Conflict, "Breaks vertical penetration tempo", "Làm chậm nhịp xuyên tuyến của Tiki-Taka dọc");
                break;

            case TacticalPresetKind.Gegenpress:
                if (trait is TraitFlag.PlaysOneTwos or TraitFlag.PlaysWayOutOfTrouble or TraitFlag.MovesIntoChannels or TraitFlag.MarksOpponentTightly)
                    (delta, noteEn, noteVi) = (8, "Ideal for Gegenpress high tempo & pressing traps", "Rất hợp nhịp pressing rát & chuyển trạng thái nhanh");
                else if (trait is TraitFlag.GetsForwardWheneverPossible && !isDefendRole)
                    (delta, noteEn, noteVi) = (6, "Supports aggressive Gegenpress wave", "Bổ trợ tốt cho nhịp dâng cao Gegenpress");
                else if (trait is TraitFlag.LikesToBeatOffsideTrap or TraitFlag.DivesIntoTackles)
                    delta += 5;
                else if (trait == TraitFlag.CrossesEarly && isWide)
                    (delta, noteEn, noteVi) = (5, "Punishes unsettled defences immediately", "Tạt sớm tận dụng lúc hàng thủ đối phương chưa ổn định");
                else if (trait is TraitFlag.StopsPlay or TraitFlag.DwellsOnBall)
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Conflict, "Kills Gegenpress counter-press tempo", "Làm gãy nhịp phản công nhanh Gegenpress");
                else if (trait == TraitFlag.StaysBackAtAllTimes && !isDefendRole && slot != PositionSlot.DefenderCentral)
                    delta -= 6;
                break;

            case TacticalPresetKind.WingPlay:
                if (trait is TraitFlag.CrossesEarly or TraitFlag.HugsLine or TraitFlag.SwitchesBallToOtherFlank
                    or TraitFlag.RunsWithBallDownLeft or TraitFlag.RunsWithBallDownRight)
                    (delta, noteEn, noteVi) = (10, "Core Wing Play width & early service", "Cực hợp lối đá Chơi biên kéo rộng & tạt bóng");
                else if (trait == TraitFlag.PossessesLongFlatThrow && isWide)
                    delta += 6;
                else if (trait is TraitFlag.GetsIntoOppositionArea or TraitFlag.ArrivesLateInOppositionArea)
                    (delta, noteEn, noteVi) = (6, "Attacks crosses inside the penalty box", "Tích cực vào vòng cấm đón tạt từ hai biên");
                else if (trait == TraitFlag.GetsForwardWheneverPossible && isWide && !isDefendRole)
                    delta += 5;
                else if (trait is TraitFlag.CutsInsideFromLeftWing or TraitFlag.CutsInsideFromRightWing or TraitFlag.CutsInsideFromBothWings
                         && role.Code is "FB" or "WB" or "CWB" or "W" or "WM" or "DW")
                    delta -= 6;
                break;

            case TacticalPresetKind.RouteOne:
                if (trait is TraitFlag.TriesLongRangePasses or TraitFlag.SwitchesBallToOtherFlank or TraitFlag.CrossesEarly)
                    (delta, noteEn, noteVi) = (10, "Essential direct long distribution for Route One", "Rất hợp lối đá Route One phất bóng trực diện");
                else if (trait == TraitFlag.PlaysWithBackToGoal && slot == PositionSlot.Striker)
                    (delta, noteEn, noteVi) = (8, "Wins & holds long direct balls upfield", "Đỡ và làm tường cực tốt cho bóng dài Route One");
                else if (trait == TraitFlag.LikesToBeatOffsideTrap && slot == PositionSlot.Striker)
                    delta += 6;
                else if (trait is TraitFlag.PlaysShortSimplePasses or TraitFlag.StopsPlay or TraitFlag.DwellsOnBall)
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Conflict, "Clashes with Route One direct verticality", "Xung đột nhịp phất dài trực diện Route One");
                break;

            case TacticalPresetKind.DirectCounterAttack:
                if (trait is TraitFlag.TriesLongRangePasses or TraitFlag.TriesKillerBallsOften or TraitFlag.KnocksBallPastOpponent
                    or TraitFlag.LikesToBeatOffsideTrap or TraitFlag.CrossesEarly or TraitFlag.SwitchesBallToOtherFlank)
                    (delta, noteEn, noteVi) = (9, "Explosive Direct Counter outlet", "Rất hợp phản công trực diện tốc độ cao");
                else if (trait is TraitFlag.StopsPlay or TraitFlag.DwellsOnBall)
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Conflict, "Delays rapid direct counter breaks", "Làm mất nhịp phản công trực diện");
                break;

            case TacticalPresetKind.FluidCounterAttack:
                if (trait is TraitFlag.PlaysOneTwos or TraitFlag.TriesKillerBallsOften or TraitFlag.PlaysWayOutOfTrouble
                    or TraitFlag.LikesToBeatOffsideTrap or TraitFlag.MovesIntoChannels or TraitFlag.RunsWithBallThroughCentre)
                    (delta, noteEn, noteVi) = (8, "Powers Fluid Counter-Attacking interplay", "Tăng tính cơ động cho phản công linh hoạt");
                else if (trait is TraitFlag.StopsPlay or TraitFlag.DwellsOnBall)
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Conflict, "Slows fluid transition speed", "Làm chậm chuyển trạng thái phản công");
                break;

            case TacticalPresetKind.Catenaccio:
                if (trait is TraitFlag.StaysBackAtAllTimes && isBacklineOrDm)
                    (delta, noteEn, noteVi) = (10, "Locks Catenaccio defensive structure", "Giữ chặt khối phòng ngự kỷ luật Catenaccio");
                else if (trait is TraitFlag.DoesNotDiveIntoTackles or TraitFlag.MarksOpponentTightly or TraitFlag.PlaysNoThroughBalls or TraitFlag.RefrainsFromTakingLongShots)
                    (delta, noteEn, noteVi) = (6, "Reinforces low-risk Catenaccio discipline", "Gia cố tính kỷ luật & an toàn kiểu Catenaccio");
                else if (trait == TraitFlag.TriesLongRangePasses && !isDefendRole)
                    delta += 4;
                else if (trait == TraitFlag.GetsForwardWheneverPossible && isBacklineOrDm)
                    (delta, ov, noteEn, noteVi) = (-10, isDefendRole || role.Duty == RoleDuty.Support ? TraitFitLevel.Conflict : TraitFitLevel.Neutral,
                        "Catenaccio forbids defenders abandoning the low block", "Catenaccio hạn chế hậu vệ/trụ bỏ vị trí dâng cao");
                break;

            case TacticalPresetKind.ParkTheBus:
                if (trait is TraitFlag.StaysBackAtAllTimes && isBacklineOrDm)
                    (delta, noteEn, noteVi) = (12, "Essential Park-the-Bus low-block discipline", "Bắt buộc giữ vị trí thấp khi đổ xe buýt");
                else if (trait is TraitFlag.DoesNotDiveIntoTackles or TraitFlag.MarksOpponentTightly or TraitFlag.PlaysNoThroughBalls or TraitFlag.RefrainsFromTakingLongShots)
                    (delta, noteEn, noteVi) = (8, "Protects zero-risk Park the Bus compactness", "Ưu tiên an toàn tuyệt đối khi phòng ngự số đông");
                else if (trait == TraitFlag.GetsForwardWheneverPossible && slot != PositionSlot.Striker && slot != PositionSlot.AttackingMidCentral)
                    (delta, ov, noteEn, noteVi) = (-12, TraitFitLevel.Conflict, "Park the Bus demands holding defensive shape", "Đổ xe buýt không cho phép bỏ tuyến dâng cao");
                else if (trait == TraitFlag.BringsBallOutOfDefence || (trait == TraitFlag.ArrivesLateInOppositionArea && isBacklineOrDm))
                    (delta, ov, noteEn, noteVi) = (-10, TraitFitLevel.Neutral, "Too adventurous for deep Park the Bus setup", "Quá mạo hiểm khi đội đang chủ trương tử thủ");
                break;
        }

        // Team Mentality bias
        switch (mentality)
        {
            case TeamMentality.Attacking:
            case TeamMentality.VeryAttacking:
            {
                int bonus = mentality == TeamMentality.VeryAttacking ? 7 : 5;
                if (trait is TraitFlag.GetsForwardWheneverPossible or TraitFlag.GetsIntoOppositionArea or TraitFlag.ArrivesLateInOppositionArea
                    or TraitFlag.TriesKillerBallsOften or TraitFlag.LikesToBeatOffsideTrap or TraitFlag.MovesIntoChannels or TraitFlag.TriesFirstTimeShots)
                    delta += bonus;
                else if (trait is TraitFlag.StaysBackAtAllTimes or TraitFlag.PlaysNoThroughBalls or TraitFlag.StopsPlay or TraitFlag.DwellsOnBall)
                    delta -= bonus;
                break;
            }
            case TeamMentality.Positive:
            {
                if (trait is TraitFlag.GetsForwardWheneverPossible or TraitFlag.PlaysOneTwos or TraitFlag.MovesIntoChannels or TraitFlag.TriesKillerBallsOften)
                    delta += 3;
                break;
            }
            case TeamMentality.Cautious:
            case TeamMentality.Defensive:
            case TeamMentality.VeryDefensive:
            {
                int bonus = mentality == TeamMentality.VeryDefensive ? 7 : mentality == TeamMentality.Defensive ? 5 : 3;
                if (trait is TraitFlag.StaysBackAtAllTimes or TraitFlag.DoesNotDiveIntoTackles or TraitFlag.MarksOpponentTightly
                    or TraitFlag.PlaysNoThroughBalls or TraitFlag.RefrainsFromTakingLongShots)
                    delta += bonus;
                else if (trait == TraitFlag.GetsForwardWheneverPossible && isBacklineOrDm)
                {
                    delta -= bonus;
                    if (mentality is TeamMentality.Defensive or TeamMentality.VeryDefensive && !isAttackingRole && baseFit == TraitFitLevel.Synergistic)
                        ov ??= TraitFitLevel.Neutral;
                }
                else if (trait == TraitFlag.DivesIntoTackles && isBacklineOrDm && role.Code != "BWM")
                {
                    delta -= 4;
                }
                break;
            }
        }

        return new(delta, ov, noteEn, noteVi);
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
                if (isCb || role.Code is "DM" or "BWM" or "A" || (role.Code == "FB" && role.Duty != RoleDuty.Attack) || (isPressSt && role.Duty != RoleDuty.Attack))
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
                if (isPlaymaker || (role.Code is "F9" or "DLF" && role.Duty == RoleDuty.Support) || preset == TacticalPresetKind.RouteOne)
                    return (TraitFitLevel.Conflict, "Restricts creative killer balls expected from this playmaking role.", "Kìm hãm những đường chọc khe sáng tạo cần có của vai trò này.");
                return (TraitFitLevel.Neutral, "Safe ball circulation.", "Chuyền bóng an toàn.");

            case TraitFlag.TriesKillerBallsOften:
                if (isPlaymaker || isLinkSt || (isCompleteSt && role.Duty == RoleDuty.Support) || role.Code is "MEZ" or "CM" or "W" or "IW")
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
                if (isDefendRole && (isCb || role.Code is "A" or "HB" or "IFB" or "NFB" or "DLP" or "REG" or "FB"))
                    return (TraitFitLevel.Conflict, "Leaves defensive zone exposed on transitions.", "Xung đột vai trò giữ vị trí—dâng cao dễ hở sườn khi mất bóng.");
                return (TraitFitLevel.Neutral, "Aggressive forward positioning.", "Tích cực tham gia tấn công.");

            case TraitFlag.StaysBackAtAllTimes:
                if ((isDefendRole && (isCb || isWide || isDmOrCm)) || role.Code is "A" or "HB" or "IFB" or "NFB")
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
                if (isLeftFlank && ((role.Code is "W" or "WB" or "CWB" or "WM" or "DW" or "IW") || (role.Code == "FB" && role.Duty != RoleDuty.Defend)))
                    return (TraitFitLevel.Synergistic, "Natural left-flank carrying threat.", "Cực hợp cầu thủ bám biên / hậu vệ biên trái dốc bóng.");
                if (isRightFlank || isCb || isDmOrCm)
                    return (TraitFitLevel.Conflict, "Wrong flank/zone—conflicts with right-side or central duties.", "Sai hành lang / vị trí—không phù hợp cánh phải hoặc trục trung tâm.");
                return (TraitFitLevel.Neutral, "Left-channel carrying tendency.", "Xu hướng dốc bóng lệch sang trái.");

            case TraitFlag.RunsWithBallDownRight:
                if (isRightFlank && ((role.Code is "W" or "WB" or "CWB" or "WM" or "DW" or "IW") || (role.Code == "FB" && role.Duty != RoleDuty.Defend)))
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
                if ((isSt && !isTargetSt) || role.Code is "IF" or "IW" or "AP" or "WP" or "AM" or "T" or "MEZ" or "WB" or "CWB")
                    return (TraitFitLevel.Synergistic, "Enhances whipped crosses, curved through balls, and far-post finesses.", "Tăng độ xoáy cho cả cứa lòng lẫn tạt bóng vòng cung.");
                return (TraitFitLevel.Neutral, "Added curve on passes and shots.", "Tăng độ xoáy khi chuyền và sút.");

            case TraitFlag.TriesFirstTimeShots:
                if (isSt || role.Code is "SS" or "IF" or "RMD" or "AM")
                    return (TraitFitLevel.Synergistic, "Punishes cutbacks and rebounds before defenders recover.", "Dứt điểm một chạm kết liễu nhanh các pha căng ngang.");
                if (isCb || role.Code is "A" or "HB" or "DLP")
                    return (TraitFitLevel.Conflict, "Wastes possession with rushed long-range snaps.", "Dễ mất bóng vì sút vội từ tuyến dưới.");
                return (TraitFitLevel.Neutral, "Quick first-time finishing instinct.", "Sẵn sàng sút ngay khi bóng tới chân.");

            case TraitFlag.LikesToRoundKeeper:
            case TraitFlag.LikesToLobKeeper:
                if ((isSt && !isTargetSt) || role.Code is "IF" or "SS" or "T" or "RMD")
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
                if ((role.Code is "DLF" && role.Duty == RoleDuty.Support) || role.Code is "F9" or "AP" or "EG" or "WP" or "DLP" or "REG")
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

            case TraitFlag.HitsFreeKicksWithPower:
            case TraitFlag.TriesLongRangeFreeKicks:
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
