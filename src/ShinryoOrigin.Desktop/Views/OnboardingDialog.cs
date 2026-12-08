using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using ShinryoOrigin.Core.Storage;
using ShinryoOrigin.Desktop.Theme;

namespace ShinryoOrigin.Desktop.Views;

/// <summary>
/// Progressive 3-step bilingual (EN/VI) interactive guide:
/// Step 1: Live FM27 Save + Graphics status;
/// Step 2: Workspace Tools overview;
/// Step 3: Screen-by-Screen interactive walkthrough covering all 10 major workflows (including shortcuts like clicking Position codes to toggle 20 ↔ 1).
/// </summary>
public sealed class OnboardingDialog : Window
{
    public sealed record ScreenGuideItem(
        string ShortEn,
        string ShortVi,
        string TitleEn,
        string TitleVi,
        string SubtitleEn,
        string SubtitleVi,
        int TargetSectionIdx,
        string[] StepsEn,
        string[] StepsVi,
        string ProTipEn,
        string ProTipVi);

    readonly WorkspaceState _state;
    readonly Action<int> _onJumpSection;
    readonly Action? _onLanguageChanged;
    readonly CheckBox _dontShowCheck;
    readonly TextBlock _titleBlock = new() { FontSize = 18, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary };
    readonly TextBlock _subBlock = new() { FontSize = 12.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap };
    readonly Button _langToggleBtn = new() { Height = 28, Classes = { "chip" } };
    readonly Button _step1TabBtn = new() { Height = 32 };
    readonly Button _step2TabBtn = new() { Height = 32 };
    readonly Button _step3TabBtn = new() { Height = 32 };
    readonly ContentControl _stepBodyHost = new();
    readonly Button _backBtn = new() { Height = 32, Classes = { "ghost" } };
    readonly Button _nextBtn = new() { Height = 32, Classes = { "accent" } };
    readonly Button _finishBtn = new() { Height = 32 };

    int _currentStep;
    int _screenGuideIndex;

