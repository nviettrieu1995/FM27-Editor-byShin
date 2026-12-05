namespace ShinryoOrigin.Core.Domain;

public sealed record PersonalityArchetype(string NameEn, string NameVi, string TierColorHex);

/// <summary>Classifies a player's 8 hidden personality ratings + Determination + Leadership into Football Manager personality archetypes.</summary>
public static class PersonalityClassifier
{
    public static PersonalityArchetype Classify(PlayerEntity player)
    {
        int adapt = player.Personality[(int)PersonalityTrait.Adaptability];
        int amb = player.Personality[(int)PersonalityTrait.Ambition];
        int loy = player.Personality[(int)PersonalityTrait.Loyalty];
        int press = player.Personality[(int)PersonalityTrait.Pressure];
        int prof = player.Personality[(int)PersonalityTrait.Professionalism];
        int sport = player.Personality[(int)PersonalityTrait.Sportsmanship];
        int temp = player.Personality[(int)PersonalityTrait.Temperament];
        int contro = player.Personality[(int)PersonalityTrait.Controversy];
        int det = player.GetAttr(Attr.Determination);
        int lead = player.GetAttr(Attr.Leadership);

        if (prof >= 15 && det >= 15 && amb >= 14 && loy >= 14 && press >= 14 && sport >= 14 && temp >= 14)
            return new("Model Citizen", "Công dân gương mẫu", "#22C55E");
        if (prof >= 18 && temp >= 10)
            return new("Model Professional", "Chuyên nghiệp mẫu mực", "#22C55E");
        if (lead >= 18 && det >= 17 && prof >= 13 && temp >= 10)
            return new("Born Leader", "Thủ lĩnh bẩm sinh", "#22C55E");
        if (lead >= 18 && sport >= 14 && temp >= 14)
            return new("Charismatic Leader", "Thủ lĩnh có sức hút", "#22C55E");
        if (prof >= 15 && amb >= 15 && det >= 15 && temp <= 9)
            return new("Perfectionist", "Người cầu toàn", "#38BDF8");
        if (prof >= 15 && det >= 15 && press >= 14)
            return new("Resolute", "Kiên định", "#22C55E");
        if (det >= 18 && amb >= 14 && prof >= 11)
            return new("Driven", "Giàu khát vọng", "#38BDF8");
        if (prof >= 15)
            return new("Professional", "Chuyên nghiệp", "#22C55E");
        if (press >= 16 && prof >= 12 && temp >= 12)
            return new("Spirited", "Nhiệt huyết", "#38BDF8");
        if (lead >= 16 && det >= 13 && prof >= 11)
            return new("Leader", "Thủ lĩnh", "#38BDF8");
        if (det >= 16)
            return new("Determined", "Quyết tâm cao", "#38BDF8");
        if (amb >= 16 && loy <= 9)
            return new("Ambitious", "Tham vọng", "#F59E0B");
        if (loy >= 17 && amb <= 10)
            return new("Loyal", "Trung thành", "#22C55E");
        if (prof >= 12)
            return new("Fairly Professional", "Khá chuyên nghiệp", "#38BDF8");
        if (contro >= 15 && temp <= 8)
            return new("Temperamental", "Nóng nảy", "#EF4444");
        if (prof <= 7 && det <= 7)
            return new("Casual / Slack", "Thiếu nghiêm túc", "#EF4444");

        _ = adapt;
        return new("Balanced", "Cân bằng", "#94A3B8");
    }
}
