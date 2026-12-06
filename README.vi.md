<div align="center">

# ShinryoFM27-Origin `v3.9.4`

**Bộ công cụ Chỉnh sửa RAM Trực tiếp (Live Editor), Tư vấn Chiến thuật & Traits 3 Trục, Tuyển trạch, Data Hub & Lò Đào tạo Wonderkid cho Football Manager 27**

[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64-0EA5E9.svg)](#cài-đặt-build--chạy-thử)
[![Runtime](https://img.shields.io/badge/.NET-10.0-6366F1.svg)](#cài-đặt-build--chạy-thử)
[![UI](https://img.shields.io/badge/UI-Avalonia%2011.3-38BDF8.svg)](#toàn-bộ-màn-hình-của-bản-v394)
[![Tests](https://img.shields.io/badge/Tests-54%20Passing-22C55E.svg)](#cài-đặt-build--chạy-thử)

[English](README.md) · [Tiếng Việt](README.vi.md)

</div>

---

## Tổng quan

Phần lớn các công cụ hỗ trợ Football Manager truyền thống thường tách rời từng mảng (muốn soi cầu thủ dùng 1 app, muốn chỉnh chỉ số dùng 1 app, muốn thử chiến thuật phải tự tính ngoài), chỉnh chỉ số kiểu điền tay rời rạc thiếu kiểm soát CA, và tiềm ẩn rủi ro ghi nhầm vùng nhớ khi dữ liệu game thay đổi.

**ShinryoFM27-Origin v3.9.4** được xây dựng **mới hoàn toàn 100% từ đầu** theo giấy phép **MIT**, gom toàn bộ quy trình **Chỉnh sửa Live RAM an toàn – Xếp đội hình 98 Role – Phân tích Chiến thuật & Data Hub – Tuyển trạch đa điều kiện – Lò Đào tạo Regen/Wonderkid** vào một file `.exe` duy nhất chạy ngay trên Windows x64 (có sẵn chế độ **Sandbox Demo 20 CLB** để dùng thử và phân tích kể cả khi chưa bật FM27).

---

## Những điểm khác biệt vượt trội so với các công cụ khác

| Tiêu chí | Các công cụ chỉnh sửa / soi FM thông thường | **ShinryoFM27-Origin v3.9.4** |
| :--- | :--- | :--- |
| **Chỉnh chỉ số & Kiểm soát CA** | Nhập số từng ô thủ công, dễ làm lệch CA hoặc mất cân bằng vai trò | **Pure-Editor Studio**: có đồng hồ **CA gợi ý (RCA)** tính theo thời gian thực, **Dồn điểm chuẩn Role** (tối ưu đúng chỉ số chính của 1 trong 98 vai trò mà không đẩy lố CA), **Chép DNA thông minh**, hiển thị **Delta Ghosting (`+N`/`-N`)**, chấm số lượng thay đổi trên từng tab (`•N`) và **Chuột phải để khôi phục từng ô** |
| **Chỉnh độ thuận Chân Trái / Phải** | Chỉ hiển thị đọc hoặc chọn sơ sài | Chỉnh trực tiếp mức **1–20 riêng biệt cho cả Chân Trái và Chân Phải**, kèm 4 mẫu bấm 1 chạm (`Thuận 2 chân 20/20`, `Chân trái 20/12`, `Chân phải 12/20`, `Đổi L ↔ R`), đồng bộ thẳng lên Hero badge và gợi ý Traits |
| **Gợi ý 63 Tuyệt kỹ (Traits) thông minh 3 Trục** | Danh sách checkbox tĩnh hoặc gợi ý máy móc theo tên vị trí chung | **Tự động đồng bộ theo Tactics đang xếp** (`Đá chính XI` / `Dự bị` / `Khớp sơ đồ`), có **Cổng chỉ số (Attribute Gate)** & **Kiểm tra chân thuận** tự hạ hạng trait nếu cầu thủ không đủ lực (vd: `Ném biên xa căng` bị hạ nếu `Ném biên dài < 13`), chấm điểm theo **đủ 11 Lối đá + 7 Tâm lý**, sắp xếp theo **`FitScore` (0–99đ)** để nút **`+ Gợi ý Top 4 hợp`** luôn chọn 4 trait xịn nhất |
| **Giả lập lắp vào XI & Khay so sánh toàn cục** | Phải tự chỉnh chuyển nhượng hoặc ghi nhớ bằng tay | **Thử vào XI (What-If Simulation)**: nhấc bất kỳ cầu thủ nào (kể cả mục tiêu chuyển nhượng ngoài CLB) lắp thử vào sơ đồ hiện tại để xem ngay mức tăng/giảm **`+Nđ` Tổng XI / Công / Thủ** mà không đụng tới file save; tích hợp khay **`Ghim A/B` (`Ctrl+D`)** so sánh 1v1 mọi lúc |
| **Cơ chế an toàn RAM & Hoàn tác theo giao dịch** | Ghi đè trực tiếp xuống RAM ngay khi gõ; khó hoàn tác đồng thời nhiều ô; rủi ro ghi nhầm khi game giải phóng vùng nhớ hoặc ngắt kết nối | **Staging Ledger + Live Diff Inspector**: mọi sửa đổi được xếp hàng kiểm tra từng địa chỉ trước khi nhấn `Ctrl+S`; mỗi patch đều kèm **`MemoryTargetGuard` đóng-an-toàn** đối chiếu đúng Player/Club ID trước khi ghi; từ chối commit ảo nếu game đã tắt; **Hoàn tác / Làm lại nguyên cụm (`Ctrl+Z` / `Ctrl+Y`)** chỉ với 1 bấm cho các thao tác nhiều trường |
| **Chuẩn bị Top 18 trận đấu & Đóng băng tự động** | Phải chỉnh hồi thể lực từng người; freeze hay hỏng sau khi qua ngày / reload | **Sẵn sàng Top 18 + Đóng băng tự bắt lại địa chỉ**: 1 click hồi 100% Thể lực / Cảm giác bóng / Tinh thần cho 11 đá chính + 7 dự bị mạnh nhất và đóng băng tự động; khi bấm `F5` nạp lại game, địa chỉ đóng băng tự động ánh xạ lại qua `PersonSubobjectAddress` và **không đá người dùng khỏi tab cầu thủ đang mở** |
| **Tự dò tìm cấu trúc bộ nhớ (Auto-Calibrator)** | Phụ thuộc bảng offset đóng gói cứng từ bên thứ ba, dễ gãy khi game cập nhật | `Fm27RuntimeScanner` phân tích **PE32+ / MSVC x64 RTTI & Vtable** tự động ngay lúc chạy + thuật toán **tự khôi phục ngày trong game (`GameDate`)** theo cụm ngày hợp đồng, hoàn toàn không chứa bảng offset bên thứ ba |
| **Tactics 98 Role + Data Hub + Scouting + Regen** | Tách rời từng phần mềm hoặc phụ thuộc biểu đồ hạn chế trong game | **98 vai trò FM27 riêng biệt**, 12 sơ đồ + đọc file `.fmf`, phân tích **4 Giai đoạn / 23 Chỉ đạo**, xuất **Báo cáo chiến thuật `.md`**, **3 biểu đồ Radar CLB vs Giải đấu**, biểu đồ **Phân tán Công/Thủ toàn giải**, bộ lọc **Tuyển trạch (chỉ số thật + ẩn + 63 Traits + HĐ)**, sửa **CLB/Tài chính/Cơ sở vật chất/Staff**, và **Lò Wonderkid** |
| **Giao diện Tiếng Việt bản địa & Tối/Sáng chuẩn** | Giao diện cũ chật hẹp, thiếu tiếng Việt tự nhiên | Thiết kế **Avalonia 11.3** hiện đại, chuyển đổi **Tiếng Việt / English** và **Tối / Sáng (WCAG)** tức thì, tự nhận diện bộ **Ảnh cầu thủ / Logo CLB (Facepack / Logopack)** sẵn có trên máy, bảng tìm nhanh **`Ctrl+K`** |
| **Miễn phí 100%, Portable & Mã nguồn mở (MIT)** | Khóa tính năng trả phí, gắn quảng cáo hoặc đóng mã nguồn | Chạy thẳng bằng 1 file `.exe` độc lập, sạch sẽ, dữ liệu cá nhân lưu riêng tại `%LocalApplicationData%\ShinryoFM27-Origin\` |

---

## Toàn bộ màn hình của bản v3.9.4

### 1. Danh sách Cầu thủ, Tìm kiếm thông minh & Spotlight Radar
Hỗ trợ cú pháp lọc nhanh (`st u21 ca>140 milan`), xem ngay biểu đồ lục giác 6 trục + Top 3 vai trò ở khung Chi tiết bên phải, ghim so sánh `A/B`, thử vào XI hoặc sửa hàng loạt.
![Danh sách cầu thủ](docs/screenshots/01-players-browser.png)

### 2. Pure-Editor Studio (`CA/PA`, Dồn điểm Role, Delta Ghosting & Khay so sánh)
Theo dõi **CA gợi ý**, nút **Khớp CA → Gợi ý**, đánh dấu thay đổi trực quan trên từng chỉ số (`+3`) và tiêu đề tab (`•1`), khay **`So sánh: A vs B`** trên thanh công cụ, cùng nút **Hoàn tác / Lưu vào Game**.
![Pure Editor Studio](docs/screenshots/02-player-studio-editor.png)

### 3. Bản đồ 14 Vị trí trên sân & Chỉnh độ thuận Chân Trái / Phải (1–20)
Chạm trực tiếp vào node vị trí trên sân hoặc kéo số 1–20 cho 14 vị trí và **Độ thuận chân Trái / Phải** (có 4 preset nhanh `Thuận 2 chân 20/20`, `Chân trái 20/12`, `Chân phải 12/20`, `Đổi L ↔ R` hỗ trợ Hoàn tác trong 1 bước).
![Vị trí và Chân thuận](docs/screenshots/03-positions-and-feet.png)

### 4. Tư vấn 63 Tuyệt kỹ (Traits) thông minh 3 Trục
Tự đồng bộ đúng vị trí & vai trò trên sơ đồ (`⚡ Theo Tactics (4-2-3-1) · Đá chính XI: DR · FB (S) · Gegenpress · Tích cực`), lọc chéo **Chỉ số thật + Chân thuận + Lối đá + Tâm lý**, và xếp hạng giảm dần theo **`FitScore` (`99đ -> 84đ`)**.
![Tư vấn Traits 3 trục](docs/screenshots/04-traits-3axis-advisor.png)

### 5. Xếp đội hình 98 Vai trò & Mô phỏng "Thử vào XI"
Xây dựng đội hình tối ưu theo từng sơ đồ / vai trò, kiểm tra chiều sâu 11 vị trí, nạp file `.fmf`, bấm **Sẵn sàng Top 18**, hoặc **Thử lắp cầu thủ bất kỳ vào XI** để đo chênh lệch điểm tổng XI theo thời gian thực.
![Xếp đội hình và Mô phỏng XI](docs/screenshots/05-squad-builder-sim.png)

### 6. Phân tích Chiến thuật FM27 chuyên sâu (4 Giai đoạn & 23 Chỉ đạo)
Đánh giá điểm nghẽn từng tuyến, cảnh báo cầu thủ hụt thể lực / bình tĩnh / trái sở trường / trait xung đột ngay theo vai trò thực tế, và xuất báo cáo `.md`.
![Phân tích chiến thuật sâu](docs/screenshots/06-tactics-deep-analysis.png)

### 7. Data Hub FM27 — 3 Radar CLB & Biểu đồ Phân tán Toàn giải
Đối chiếu trực tiếp sức mạnh **Tổng thể · Tấn công · Phòng ngự** của CLB bạn với mặt bằng giải đấu, kèm biểu đồ phân tán 4 góc phần tư Công vs Thủ toàn giải.
![Data Hub Giải đấu](docs/screenshots/07-datahub-league-visuals.png)

### 8. Trung tâm Tuyển trạch & Kế hoạch thay thế XI
Chấm điểm **Hạng A / B / C / D** cho mọi mục tiêu theo từng ô đội hình hiện tại, kết hợp lọc đa điều kiện (chỉ số thật, chỉ số ẩn *Ổn định / Trận lớn / Chấn thương*, 63 Traits, thời hạn HĐ) và lưu chiến dịch tìm kiếm.
![Trung tâm Tuyển trạch](docs/screenshots/08-scouting-workbench.png)

### 9. Quản lý CLB, Tài chính, Cơ sở vật chất & Staff
Chỉnh sửa số dư, ngân sách chuyển nhượng/quỹ lương, giá vé, hệ thống sân tập, đào tạo trẻ, danh tiếng và kiểm tra các rủi ro hợp đồng / tài chính trong CLB.
![CLB và Thế giới](docs/screenshots/09-clubs-and-world.png)

### 10. Lò Đào tạo Regen & Nâng cấp Wonderkid
Theo dõi lứa cầu thủ trẻ U18/U21, đối chiếu Thế hệ vàng và áp dụng nhanh các mẫu **Biến thành Wonderkid / Hình mẫu Huyền thoại**.
![Lò Đào tạo và Regen](docs/screenshots/10-regen-wonderkid-studio.png)

### 11. Giao diện Sáng (Light WCAG) & Đổi ngôn ngữ VI / EN tức thì
Hỗ trợ cả giao diện **Tối (Dark)** dịu mắt lẫn **Sáng (Light)** tương phản cao, chuyển đổi mượt mà mà không mất trạng thái chỉnh sửa.
![Giao diện Sáng](docs/screenshots/11-light-theme.png)

---

## Kiến trúc hệ thống

- **`ShinryoOrigin.Core`**: Mô hình domain (54 chỉ số, 63 Traits, 14 vị trí, 8 chỉ số tính cách ẩn, điều khoản hợp đồng, CLB, Staff, SVĐ, Giải đấu), kênh đọc/ghi Win32 (`Win32MemoryChannel` + `VirtualQueryEx`), `Fm27RuntimeScanner` tự dò PE32+ / MSVC x64 RTTI & Vtable, `Fm27LiveSession` kèm **`MemoryTargetGuard` đóng-an-toàn**, `TransactionLedger` (Hoàn tác/Làm lại theo Batch, Diff staging, `MassEditEngine`), `FreezeRegistry`, và kho lưu trữ cục bộ tách biệt tại `%LocalApplicationData%\ShinryoFM27-Origin\`.
- **`ShinryoOrigin.Analytics`**: `RoleCatalog` (98 vai trò FM27 riêng biệt), `TraitFitEngine` (3 trục: chỉ số thật/chân thuận + 11 lối đá + 7 tâm lý + đồng bộ Tactics), `AttributeStudioEngine` (RCA, Dồn điểm Role, Chép DNA), `FormationCatalog` (12 sơ đồ + đọc `.fmf`), `TacticsEngine`, `LeagueDataHubEngine`, `TacticsDossierExporter` (`.md`), và `ScoutingWorkbenchEngine`.
- **`ShinryoOrigin.Desktop`**: Ứng dụng Windows x64 Avalonia 11.3, đồ họa vector gốc (`HexRadarChart`, `LeagueScatterChart`, `TacticalPitchControl`, `PositionMapControl`, `MetricBar`, `DuelBar`), tự nhận diện bộ ảnh/logo FM tại máy người dùng, song ngữ VI/EN và 2 giao diện Dark/Light.
- **`ShinryoOrigin.Tests`**: Bộ 54 bài test xUnit kiểm chứng logic phân tích, ghi/hoàn tác RAM giả lập và render giao diện headless.

---

## Phím tắt nhanh

| Phím tắt | Chức năng |
| :--- | :--- |
| `Ctrl+K` | Mở bảng **Tìm nhanh Cầu thủ & CLB** |
| `Ctrl+S` | **Lưu các thay đổi đang chờ** xuống game (hoặc Sandbox) |
| `Ctrl+Z` / `Ctrl+Y` | **Hoàn tác / Làm lại** nguyên cụm thao tác |
| `Ctrl+D` | **Ghim / So sánh nhanh** cầu thủ đang xem vào Khay A/B |
| `Ctrl+1` – `Ctrl+7` | Chuyển nhanh giữa 7 màn hình chức năng |
| `F5` | **Tải lại dữ liệu FM27 sống** (vẫn giữ nguyên tab cầu thủ & màn hình hiện tại) |
| `F1` | Mở hộp thoại Hướng dẫn & Phím tắt |

---

## Cài đặt, Build & Chạy thử

### Yêu cầu khi build từ mã nguồn
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/) *(bản `.exe` phát hành sẵn là bản độc lập tự chứa runtime, người dùng cuối không cần cài thêm .NET)*

### Chạy bộ kiểm thử Release (54 tests)
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
```

### Đóng gói bản Portable phát hành
```powershell
.\scripts\build-release.ps1 -Version 3.9.4
```
Xuất ra file chạy độc lập tại `dist\ShinryoFM27-Origin\ShinryoFM27-Origin.exe` (hoặc `dist\ShinryoFM27-Origin-v3.9.4\`) kèm gói `dist\ShinryoFM27-Origin-v3.9.4-win-x64.zip` và `SHA256SUMS.txt`.

---

## Giấy phép

Phát hành theo giấy phép [MIT License](LICENSE).
