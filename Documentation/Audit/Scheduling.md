# Phiếu audit: Scheduling (M5a-2)

Ngày: 2026-12-03. Phạm vi: `Modules/Scheduling` (Domain 5, Unity 4, README, 1 file test 281). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ Runtime (621 dòng) và README.

## 1. Luồng (C3)
`Schedule/ScheduleRepeating` -> `ScheduledEntry` vào hàng đợi sắp xếp theo `NextRun` (hai hàng: Scaled/Unscaled, thời gian cộng dồn từ `IGameClock`). Mỗi `Tick` (qua `Lifecycle.Updated`): cộng delta, thu các mục đến hạn trong giới hạn ngân sách (`MaxCallbacksPerUpdate`, luân phiên hàng nào đi trước), rồi chạy ngoài khóa. Lặp lại gộp các chu kỳ bị lỡ (không chạy bù). Hủy từ thread khác an toàn; `Dispose` scheduler vô hiệu hóa mọi mục.
Kiểm: mục bị hủy giữa lúc thu và chạy được `TryBeginInvoke` chặn; lỗi callback ghi qua `ILogService` (dự phòng `Debug.LogException` khi chính logger lỗi). Luồng ổn.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| S1 | Nhẹ | README rất rõ về sở hữu, thời gian, ngân sách nhưng không có ví dụ mã | Thêm ví dụ (một lần, lặp, hủy bằng Dispose) |
| S2 | Ổn | Không có thao tác hủy toàn cục (cố ý, README nêu lý do); validation tham số đầy đủ (delay, interval, enum) | Giữ |
| S3 | Sau | Chưa có dạng chờ được (`await Delay`) | Chưa cần; UniTask sẵn có ở chỗ gọi |
| S4 | Ổn | `UnitySchedulerModule` khai Logging, Lifecycle, Time; có `AddUnityScheduling` cho scope riêng | Giữ |

## 3. Cần quyết định
Không có. Đề xuất sửa S1.

## 4. Kết quả sửa (2026-12-03)
- S1 xong: README có ví dụ. Không đổi mã.
