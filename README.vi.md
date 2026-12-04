# ShinryoFM27-Origin

Bộ công cụ chỉnh sửa trực tiếp bộ nhớ game & phân tích chiến thuật chuyên sâu cho **Football Manager 27** — **xây dựng mới 100% từ đầu** (clean-room origin, giấy phép MIT tại [LICENSE](LICENSE)).

## Kiến trúc & Tính năng chính
- **`ShinryoOrigin.Core`**: Engine đọc/ghi RAM Windows viết mới (`Win32MemoryChannel`, `Fm27RuntimeScanner` phân tích PE32+/MSVC RTTI tại runtime, `TransactionLedger` hỗ trợ Hoàn tác/Làm lại/Chỉnh sửa hàng loạt), chế độ **Sandbox Demo** dùng ngay không cần mở game, và lưu trữ tách biệt tại `%LocalApplicationData%\ShinryoFM27-Origin\` (`TacticVault` nội bộ, `ShortlistVault`, hỗ trợ nạp `user-memory-profile.json` do người dùng tự đo — không đóng gói sẵn bảng offset bên thứ ba).
- **`ShinryoOrigin.Analytics`**:
  - **98 vai trò & nhiệm vụ FM27 riêng biệt** (không trùng công thức).
  - **Phân tích Traits sở hữu** theo đúng vị trí, vai trò và lối đá.
  - **Đủ 12 sơ đồ, 10 Phong cách FM27 & 7 Tâm lý**, phân tích **4 Giai đoạn**, **14 chỉ đạo Khi có bóng** + **9 chỉ đạo Khi không có bóng**, chẩn đoán đích danh cầu thủ.
  - **Data Hub FM27**: 3 Radar đội bóng vs trung bình giải, biểu đồ phân tán Công/Thủ toàn giải, và 5 thẻ Điểm sáng cầu thủ.
- **`ShinryoOrigin.Desktop`**: Giao diện dark-tactical tự thiết kế trên Avalonia 11.3, chuyển nhanh **VI/EN** & **Dark/Light**, `Ctrl+K` tìm nhanh, popup So sánh ứng viên 2 cụm rõ ràng.

## Build, Test & Đóng gói
```powershell
dotnet restore ShinryoOrigin.slnx
dotnet test ShinryoOrigin.slnx -c Release
.\scripts\build-release.ps1 -Version 1.0.0
```
Bản phát hành tạo tại `dist\ShinryoFM27-Origin\ShinryoFM27-Origin.exe` kèm `data\`, `LICENSE`, `READ-ME.txt`, `SHA256SUMS.txt` và gói `.zip`.