    public static IReadOnlyList<ScreenGuideItem> ScreenGuides { get; } =
    [
        new(
            "1. Players",
            "1. DS Cầu thủ",
            "Players Browser, Smart Search & Batch Mass Edit",
            "Danh sách Cầu thủ, Lọc thông minh & Sửa hàng loạt",
            "Filter the entire save instantaneously and open any player's Studio.",
            "Tìm kiếm tức thì toàn thế giới game và mở hồ sơ chỉnh sửa chi tiết.",
            0,
            [
                "Type smart queries in the search box such as: st u21 ca>140 milan, or click quick chips (U21 Wonderkids, Superstars, PA ≥ 175).",
                "Click any row once to inspect the 6-axis Spotlight Radar & Top 3 Role gauges on the right; double-click any row to open its full Profile Tab.",
                "Select multiple rows (Ctrl/Shift + click), pick an action from the Mass Edit dropdown (Heal 100%, Match CA=PA, +2 All Attrs), and click Apply to Selected.",
                "Press Ctrl+K from anywhere in the app to open the unified Players & Clubs Command Palette.",
            ],
            [
                "Gõ cú pháp lọc thông minh vào ô tìm kiếm như: st u21 ca>140 milan, hoặc bấm chip lọc nhanh (Thần đồng U21, Siêu sao, PA ≥ 175).",
                "Bấm 1 lần vào một dòng để xem ngay Radar 6 trục & Top 3 vai trò ở cột phải; nhấp đúp để mở Tab Hồ sơ chi tiết.",
                "Chọn nhiều cầu thủ (giữ Ctrl/Shift + click), chọn tác vụ ở ô Hàng loạt (Chữa chấn thương, CA=PA, +2 toàn bộ chỉ số) rồi bấm Áp dụng.",
                "Nhấn Ctrl+K ở bất kỳ màn hình nào để mở bảng Tìm nhanh Cầu thủ & CLB.",
            ],
            "Use Pin A/B on the right Spotlight card (or press Ctrl+D) to queue two players for instant side-by-side comparison.",
            "Dùng nút Ghim A/B ở khung phải (hoặc nhấn Ctrl+D) để đưa 2 cầu thủ vào Khay so sánh toàn cục bất cứ lúc nào."),
        new(
            "2. Attributes & CA",
            "2. Chỉ số & CA/PA",
            "Pure-Editor Studio: Attributes, Recommended CA, Rebalance & Clone DNA",
            "Pure-Editor Studio: Chỉ số, CA gợi ý, Dồn điểm Role & Chép DNA",
            "Fine-tune player attributes intelligently without breaking CA balance.",
            "Chỉnh sửa chỉ số chuyên sâu có kiểm soát CA chuẩn và hoàn tác từng ô.",
            0,
            [
                "Watch the live Recommended CA (RCA) badge update as you edit attributes; click Match CA → RCA to align official CA with actual attribute strength.",
                "Select a tactical role button (e.g. Rebalance AF (A)) to automatically shift surplus points (such as excess Long Throws/Corners) into core role primaries without inflating CA.",
                "Every modified field shows inline +N / -N Delta Ghosting and increments the tab dirty dot (•N); Right-Click any edited row and choose Revert Field to undo just that stat.",
                "Click Clone DNA… to copy role attributes, hidden consistency/pressure, personality, or non-conflicting traits from any star mentor.",
            ],
            [
                "Theo dõi đồng hồ CA gợi ý (RCA) tự tính theo thời gian thực khi tăng/giảm chỉ số; bấm Khớp CA → Gợi ý để đồng bộ lại CA chuẩn.",
                "Bấm nút Dồn điểm Role (vd: Dồn điểm AF (A)) để hệ thống tự rút bớt điểm thừa ở các chỉ số phụ và bù sang chỉ số chính của vai trò mà không đẩy lố CA.",
                "Mỗi ô đã sửa đều hiện số chênh +N / -N và chấm đỏ trên tab (•N); Chuột phải vào bất kỳ dòng nào và chọn Khôi phục ô này để hoàn tác riêng ô đó.",
                "Bấm Chép DNA… để sao chép khung chỉ số vai trò, chỉ số ẩn, tính cách hoặc tuyệt kỹ không xung đột từ một hình mẫu.",
            ],
            "Clicking +N / Make Wonderkid or Match CA = PA wraps all field writes into one atomic Undo step (Ctrl+Z restores everything cleanly).",
            "Các thao tác nhanh (+2 Toàn bộ, CA = PA, Biến thành Wonderkid) được gom thành 1 cụm duy nhất — nhấn Ctrl+Z là hoàn tác sạch trong 1 bước."),
        new(
            "3. Positions & Feet",
            "3. Vị trí & Chân",
            "Interactive 14-Position Pitch Map & 1–20 Left / Right Foot Editor",
            "Bản đồ 14 Vị trí trên sân & Chỉnh độ thuận Chân Trái / Phải (1–20)",
            "Fast 1-click toggles for all 14 positional ratings and granular Left/Right Foot familiarity.",
            "Bật/tắt nhanh độ quen 14 vị trí bằng 1 click và tinh chỉnh chân Trái/Phải 1–20.",
            0,
            [
                "Click any Position Code button (ST, AMC, DR, WBR, MC…) inside the 4 zone panels to instant-toggle 20 ↔ 1 (Natural ↔ Unfamiliar) — click once to turn a 20 off to 1, or click again to restore 20!",
                "Click a node directly on the left 2D Pitch Map, type any 1–20 rating into a box, or use Quick Role Zone presets (Front 3, Midfield Core, Defence, Wingbacks) and Set All = 20.",
                "In the Preferred Feet (1–20) bar, adjust Left Foot / Right Foot sliders individually (live 5x RAM scale) or click the 4 quick presets: Both Feet (20/20), Left (20/12), Right (12/20), or Swap L ↔ R.",
                "Hover/Right-Click any foot row or use Ctrl+Z to revert Left+Right preset swaps atomically.",
            ],
            [
                "Bấm thẳng vào nút Mã vị trí (ST, AMC, DR, WBR, MC…) để BẬT/TẮT tức thì 20 ↔ 1 (Tự nhiên ↔ Chưa quen) — bấm vào vị trí đang 20 để tắt về 1, bấm lại lần nữa để bật lên 20!",
                "Bấm trực tiếp lên các chấm tròn trên Sân 2D bên trái, gõ thẳng số 1–20 vào ô, hoặc dùng Bộ mẫu nhanh (Bộ ba công, Tuyến giữa, Hàng thủ, Hậu vệ biên) và Đặt tất cả = 20.",
                "Ở khu Độ thuận chân Trái / Phải (1–20), tinh chỉnh riêng từng chân hoặc bấm 4 nút nhanh: Thuận 2 chân (20/20), Chân trái (20/12), Chân phải (12/20), Đổi L ↔ R.",
                "Chuột phải vào ô Chân để khôi phục, hoặc bấm Hoàn tác (Ctrl+Z) để hoàn lại nguyên cặp Trái/Phải trong 1 bước.",
            ],
            "Left/Right Foot ratings immediately update both the Hero badge and TraitFitEngine checks (e.g. Cuts Inside From Left Wing requires a strong Right Foot).",
            "Độ thuận chân Trái/Phải sẽ cập nhật thẳng lên huy hiệu Hero và hệ thống gợi ý Traits (vd: Cắt vào từ cánh trái đòi hỏi Chân phải mạnh)."),
        new(
            "4. Traits (3-Axis)",
            "4. Traits 3 Trục",
            "3-Axis Trait Advisor (Attributes + 11 Presets & Mentality + Active Tactics Sync)",
            "Tư vấn 63 Tuyệt kỹ 3 Trục (Chỉ số + Lối đá/Tâm lý + Tự đồng bộ Tactics)",
            "Recommendations tailored to the player's actual role, attributes, weak foot, and team style.",
            "Gợi ý chính xác theo đúng vị trí đang đá trong sơ đồ, lực chỉ số và lối chơi CLB.",
            0,
            [
                "The green ⚡ Synced Tactics banner auto-loads the player's real Starter XI / Backup slot, Role, Tactical Style, and Mentality from Squad Builder.",
                "Each card displays a composite FitScore (0–99); traits with weak prerequisite attributes (e.g. Long Throws < 13 or low Crossing) are auto-demoted with an amber ↓ Attribute gate explanation.",
                "Click + Add Top 4 Fitting to equip the 4 highest-scoring non-conflicting traits cleanly, or click Remove Conflicts to strip traits clashing with the selected role.",
                "Switch Target Position, Role, Style, or Mentality manually anytime to test what-if builds—then click ↺ Sync Active Tactics to snap back.",
            ],
            [
                "Thanh xanh ⚡ Theo Tactics tự động nhận đúng ô Đá chính XI / Dự bị, Vai trò, Lối đá và Tâm lý thực tế của cầu thủ từ sơ đồ đang xếp.",
                "Mỗi thẻ hiện điểm FitScore (0–99đ); các trait thiếu chỉ số nền (vd: Ném biên dài < 13, Tạt bóng yếu) tự động bị hạ hạng kèm dòng cảnh báo màu vàng ↓ Hạ hạng theo chỉ số.",
                "Bấm + Gợi ý Top 4 hợp để gắn ngay 4 tuyệt kỹ điểm cao nhất không xung đột lẫn nhau, hoặc bấm Gỡ xung đột để loại bỏ trait trái vai trò.",
                "Bạn có thể đổi tay Vị trí / Vai trò / Lối đá / Tâm lý để thử nghiệm, rồi bấm ↺ Đồng bộ lại Tactics để quay về đội hình thật.",
            ],
            "Neutral and Conflicting expanders stay expanded while you check/uncheck multiple traits inside them—no sudden collapsing.",
            "Nhóm Trung tính và Không hợp sẽ giữ nguyên trạng thái đang mở khi bạn tick chọn nhiều trait liên tiếp mà không bị tự đóng."),
        new(
            "5. Contract & Mentals",
            "5. Hợp đồng & Tính cách",
            "Contracts, Bonuses/Clauses, Determination & 8 Hidden Personality Traits",
            "Hợp đồng, Điều khoản thưởng & 8 Chỉ số Tính cách ẩn",
            "Manage wages, expiry dates, bonuses, and hidden mental growth drivers with full Undo.",
            "Chỉnh lương tuần, năm hết hạn, thưởng điều khoản và tính cách ẩn có đầy đủ Hoàn tác.",
            0,
            [
                "Use quick contract buttons (+1 Year, +3 Years, Extend to 2035, Halve Wage -50%) or edit Weekly Wage, Squad #, Contract Type, Playing Time, and Expiry Year directly.",
                "Modify individual Match Appearance, Goal, or Clean Sheet clause amounts right below (live RAM-backed when connected; full Undo/Redo in both live and offline modes).",
                "Determination and Leadership in the Personality panel sync bidirectionally with the Attributes tab and recalculate the player's FM Personality archetype live.",
                "Remember: Controversy ↓ is Lower = Better for dressing-room harmony, while Professionalism drives training progression.",
            ],
            [
                "Dùng các nút nhanh (+1 năm HĐ, +3 năm HĐ, Gia hạn tới 2035, Giảm 50% lương) hoặc nhập trực tiếp Lương tuần, Số áo, Vai trò cam kết và Năm hết hạn.",
                "Chỉnh trực tiếp tiền Thưởng ra sân / Ghi bàn / Sạch lưới ở danh sách Điều khoản bên dưới (đều hỗ trợ Hoàn tác Ctrl+Z ở cả chế độ Live lẫn Offline).",
                "Chỉ số Quyết tâm & Thủ lĩnh ở khung Tính cách đồng bộ 2 chiều với tab Chỉ số và tự tính lại Nhóm tính cách (Chuyên nghiệp, Thủ lĩnh…).",
                "Lưu ý: Gây tranh cãi ↓ (Controversy) càng thấp càng tốt cho phòng thay đồ; còn Chuyên nghiệp (Professionalism) quyết định tốc độ phát triển.",
            ],
            "All Bio & Personality tab edits increment the •N counter on the tab header so you never lose track of staged contract changes.",
            "Mọi sửa đổi ở tab Hợp đồng & Tính cách đều hiện chấm •N trên tiêu đề tab giúp bạn kiểm soát rõ thay đổi trước khi lưu."),
        new(
            "6. Squad & Test XI",
            "6. Xếp XI & Thử XI",
            "Squad Builder (98 Roles), Live FM27 XI Sync & 'Test in XI' Simulation",
            "Xếp đội hình (98 Vai trò), Khớp XI thật FM27 & Mô phỏng 'Thử vào XI'",
            "Sync your live FM27 Starting XI across 98 roles and simulate transfers without modifying your save.",
            "Đồng bộ đúng 11 cầu thủ đang đá trong FM27 chuẩn 98 role và lắp thử tân binh xem trước tăng/giảm sức mạnh.",
            2,
            [
                "When connected to FM27, Squad Builder auto-syncs your real Starting XI (toggle 'Sync FM27 XI' ↔ 'Auto Best XI' anytime). Click a pitch badge to select that slot, or double-click / right-click / 'Open Profile →' to jump to their Profile tab.",
                "In Best Candidates, switch from 'My Club' to 'All Clubs · Hunt' to scout external players, and click 'Compare: Starter vs Candidate…' (or double-click any row) to open head-to-head stats + Trait analysis.",
                "Switch to Squad Depth Matrix (top-right tab) to audit Starter + Backup coverage across all 11 tactical positions.",
                "Use Test in XI on any external player (or accept an external candidate in comparison) to preview +Δ Overall gains via the What-If banner — Matchday fitness locks live in Live Tools.",
                "Use Load .fmf tactic… on the left to auto-apply your tactic directly onto the 2D pitch (if a custom binary name hides the formation label, pick the closest Formation/Preset on the left — updates live).",
            ],
            [
                "Khi kết nối FM27, màn hình tự đồng bộ đúng 11 cầu thủ đang đá chính trong game (chuyển nhanh 'Khớp đội hình FM27' ↔ 'Tự xếp đội hình mạnh nhất'). Bấm 1 lần trên Sân 2D để chọn vị trí; nhấp đúp, chuột phải hoặc 'Mở hồ sơ →' để mở hồ sơ.",
                "Ở khung Ứng viên phù hợp, chuyển từ 'Chỉ CLB' sang 'Săn toàn cầu' để săn cầu thủ ngoài CLB, rồi bấm 'So sánh: <Đá chính> vs <Ứng viên>…' (hoặc nhấp đúp 1 dòng) để xem bảng so sánh chỉ số & Traits chi tiết.",
                "Chuyển sang chế độ Chiều sâu đội hình (góc trên phải) để kiểm tra độ dày Đá chính + Dự bị cho đủ 11 vị trí.",
                "Chức năng Thử vào XI (hoặc chấp nhận ứng viên CLB khác) giúp xem trước +Δđ Tổng XI qua banner Mô phỏng mà không chạm vào file save — các nút Sẵn sàng Top 18 nằm ở mục Công cụ Live.",
                "Nút Nạp file .fmf… tự động áp dụng thẳng lên sân 2D (không cần bấm nút thứ 2). Nếu file .fmf đặt tên riêng không chứa chữ sơ đồ, bạn chọn Sơ đồ/Phong cách ở cột trái là sân cập nhật ngay.",
            ],
            "Enabling Optimize role per slot lets TacticsEngine pick each player's highest-scoring role dynamically when swapping starters.",
            "Tích Tối ưu vai trò từng vị trí nếu muốn hệ thống tự động chọn Role điểm cao nhất theo từng cầu thủ thay vì khóa cứng 1 role."),
        new(
            "7. Deep Tactics",
            "7. Chiến thuật Sâu",
            "Tactics Rating, 4-Phase Diagnostics & Markdown Dossier Export",
            "Đánh giá Chiến thuật, Phân tích 4 Giai đoạn & Xuất báo cáo .md",
            "Audit Head-to-Head vs any opponent across 12 formations, 11 presets & 23 tactical instructions.",
            "Đối đầu 1v1 với mọi đối thủ qua 12 sơ đồ, 11 phong cách & 23 chỉ đạo FM27.",
            3,
            [
                "Pick Your XI club, Formation, Preset, and Mentality in the top bar, then select any Opponent club to compare line ratings and radar profiles in Head to Head.",
                "Check Improvements & Full XI tabs to spot weak tactical slots (+ Find backup → jumps straight to Scouting Hub filtered for that exact slot!).",
                "Open Deep Analysis to inspect 4 Phases (Build-up, Progression, Final Third, Out of Possession) plus clickable 14 In-Possession & 9 Out-of-Possession instructions.",
                "Load .fmf tactic files or click Export Dossier (.md) at top-right to save a complete bilingual Markdown tactical report.",
            ],
            [
                "Chọn CLB, Sơ đồ, Phong cách và Tâm lý của đội bạn ở thanh trên, rồi chọn CLB Đối thủ để đối chiếu ở tab Đối đầu.",
                "Xem tab Gợi ý cải thiện & Đội hình chi tiết để phát hiện lỗ hổng (bấm + Tìm dự bị → để nhảy thẳng sang Tuyển trạch lọc đúng vị trí đó!).",
                "Vào Phân tích sâu FM27 để soi 4 Giai đoạn (Triển khai, Chuyển tiếp, 1/3 cuối sân, Không bóng) và bấm xem chi tiết 23 chỉ đạo chiến thuật.",
                "Có thể nạp thử file .fmf hoặc bấm Xuất báo cáo (.md) ở góc trên phải để lưu toàn bộ phân tích chiến thuật ra file Markdown.",
            ],
            "The Traits Audit column in Full XI & Bench uses your active Tactics Preset AND Mentality together.",
            "Cột Rà soát Traits trong tab Đội hình chi tiết tự động kết hợp cả Lối đá lẫn Tâm lý thi đấu hiện tại."),
        new(
            "8. Data Hub",
            "8. Data Hub",
            "FM27 Data Hub: League Hex Radars, Attack-vs-Defence Scatter & Player Peers",
            "Data Hub FM27: 3 Radar CLB, Biểu đồ Phân tán Toàn giải & Cầu thủ vs Giải",
            "Benchmark your squad and individual stars statistically against the rest of the division.",
            "Đo đạc sức mạnh đội bóng và từng ngôi sao đặt cạnh mặt bằng chung cả giải đấu.",
            3,
            [
                "Inside Tactics & Data Hub, click Deep Analysis & Data Hub → Data Hub · League Visuals.",
                "Compare the 3 hexagonal radars (Overall, Attack, Defence) showing your club's polygon overlaid cleanly on the League Average.",
                "Hover or read the 4-Quadrant Attack-vs-Defence League Scatter to see whether your club sits in the Elite Top-Right quadrant or lags defensively.",
                "Switch to Data Hub · Player Analysis to benchmark any squad player against positional peers across the entire league on dual 6-axis radars.",
            ],
            [
                "Trong mục Đánh giá chiến thuật, mở tab Phân tích sâu FM27 & Data Hub → chọn Data Hub · Biểu đồ vs Giải đấu.",
                "Quan sát 3 biểu đồ Radar (Tổng thể, Tấn công, Phòng ngự) đặt đa giác đội bạn chồng trực tiếp lên đường Trung bình giải đấu.",
                "Xem biểu đồ Phân tán Công vs Thủ toàn giải để biết CLB đang đứng ở nhóm Ưu tú góc trên phải hay hụt công/thủ so với đối thủ cạnh tranh.",
                "Chuyển sang Data Hub · Phân tích cầu thủ để so sánh từng ngôi sao với mặt bằng các cầu thủ cùng vị trí toàn giải.",
            ],
            "If you change formation or pin new starters in Squad Builder, all Data Hub charts and league percentiles recalculate automatically.",
            "Khi bạn đổi sơ đồ hoặc ghim đá chính mới ở Xếp đội hình, toàn bộ chỉ số Data Hub tự động tính lại theo thời gian thực."),
        new(
            "9. Scouting & Compare",
            "9. Tuyển trạch & A/B",
            "Scouting Hub, Succession Planner, Hidden-Attribute Filtering & Compare Tray",
            "Trung tâm Tuyển trạch, Lọc Chỉ số ẩn & So sánh 1v1 Toàn cục",
            "Find high-ROI signings and hidden gems graded directly against your starting XI.",
            "Tìm tân binh và ngọc thô giá hời được chấm điểm trực tiếp so với trụ cột hiện tại.",
            4,
            [
                "Pick 1-click Scouting presets (U21 Wonderkids, Expiring Contracts ≤6m, Big-Match Stars, Pressing Monsters) or expand Advanced Filters (Hidden Consistency/Injury/Portability + 63 Traits).",
                "Click any row to read the full Scouting Report on the right showing exact Upgrade/Downgrade +Δ score vs your current starter in that slot, plus Pros & Cons.",
                "Use Squad Planner tab for 11-slot succession planning, Analytics & Scatter for Moneyball Age/Price vs Grade plots, and Shortlists to organize saved targets.",
                "Click Pin A/B anywhere (Players, Scouting, Editor) and press Ctrl+D to launch the global 1v1 Duel Comparison modal.",
            ],
            [
                "Bấm các preset sẵn có (Thần đồng U21, Chờ ký Bosman ≤6th, Sao Trận lớn, Quái vật Pressing) hoặc mở Bộ lọc nâng cao (lọc Chỉ số ẩn Ổn định/Chấn thương + 63 Traits + HĐ).",
                "Chọn 1 cầu thủ để đọc Phiếu báo cáo Tuyển trạch ở cột phải với mức hơn/kém +Δđ so thẳng với cầu thủ đá chính cùng vị trí và danh sách Ưu/Nhược điểm.",
                "Dùng tab Kế hoạch Đội hình để rà 11 vị trí cần nâng cấp, tab Phân tích & Biểu đồ để soi Age/Giá vs Điểm, và Shortlist để lưu danh sách theo dõi.",
                "Bấm Ghim A/B ở bất kỳ đâu rồi nhấn Ctrl+D để bật cửa sổ so sánh 1v1 chi tiết hai cầu thủ.",
            ],
            "Save custom search filters as reusable Scouting Campaigns so you can re-run the exact same hunt after every transfer window.",
            "Bạn có thể lưu bộ lọc đa điều kiện thành Chiến dịch Tuyển trạch để chạy lại đúng tiêu chí đó qua từng kỳ chuyển nhượng."),
        new(
            "10. Clubs, Regen & Safety",
            "10. CLB, Regen & Lưu an toàn",
            "Clubs/Facilities, Regen Wonderkid Studio & Fail-Closed Live Diff Safety",
            "Sửa CLB/Tài chính, Lò Regen & Kiểm soát Lưu RAM an toàn (Diff / Undo / F5)",
            "Edit club finances & infrastructure, forge Wonderkids, and verify every byte before committing.",
            "Chỉnh quỹ CLB, tạo Wonderkid ở Lò Regen và kiểm tra từng byte thay đổi trước khi lưu.",
            1,
            [
                "In Clubs & World (Section 2), edit club balance, transfer/wage budgets, ticket prices, training/youth facilities, recruitment, and Staff/World attributes.",
                "In Regen & Wonderkid Studio (Section 7), track U18/U21 intakes or open Make Wonderkid… to elevate any prospect cleanly.",
                "Click the bottom N unsaved patch(es) ▴ pill to open the Live Diff Inspector — inspect exact RAM addresses and discard individual patches with × before pressing Ctrl+S (Save to FM27).",
                "CRITICAL AFTER CLICKING 'Save to FM27': DO NOT load an old save or quit FM27 without saving inside FM27 first — switch screens inside FM27 to see changes immediately, then press Ctrl+S inside FM27.",
                "Press F5 (Reload FM27) after advancing days in-game: ShinryoFM27 preserves your open Player Tabs, rebinds frozen entries via PersonSubobjectAddress, and guards every write against stale IDs.",
            ],
            [
                "Ở mục CLB & Thế giới (Ctrl+2), chỉnh số dư, quỹ chuyển nhượng/lương, giá vé, cơ sở tập luyện/đào tạo trẻ, Staff và các quốc gia.",
                "Ở mục Lò Đào tạo & Regen (Ctrl+7), theo dõi lứa trẻ U18/U21 toàn cầu hoặc dùng Biến thành Wonderkid… cho cầu thủ tiềm năng.",
                "Bấm vào dòng N thay đổi chưa lưu ▴ ở thanh đáy để mở Live Diff Inspector — xem từng địa chỉ RAM và có thể bấm × hủy lẻ từng dòng trước khi nhấn Ctrl+S (Lưu vào FM27).",
                "⚠️ QUAN TRỌNG SAU KHI BẤM 'Lưu vào FM27': TUYỆT ĐỐI KHÔNG load lại save cũ hay thoát FM27 mà chưa save — chỉ cần chuyển sang màn hình khác trong FM27 để xem thay đổi cập nhật ngay, rồi nhấn Ctrl+S trong game.",
                "Sau khi qua ngày trong FM27, nhấn F5 (Tải lại FM27): ứng dụng giữ nguyên các tab cầu thủ đang mở, tự nối lại các cầu thủ đang đóng băng và chặn ghi nếu ID bộ nhớ bị lệch.",
            ],
            "Matchday Ready Top 18 (100% fitness + sharpness + morale) lives in Live Tools. Never reload an older save after clicking Save to FM27 — switch screen in FM27 and Ctrl+S inside FM27!",
            "Nút Sẵn sàng Top 18 (hồi 100% thể lực/tinh thần/cảm giác) nằm ở Công cụ Live. Nhớ: sau khi Lưu vào FM27 KHÔNG được load save cũ — chỉ cần chuyển màn hình trong FM27 rồi nhấn Ctrl+S!"),
        new(
            "11. FM Touch (USB)",
            "11. FM Touch (USB)",
            "FM Touch USB Live: Load Save, Edit & Save Game (iOS & Android)",
            "FM Touch USB Live: Load Game, Sửa & Lưu Save (iOS & Android)",
            "Switch Desktop ↔ FM Touch anytime, edit live RAM over USB, then save inside FM Touch.",
            "Đổi Desktop ↔ FM Touch bất cứ lúc nào, chỉnh RAM trực tiếp qua USB rồi Save ngay trong FM Touch.",
            5,
            [
                "1) Load Save First: Open FM Touch on Android or iPhone/iPad and enter your save game (not the Main Menu). Plug in USB — Android: enable USB Debugging + tap Allow (Root su, or gdbserver + adb forward); iOS: tap Trust + Apple Devices/usbmuxd + pymobiledevice3/iproxy.",
                "2) Switch & Connect: Select FM Touch · USB Live on the Start Hub (or Desktop ↔ FM Touch switch). Check the 4 readiness lights or copy setup commands in Live Tools → USB Mobile Hub, then click Connect USB (auto-calibrates into touch-android-profile.json / touch-ios-profile.json).",
                "3) Edit & Save to RAM: Edit players, clubs, traits, tactics, or Wonderkids on PC/Mac. Changes stay queued safely (Ctrl+Z to Undo, N unsaved patches to inspect) until you click Save to FM Touch (Ctrl+S), which writes asynchronously over USB without freezing the UI.",
                "4) Save Game on Device: DO NOT reload an older save! Switch tabs inside FM Touch on your phone/iPad to see the new numbers immediately, then open the in-game Save Game menu and save to disk.",
            ],
            [
                "1) Mở & Load Save trước trên máy: Vào hẳn file save trong FM Touch trên Android / iPhone / iPad (không dừng ở Menu chính). Cắm cáp USB — Android: bật Gỡ lỗi USB + Cho phép (máy Root su, hoặc gdbserver + adb forward); iOS: bấm Tin cậy + Apple Devices/usbmuxd + pymobiledevice3/iproxy.",
                "2) Chuyển chế độ & Kết nối: Chọn thẻ FM Touch · USB Live trên màn hình đầu (hoặc công tắc Desktop ↔ FM Touch). Xem 4 đèn kiểm tra / copy lệnh tại Công cụ Live → Trung tâm USB rồi bấm Kết nối USB (tự lưu cấu hình riêng touch-android-profile.json / touch-ios-profile.json).",
                "3) Sửa & Ghi vào RAM: Chỉnh cầu thủ, CLB, Traits, chiến thuật, tạo Wonderkid ngay trên máy tính. Mọi thay đổi được xếp hàng chờ kiểm tra (Ctrl+Z hoàn tác, bấm N thay đổi chưa lưu để soi Diff) rồi bấm Lưu vào FM Touch (Ctrl+S) — ghi bất đồng bộ qua USB không đơ giao diện.",
                "4) Lưu cứng Save ngay trong game: TUYỆT ĐỐI KHÔNG load lại save cũ! Chỉ cần chuyển sang tab khác rồi quay lại trong FM Touch trên điện thoại/iPad là thấy số liệu mới ngay, sau đó bấm Save Game (Lưu game) ngay trong FM Touch.",
            ],
            "Live RAM editing does not open .fm/.fmt files on disk. After advancing days in FM Touch, press F5 to reload latest RAM before editing; if USB disconnects, replug cable and press F5.",
            "Chế độ USB chỉnh trực tiếp RAM (không mở file .fm/.fmt trên đĩa). Khi chơi qua ngày mới trong FM Touch hãy bấm F5 để tải lại trước khi sửa tiếp; nếu tuột cáp chỉ cần cắm lại và bấm F5."),
    ];

