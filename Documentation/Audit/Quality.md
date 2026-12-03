# Phiếu audit: Quality (M5a-7)

Ngày: 2026-12-03. Phạm vi: `Modules/Quality` (Domain 6, Unity 7, Editor 2 file ~400, README, test 282). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ Domain, `UnityQualityProvider`, `QualityConfig`, README. Chỉ lướt: `QualityConfigEditor` (332) + `.ChoiceSnapshot`, `UnityQualityPresetConfig`, module/extension.

## 1. Luồng (C3)
Soạn `QualityConfig` (asset): danh sách preset {id, tên Unity Quality Level, FPS đích, áp dụng thay đổi đắt}; Inspector chọn level từ Project Settings, có Undo và kiểm trùng/mơ hồ. Dựng: `QualityModule` + `UnityQualityModule(config)` -> `UnityQualityProvider` ánh xạ id -> **chỉ số level lúc chạy** (build có thể cắt level, preset không có level bị bỏ; mặc định bắt buộc có). Dùng: `IQualityService.TryApply(id)` (kiểm id, main thread) trả kết quả có kiểu (`Applied/Unchanged/PresetNotFound/WrongThread/Failed`); lỗi engine thì khôi phục tốt nhất có thể. `ApplyQualityGameFlowStep` áp dụng sau khi nạp cài đặt, tránh đổi chất lượng hai lần lúc khởi động.
Luồng ổn: đường áp dụng không cấp phát, không poll ngoài Editor.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| Qa1 | **Cần sửa** | `IQualityService.cs` có `using System;` lặp hai lần (cảnh báo CS0105) | Xóa dòng thừa |
| Qa2 | **Cần sửa** | `UnityQualityProvider` ghi lỗi đổi chất lượng/khôi phục bằng `Debug.LogException` (2 chỗ) trong khi nhận được `ILogService` tùy chọn qua DI | Thêm `ILogService` tùy chọn vào hàm dựng và extension (như Pooling P2); dự phòng `Debug` khi không có |
| Qa3 | Ổn | `QualityService` chỉ chuẩn hóa id rồi chuyển cho provider: mỏng có chủ ý (nơi thay provider khi thêm URP render scale, README nêu) | Giữ |
| Qa4 | Sau | Chưa có sự kiện "chất lượng đã đổi" cho UI; UI đọc `CurrentPresetId` sau `TryApply` | Chưa cần; thêm sau được |
| Qa5 | Nhẹ | README rất đầy đủ phần cấu hình/Editor nhưng không có ví dụ mã dùng service | Thêm ví dụ ngắn (đọc `Presets`, `TryApply`, xử lý kết quả) |
| E1 | Chưa kiểm | Giao diện Inspector (mục chọn level, poll 0,5 s trong Editor) cần xem trong Editor có giao diện; test `QualityConfigEditorTests` phủ trạng thái cache và chỉnh sửa tuần tự hóa | Gộp vào lượt Editor có giao diện |

## 3. Cần quyết định
Không có. Đề xuất sửa Qa1, Qa2, Qa5.

## 4. Kết quả sửa (2026-12-03)
- Qa1 xong (xóa `using` lặp). Qa2 xong: `UnityQualityProvider(…, ILogService log = null)`; lỗi áp dụng/khôi phục đi qua `ILogService` (nguồn `Quality`) hoặc `Debug` khi không có; asmdef + csproj thêm Systems.Logging. Qa5 xong: README có ví dụ. Quality.Editor.Tests 17/17.
