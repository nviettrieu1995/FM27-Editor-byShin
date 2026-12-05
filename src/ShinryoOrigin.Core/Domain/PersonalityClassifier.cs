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

public sealed record PersonalityPreset(
    string Key,
    string NameEn,
    string NameVi,
    string TierBadge,
    string ColorHex,
    byte Adaptability,
    byte Ambition,
    byte Loyalty,
    byte Pressure,
    byte Professionalism,
    byte Sportsmanship,
    byte Temperament,
    byte Controversy,
    byte Determination,
    byte Leadership,
    string TrainingImpactVi,
    string TrainingImpactEn,
    string MatchImpactVi,
    string MatchImpactEn,
    string DressingRoomImpactVi,
    string DressingRoomImpactEn,
    string? CautionVi = null,
    string? CautionEn = null);

public static class PersonalityPresetCatalog
{
    public static readonly IReadOnlyList<PersonalityPreset> All =
    [
        new("model-citizen", "Model Citizen", "Công dân gương mẫu", "S+", "#22C55E",
            Adaptability: 15, Ambition: 17, Loyalty: 17, Pressure: 18, Professionalism: 19, Sportsmanship: 18, Temperament: 18, Controversy: 2, Determination: 18, Leadership: 14,
            TrainingImpactVi: "Tập luyện tốt nhất game (Chuyên nghiệp 19 + Tham vọng 17): cày chỉ số chạm trần PA nhanh tối đa và cực hiếm xuống phong độ.",
            TrainingImpactEn: "Fastest possible CA development (Professionalism 19 + Ambition 17), training near peak efficiency every week.",
            MatchImpactVi: "Vững tâm tuyệt đối trong các trận chung kết/áp lực lớn (Áp lực 18, Quyết tâm 18), không bị khớp tâm lý và giữ cái đầu lạnh.",
            MatchImpactEn: "Rock-solid composure in finals and high-stakes fixtures (Pressure 18, Determination 18).",
            DressingRoomImpactVi: "Cực kỳ trung thành, ít đòi tăng lương vô lý và là hình mẫu Mentoring tốt nhất để truyền tính cách chuẩn cho toàn bộ lứa U18/U21.",
            DressingRoomImpactEn: "Fiercely loyal and the gold-standard mentor to shape an entire youth squad positively."),

        new("model-pro", "Model Professional", "Chuyên nghiệp mẫu mực", "S", "#22C55E",
            Adaptability: 14, Ambition: 15, Loyalty: 11, Pressure: 16, Professionalism: 20, Sportsmanship: 15, Temperament: 17, Controversy: 3, Determination: 16, Leadership: 12,
            TrainingImpactVi: "Chuyên nghiệp 20/20 tối đa: hoàn thành giáo án tập cá nhân hoàn hảo, kéo dài đỉnh cao sự nghiệp sang tuổi 34–36.",
            TrainingImpactEn: "Max 20/20 Professionalism guarantees elite daily training output and late-career longevity past age 34.",
            MatchImpactVi: "Ít bỏ lỡ buổi tập, hồi thể lực đều đặn và giữ phong độ ổn định suốt cả mùa giải dài.",
            MatchImpactEn: "Minimal training misses and steady week-to-week match consistency over long campaigns.",
            DressingRoomImpactVi: "Rất được HLV trưởng tin cậy, truyền thói quen tập chuyên nghiệp cực mạnh khi ghép nhóm Mentoring.",
            DressingRoomImpactEn: "Strong positive mentoring influence that raises youth Professionalism across training groups."),

        new("born-leader", "Born Leader", "Thủ lĩnh bẩm sinh", "S", "#22C55E",
            Adaptability: 14, Ambition: 16, Loyalty: 12, Pressure: 18, Professionalism: 16, Sportsmanship: 15, Temperament: 16, Controversy: 4, Determination: 18, Leadership: 19,
            TrainingImpactVi: "Tập luyện nghiêm túc và kéo tinh thần cả nhóm trẻ đi lên rõ rệt khi đóng vai trò đầu tàu.",
            TrainingImpactEn: "Sets high daily standards and elevates younger teammates' mentality.",
            MatchImpactVi: "Đeo băng đội trưởng lý tưởng nhất: vực dậy tinh thần đồng đội ngay trên sân khi đội bị dẫn bàn (Lãnh đạo 19 + Quyết tâm 18).",
            MatchImpactEn: "Ultimate on-pitch captain: rallies teammates when trailing via 19 Leadership & 18 Determination.",
            DressingRoomImpactVi: "Làm Đội trưởng Team Leader hạng 1 phòng thay đồ, dễ dàng dàn xếp khi có cầu thủ bất mãn trong CLB.",
            DressingRoomImpactEn: "Natural dressing-room Team Leader who resolves squad unhappiness cleanly."),

        new("charismatic-leader", "Charismatic Leader", "Thủ lĩnh có sức hút", "A+", "#22C55E",
            Adaptability: 15, Ambition: 15, Loyalty: 14, Pressure: 15, Professionalism: 14, Sportsmanship: 17, Temperament: 17, Controversy: 4, Determination: 15, Leadership: 19,
            TrainingImpactVi: "Duy trì bầu không khí tập luyện hòa đồng, tích cực; phát triển khá đều nếu có ban huấn luyện tốt.",
            TrainingImpactEn: "Promotes harmonious, upbeat training morale alongside steady progression.",
            MatchImpactVi: "Gắn kết lối chơi tập thể và giữ tinh thần bình tĩnh, fair-play khi bị đối thủ khiêu khích.",
            MatchImpactEn: "Keeps teammates calm and focused with high Sportsmanship and 19 Leadership.",
            DressingRoomImpactVi: "Đội trưởng được lòng toàn bộ cầu thủ & truyền thông, hiếm khi tạo drama nội bộ.",
            DressingRoomImpactEn: "Beloved captain figure who stabilizes dressing-room cohesion effortlessly."),

        new("resolute", "Resolute", "Kiên định", "A+", "#22C55E",
            Adaptability: 14, Ambition: 15, Loyalty: 11, Pressure: 17, Professionalism: 17, Sportsmanship: 15, Temperament: 16, Controversy: 4, Determination: 17, Leadership: 13,
            TrainingImpactVi: "Tăng CA rất nhanh và ổn định gần ngang Công dân gương mẫu nhờ Chuyên nghiệp 17 & Quyết tâm 17.",
            TrainingImpactEn: "Top-tier CA development nearly matching Model Citizen via Professionalism 17 + Determination 17.",
            MatchImpactVi: "Không nao núng trước áp lực sân khách hoặc khi phải lội ngược dòng (Áp lực 17).",
            MatchImpactEn: "Thrives under away-crowd pressure and late comebacks (Pressure 17).",
            DressingRoomImpactVi: "Phản hồi rất tốt với các bài Team Talk nghiêm khắc đòi hỏi thắng trận, ít kêu ca khi xoay tua.",
            DressingRoomImpactEn: "Responds positively to demanding team talks and handles squad rotation calmly."),

        new("perfectionist", "Perfectionist", "Người cầu toàn", "A", "#38BDF8",
            Adaptability: 13, Ambition: 17, Loyalty: 11, Pressure: 15, Professionalism: 17, Sportsmanship: 12, Temperament: 8, Controversy: 8, Determination: 17, Leadership: 13,
            TrainingImpactVi: "Tốc độ tăng trưởng đỉnh cao (Chuyên nghiệp 17, Tham vọng 17, Quyết tâm 17) — đặc biệt hợp tiền đạo/ngôi sao trẻ.",
            TrainingImpactEn: "Elite growth ceiling driven by 17 Professionalism, 17 Ambition, and 17 Determination.",
            MatchImpactVi: "Cực kỳ khát khao ghi bàn và thắng trận, luôn đòi hỏi tiêu chuẩn cao nhất.",
            MatchImpactEn: "Relentless drive to win every duel and score decisive goals.",
            DressingRoomImpactVi: "Truyền khát vọng chiến thắng mạnh mẽ cho thế hệ đàn em trong nhóm Mentoring.",
            DressingRoomImpactEn: "Instills high ambition and competitiveness in Mentoring groups.",
            CautionVi: "Điềm tĩnh thấp (8): dễ nổi nóng, nhận thẻ hoặc phản ứng mạnh nếu bạn góp ý quá gắt.",
            CautionEn: "Lower Temperament (8): watch out for bookings or sharp reactions to harsh criticism."),

        new("driven", "Driven", "Giàu khát vọng", "A", "#38BDF8",
            Adaptability: 14, Ambition: 18, Loyalty: 10, Pressure: 15, Professionalism: 13, Sportsmanship: 13, Temperament: 13, Controversy: 6, Determination: 19, Leadership: 13,
            TrainingImpactVi: "Phát triển nhanh nhờ Tham vọng 18 & Quyết tâm 19, đặc biệt bùng nổ nếu được đá chính thường xuyên.",
            TrainingImpactEn: "Accelerates strongly with 18 Ambition and 19 Determination when given regular minutes.",
            MatchImpactVi: "Không bao giờ bỏ cuộc dù bị dẫn trước 2–3 bàn; rất hợp lối đá pressing cường độ cao.",
            MatchImpactEn: "Never stops fighting regardless of scoreline; thrives in high-intensity systems.",
            DressingRoomImpactVi: "Thúc đẩy cạnh tranh nội bộ tích cực, kéo Quyết tâm toàn nhóm trẻ lên rất cao.",
            DressingRoomImpactEn: "Raises squad Determination levels quickly in mentoring units.",
            CautionVi: "Tham vọng cao (18): sẽ xin sang CLB lớn hơn nếu đội không có danh hiệu/suất C1.",
            CautionEn: "High Ambition (18) may prompt transfer requests if the club lacks top silverware."),

        new("professional", "Professional", "Chuyên nghiệp", "A", "#22C55E",
            Adaptability: 13, Ambition: 13, Loyalty: 12, Pressure: 14, Professionalism: 16, Sportsmanship: 14, Temperament: 15, Controversy: 4, Determination: 13, Leadership: 12,
            TrainingImpactVi: "Chuyên nghiệp 16 giúp tự giác tập luyện chăm chỉ, không phụ thuộc quá nhiều vào HLV kèm cặp.",
            TrainingImpactEn: "Self-motivated daily training via Professionalism 16 with minimal supervision.",
            MatchImpactVi: "Giữ kỷ luật chiến thuật tốt và ít mắc lỗi ngớ ngẩn ở cuối trận.",
            MatchImpactEn: "Follows tactical instructions reliably and stays focused late in matches.",
            DressingRoomImpactVi: "Ít đòi hỏi hợp đồng quá đáng, dễ hòa nhập và làm gương tốt cho đội.",
            DressingRoomImpactEn: "Low-maintenance squad member who reinforces positive dressing-room habits."),

        new("spirited", "Spirited", "Nhiệt huyết", "B+", "#38BDF8",
            Adaptability: 15, Ambition: 13, Loyalty: 14, Pressure: 18, Professionalism: 14, Sportsmanship: 15, Temperament: 15, Controversy: 4, Determination: 14, Leadership: 12,
            TrainingImpactVi: "Tập luyện khá ổn định và dễ thích nghi khi chuyển sang giải đấu mới (Thích nghi 15).",
            TrainingImpactEn: "Steady training ethic with quick adaptation to new leagues or countries.",
            MatchImpactVi: "Chơi cực hay ở derby, knockout và luân lưu nhờ Áp lực 18 và Điềm tĩnh 15.",
            MatchImpactEn: "Excels in derbies, cup knockouts, and shootouts thanks to Pressure 18.",
            DressingRoomImpactVi: "Dễ giữ tinh thần lạc quan khi đội gặp chuỗi trận khó khăn.",
            DressingRoomImpactEn: "Helps maintain upbeat squad morale during tough fixture runs."),

        new("leader", "Leader", "Thủ lĩnh", "B+", "#38BDF8",
            Adaptability: 13, Ambition: 14, Loyalty: 14, Pressure: 13, Professionalism: 13, Sportsmanship: 13, Temperament: 14, Controversy: 5, Determination: 15, Leadership: 17,
            TrainingImpactVi: "Phát triển cân đối, giữ kỷ luật tập luyện ở mức khá tốt.",
            TrainingImpactEn: "Balanced training progression with reliable daily discipline.",
            MatchImpactVi: "Phù hợp làm đội phó hoặc đội trưởng xoay tua với Lãnh đạo 17 & Quyết tâm 15.",
            MatchImpactEn: "Dependable vice-captain or captaincy option with 17 Leadership.",
            DressingRoomImpactVi: "Có tiếng nói trọng lượng trong phòng thay đồ và hỗ trợ tốt khi họp toàn đội.",
            DressingRoomImpactEn: "Respected voice in team meetings and dressing-room hierarchy."),

        new("determined", "Determined", "Quyết tâm cao", "B", "#38BDF8",
            Adaptability: 13, Ambition: 14, Loyalty: 12, Pressure: 14, Professionalism: 13, Sportsmanship: 13, Temperament: 13, Controversy: 5, Determination: 17, Leadership: 12,
            TrainingImpactVi: "Phản hồi tích cực khi bị nhắc nhở về phong độ tập luyện, vượt qua chấn thương khá nhanh.",
            TrainingImpactEn: "Responds well to training feedback and bounces back solidly from setbacks.",
            MatchImpactVi: "Giữ nỗ lực đến phút 90+, thích hợp các bài Team Talk động viên \"Tôi tin ở các bạn\".",
            MatchImpactEn: "Maintains high work-ethic mentality deep into stoppage time.",
            DressingRoomImpactVi: "Góp phần nâng Quyết tâm chung của dàn cầu thủ trẻ khi được Mentoring.",
            DressingRoomImpactEn: "Provides a solid Determination boost when grouped with academy prospects."),

        new("loyal", "Loyal", "Trung thành", "B", "#22C55E",
            Adaptability: 12, Ambition: 8, Loyalty: 19, Pressure: 13, Professionalism: 13, Sportsmanship: 15, Temperament: 15, Controversy: 3, Determination: 13, Leadership: 12,
            TrainingImpactVi: "Tập luyện ổn định quanh năm, phù hợp giữ chân trụ cột nội địa gắn bó lâu dài.",
            TrainingImpactEn: "Steady, dependable progression ideal for long-term club servants.",
            MatchImpactVi: "Thi đấu tròn vai, hiếm khi sa sút tinh thần vì tin đồn chuyển nhượng.",
            MatchImpactEn: "Rarely unsettled by transfer rumors; performs reliably week in, week out.",
            DressingRoomImpactVi: "Trung thành 19/20: rất dễ gia hạn hợp đồng giá mềm và sẵn sàng ở lại CLB kể cả khi rớt hạng/thiếu vé C1.",
            DressingRoomImpactEn: "19/20 Loyalty: signs reasonable renewals easily and resists poaching bids.",
            CautionVi: "Tham vọng thấp (8): phát triển PA tối đa có thể chậm hơn mẫu Tham vọng/Chuyên nghiệp cao.",
            CautionEn: "Lower Ambition (8): ceiling chasing can be slightly slower unless mentored well."),

        new("fairly-pro", "Fairly Professional", "Khá chuyên nghiệp", "B", "#38BDF8",
            Adaptability: 12, Ambition: 13, Loyalty: 12, Pressure: 13, Professionalism: 13, Sportsmanship: 13, Temperament: 13, Controversy: 5, Determination: 13, Leadership: 11,
            TrainingImpactVi: "Nền tảng an toàn để cầu thủ trẻ tiếp tục phát triển đều mà không mắc bệnh ngôi sao.",
            TrainingImpactEn: "Safe baseline personality allowing smooth academy progression.",
            MatchImpactVi: "Ít dao động tâm lý bất thường trong trận đấu thường nhật.",
            MatchImpactEn: "Predictable match temperament without extreme swings.",
            DressingRoomImpactVi: "Dễ quản lý, hòa hợp với hầu hết nhóm tính cách trong đội.",
            DressingRoomImpactEn: "Blends easily into virtually any dressing room."),

        new("ambitious", "Ambitious", "Tham vọng", "C", "#F59E0B",
            Adaptability: 14, Ambition: 18, Loyalty: 7, Pressure: 13, Professionalism: 11, Sportsmanship: 11, Temperament: 11, Controversy: 8, Determination: 14, Leadership: 11,
            TrainingImpactVi: "Thích cạnh tranh và vươn lên nhanh nếu được đá chính ở sân chơi lớn.",
            TrainingImpactEn: "Hungry to improve fast when competing at top level.",
            MatchImpactVi: "Chơi quyết tâm khi đối đầu đội mạnh để chứng tỏ bản thân.",
            MatchImpactEn: "Motivated against big clubs to showcase ability.",
            DressingRoomImpactVi: "Tạo áp lực cạnh tranh suất đá chính.",
            DressingRoomImpactEn: "Drives competition for starting spots.",
            CautionVi: "Trung thành thấp (7): rất dễ làm loạn đòi đi hoặc đòi lương cao khi có ông lớn hỏi mua.",
            CautionEn: "Low Loyalty (7): quick to push for moves or hefty wage hikes when big clubs bid."),

        new("balanced", "Balanced", "Cân bằng", "TB", "#94A3B8",
            Adaptability: 11, Ambition: 11, Loyalty: 11, Pressure: 11, Professionalism: 11, Sportsmanship: 11, Temperament: 11, Controversy: 7, Determination: 11, Leadership: 10,
            TrainingImpactVi: "Mức trung tính chuẩn — tăng trưởng bình thường theo cơ sở vật chất CLB và số phút ra sân.",
            TrainingImpactEn: "Neutral baseline — develops strictly according to facilities and match minutes.",
            MatchImpactVi: "Không có điểm mạnh/yếu tâm lý nổi trội.",
            MatchImpactEn: "Neither unusually clutch nor fragile in big matches.",
            DressingRoomImpactVi: "Dễ uốn nắn lại bằng nhóm Mentoring với các đàn anh Công dân gương mẫu / Thủ lĩnh.",
            DressingRoomImpactEn: "Blank canvas easily reshaped via Mentoring with Model Citizens or Leaders."),
    ];

    public static PersonalityPreset? FindByNameEn(string? nameEn) =>
        string.IsNullOrWhiteSpace(nameEn)
            ? null
            : All.FirstOrDefault(p => string.Equals(p.NameEn, nameEn, StringComparison.OrdinalIgnoreCase));

    public static void Apply(PlayerEntity player, PersonalityPreset preset, Action<Attr, byte> setAttr, Action<PersonalityTrait, byte> setPers)
    {
        setAttr(Attr.Determination, preset.Determination);
        setAttr(Attr.Leadership, preset.Leadership);
        setPers(PersonalityTrait.Adaptability, preset.Adaptability);
        setPers(PersonalityTrait.Ambition, preset.Ambition);
        setPers(PersonalityTrait.Loyalty, preset.Loyalty);
        setPers(PersonalityTrait.Pressure, preset.Pressure);
        setPers(PersonalityTrait.Professionalism, preset.Professionalism);
        setPers(PersonalityTrait.Sportsmanship, preset.Sportsmanship);
        setPers(PersonalityTrait.Temperament, preset.Temperament);
        setPers(PersonalityTrait.Controversy, preset.Controversy);
        _ = player;
    }
}