    public OnboardingDialog(WorkspaceState state, Action<int> onJumpSection, int initialStep = 0, Action? onLanguageChanged = null)
    {
        _state = state;
        _onJumpSection = onJumpSection;
        _onLanguageChanged = onLanguageChanged;

        Width = 860;
        Height = 690;
        CanResize = false;
        Background = OriginTheme.CanvasBg;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _dontShowCheck = new CheckBox
        {
            IsChecked = state.Preferences.OnboardingCompleted,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 12,
            Foreground = OriginTheme.TextMuted,
        };

        _langToggleBtn.Click += (_, _) =>
        {
            var next = Loc.IsVi ? UiLanguage.English : UiLanguage.Vietnamese;
            _state.Preferences.Language = next;
            _state.Preferences.Save();
            Loc.SetLanguage(next);
            RefreshLocalizedChrome();
            SelectStep(_currentStep);
            _onLanguageChanged?.Invoke();
        };

        _step1TabBtn.Click += (_, _) => SelectStep(0);
        _step2TabBtn.Click += (_, _) => SelectStep(1);
        _step3TabBtn.Click += (_, _) => SelectStep(2);
        _backBtn.Click += (_, _) => SelectStep(_currentStep - 1);
        _nextBtn.Click += (_, _) => SelectStep(_currentStep + 1);
        _finishBtn.Click += (_, _) => CompleteAndClose(markCompleted: true);

        var titleGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        titleGrid.Children.Add(new StackPanel { Spacing = 3, Children = { _titleBlock, _subBlock } });
        SetCol(_langToggleBtn, 1);
        _langToggleBtn.VerticalAlignment = VerticalAlignment.Top;
        titleGrid.Children.Add(_langToggleBtn);

        var header = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                titleGrid,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _step1TabBtn, _step2TabBtn, _step3TabBtn } },
            },
        };

        var footer = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 11),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    _dontShowCheck,
                    SetCol(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _backBtn, _nextBtn, _finishBtn } }, 1),
                },
            },
        };

        _stepBodyHost.Margin = new Thickness(22, 14, 22, 14);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        root.Children.Add(new Border
        {
            Padding = new Thickness(22, 14, 22, 12),
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = OriginTheme.SurfaceBg,
            Child = header,
        });
        var bodyWrap = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _stepBodyHost,
        };
        Grid.SetRow(bodyWrap, 1);
        root.Children.Add(bodyWrap);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);
        Content = root;

        KeyDown += (_, ke) =>
        {
            if (ke.Key == Key.Escape)
            {
                CompleteAndClose(markCompleted: _dontShowCheck.IsChecked == true);
                ke.Handled = true;
            }
        };

        RefreshLocalizedChrome();
        SelectStep(initialStep);
    }

    void RefreshLocalizedChrome()
    {
        Title = Loc.T("Interactive Guide · ShinryoFM27-Origin", "Hướng dẫn sử dụng từng bước · ShinryoFM27-Origin");
        _titleBlock.Text = Loc.T("ShinryoFM27 · Interactive Guide", "Hướng dẫn sử dụng · ShinryoFM27");
        _subBlock.Text = Loc.T(
            "Connect your live FM27 save, explore the workspace tools, or follow the step-by-step guide for every screen.",
            "Kết nối save FM27 đang chạy, xem các công cụ chính hoặc đọc hướng dẫn từng bước cho mọi màn hình.");
        _langToggleBtn.Content = Loc.IsVi ? "🌐 Tiếng Việt → EN" : "🌐 English → VI";
        _dontShowCheck.Content = Loc.T("Enter workspace automatically next time", "Lần sau tự vào thẳng bảng làm việc");
        _step1TabBtn.Content = Loc.T("1. Connect & Graphics", "1. Kết nối & Ảnh FM27");
        _step2TabBtn.Content = Loc.T("2. Workspace Tools", "2. Các công cụ chính");
        _step3TabBtn.Content = Loc.T($"3. Screen Guide ({ScreenGuides.Count})", $"3. Từng màn hình ({ScreenGuides.Count})");
        _backBtn.Content = Loc.T("← Back", "← Quay lại");
        _finishBtn.Content = Loc.T("Done", "Đóng");
    }

    public void SelectStep(int step)
    {
        RefreshLocalizedChrome();
        _currentStep = Math.Clamp(step, 0, 2);

        _step1TabBtn.Classes.Clear();
        _step2TabBtn.Classes.Clear();
        _step3TabBtn.Classes.Clear();
        _step1TabBtn.Classes.Add(_currentStep == 0 ? "accent" : "ghost");
        _step2TabBtn.Classes.Add(_currentStep == 1 ? "accent" : "ghost");
        _step3TabBtn.Classes.Add(_currentStep == 2 ? "accent" : "ghost");

        _backBtn.IsVisible = _currentStep > 0;
        _nextBtn.IsVisible = _currentStep < 2;
        _nextBtn.Content = _currentStep == 0
            ? Loc.T("Next: Tools →", "Tiếp: Xem công cụ →")
            : Loc.T($"Next: {ScreenGuides.Count} Screen Guides →", $"Tiếp: Hướng dẫn {ScreenGuides.Count} màn hình →");

        _finishBtn.Classes.Clear();
        _finishBtn.Classes.Add(_currentStep == 2 ? "accent" : "ghost");

        _stepBodyHost.Content = _currentStep switch
        {
            0 => BuildStep1(),
            1 => BuildStep2(),
            _ => BuildStep3(),
        };
    }

    public void SelectScreenGuide(int index)
    {
        _screenGuideIndex = Math.Clamp(index, 0, ScreenGuides.Count - 1);
        if (_currentStep != 2)
            SelectStep(2);
        else
            _stepBodyHost.Content = BuildStep3();
    }

    Control BuildStep1()
    {
        bool connected = _state.World.Players.Count > 0;
        bool hasGfx = MediaAssetResolver.IndexedFaceCount > 0 || MediaAssetResolver.IndexedLogoCount > 0 || MediaAssetResolver.SearchRoots().Count > 0;

        bool isTouch = _state.IsTouchMode;
        var modeSwitchBtn = new Button
        {
            Content = isTouch ? Loc.T("Switch to Desktop", "Đổi sang Desktop") : Loc.T("Switch to FM Touch (USB)", "Đổi sang FM Touch (USB)"),
            Height = 30,
            Classes = { "ghost" },
        };
        modeSwitchBtn.Click += (_, _) =>
        {
            var next = isTouch ? FmEditionMode.Desktop : FmEditionMode.Touch;
            if (_state.IsLedgerBusy)
            {
                modeSwitchBtn.Content = Loc.T("Busy saving…", "Đang lưu…");
                return;
            }
            if (Owner is MainShellWindow shell)
            {
                var beforeMode = _state.EditionMode;
                shell.RequestSwitchEditionMode(next);
                if (_state.EditionMode == beforeMode && _state.IsSessionMismatchedFor(next) && _state.Ledger.PendingCount > 0)
                {
                    modeSwitchBtn.Content = Loc.T($"Click again ({_state.Ledger.PendingCount} unsaved)", $"Bấm lại ({_state.Ledger.PendingCount} chưa lưu)");
                    return;
                }
            }
            else if (_state.IsSessionMismatchedFor(next) && _state.Ledger.PendingCount > 0)
            {
                modeSwitchBtn.Content = Loc.T($"Save/discard {_state.Ledger.PendingCount} edit(s) first", $"Lưu/hủy {_state.Ledger.PendingCount} mục trước");
                return;
            }
            else
            {
                _state.SetEditionMode(next);
            }
            SelectStep(0);
        };

        var step1Btn = new Button
        {
            Content = isTouch ? Loc.T("Open USB Mobile Hub →", "Mở Trung tâm USB →") : Loc.T("Open Live Tools →", "Mở Công cụ Live →"),
            Height = 30,
            Classes = { connected ? "ghost" : "accent" },
        };
        step1Btn.Click += (_, _) => JumpAndClose(5);

        var card1 = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = connected ? OriginTheme.AccentEmerald : (isTouch ? OriginTheme.AccentViolet : OriginTheme.AccentCyan),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                ColumnSpacing = 12,
                Children =
                {
                    OriginTheme.Pill(connected ? Loc.T("✓ Connected", "✓ Đã kết nối") : (isTouch ? Loc.T("Step 1 · USB", "Bước 1 · USB") : Loc.T("Step 1", "Bước 1")),
                        connected ? OriginTheme.AccentEmerald : (isTouch ? OriginTheme.AccentViolet : OriginTheme.AccentCyan), 11.5),
                    SetCol(new StackPanel
                    {
                        Spacing = 4,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = isTouch
                                    ? Loc.T("Connect FM Touch via USB Cable (iOS & Android)", "Kết nối FM Touch qua cáp USB (iOS & Android)")
                                    : Loc.T("Load Live Save From Football Manager 27", "Kết nối trực tiếp save Football Manager 27"),
                                FontSize = 14.5,
                                FontWeight = FontWeight.Bold,
                                Foreground = OriginTheme.TextPrimary,
                            },
                            new TextBlock
                            {
                                Text = connected
                                    ? Loc.T($"{_state.TargetClub?.Name ?? "Live"} · {_state.World.Players.Count:N0} players loaded.", $"Đã nạp save: {_state.TargetClub?.Name ?? "Live"} · {_state.World.Players.Count:N0} cầu thủ.")
                                    : (isTouch
                                        ? Loc.T("Plug in your Android or iPhone/iPad via USB, open FM Touch with a save loaded, then open USB Mobile Hub to connect in 1 click.", "Cắm cáp USB Android hoặc iPhone/iPad, mở FM Touch vào sẵn file save rồi mở Trung tâm USB để kết nối 1 chạm.")
                                        : Loc.T("Open Football Manager 27 and load your save, then click Attach FM27 at the top-right.", "Mở Football Manager 27 và vào file save, rồi bấm Kết nối FM27 ở góc trên bên phải.")),
                                FontSize = 12.5,
                                Foreground = OriginTheme.TextSecondary,
                                TextWrapping = TextWrapping.Wrap,
                            },
                        },
                    }, 1),
                    SetCol(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { modeSwitchBtn, step1Btn } }, 2),
                },
            },
        };

        var card2 = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 12),
            Opacity = connected ? 1.0 : 0.45,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                ColumnSpacing = 12,
                Children =
                {
                    OriginTheme.Pill(Loc.T("Step 2", "Bước 2"), hasGfx ? OriginTheme.AccentEmerald : OriginTheme.TextMuted, 11.5),
                    SetCol(new StackPanel
                    {
                        Spacing = 3,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = Loc.T("FM27 Player Faces & Club Logos", "Ảnh cầu thủ & Logo CLB thật từ FM27"), FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                            new TextBlock { Text = MediaAssetResolver.SummaryText(Loc.IsVi), FontSize = 12, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap },
                        },
                    }, 1),
                },
            },
        };

        string saveShortcut = OperatingSystem.IsMacOS() ? "⌘S" : "Ctrl+S";
        var tipCard = new Border
        {
            Background = OriginTheme.SurfaceBg,
            BorderBrush = OriginTheme.AccentAmber,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10),
            Child = new TextBlock
            {
                Text = isTouch
                    ? Loc.T(
                        $"⚠️ FM Touch Save & Load Workflow (RAM Live): 1) Load save in FM Touch → 2) Connect USB & edit → 3) Save to FM Touch ({saveShortcut}) → 4) Switch tabs inside FM Touch to refresh UI, then Save Game on your device (DO NOT reload an old save!). Press F5 after advancing days.\nTip: Open tab '3. Screen Guide ({ScreenGuides.Count})' → 11. FM Touch (USB) anytime for full Android / iOS setup.",
                        $"⚠️ Quy trình Sửa & Lưu Save FM Touch (Chỉnh RAM Live): 1) Mở sẵn save trên điện thoại/iPad → 2) Nối USB & sửa trên máy tính → 3) Bấm Lưu vào FM Touch ({saveShortcut}) → 4) Chuyển tab trong FM Touch để thấy số mới rồi bấm Lưu game ngay trong FM Touch (TUYỆT ĐỐI KHÔNG load lại save cũ!). Sang ngày mới bấm F5 để tải lại.\nMẹo: Mở tab '3. Từng màn hình ({ScreenGuides.Count})' → 11. FM Touch (USB) để xem đủ hướng dẫn Android / iOS.")
                    : Loc.T(
                        $"⚠️ Important after clicking 'Save to FM27': DO NOT reload an old save! Simply switch screens inside FM27 to refresh the UI, then press {saveShortcut} inside FM27 to save permanently.\nTip: Switch to tab '3. Screen Guide ({ScreenGuides.Count})' anytime for full shortcuts (including Desktop ↔ FM Touch USB mode, Analytics & 1v1, and Tactics & Data Hub).",
                        $"⚠️ Lưu ý quan trọng khi nhấn 'Lưu vào FM27': KHÔNG load lại save cũ! Bạn chỉ cần chuyển sang tab khác trong FM27 để thấy số liệu mới, sau đó nhấn {saveShortcut} trong FM27 để lưu cứng.\nMẹo: Mở tab '3. Từng màn hình ({ScreenGuides.Count})' bất cứ lúc nào để xem hướng dẫn chi tiết từng thao tác (gồm chế độ FM Touch USB iOS/Android, Phân tích & 1v1, và bấm mã vị trí 20 ↔ 1)."),
                FontSize = 12,
                Foreground = OriginTheme.TextPrimary,
                TextWrapping = TextWrapping.Wrap,
            },
        };

        return new StackPanel { Spacing = 12, Children = { card1, card2, tipCard } };
    }

    Control BuildStep2()
    {
        bool unlocked = _state.World.Players.Count > 0;
        var primaryGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 10 };
        var primaryTools = new (int Idx, string En, string Vi, string DescEn, string DescVi, IBrush Accent)[]
        {
            (3, "Tactics & Data Hub", "Đánh giá chiến thuật", "Rate 11 starters, weak spots & league rank.", "Chấm điểm đội hình 11 người & xếp hạng giải.", OriginTheme.AccentCyan),
            (0, "Players & Edit", "Cầu thủ & Sửa chỉ số", "Search players, edit CA/PA/attributes & save.", "Tìm nhanh, sửa CA/PA/chỉ số & lưu vào FM27.", OriginTheme.AccentEmerald),
            (4, "Scouting Hub", "Tuyển trạch", "Find U21 wonderkids, 1v1 duel & bargains.", "Lọc U21, Phân tích & 1v1, mục tiêu giá hời.", OriginTheme.AccentAmber),
        };

        for (int i = 0; i < primaryTools.Length; i++)
        {
            var t = primaryTools[i];
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(12, 12),
                CornerRadius = new CornerRadius(10),
                Background = OriginTheme.CardBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                IsEnabled = unlocked,
                Content = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new TextBlock { Text = Loc.T(t.En, t.Vi), FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = t.Accent },
                        new TextBlock { Text = Loc.T(t.DescEn, t.DescVi), FontSize = 12, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    },
                },
            };
            int targetIdx = t.Idx;
            btn.Click += (_, _) => JumpAndClose(targetIdx);
            Grid.SetColumn(btn, i);
            primaryGrid.Children.Add(btn);
        }

        var secondaryGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*"), ColumnSpacing = 8 };
        var secondaryTools = new (int Idx, string En, string Vi, string DescEn, string DescVi, bool AlwaysOpen)[]
        {
            (2, "Squad Builder", "Xếp đội hình", "98 roles, depth & Test in XI.", "98 role, chiều sâu & Thử vào XI.", false),
            (1, "Clubs & World", "CLB & Thế giới", "Budgets, facilities & staff.", "Quỹ CLB, sân tập & HLV.", false),
            (6, "Regen & Wonderkids", "Lò Đào tạo & Regen", "Golden Gen, Legend DNA & Newgen.", "Thế hệ Vàng & DNA Huyền thoại.", false),
            (5, "Live Tools", "Công cụ Live", "Top 18 Ready, Freezer & RAM.", "Sẵn sàng Top 18 & Khóa thể lực.", true),
        };
        for (int i = 0; i < secondaryTools.Length; i++)
        {
            var t = secondaryTools[i];
            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(10, 8),
                CornerRadius = new CornerRadius(8),
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                IsEnabled = unlocked || t.AlwaysOpen,
                Opacity = (unlocked || t.AlwaysOpen) ? 0.85 : 0.40,
                Content = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = Loc.T(t.En, t.Vi), FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = OriginTheme.TextPrimary },
                        new TextBlock { Text = Loc.T(t.DescEn, t.DescVi), FontSize = 11.5, Foreground = OriginTheme.TextMuted, TextWrapping = TextWrapping.Wrap },
                    },
                },
            };
            int targetIdx = t.Idx;
            btn.Click += (_, _) => JumpAndClose(targetIdx);
            Grid.SetColumn(btn, i);
            secondaryGrid.Children.Add(btn);
        }

        return new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = Loc.T("CORE TOOLS (80% USAGE)", "3 CÔNG CỤ CHÍNH"), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.AccentCyan, LetterSpacing = 0.7 },
                new StackPanel { Opacity = unlocked ? 1.0 : 0.40, Children = { primaryGrid } },
                new TextBlock { Text = Loc.T("SECONDARY TOOLS", "CÔNG CỤ BỔ TRỢ"), FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextMuted, LetterSpacing = 0.7, Margin = new Thickness(0, 4, 0, 0) },
                secondaryGrid,
            },
        };
    }

    static string FormatShortcutHints(string text) => OperatingSystem.IsMacOS()
        ? text.Replace("Ctrl/", "⌘/", StringComparison.Ordinal)
              .Replace("Ctrl+", "⌘", StringComparison.Ordinal)
              .Replace("F5", "⌘R / F5", StringComparison.Ordinal)
        : text;

    Control BuildStep3()
    {
        bool vi = Loc.IsVi;
        var cur = ScreenGuides[_screenGuideIndex];
        bool unlocked = _state.World.Players.Count > 0 || cur.TargetSectionIdx == 5;

        var chipsWrap = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
        for (int i = 0; i < ScreenGuides.Count; i++)
        {
            var g = ScreenGuides[i];
            bool active = i == _screenGuideIndex;
            int cap = i;
            var chip = new Button
            {
                Content = vi ? g.ShortVi : g.ShortEn,
                Height = 27,
                Padding = new Thickness(9, 2),
                FontSize = 11.5,
                FontWeight = active ? FontWeight.Bold : FontWeight.Medium,
                Classes = { active ? "accent" : "chip" },
            };
            chip.Click += (_, _) => SelectScreenGuide(cap);
            chipsWrap.Children.Add(chip);
        }

        var jumpBtn = new Button
        {
            Content = Loc.T("Open Screen →", "Mở màn hình này →"),
            Height = 30,
            Classes = { "accent" },
            IsEnabled = unlocked,
            VerticalAlignment = VerticalAlignment.Center,
        };
        int jumpTarget = cur.TargetSectionIdx;
        jumpBtn.Click += (_, _) => JumpAndClose(jumpTarget);

        var titleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        titleRow.Children.Add(new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new TextBlock { Text = FormatShortcutHints(vi ? cur.TitleVi : cur.TitleEn), FontSize = 15.5, FontWeight = FontWeight.Bold, Foreground = OriginTheme.TextPrimary, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = FormatShortcutHints(vi ? cur.SubtitleVi : cur.SubtitleEn), FontSize = 12.5, Foreground = OriginTheme.TextSecondary, TextWrapping = TextWrapping.Wrap },
            },
        });
        SetCol(jumpBtn, 1);
        titleRow.Children.Add(jumpBtn);

        var stepsList = new StackPanel { Spacing = 8 };
        var steps = vi ? cur.StepsVi : cur.StepsEn;
        for (int s = 0; s < steps.Length; s++)
        {
            var stepRow = new Border
            {
                Background = OriginTheme.SurfaceBg,
                BorderBrush = OriginTheme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 8),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 10,
                    Children =
                    {
                        OriginTheme.Pill($"{s + 1}", OriginTheme.AccentCyan, 11),
                        SetCol(new TextBlock
                        {
                            Text = FormatShortcutHints(steps[s]),
                            FontSize = 12.5,
                            Foreground = OriginTheme.TextPrimary,
                            TextWrapping = TextWrapping.Wrap,
                            VerticalAlignment = VerticalAlignment.Center,
                        }, 1),
                    },
                },
            };
            stepsList.Children.Add(stepRow);
        }

        var tipBox = new Border
        {
            Background = new SolidColorBrush(OriginTheme.AccentEmerald.Color, 0.12),
            BorderBrush = OriginTheme.AccentEmerald,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 9),
            Child = new TextBlock
            {
                Text = $"💡 {Loc.T("Pro Tip", "Mẹo thao tác nhanh")}: {FormatShortcutHints(vi ? cur.ProTipVi : cur.ProTipEn)}",
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                Foreground = OriginTheme.AccentEmerald,
                TextWrapping = TextWrapping.Wrap,
            },
        };

        var prevScreenBtn = new Button
        {
            Content = Loc.T("◀ Prev Screen", "◀ Màn hình trước"),
            Height = 28,
            Classes = { "chip" },
            IsEnabled = _screenGuideIndex > 0,
        };
        prevScreenBtn.Click += (_, _) => SelectScreenGuide(_screenGuideIndex - 1);

        var nextScreenBtn = new Button
        {
            Content = Loc.T("Next Screen ▶", "Màn hình tiếp ▶"),
            Height = 28,
            Classes = { "chip" },
            IsEnabled = _screenGuideIndex < ScreenGuides.Count - 1,
        };
        nextScreenBtn.Click += (_, _) => SelectScreenGuide(_screenGuideIndex + 1);

        var navRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            Children =
            {
                prevScreenBtn,
                SetCol(new TextBlock
                {
                    Text = $"{_screenGuideIndex + 1} / {ScreenGuides.Count}",
                    FontSize = 11.5,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = OriginTheme.TextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }, 1),
                SetCol(nextScreenBtn, 2),
            },
        };

        var detailCard = new Border
        {
            Background = OriginTheme.CardBg,
            BorderBrush = OriginTheme.BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14),
            Child = new StackPanel
            {
                Spacing = 10,
                Children = { titleRow, OriginTheme.SectionDivider(), stepsList, tipBox, navRow },
            },
        };

        return new StackPanel { Spacing = 10, Children = { chipsWrap, detailCard } };
    }

    void JumpAndClose(int sectionIdx)
    {
        _state.Preferences.OnboardingCompleted = true;
        _state.Preferences.Save();
        _onJumpSection(sectionIdx);
        Close();
    }

    void CompleteAndClose(bool markCompleted)
    {
        bool shouldSkipNextTime = _dontShowCheck.IsChecked == true;
        if (markCompleted || _state.Preferences.OnboardingCompleted != shouldSkipNextTime)
        {
            _state.Preferences.OnboardingCompleted = shouldSkipNextTime;
            _state.Preferences.Save();
        }
        Close();
    }

    static Control SetCol(Control c, int col) { Grid.SetColumn(c, col); return c; }
}
