# Phiếu audit: Analytics – Firebase (P3)

Ngày: 2026-12-03. Phạm vi: `Modules/Analytics/Providers/Firebase` (Runtime 2 file ~600, Editor 6 file ~1180, Tests 409, README). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ `FirebaseAnalyticsProvider.cs` (520), `FirebaseAnalyticsProviderFactoryAsset` (cấu trúc), các `catch` và `async void` ở Editor. Chỉ lướt: Debug mode controller (479), debug window, iOS postprocessor, build validator.

## 1. Luồng (C3)
```
Dựng       Factory asset -> FirebaseAnalyticsProvider (IAnalyticsProvider) trong AnalyticsService (module Analytics)
Bật        InitializeAsync(collectionEnabled): chưa bật = không chạm SDK; bật -> FirebaseRuntime.InitializeAsync (P7) -> SetAnalyticsCollectionEnabled(false) trước, rồi theo cờ
Gửi        SendBatchAsync: kiểm tên/độ dài/số tham số TRƯỚC khi chuyển main thread, sau đó LogEvent từng sự kiện
User prop  PrepareUserPropertyBatch: kiểm trùng, tối đa 25, thực hiện xóa trước, đặt sau; user id riêng
Đóng       Dispose: tắt thu thập nếu Firebase đã khởi tạo
```
Fail-closed đúng: không gửi gì khi chưa khởi tạo hoặc tắt thu thập; hủy kiểm lại sau mỗi lần chuyển luồng.

## 2. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | `FirebaseAnalyticsProvider.cs` 520 dòng, vượt 500 | Tách phần kiểm tra (`ValidateName`, `ValidateUserProperty*`, `PrepareUserPropertyBatch`, hằng giới hạn) ra partial `FirebaseAnalyticsProvider.Validation.cs` |
| A2 | Nhẹ | Giới hạn Firebase (40/24/36/100/25) là hằng trong provider; không có chỗ nào khác phụ thuộc | Giữ; ghi nguồn tài liệu Firebase trong README |
| A3 | Nhẹ | Chỉ kiểm giá trị chuỗi tham số (`Length>100`); không kiểm tên tham số trùng trong một event (từ điển đã bảo đảm) và không giới hạn theo Firebase cho item/danh sách | Giữ |
| A4 | Ổn | `Dispose` bỏ qua lỗi tắt thu thập khi SDK đã biến mất (có comment) | Giữ |
| E1 | **Cần xem xét** | Editor debug mode (479 dòng) chạy `adb` bằng `Task.Run` + `GetAwaiter().GetResult()` đọc output sau khi tiến trình kết thúc; 3 `catch {}` có chú thích hợp lý; 3 `async void` ở cửa sổ (đúng cho sự kiện UI) | Chưa đọc thân; kiểm sau: khóa tiến trình treo, hủy, Windows/Mac khác biệt |
| E2 | **Cần sửa** | `FirebaseAnalyticsDebugModeController.cs` 479 dòng, sát giới hạn | Theo dõi; tách nếu sửa thêm |
| Q1 | Đạt một phần | Test 409 dòng phủ kiểm tra và user property; phần gọi SDK thật không test (như các provider SDK khác) | Giữ |
| Q3 | Đạt | Có README | Thêm ví dụ khởi tạo nếu thiếu (chưa đối chiếu) |

## 3. Cần bạn quyết định
- A1/E2: tách file? Đề xuất: **tách A1 ngay**; E2 để sau khi đọc thân.

## 4. Kết quả sửa (2026-12-03)
- A1 xong: tách `FirebaseAnalyticsProvider.Validation.cs` (226 dòng; hằng giới hạn, kiểm tên/sự kiện/user property, chuẩn bị batch); file chính còn 303. Analytics.Firebase.Tests 22/22. E1/E2 chưa đọc thân, để sau.
