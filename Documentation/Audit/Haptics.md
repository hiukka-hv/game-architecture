# Phiếu audit: Haptics (M30)

Ngày: 2026-12-03. Phạm vi: `Modules/Haptics` (Runtime 424 dòng, Tests 744 dòng, README 107 dòng; không có Editor). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README, `UnityHapticsProvider`, `UnityHapticsModule`, `HapticPattern` (tên). Chỉ lướt: `HapticsService`, `HapticsOptions`, `HapticCapabilities`, `HapticPlayResult`, `HapticsConfig`, test.

## 1. Luồng xuyên lớp (C3)
Mục đích: phát rung ngữ nghĩa mà không dính SDK di động.
```
Cấu hình HapticsConfig (bật mặc định, khoảng tối thiểu) -> HapticsOptions bất biến lúc đăng ký
Dựng     HapticsModule + UnityHapticsModule(config) sau UnityMainThreadModule; hoặc services.AddUnityHaptics(config) cho scope scene
Dùng     IHapticsService.TryPlay(pattern): kiểm mẫu -> kiểm bật -> kiểm khả năng -> provider
Provider kiểm mẫu, thiết bị không hỗ trợ -> Unsupported, sai luồng -> WrongThread, trong khoảng chờ -> RateLimited, gọi Handheld.Vibrate, lỗi -> Failed
Game     HapticsServiceInstaller đồng bộ GameSettings.VibrationEnabled
```
Kiểm từng bước: mỗi kết quả có tên, không ném cho lỗi thiết bị, không xếp hàng. **Luồng ổn.**

## 2. Kiểm kê lớp (C1)
Hợp đồng (`IHapticsService`, `IHapticsProvider`, `HapticPattern`, `HapticPlayResult`, `HapticCapabilities`), dịch vụ (`HapticsService` 57), options, module ×2 + extension, `UnityHapticsProvider` (114), `HapticsConfig`. Tất cả nhỏ và đúng chỗ. Không lớp thừa.

## 3. Chức năng (C2)
Mục đích một câu: rung ngắn có chính sách bật/tắt và giới hạn tần suất, an toàn khi thiết bị không hỗ trợ.
| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Rung cơ bản, bật/tắt, giới hạn tần suất | Ngay | Có | Đủ |
| Mẫu khác nhau cảm nhận được (Light/Heavy) | Sau | Provider mặc định không phân biệt, README nói thẳng | Đúng; cần provider native khi muốn |
| Provider native (iOS Core Haptics, Android VibrationEffect) | Sau | Điểm gắn `IHapticsProvider` có | Chưa cần |
| Cường độ, thời lượng, mẫu tùy chỉnh | Sau | Không | Chưa cần; thêm bằng mẫu mới hoặc overload |
C4 Đạt (provider thay được). C5 Đạt (delegate nội bộ cho thiết bị, đồng hồ). C6 Đạt.

## 4. Phát hiện kiến trúc
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | README còn ghi "The tests have not run", "Test Runner remains deferred to R09" (hai chỗ) và nhắc "R09", "Domain and composition regression tests are included for R09" | Cập nhật theo lần chạy hiện tại (hoặc bỏ số liệu) |
| A2 | Nhẹ | `UnityHapticsProvider.TryPlay` nuốt ngoại lệ thành `Failed` không log | Chấp nhận (kết quả tường minh); thêm log cảnh báo tùy chọn qua `ILogService` nếu bạn muốn (hỏi) |
| A3 | Nhẹ | Cooldown dùng `_nextAllowedTime` đọc ghi không khóa; chỉ gọi trên main thread (đã kiểm `IsMainThread`) | Giữ; ghi chú |
| A4 | Ổn | Chọn đúng: không phụ thuộc Game; Game có installer riêng | Giữ |

## 5. Editor
Không có Editor (README giải thích: hai trường, Inspector mặc định đủ). E1 Đạt theo lập luận; cần mở Inspector xác nhận mô tả trường (Tooltip).

## 6. Giao hàng
Q1 Đạt (domain, provider, composition). Q2 Đạt. Q3 Đạt một phần: README đúng nhưng có chuyện dự án cũ (A1) và không có ví dụ ngắn `TryPlay`.

## 7. Đề xuất sửa
1. README: bỏ câu cũ (A1), thêm ví dụ `TryPlay` và cách viết provider native.
2. Chạy test (Haptics.Tests) và ghi số thật.
3. A2 theo quyết định.

## 8. Cần bạn quyết định
- A2: log cảnh báo khi rung thất bại? Đề xuất: **không**; kết quả `Failed` đủ, tránh phụ thuộc Logging.
