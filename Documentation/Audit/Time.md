# Phiếu audit: Time (M5a-1)

Ngày: 2026-12-03. Phạm vi: `Modules/Time` (Domain 5 file, Unity 2 file, README, 1 file test 358 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ Runtime (445 dòng) và README. Chưa mở file test.

## 1. Luồng (C3)
`TimeModule` đăng ký `IClock` (đồng hồ tường UTC + `Elapsed` đơn điệu bằng Stopwatch). `UnityTimeModule` (sau Lifecycle) đăng ký `UnityGameClock` cho `IGameClock`: đọc `Time.*`, quản lý `timeScale` bằng **chủ sở hữu tạm dừng** (`AcquirePause` trả handle; chỉ khi mọi handle thả mới chạy lại), theo dõi thay đổi bên ngoài qua `Lifecycle.Updated`, phát `TimeScaleChanged` khi đổi. Mọi lệnh sửa phải ở main thread (kiểm bằng thread id).
Kiểm: các tình huống phức tạp (người ngoài đặt scale khi đang tạm dừng, dừng do người ngoài sở hữu trước, Dispose khôi phục scale ngoài) đều có nhánh riêng và đã ghi trong README. Luồng ổn.

## 2. Kiểm kê lớp (C1)
`IClock`/`SystemClock`, `IGameClock`, `IGamePauseHandle`, `TimeModule`, `UnityTimeModule`, `UnityGameClock` (287, lớp lớn nhất). Không lớp thừa.

## 3. Chức năng (C2)
Đủ cho: đo thời gian đồng hồ tường/đơn điệu, scale, tạm dừng nhiều chủ. Thiếu nhẹ/để sau: giá trị tuyệt đối (`Time.time`, `unscaledTime`, số khung hình), đồng hồ giả cho test (`IClock` giả viết dễ vì interface nhỏ), đồng bộ thời gian máy chủ (module riêng, ngoài phạm vi).

## 4. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| T1 | **Cần sửa** | `NotifyIfChanged` tự bắt lỗi người nghe và gọi `Debug.LogException` trực tiếp, trong khi Core có `SafeEventInvoker` (có tham số dừng) | Dùng `SafeEventInvoker.InvokeSafely(handlers, value, () => _disposed \|\| version != _notificationVersion)` |
| T2 | Nhẹ | README không có ví dụ mã (mua tạm dừng, đọc scale) | Thêm ví dụ ngắn |
| T3 | Ổn | `SystemClock.Elapsed` bằng Stopwatch; `AcquirePause` kiểm main thread | Giữ |
| T4 | Nhẹ | `UnityGameClock` không dùng `ILogService` (chỉ `IUnityLifecycle`) | Giữ; sau T1 lỗi đi qua reporter mặc định của Core |

## 5. Cần quyết định
Không có. Đề xuất sửa T1, T2.

## 6. Kết quả sửa (2026-12-03)
- T1 xong: `NotifyIfChanged` dùng `SafeEventInvoker.InvokeSafely` với điều kiện dừng; test `TimeScaleChanged_WhenSubscriberThrows` đổi sang bắt `DefaultErrorReporter` (Bootstrap vẫn trỏ nó vào console nên hành vi thật không đổi). T2 xong (README có ví dụ). Platforms.Unity.Time.Tests 20/20.
