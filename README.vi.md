<div align="center">

# ShinryoFM27-Origin `v3.11.1`

**Bộ công cụ Chỉnh sửa RAM Trực tiếp (Desktop + FM Touch USB), Tư vấn Chiến thuật & Traits 3 Trục, Tuyển trạch, Data Hub & Hướng dẫn Từng bước Song ngữ (VI / EN) cho Football Manager 27 trên Windows x64 & macOS (Apple Silicon / Intel)**

[![Tải Bản Chạy Ngay](https://img.shields.io/badge/T%E1%BA%A2I_B%E1%BA%A2N_CH%E1%BA%A0Y_NGAY-v3.11.1_(.exe_%2F_MacBook)-22C55E?style=for-the-badge)](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/latest)

[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20macOS%20arm64%2Fx64-0EA5E9.svg)](#%EF%B8%8F-t%E1%BA%A3i-v%E1%BB%81-s%E1%BB%AD-d%E1%BB%A5ng-ngay-kh%C3%B4ng-c%E1%BA%A7n-c%C3%A0i-net--kh%C3%B4ng-c%E1%BA%A7n-code)
[![Runtime](https://img.shields.io/badge/.NET-10.0-6366F1.svg)](#d%C3%A0nh-cho-l%E1%BA%ADp-tr%C3%ACnh-vi%C3%AAn-t%E1%BB%B1-build-t%E1%BB%AB-m%C3%A3-ngu%E1%BB%93n)
[![UI](https://img.shields.io/badge/UI-Avalonia%2011.3-38BDF8.svg)](#h%C6%B0%E1%BB%9Bng-d%E1%BA%ABn-chi-ti%E1%BA%BFt-t%E1%BB%ABng-m%C3%A0n-h%C3%ACnh-v3111)
[![Tests](https://img.shields.io/badge/Tests-101%20Passing-22C55E.svg)](#d%C3%A0nh-cho-l%E1%BA%ADp-tr%C3%ACnh-vi%C3%AAn-t%E1%BB%B1-build-t%E1%BB%AB-m%C3%A3-ngu%E1%BB%93n)

[English](README.md) · [Tiếng Việt](README.vi.md)

</div>

---

## ⬇️ Tải Về Sử Dụng Ngay (Không Cần Cài .NET / Không Cần Code)

> [!IMPORTANT]
> **KHÔNG BẤM nút xanh `<> Code → Download ZIP` ở góc trên!**  
> Nút đó chỉ tải **mã nguồn thô** cho lập trình viên — **bên trong KHÔNG có file `.exe` hay app cho Mac đâu!**  
> Hãy tải trực tiếp đúng bản cho máy của bạn trong bảng dưới đây (hoặc bấm mục **Releases** ở cột bên phải).

| Bạn Đang Dùng Máy Nào? | Tải Đúng File Này | Cách Mở Nhanh (30 Giây) |
| :--- | :--- | :--- |
| **Máy Windows (PC / Laptop Win 10 & 11)** | **[`ShinryoFM27-Origin-v3.11.1-Windows-64bit.exe`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-Windows-64bit.exe)** *(Khuyên dùng — bấm chạy thẳng)*<br>hoặc **[`ShinryoFM27-Origin-v3.11.1-Windows-Portable.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-Windows-Portable.zip)** *(bản nén ZIP)* | Bấm đúp file `.exe` để mở ngay (không cần cài thêm gì). Nếu Windows Defender hiện màn hình xanh chặn app mới, bấm **More info → Run anyway**. |
| **MacBook chip Apple Silicon (M1 / M2 / M3 / M4 — 2020 trở lên)** | **[`ShinryoFM27-Origin-v3.11.1-MacBook-AppleSilicon-M1-M2-M3-M4.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-MacBook-AppleSilicon-M1-M2-M3-M4.zip)** | Giải nén → kéo **`ShinryoFM27-Origin.app`** vào thư mục **Applications**.<br>Lần đầu mở nếu macOS báo chưa xác minh nhà phát triển, mở **Terminal** chạy 1 dòng: `xattr -cr /Applications/ShinryoFM27-Origin.app` |
| **MacBook chip Intel (đời cũ 2019 trở về trước)** | **[`ShinryoFM27-Origin-v3.11.1-MacBook-Intel-OldMac.zip`](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/download/v3.11.1/ShinryoFM27-Origin-v3.11.1-MacBook-Intel-OldMac.zip)** | Giải nén → kéo vào **Applications** → chạy 1 lần `xattr -cr /Applications/ShinryoFM27-Origin.app` nếu macOS cảnh báo. |

> **Cách kiểm tra MacBook chip gì trong 3 giây:** Bấm **Logo Táo (``)** góc trên trái → **Giới thiệu về máy Mac này (About This Mac)**: thấy **Apple M1/M2/M3/M4** chọn bản **AppleSilicon**; thấy **Intel** chọn bản **Intel-OldMac**.

---

## Tổng quan

Phần lớn các công cụ hỗ trợ Football Manager truyền thống thường tách rời từng mảng (muốn soi cầu thủ dùng một phần mềm, muốn chỉnh chỉ số mở phần mềm khác, muốn thử chiến thuật phải tự tính ngoài), sửa chỉ số kiểu nhập tay rời rạc không kiểm soát CA, thiếu hướng dẫn trực quan cho người mới và tiềm ẩn rủi ro ghi nhầm vùng nhớ khi game qua ngày.

**ShinryoFM27-Origin v3.11.1** được xây dựng **mới hoàn toàn 100% từ đầu** theo giấy phép **MIT**, gom toàn bộ quy trình **Chỉnh sửa Live RAM đóng-an-toàn (cả bản Desktop lẫn FM Touch USB iOS/Android) – Xếp đội hình 98 Role – Phân tích Chiến thuật & Data Hub – Tuyển trạch đa điều kiện – Lò Đào tạo Regen/Wonderkid – Chọn ngôn ngữ bằng 2 lá cờ Việt Nam / Mỹ mọi lúc – kèm Hướng dẫn tương tác từng bước 11 màn hình ngay trong app** vào bản chạy độc lập cho **Windows x64 (`.exe`) và macOS Apple Silicon / Intel (`.app`)** (kèm chế độ **Sandbox Demo 20 CLB** trải nghiệm ngay khi chưa mở game).

---

## Những điểm khác biệt vượt trội so với các công cụ khác

| Tiêu chí | Các công cụ chỉnh sửa / soi FM thông thường | **ShinryoFM27-Origin v3.11.1** |
| :--- | :--- | :--- |
| **Chế độ Desktop ↔ FM Touch USB** *(Cải tiến ở `v3.11.1`)* | Chỉ chạy cho bản PC/Mac, không hỗ trợ chỉnh live điện thoại / iPad | **Thẻ chọn chế độ không tự tắt khi mở app** (giữ nguyên bảng chọn Desktop & FM Touch để bạn bấm) + **Nút chuyển nhanh Desktop ↔ FM Touch** + **Trung tâm USB Mobile có đèn dẫn đường**: tự dò cáp **Android** (ADB Root / ADB Forward + GDB-RSP, hỗ trợ cả APK `extractNativeLibs="false"` Android 10–15) & **iOS / iPadOS** (Apple `usbmuxd` / `pymobiledevice3` / `iproxy`), 4 đèn kiểm tra môi trường, nút kết nối thông minh 1 chạm, lệnh copy sẵn theo thiết bị, ghi RAM USB bất đồng bộ không đứng UI, và cô lập riêng `touch-android-profile.json` / `touch-ios-profile.json` *(xem [Mục 13](#13-h%C6%B0%E1%BB%9Bng-d%E1%BA%ABn-d%C3%B9ng-fm-touch-usb--load-game-s%E1%BB%ADa--l%C6%B0u-save-android--ios) cho quy trình Sửa & Lưu save)* |
| **Chỉnh chỉ số & Kiểm soát CA** | Nhập số từng ô thủ công, dễ làm lệch CA hoặc mất cân bằng vai trò | **Pure-Editor Studio**: có đồng hồ **CA gợi ý (RCA)** tính theo thời gian thực, **Dồn điểm chuẩn Role** (tối ưu đúng chỉ số chính của 1 trong 98 vai trò mà không đẩy lố CA), **Chép DNA thông minh**, hiển thị **Delta Ghosting (`+N`/`-N`)**, chấm số lượng thay đổi trên từng tab (`•N`) và **Chuột phải để khôi phục từng ô** |
| **Vị trí & Chân Trái / Phải** | Gõ tay từng số cho 14 vị trí; chỉnh chân thuận sơ sài | **Bấm 1 chạm nút Mã vị trí (`ST`, `AMC`, `DR`…) để BẬT/TẮT tức thì `20 ↔ 1`**, bản đồ **Sân 2D tương tác**, và thanh **Chân Trái / Phải 1–20 riêng biệt** kèm 4 preset nhanh (`Thuận 2 chân 20/20`, `Chân trái 20/12`, `Chân phải 12/20`, `Đổi L ↔ R`) |
| **Gợi ý 63 Tuyệt kỹ (Traits) 3 Trục** | Danh sách checkbox tĩnh hoặc gợi ý máy móc theo vị trí chung | **Tự động đồng bộ theo Tactics đang xếp** (`Đá chính XI` / `Dự bị` / `Khớp sơ đồ`), có **Cổng chỉ số (Attribute Gate)** & **Kiểm tra chân thuận** tự hạ hạng trait nếu cầu thủ thiếu lực (vd: `Ném biên xa căng` hạ nếu `Ném biên dài < 13`), chấm điểm theo **đủ 11 Lối đá + 7 Tâm lý**, sắp xếp theo **`FitScore` (0–99đ)** cho nút **`+ Gợi ý Top 4 hợp`** |
| **Giả lập lắp vào XI & Khay so sánh** | Phải tự chỉnh chuyển nhượng hoặc ghi nhớ bằng tay | **Thử vào XI (What-If Simulation)**: nhấc bất kỳ cầu thủ nào (kể cả mục tiêu chuyển nhượng ngoài CLB) lắp thử vào sơ đồ để xem ngay mức tăng/giảm **`+Nđ` Tổng XI / Công / Thủ** mà không đụng tới save; tích hợp khay **`Ghim A/B` (`Ctrl+D`)** so sánh 1v1 mọi nơi |
| **Cơ chế an toàn RAM & Hoàn tác** | Ghi đè trực tiếp xuống RAM ngay khi gõ; khó hoàn tác đồng thời nhiều ô; rủi ro ghi nhầm khi game giải phóng vùng nhớ hoặc ngắt kết nối | **Staging Ledger + Live Diff Inspector**: mọi sửa đổi được xếp hàng kiểm tra từng byte trước khi nhấn `Ctrl+S`; mỗi patch kèm **`MemoryTargetGuard` đóng-an-toàn** đối chiếu Player/Club ID; từ chối lưu ảo nếu game đã tắt; **Hoàn tác / Làm lại nguyên cụm (`Ctrl+Z` / `Ctrl+Y`)** |
| **Chuẩn bị Top 18 & Tự nối Freeze** | Hồi thể lực từng người; freeze hay hỏng sau khi qua ngày / F5 | **Sẵn sàng Top 18 + Đóng băng tự bắt lại địa chỉ**: 1 click hồi 100% Thể lực / Cảm giác bóng / Tinh thần cho 11 đá chính + 7 dự bị mạnh nhất; nhấn `F5` tự động nối lại địa chỉ freeze qua `PersonSubobjectAddress` và **không đá người dùng khỏi tab đang mở** |
| **Tự dò bộ nhớ (Auto-Calibrator)** | Phụ thuộc bảng offset đóng gói cứng từ bên thứ ba | `Fm27RuntimeScanner` phân tích **PE32+ (MSVC x64) & Mach-O 64-bit (Itanium C++ ABI)** ngay lúc chạy + tự khôi phục `GameDate` theo cụm ngày hợp đồng, 0% bảng offset bên thứ ba |
| **Tactics 98 Role + Data Hub + Regen** | Tách rời từng app hoặc thiếu biểu đồ tổng quan giải đấu | **98 vai trò FM27**, 12 sơ đồ + đọc `.fmf`, **4 Giai đoạn / 23 Chỉ đạo**, xuất `.md`, **3 Radar CLB vs Giải**, **Phân tán Công/Thủ toàn giải**, lọc **Tuyển trạch đa điều kiện**, sửa **CLB/Staff**, và **Lò Wonderkid** |
| **Onboarding Từng bước Song ngữ** | Khó biết hết tính năng ẩn & phím tắt hữu ích | **Màn hình chọn 2 lá cờ Việt Nam / Mỹ** + Nút đổi cờ **Tiếng Việt / English** ngay màn hình đầu & thanh đáy (chuột phải / `F1` mở lại bảng cờ lớn) + **Hướng dẫn 11 Màn hình** ngay trong app |
| **Miễn phí 100%, Portable & MIT** | Khóa tính năng trả phí, gắn quảng cáo hoặc đóng mã nguồn | Chạy thẳng bằng **`.exe` (Windows x64) hoặc `.app` (macOS Apple Silicon / Intel)**, dữ liệu lưu riêng (`%LocalApplicationData%\ShinryoFM27-Origin\` hoặc `~/Library/Application Support/ShinryoFM27-Origin/`) |

---

## Hướng dẫn Chi tiết Từng màn hình (`v3.11.1`)

*(Toàn bộ ảnh giao diện dưới đây chụp trực tiếp từ bản tiếng Anh để đồng bộ cho cộng đồng GitHub; ở lần mở đầu tiên bạn chọn **lá cờ Việt Nam (`Tiếng Việt`)** hoặc **lá cờ Mỹ (`English`)**, và ở những lần mở sau luôn có nút cờ chuyển **`Tiếng Việt` | `English`** ngay trên màn hình khởi động lẫn góc dưới bên phải.)*

### 0. Chọn Ngôn ngữ & Thẻ Chọn Chế độ Desktop / FM Touch
![First-Launch Language Picker](docs/screenshots/00-language-picker.png)

**Hướng dẫn thao tác từng bước:**
1. Lần mở **ShinryoFM27-Origin** đầu tiên, bảng chọn 2 lá cờ **Việt Nam (`Tiếng Việt`)** và **Hoa Kỳ (`English`)** hiện ra để bạn chọn trước khi vào app.
2. Từ các lần mở sau, màn hình khởi động giữ nguyên **2 thẻ chọn chế độ `Football Manager 27 · Desktop` và `FM Touch · USB Live`** kèm cụm nút cờ **`Tiếng Việt` | `English`** ngay góc phải tiêu đề — không bao giờ tự động tắt mất trước khi bạn kịp bấm chọn!
3. Bạn luôn có thể đổi ngôn ngữ bất cứ lúc nào ở pill cờ **`Tiếng Việt` / `English`** dưới thanh trạng thái (hoặc chuột phải / nhấn **`F1`** để mở lại bảng chọn 2 lá cờ lớn).

---

### 1. Danh sách Cầu thủ, Lọc thông minh & Sửa hàng loạt
![Players Browser](docs/screenshots/01-players-browser.png)

**Hướng dẫn thao tác từng bước:**
1. Gõ cú pháp lọc thông minh vào thanh tìm kiếm (vd: `st u21 ca>140 milan`) hoặc bấm nhanh các chip lọc (**U21 Wonderkids**, **Superstars CA ≥ 165**, **PA ≥ 175**).
2. **Bấm 1 lần** vào một dòng bất kỳ để xem ngay **Radar 6 trục** và **Top 3 vai trò hợp nhất** ở cột Spotlight bên phải.
3. **Nhấp đúp** vào dòng (hoặc bấm **Open Profile**) để mở Tab Hồ sơ cầu thủ; giữ `Ctrl` / `Shift` chọn nhiều dòng rồi chọn tác vụ ở ô Hàng loạt và bấm **Áp dụng**.

---

### 2. Pure-Editor Studio (`Chỉ số`, `CA gợi ý`, `Dồn điểm Role` & `Chép DNA`)
![Player Studio Editor](docs/screenshots/02-player-studio-editor.png)

**Hướng dẫn thao tác từng bước:**
1. Chỉnh các chỉ số trực tiếp và quan sát **Rec CA** (CA gợi ý) tự cập nhật; bấm **Sync CA → Rec** để khớp lại CA chính thức đúng với lực thực tế.
2. Bấm nút tối ưu theo vai trò (vd: **Focus Role Budget (AF (A))**) để hệ thống tự rút bớt điểm thừa ở các chỉ số phụ và bù sang chỉ số chính mà không đẩy lố CA.
3. Mọi ô đã sửa đều hiện **`+N` / `-N` (Delta Ghosting)** và tăng số đếm trên tiêu đề tab (`•1`). **Chuột phải vào bất kỳ dòng chỉ số nào** → **Revert Field** để khôi phục riêng ô đó, hoặc bấm **Clone DNA…** để chép DNA từ hình mẫu.

---

### 3. Bản đồ 14 Vị trí trên sân & Chỉnh độ thuận Chân Trái / Phải (1–20)
![Positions and Feet](docs/screenshots/03-positions-and-feet.png)

**Hướng dẫn thao tác từng bước:**
1. **Bấm thẳng vào nút Mã vị trí (`ST`, `AMC`, `DR`, `WBR`, `MC`…)** trong bảng 4 tuyến để **BẬT/TẮT tức thì `20 ↔ 1`** (`Tự nhiên ↔ Chưa quen`) — bấm vào vị trí đang `20` để tắt nhanh về `1`, hoặc bấm lại lần nữa để bật lên `20`!
2. Ngoài ra có thể chạm trực tiếp lên các chấm tròn trên **Sân 2D bên trái**, gõ số `1–20` vào ô, hoặc dùng Bộ mẫu nhanh (**Front 3**, **Midfield Trio**, **Back Line**, **Wingbacks**, **All 14 = 20**).
3. Ở thanh **PREFERRED FEET (1–20)**, kéo mức **Chân Trái / Phải** riêng biệt (tự nhân hệ số x5 xuống RAM) hoặc bấm 4 nút nhanh (**Both Feet 20/20**, **Left 20/12**, **Right 12/20**, **Swap L ↔ R**)—mọi thay đổi cặp chân đều hoàn tác gọn trong 1 bước **`Ctrl+Z`**.

---

### 4. Tư vấn 63 Tuyệt kỹ (Traits) thông minh 3 Trục
![3-Axis Trait Advisor](docs/screenshots/04-traits-3axis-advisor.png)

**Hướng dẫn thao tác từng bước:**
1. Quan sát thanh xanh **`⚡ Synced Tactics`** — màn hình tự động nhận đúng ô Đá chính / Dự bị, Vai trò, Lối đá và Tâm lý thực tế từ sơ đồ đang xếp (vd: `4-2-3-1 · Starter XI · DR · FB (S) · Gegenpress · Positive`).
2. Xem điểm tổng hợp **`FitScore` (0–99)** trên từng thẻ và các dòng giải thích chỉ số nền (những trait thiếu chỉ số hoặc trái chân thuận sẽ tự động bị hạ hạng kèm dòng cảnh báo màu vàng **`↓ Attribute gate`** thay vì gợi ý bừa).
3. Bấm **`+ Add Top 4 Fitting`** để gắn ngay 4 tuyệt kỹ điểm cao nhất không xung đột, bấm **Remove Conflicts** để gỡ trait trái vai trò, hoặc tự chỉnh bộ lọc rồi bấm **`↺ Sync Active Tactics`** để quay về sơ đồ thật.

---

### 5. Xếp đội hình 98 Vai trò & Mô phỏng "Thử vào XI"
![Squad Builder Sim](docs/screenshots/05-squad-builder-sim.png)

**Hướng dẫn thao tác từng bước:**
1. Bấm trực tiếp vào bất kỳ cầu thủ nào trên **Sân 2D** để xem danh sách ứng viên thay thế, chip đánh giá Traits và đổi Role/Nhiệm vụ trong **98 vai trò FM27**.
2. Chuyển sang **Squad Depth Matrix (11 Slots)** ở góc trên phải để kiểm tra độ dày Đá chính + Dự bị ở đủ 11 vị trí, hoặc nạp file chiến thuật `.fmf`.
3. Bấm **Matchday Top 18** trước trận lớn (có thể bật kèm Đóng băng), hoặc bấm **Test in XI** từ bất kỳ hồ sơ nào để xem banner **WHAT-IF XI SIM** đo ngay mức tăng/giảm `+Δ` tổng XI mà không đụng vào file save.

---

### 6. Đánh giá Chiến thuật & Phân tích sâu FM27 (4 Giai đoạn & 23 Chỉ đạo)
![Tactics Deep Analysis](docs/screenshots/06-tactics-deep-analysis.png)

**Hướng dẫn thao tác từng bước:**
1. Chọn CLB, Sơ đồ, Lối đá và Tâm lý đội bạn ở thanh trên rồi chọn bất kỳ **Đối thủ** nào để soi tương quan từng tuyến và Radar trong tab **Head to Head**.
2. Kiểm tra tab **Improvements** và **Full XI & Bench** (mỗi ô tự rà soát Traits theo cả Lối đá lẫn Tâm lý; vị trí thiếu dự bị có nút **`+ Find backup →`** nhảy thẳng sang Tuyển trạch).
3. Mở **FM27 Deep Analysis** để đọc chẩn đoán **4 Giai đoạn**, bấm xem chi tiết **23 Chỉ đạo chiến thuật**, rồi bấm **Export Dossier (`.md`)** để xuất báo cáo Markdown hoàn chỉnh.

---

### 7. Data Hub FM27 — 3 Radar CLB & Biểu đồ Phân tán Toàn giải
![Data Hub League Visuals](docs/screenshots/07-datahub-league-visuals.png)

**Hướng dẫn thao tác từng bước:**
1. Trong mục **Tactics & Data Hub**, mở tab **FM27 Deep Analysis & Data Hub → Data Hub · League Visuals**.
2. Đối chiếu **3 biểu đồ Radar** (**Team Overview**, **Team Attack**, **Team Defence**) đặt sức mạnh đội bạn chồng trực tiếp lên đường **Trung bình giải đấu**.
3. Xem biểu đồ **Phân tán Công vs Thủ toàn giải** phía dưới để biết vị thế CLB, hoặc chuyển sang **Data Hub · Player Analysis** để so sánh cầu thủ với mặt bằng cùng vị trí toàn giải.

---

### 8. Trung tâm Tuyển trạch & Khay So sánh 1v1 (`Pin A/B`, `Ctrl+D`)
![Scouting Workbench](docs/screenshots/08-scouting-workbench.png)

**Hướng dẫn thao tác từng bước:**
1. Chọn các bộ lọc 1 chạm (**U21 Wonderkids**, **Expiring ≤ 6m**, **Pressing Monsters**, **Big Match Stars**) hoặc mở **Advanced Filters** để lọc sâu chỉ số ẩn (**Consistency / Important Matches / Injury Proneness**), **63 Traits** và thời hạn HĐ.
2. Chọn 1 mục tiêu để đọc **Phiếu báo cáo Tuyển trạch** bên phải chấm điểm trực tiếp so với trụ cột đá chính hiện tại ở vị trí đó (`+Δ`, danh sách Ưu/Nhược điểm).
3. Dùng các tab **Squad Planner**, **Analytics & Scatter**, **Shortlists**, hoặc bấm **Pin A/B** (`Ctrl+D`) ở bất kỳ đâu để bật cửa sổ so sánh 1v1 hai cầu thủ.

---

### 9. Quản lý CLB, Tài chính, Cơ sở vật chất & Staff
![Clubs and World](docs/screenshots/09-clubs-and-world.png)

**Hướng dẫn thao tác từng bước:**
1. Chọn CLB bất kỳ ở cột trái (hoặc nhấn `Ctrl+K` tìm CLB) để xem báo cáo tài chính, quỹ lương và các hợp đồng sắp hết hạn.
2. Chỉnh trực tiếp Số dư, Quỹ chuyển nhượng, Quỹ lương, Giá vé và điểm **Cơ sở tập luyện / Đào tạo trẻ / Tuyển mộ (1–20)**.
3. Sử dụng các nút tác vụ hàng loạt cho cả CLB (**Heal Whole Squad**, **Max Morale Squad**, **Extend Expiring (+2y)**, **Match CA = PA (U21)**)—tự động đồng bộ sang mọi tab đang mở.

---

### 10. Lò Đào tạo Regen & Nâng cấp Wonderkid
![Regen Wonderkid Studio](docs/screenshots/10-regen-wonderkid-studio.png)

**Hướng dẫn thao tác từng bước:**
1. Theo dõi danh sách cầu thủ trẻ **U18 / U21** toàn thế giới hoặc chạy quét thử **Golden Generation** cho lò đào tạo CLB.
2. Chuyển sang tab **Make Wonderkid…** (hoặc bấm trực tiếp trên thanh tiêu đề hồ sơ cầu thủ) để áp dụng nhanh khung tiềm năng / DNA huyền thoại.
3. Trước khi lưu chính thức, bấm vào thanh **`N unsaved patch(es) ▴`** ở góc dưới trái để kiểm tra từng byte thay đổi trong **Live Diff Inspector** rồi nhấn **`Ctrl+S`**.

---

### 11. Giao diện Sáng (Light WCAG) & Đổi ngôn ngữ `VI / EN` tức thì
![Light Theme](docs/screenshots/11-light-theme.png)

**Hướng dẫn thao tác từng bước:**
1. Bấm **Dark / Light** (hoặc **Tối / Sáng**) ở góc dưới phải thanh trạng thái để chuyển đổi mượt mà giữa 2 giao diện độ tương phản chuẩn WCAG.
2. Bấm nút **EN / VI** ngay bên cạnh để chuyển toàn bộ ứng dụng (bao gồm tên 98 vai trò, 63 Traits, báo cáo chiến thuật) giữa Tiếng Việt và Tiếng Anh ngay lập tức.
3. Bấm **Faces/Logos…** để trỏ tới thư mục ảnh/logo FM có sẵn trên máy—hệ thống tự nhận diện và hiển thị đồng bộ trên toàn bộ sân đấu và bảng danh sách.

---

### 12. Cửa sổ Hướng dẫn Từng bước Song ngữ (11 Màn hình) ngay trong App
![Onboarding Screen Guide](docs/screenshots/12-onboarding-screen-guide.png)

**Hướng dẫn thao tác từng bước:**
1. Bấm nút **Hướng dẫn (`Guide`)** ở góc dưới phải (hoặc nhấn **`F1` → Mở Hướng dẫn 11 Màn hình**) bất cứ lúc nào khi đang dùng app.
2. Bấm nút **`🌐 Tiếng Việt → EN`** (hoặc **`🌐 English → VI`**) ngay trên tiêu đề cửa sổ Hướng dẫn để đọc hướng dẫn chi tiết bằng cả hai ngôn ngữ.
3. Bấm chọn lần lượt **11 chip màn hình** (gồm cả mục **`11. FM Touch (USB)`**), xem các bước đánh số `1-2-3-4` kèm **💡 Mẹo thao tác nhanh**, rồi bấm **Mở màn hình này →** để nhảy thẳng tới khu vực tương ứng.

---

### 13. Hướng dẫn Dùng FM Touch USB — Load Game, Sửa & Lưu Save (Android & iOS)

*(Chế độ **FM Touch USB** chỉnh trực tiếp **RAM khi game đang chạy**, giống bản Desktop — **không** mở file `.fm` / `.fmt` ngoài đĩa.)*

1. **Bước 1 — Mở game & Load Save trên điện thoại / iPad trước:**
   - Trên **Android / iPhone / iPad**, mở **FM Touch** và **vào hẳn file save của bạn** *(không dừng ở Menu chính vì lúc đó game chưa nạp cầu thủ — 0 players)*.
   - Cắm cáp USB vào PC/Mac:
     - **Android:** Bật **USB Debugging (Gỡ lỗi USB)**, bấm **Cho phép (Allow)**. Máy có **Root (`su`)** kết nối thẳng; máy chưa Root dùng `adb forward` + `gdbserver` (app đã dựng sẵn lệnh copy theo đúng máy trong **Công cụ Live → Trung tâm USB**).
     - **iOS / iPadOS:** Bấm **Tin cậy máy tính (Trust)** (trên Windows cần cài **Apple Devices / iTunes** để dịch vụ `usbmuxd` chạy), sau đó mở phiên `debugserver` / `pymobiledevice3` / `iproxy` theo lệnh copy sẵn trong app.
2. **Bước 2 — Chuyển sang chế độ FM Touch & Kết nối:**
   - Chọn thẻ **FM Touch · USB Live** ngay màn hình mở đầu (hoặc bấm công tắc **Desktop ↔ FM Touch** cạnh nút Tối/Sáng ở thanh đáy / thanh trên).
   - Bấm **Kết nối USB (FM Touch)** (hoặc bấm **Mở Trung tâm USB →** để kiểm tra 4 đèn môi trường và kết nối 1 chạm).
   - Lần đầu kết nối build mới, app tự quét cấu trúc ELF64 (Android) / Mach-O (iOS) và lưu riêng vào `touch-android-profile.json` / `touch-ios-profile.json` mà không đụng tới bản Desktop.
3. **Bước 3 — Chỉnh sửa & Ghi vào RAM (`Lưu vào FM Touch`):**
   - Sửa cầu thủ, chỉ số, vị trí, chân thuận, Traits, CLB, chiến thuật hoặc tạo Wonderkid ngay trên máy tính.
   - Mọi thay đổi được xếp hàng an toàn (`N thay đổi chưa lưu`, hỗ trợ `Ctrl+Z` / `⌘Z` hoàn tác) cho tới khi bạn bấm **Lưu vào FM Touch** (`Ctrl+S` / `⌘S`) — ghi bất đồng bộ qua cáp USB không làm đơ giao diện.
4. **Bước 4 — Lưu cứng File Save ngay trong FM Touch (Quan trọng!):**
   - **TUYỆT ĐỐI KHÔNG Load lại save cũ** trên điện thoại/iPad sau khi bấm Lưu vào FM Touch (nếu load lại save cũ từ ổ đĩa, game sẽ ghi đè mất phần vừa sửa trong RAM).
   - Chỉ cần **chuyển sang tab khác rồi quay lại** trong FM Touch (vd: Hồ sơ → Đội hình → Hồ sơ) là thấy toàn bộ số liệu mới cập nhật ngay, rồi vào menu **Save Game (Lưu game)** ngay trong FM Touch để lưu cứng xuống bộ nhớ máy.
   - Sau khi chơi qua ngày mới trong FM Touch, bấm **`F5`** (`⌘R` trên macOS) trên tool để tải lại dữ liệu ngày mới trước khi sửa tiếp; nếu tuột cáp hoặc tắt game chỉ cần cắm lại cáp và bấm **`F5`**.

---

## Kiến trúc hệ thống

- **`ShinryoOrigin.Core`**: Mô hình domain (54 chỉ số, 63 Traits, 14 vị trí, 8 chỉ số tính cách ẩn, điều khoản hợp đồng, CLB, Staff, SVĐ, Giải đấu), kênh đọc/ghi `Win32MemoryChannel` + `MacOsMemoryChannel` (Mach VM) + `AdbRootMemoryChannel` + `GdbRspMemoryChannel` + `UsbmuxdClient`, `Fm27RuntimeScanner` tự dò **PE32+ (MSVC x64)**, **Android ELF64 (`extractNativeLibs="false"` APK)** & **iOS Mach-O 64-bit (Itanium C++ ABI)**, `Fm27LiveSession` kèm **`MemoryTargetGuard` đóng-an-toàn**, `TransactionLedger` (Hoàn tác/Làm lại bất đồng bộ theo Batch, Diff staging, `MassEditEngine`), `FreezeRegistry`, và kho lưu trữ cục bộ đa nền tảng.
- **`ShinryoOrigin.Analytics`**: `RoleCatalog` (98 vai trò FM27 riêng biệt), `TraitFitEngine` (3 trục: chỉ số thật/chân thuận + 11 lối đá + 7 tâm lý + đồng bộ Tactics), `AttributeStudioEngine` (RCA, Dồn điểm Role, Chép DNA), `FormationCatalog` (12 sơ đồ + đọc `.fmf`), `TacticsEngine`, `LeagueDataHubEngine`, `TacticsDossierExporter` (`.md`), và `ScoutingWorkbenchEngine`.
- **`ShinryoOrigin.Desktop`**: Ứng dụng đa nền tảng Windows x64 & macOS Avalonia 11.3, đồ họa vector gốc (`HexRadarChart`, `LeagueScatterChart`, `TacticalPitchControl`, `PositionMapControl`, `FlagBadgeControl`, `MetricBar`, `DuelBar`), tự nhận diện bộ ảnh/logo FM tại máy người dùng, `LiveToolsView` tích hợp Trung tâm USB Mobile, cửa sổ `OnboardingDialog` 11 màn hình song ngữ, và giao diện Dark/Light.
- **`ShinryoOrigin.Tests`**: Bộ 101 bài test xUnit kiểm chứng logic phân tích, ghi/hoàn tác RAM giả lập PE32+/ELF64/Mach-O/GDB-RSP và render giao diện headless.

---

## Phím tắt nhanh

| Phím tắt (Windows / macOS) | Chức năng |
| :--- | :--- |
| `Ctrl+K` / `⌘K` | Mở bảng **Tìm nhanh Cầu thủ & CLB** |
| `Ctrl+S` / `⌘S` | **Lưu các thay đổi đang chờ** xuống game (Desktop / FM Touch / Sandbox) |
| `Ctrl+Z` / `⌘Z` & `Ctrl+Y` / `⌘⇧Z` | **Hoàn tác / Làm lại** nguyên cụm thao tác |
| `Ctrl+D` / `⌘D` | **Ghim / So sánh nhanh** cầu thủ đang xem vào Khay A/B |
| `Ctrl+1–7` / `⌘1–7` | Chuyển nhanh giữa 7 màn hình chức năng |
| `F5` / `⌘R` | **Tải lại dữ liệu FM27 / FM Touch sống** (giữ nguyên tab cầu thủ & màn hình hiện tại) |
| `F1` | Mở hộp thoại Phím tắt, Đổi cờ ngôn ngữ & Hướng dẫn 11 Màn hình |

---

## Dành Cho Lập Trình Viên (Tự Build Từ Mã Nguồn)

*(Người chơi FM27 bình thường KHÔNG cần làm bước này — cứ bấm tải trực tiếp file `.exe` hoặc bản Mac ở mục **[Tải Về Sử Dụng Ngay](#-tải-về-sử-dụng-ngay-không-cần-cài-net--không-cần-code)** phía trên.)*

### Yêu cầu khi build từ mã nguồn
- Windows 10 / 11 (x64) **hoặc** macOS 12+ (Apple Silicon `arm64` / Intel `x64`)
- [.NET 10 SDK](https://dotnet.microsoft.com/) *(bản `.exe` / `.app` phát hành sẵn là bản độc lập tự chứa runtime, người dùng cuối không cần cài thêm .NET)*

### Chạy bộ kiểm thử Release (101 tests)
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
```

### Đóng gói bản Portable phát hành (Windows & macOS)
- **Windows x64:**
  ```powershell
  .\scripts\build-release.ps1 -Version 3.11.1
  ```
  Xuất ra bộ file dễ nhận diện tại `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-Windows-64bit.exe` và `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-Windows-Portable.zip`.
- **macOS (`osx-arm64` Apple Silicon & `osx-x64` Intel `.app`):**
  - Cross-build ngay từ Windows:
    ```powershell
    .\scripts\build-macos.ps1 -Version 3.11.1
    ```
  - Hoặc build trực tiếp trên MacBook:
    ```bash
    chmod +x scripts/build-macos.sh
    ./scripts/build-macos.sh 3.11.1
    ```
  - Xuất ra `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-MacBook-AppleSilicon-M1-M2-M3-M4.zip` và `dist\release-v3.11.1\ShinryoFM27-Origin-v3.11.1-MacBook-Intel-OldMac.zip`.
  - Lần đầu mở file `.app` chưa ký Apple Developer trên Mac, chạy 1 dòng Terminal để bỏ kiểm dịch Gatekeeper: `xattr -cr /Applications/ShinryoFM27-Origin.app`
  - **Lưu ý Live RAM trên macOS:** Kênh Mach VM (`task_for_pid` / `mach_vm_read_overwrite`) hỗ trợ build macOS Desktop (Steam) khi cấp đủ quyền debug/task; riêng bản Apple Arcade Touch bị macOS khóa App Sandbox & Hardened Runtime ở tầng hệ điều hành (chế độ **Sandbox Demo** vẫn chạy đầy đủ).

---

## Giấy phép

Phát hành theo giấy phép [MIT License](LICENSE).

---

## Ủng hộ / Buy Me a Coffee

Nếu **ShinryoFM27-Origin** giúp bạn tiết kiệm nhiều giờ soi cầu thủ, thử nghiệm chiến thuật hay chỉnh sửa FM27, bạn có thể mời mình một ly cà phê!

<div align="center">

<a href="https://paypal.me/TrieuNguyen2695">
  <img src="docs/assets/paypal-buy-me-a-coffee.png" alt="PayPal Buy me a coffee (@TrieuNguyen2695)" width="240" />
</a>

**[PayPal · @TrieuNguyen2695](https://paypal.me/TrieuNguyen2695)**  
_Cảm ơn sự ủng hộ của bạn!_

</div>
