<div align="center">

# ShinryoFM27-Origin `v3.11.1`

**Công cụ chỉnh sửa trực tiếp, phân tích chiến thuật, tuyển trạch và Data Hub song ngữ (Việt / Anh) cho Football Manager 27 & FM Touch (iOS/Android) trên Windows và macOS**

[![Tải Bản Chạy Ngay](https://img.shields.io/badge/T%E1%BA%A2I_B%E1%BA%A2N_CH%E1%BA%A0Y_NGAY-v3.11.1_(.exe_%2F_MacBook)-22C55E?style=for-the-badge)](https://github.com/nviettrieu1995/FM27-Editor-byShin/releases/latest)

[![License: MIT](https://img.shields.io/badge/License-MIT-10B981.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20macOS%20arm64%2Fx64-0EA5E9.svg)](#%EF%B8%8F-t%E1%BA%A3i-v%E1%BB%81-s%E1%BB%AD-d%E1%BB%A5ng-ngay-kh%C3%B4ng-c%E1%BA%A7n-c%C3%A0i-net--kh%C3%B4ng-c%E1%BA%A7n-code)
[![Runtime](https://img.shields.io/badge/.NET-10.0-6366F1.svg)](#d%C3%A0nh-cho-l%E1%BA%ADp-tr%C3%ACnh-vi%C3%AAn-t%E1%BB%B1-build-t%E1%BB%AB-m%C3%A3-ngu%E1%BB%93n)
[![UI](https://img.shields.io/badge/UI-Avalonia%2011.3-38BDF8.svg)](#h%C6%B0%E1%BB%9Bng-d%E1%BA%ABn-t%E1%BB%ABng-m%C3%A0n-h%C3%ACnh-v3111)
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

Các công cụ hỗ trợ Football Manager trước đây thường tách rời từng phần (soi cầu thủ riêng, sửa chỉ số riêng, thử chiến thuật riêng), nhập tay thiếu kiểm soát CA và dễ lỗi khi game qua ngày.

**ShinryoFM27-Origin v3.11.1** gom toàn bộ quy trình **chỉnh sửa trực tiếp khi game đang chạy (bản PC/Mac lẫn FM Touch qua USB) – xếp đội hình 98 vai trò – phân tích chiến thuật & Data Hub – tuyển trạch – đào tạo Wonderkid – hướng dẫn 11 màn hình ngay trong app** vào một file chạy độc lập cho **Windows (`.exe`) và macOS (`.app`)**. Miễn phí, mã nguồn mở MIT, có sẵn chế độ **Sandbox Demo 20 CLB** để thử ngay không cần mở game.

---

## Điểm nổi bật so với công cụ thông thường

| Tiêu chí | Công cụ FM thông thường | **ShinryoFM27-Origin v3.11.1** |
| :--- | :--- | :--- |
| **Desktop ↔ FM Touch USB** | Chỉ hỗ trợ bản PC/Mac | Chọn **FM27 Desktop** hoặc **FM Touch · USB Live** ngay màn hình đầu và đổi bất cứ lúc nào. Hỗ trợ kết nối cáp USB **Android** & **iOS / iPadOS**, có Trung tâm USB kiểm tra kết nối và lệnh ghép nối sẵn *(xem [Mục 13](#13-cách-dùng-fm-touch-usb-android--ios))* |
| **Chỉnh chỉ số & CA** | Nhập số thủ công, dễ làm lệch CA hoặc mất cân bằng vai trò | Hiển thị **CA gợi ý (RCA)** theo thời gian thực, **Dồn điểm chuẩn Role** (chuyển điểm thừa sang chỉ số chính mà không đẩy lố CA), **Chép DNA**, và chuột phải để hoàn tác từng ô |
| **Vị trí & Chân thuận** | Nhập tay từng số cho 14 vị trí | Bấm 1 lần vào mã vị trí (`ST`, `AMC`, `DR`…) để bật/tắt nhanh `20 ↔ 1`, chọn trực tiếp trên **Sân 2D**, và chỉnh **Chân Trái / Phải 1–20** với 4 nút đặt nhanh |
| **Gợi ý 63 Traits theo chiến thuật** | Danh sách checkbox tĩnh, không gắn với đội hình | Tự đồng bộ theo vị trí và lối đá đang dùng, lọc các trait không đủ chỉ số nền, xếp hạng theo điểm phù hợp để gắn nhanh **Top 4 trait hợp nhất** |
| **Thử lắp vào XI & So sánh 1v1** | Phải tự chỉnh chuyển nhượng mới xem được thay đổi | **Thử vào XI**: lắp thử bất kỳ cầu thủ nào vào đội hình để xem mức tăng/giảm sức mạnh các tuyến mà không chạm tới save; **Ghim A/B (`Ctrl+D`)** so sánh 1v1 mọi nơi |
| **An toàn khi lưu & Hoàn tác** | Sửa đâu ghi đè thẳng vào game tới đó, khó hoàn tác | Mọi thay đổi chỉ ghi vào game khi bấm `Ctrl+S`; xem trước hoặc hủy lẻ từng mục, tự kiểm tra đúng ID cầu thủ/CLB trước khi ghi, không lưu nhầm khi game đã tắt, hỗ trợ **`Ctrl+Z` / `Ctrl+Y`** |
| **Top 18 & Giữ thể lực** | Hồi thể lực từng người; qua ngày là mất freeze | **Sẵn sàng Top 18** hồi 100% thể lực, cảm giác bóng và tinh thần cho 18 cầu thủ trong 1 click; qua ngày bấm **`F5`** để tự nối lại danh sách đang giữ mà không văng khỏi tab |
| **Tự nhận diện bản game** | Phụ thuộc bảng offset đóng gói sẵn, dễ hỏng khi game update | Tự quét cấu trúc bộ nhớ ngay khi mở game, không dùng bảng offset từ bên thứ ba |
| **Tactics + Data Hub + Regen** | Tách rời nhiều phần mềm | **98 vai trò**, 12 sơ đồ + đọc file `.fmf`, **4 Giai đoạn / 23 Chỉ đạo**, xuất báo cáo `.md`, **3 Radar CLB**, **Biểu đồ giải đấu**, tuyển trạch đa điều kiện, sửa CLB và tạo Wonderkid |
| **Song ngữ Việt / Anh** | Chỉ có tiếng Anh, khó làm quen | Chọn cờ **Việt Nam / Mỹ** ngay lần đầu, đổi nhanh **`Tiếng Việt` / `English`** mọi lúc và có sẵn **Hướng dẫn 11 màn hình** ngay trong app |
| **Miễn phí & Portable** | Trả phí hoặc yêu cầu cài đặt phức tạp | Miễn phí 100% (MIT), chạy thẳng bằng `.exe` hoặc `.app`, không cần cài `.NET` |

---

## Hướng dẫn từng màn hình (`v3.11.1`)

*(Ảnh minh họa chụp từ bản tiếng Anh. Bạn có thể chọn **Tiếng Việt** hoặc **English** ở màn hình đầu, hoặc bấm đổi cờ ở góc dưới phải bất cứ lúc nào.)*

### 0. Chọn Ngôn ngữ & Chế độ Desktop / FM Touch
![First-Launch Language Picker](docs/screenshots/00-language-picker.png)

1. Lần mở đầu tiên, chọn **Việt Nam (`Tiếng Việt`)** hoặc **Hoa Kỳ (`English`)** từ màn hình 2 lá cờ.
2. Từ các lần mở sau, màn hình khởi động hiển thị sẵn 2 thẻ chọn chế độ **Football Manager 27 · Desktop** / **FM Touch · USB Live** cùng nút đổi cờ **`Tiếng Việt` | `English`** ở góc phải.
3. Trong quá trình sử dụng, có thể đổi ngôn ngữ bất cứ lúc nào ở nút **`Tiếng Việt` / `English`** dưới góc phải (chuột phải hoặc bấm **`F1`** để mở lại bảng chọn 2 lá cờ lớn).

---

### 1. Danh sách Cầu thủ, Lọc nhanh & Sửa hàng loạt
![Players Browser](docs/screenshots/01-players-browser.png)

1. Gõ điều kiện tìm kiếm vào ô lọc (vd: `st u21 ca>140 milan`) hoặc bấm nhanh các chip (**U21 Wonderkids**, **CA ≥ 165**, **PA ≥ 175**).
2. **Bấm 1 lần** vào cầu thủ để xem biểu đồ **Radar 6 trục** và **Top 3 vai trò** ở cột phải.
3. **Nhấp đúp** (hoặc bấm **Open Profile**) để mở tab chỉnh sửa; giữ `Ctrl` / `Shift` chọn nhiều người để sửa hàng loạt (**Hồi 100%**, **CA = PA**, **+2 Chỉ số**).

---

### 2. Chỉnh chỉ số, CA gợi ý & Chép DNA
![Player Studio Editor](docs/screenshots/02-player-studio-editor.png)

1. Khi tăng/giảm chỉ số, **CA gợi ý (Rec CA)** tự tính lại; bấm **Sync CA → Rec** để khớp CA đúng với lực thực tế.
2. Bấm nút **Focus Role Budget** để tự rút điểm ở các chỉ số ít dùng của vai trò và dồn sang chỉ số chính mà không đẩy lố CA.
3. Các ô đã sửa hiển thị mức chênh **`+N` / `-N`** và chấm đếm trên tab (`•1`). **Chuột phải vào dòng bất kỳ** → **Revert Field** để hoàn tác riêng ô đó, hoặc bấm **Clone DNA…** để chép bộ chỉ số mẫu từ cầu thủ khác.

---

### 3. Bản đồ 14 Vị trí & Chân Trái / Phải (1–20)
![Positions and Feet](docs/screenshots/03-positions-and-feet.png)

1. **Bấm vào mã vị trí (`ST`, `AMC`, `DR`, `MC`…)** để bật/tắt nhanh **`20 ↔ 1`** (`Tự nhiên ↔ Chưa quen`).
2. Hoặc bấm trực tiếp các chấm trên **Sân 2D**, nhập số `1–20` vào ô, hay chọn bộ mẫu nhanh (**Front 3**, **Midfield Trio**, **Back Line**, **All 14 = 20**).
3. Ở mục **PREFERRED FEET (1–20)**, kéo thanh **Chân Trái / Phải** riêng biệt hoặc bấm 4 nút nhanh (**20/20**, **Left 20/12**, **Right 12/20**, **Swap L ↔ R**). Hoàn tác cả cặp bằng `Ctrl+Z`.

---

### 4. Tư vấn 63 Tuyệt kỹ (Traits) theo Chiến thuật
![3-Axis Trait Advisor](docs/screenshots/04-traits-3axis-advisor.png)

1. Thanh xanh **`⚡ Synced Tactics`** tự lấy đúng vị trí đá chính/dự bị, vai trò, lối đá và tâm lý từ sơ đồ đang xếp.
2. Mỗi trait đều có điểm **`FitScore` (0–99)**; các trait cầu thủ chưa đủ chỉ số hoặc trái chân thuận sẽ bị cảnh báo vàng để tránh gắn nhầm.
3. Bấm **`+ Add Top 4 Fitting`** để gắn nhanh 4 trait hợp nhất, bấm **Remove Conflicts** để bỏ trait xung đột, hoặc chỉnh bộ lọc thử rồi bấm **`↺ Sync Active Tactics`** để quay về sơ đồ thật.

---

### 5. Xếp đội hình 98 Vai trò & "Thử vào XI"
![Squad Builder Sim](docs/screenshots/05-squad-builder-sim.png)

1. Bấm vào từng vị trí trên **Sân 2D** để xem ứng viên thay thế, độ hợp Traits và đổi vai trò trong **98 role FM27**.
2. Chuyển sang **Squad Depth Matrix** (góc trên phải) để kiểm tra chiều sâu Đá chính + Dự bị ở đủ 11 vị trí, hoặc nạp trực tiếp file chiến thuật **`.fmf`**.
3. Bấm **Test in XI** từ bất kỳ cầu thủ nào để xem trước mức tăng/giảm `+Δ` tổng XI ở banner **WHAT-IF XI SIM** mà không sửa vào save.

---

### 6. Đánh giá Chiến thuật (4 Giai đoạn & 23 Chỉ đạo)
![Tactics Deep Analysis](docs/screenshots/06-tactics-deep-analysis.png)

1. Chọn CLB, Sơ đồ, Lối đá, Tâm lý và một **Đối thủ** để so sánh sức mạnh từng tuyến ở tab **Head to Head**.
2. Kiểm tra tab **Improvements** và **Full XI & Bench**; vị trí nào thiếu dự bị có thể bấm **`+ Find backup →`** để nhảy thẳng sang Tuyển trạch.
3. Mở **FM27 Deep Analysis** để xem đánh giá **4 Giai đoạn**, chi tiết **23 Chỉ đạo**, rồi bấm **Export Dossier (`.md`)** để lưu báo cáo.

---

### 7. Data Hub — Radar CLB & Toàn giải
![Data Hub League Visuals](docs/screenshots/07-datahub-league-visuals.png)

1. Trong **Tactics & Data Hub**, mở tab **FM27 Deep Analysis & Data Hub → Data Hub · League Visuals**.
2. Xem **3 biểu đồ Radar** (**Overview**, **Attack**, **Defence**) so sánh đội hình của bạn với mặt bằng chung giải đấu.
3. Xem **Biểu đồ phân tán Công / Thủ toàn giải** bên dưới hoặc mở **Data Hub · Player Analysis** để đối chiếu từng cầu thủ với nhóm cùng vị trí.

---

### 8. Tuyển trạch & So sánh 1v1 (`Pin A/B`, `Ctrl+D`)
![Scouting Workbench](docs/screenshots/08-scouting-workbench.png)

1. Dùng các nút lọc nhanh (**U21 Wonderkids**, **Expiring ≤ 6m**, **Pressing Monsters**, **Big Match Stars**) hoặc mở **Advanced Filters** để lọc sâu chỉ số ẩn (**Consistency / Important Matches / Injury Proneness**), **63 Traits** và hạn hợp đồng.
2. Chọn 1 cầu thủ để xem **Phiếu báo cáo** bên phải so điểm trực tiếp với người đang đá chính ở vị trí đó (`+Δ`, ưu/nhược điểm).
3. Dùng các tab **Squad Planner**, **Analytics & Scatter**, **Shortlists**, hoặc bấm **Pin A/B** (`Ctrl+D`) để mở bảng so sánh 1v1 hai cầu thủ bất kỳ.

---

### 9. Quản lý CLB, Tài chính & Staff
![Clubs and World](docs/screenshots/09-clubs-and-world.png)

1. Chọn CLB ở cột trái (hoặc nhấn `Ctrl+K` tìm CLB) để xem tài chính, quỹ lương và các hợp đồng sắp hết hạn.
2. Chỉnh trực tiếp Số dư, Quỹ chuyển nhượng, Quỹ lương, Giá vé và điểm **Cơ sở tập luyện / Đào tạo trẻ / Tuyển mộ (1–20)**.
3. Dùng các nút thao tác cả đội (**Heal Whole Squad**, **Max Morale Squad**, **Extend Expiring (+2y)**, **Match CA = PA (U21)**)—tự đồng bộ sang các tab đang mở.

---

### 10. Lò Đào tạo Regen & Nâng cấp Wonderkid
![Regen Wonderkid Studio](docs/screenshots/10-regen-wonderkid-studio.png)

1. Theo dõi danh sách cầu thủ trẻ **U18 / U21** hoặc quét thử **Golden Generation** cho CLB.
2. Mở tab **Make Wonderkid…** (hoặc bấm trực tiếp trên hồ sơ cầu thủ) để áp dụng nhanh khung chỉ số & tiềm năng.
3. Trước khi lưu, bấm **`N unsaved patch(es) ▴`** ở góc dưới trái để xem lại từng thay đổi rồi nhấn **`Ctrl+S`**.

---

### 11. Giao diện Sáng / Tối & Đổi ngôn ngữ `VI / EN`
![Light Theme](docs/screenshots/11-light-theme.png)

1. Bấm **Tối / Sáng** (**Dark / Light**) ở thanh đáy góc phải để chuyển đổi giao diện theo môi trường làm việc.
2. Bấm nút cờ **`Tiếng Việt` / `English`** ngay bên cạnh để đổi ngôn ngữ toàn bộ ứng dụng tức thì.
3. Bấm **Ảnh/Logo…** (**Faces/Logos…**) để trỏ tới thư mục graphics FM trên máy—ảnh cầu thủ và logo CLB tự hiển thị đồng bộ trên sân và danh sách.

---

### 12. Hướng dẫn 11 Màn hình ngay trong App
![Onboarding Screen Guide](docs/screenshots/12-onboarding-screen-guide.png)

1. Bấm **Hướng dẫn (`Guide`)** ở góc dưới phải (hoặc nhấn **`F1`**) bất cứ lúc nào.
2. Bấm **`🌐 Tiếng Việt → EN`** (hoặc **`🌐 English → VI`**) ở góc trên để đọc bằng Tiếng Việt hoặc Tiếng Anh.
3. Chọn bất kỳ **chip màn hình** nào trong 11 mục (kể cả **`11. FM Touch (USB)`**) để xem các bước làm, mẹo nhanh và bấm **Mở màn hình này →** để chuyển thẳng tới mục đó.

---

### 13. Cách dùng FM Touch USB (Android & iOS)

*(Chế độ **FM Touch USB** chỉnh trực tiếp trong **RAM khi game đang chạy**, không mở file `.fm` / `.fmt` từ ổ đĩa.)*

1. **Chuẩn bị trên điện thoại / iPad:** Mở **FM Touch** và **vào sẵn file save** (không dừng ở Menu chính), sau đó cắm cáp USB vào máy tính:
   - **Android:** Bật **Gỡ lỗi qua USB** và bấm **Cho phép**. Máy có **Root (`su`)** kết nối thẳng; máy chưa Root dùng `adb forward` + `gdbserver` theo lệnh copy sẵn trong **Công cụ Live → Trung tâm USB**.
   - **iOS / iPadOS:** Chọn **Tin cậy máy tính** (Windows cần cài **Apple Devices / iTunes** để chạy `usbmuxd`), rồi mở `pymobiledevice3` / `iproxy` theo lệnh gợi ý trong app.
2. **Mở tool & kết nối:** Mở **ShinryoFM27-Origin**, chuyển sang chế độ **FM Touch · USB Live**, rồi bấm **Kết nối USB** (hoặc vào **Trung tâm USB** để xem trạng thái kết nối).
3. **Sửa & ghi vào game:** Chỉnh cầu thủ, chỉ số, CLB, chiến thuật trên máy tính. Xem trước hoặc hoàn tác (`Ctrl+Z` / `⌘Z`) nếu cần, rồi bấm **Lưu vào FM Touch** (`Ctrl+S` / `⌘S`).
4. **Save game ngay trong FM Touch:** **Không load lại game** vì đây là chỉnh trực tiếp khi game đang chạy. Sau khi bấm lưu chỉnh sửa ở tool, chỉ cần chuyển màn hình trong FM Touch để thấy chỉ số mới rồi bấm **Save Game**. Khi chơi qua ngày mới, bấm **`F5`** (`⌘R`) trên tool để cập nhật dữ liệu mới trước khi sửa tiếp.

---

## Kiến trúc hệ thống

- **`ShinryoOrigin.Core`**: Mô hình domain (54 chỉ số, 63 Traits, 14 vị trí, 8 chỉ số tính cách ẩn, điều khoản hợp đồng, CLB, Staff, SVĐ, Giải đấu), kênh đọc/ghi `Win32MemoryChannel` + `MacOsMemoryChannel` (Mach VM) + `AdbRootMemoryChannel` + `GdbRspMemoryChannel` + `UsbmuxdClient`, `Fm27RuntimeScanner` tự dò **PE32+ (MSVC x64)**, **Android ELF64 (`extractNativeLibs="false"` APK)** & **iOS Mach-O 64-bit (Itanium C++ ABI)**, `Fm27LiveSession` kèm kiểm tra ID trước khi ghi (`MemoryTargetGuard`), `TransactionLedger` (Hoàn tác/Làm lại theo nhóm, xem trước thay đổi, `MassEditEngine`), `FreezeRegistry`, và kho lưu trữ cục bộ đa nền tảng.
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
