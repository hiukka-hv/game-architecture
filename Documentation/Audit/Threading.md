# Phiếu audit: Threading (M5a-3)

Ngày: 2026-12-03. Phạm vi: `Modules/Threading` (Domain 1, Unity 4, README, 1 file test 260). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `IMainThreadDispatcher`, `UnityMainThreadDispatcher` (449) và README. Chưa đọc `.WorkItems` (282 dòng: lớp `PostedAction`, `ActionInvocation`, `FunctionInvocation`, hủy) và `Options`.

## 1. Luồng (C3)
`InvokeAsync` chạy ngay khi đang ở main thread; thread khác và `Post` vào hàng đợi liên kết (có sức chứa, mặc định 1024). Bộ bơm đăng ký vào PlayerLoop `Update` **chỉ khi có việc**; mỗi lần chạy tối đa 64 việc hoặc ~1 ms. Hủy gỡ khỏi hàng đợi ngay, không chạy nếu hủy thắng. Dispose (main thread) từ chối việc mới, báo lỗi cho `InvokeAsync` đang chờ, bỏ `Post`. Lỗi việc được ghi qua `ILogService`.
Kiểm: đua giữa `TakeNext` đặt `_pumpScheduled=false` và thread khác thêm việc được xử lý đúng (đăng ký lại bơm); Dispose trong khi chạy ổn. Luồng ổn.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| Th1 | Nhẹ | README đầy đủ về áp lực ngược/hủy/tắt nhưng không có ví dụ mã | Thêm ví dụ (`InvokeAsync` từ worker, `TryPost`) |
| Th2 | Chưa kiểm | `.WorkItems` (hủy/đua thắng-thua) chưa đọc | Đọc trước khi chốt, ghi kết quả vào phiếu |
| Th3 | Ổn | Ngân sách thời gian + số việc, hàng đợi có chặn, đóng không treo | Giữ |

## 3. Cần quyết định
Không có. Đề xuất sửa Th1 và đọc Th2.

## 4. Kết quả sửa (2026-12-03)
- Th2 đã đọc `.WorkItems`: hủy/hoàn tất tranh nhau qua `TryClaim` (một bên thắng), đăng ký hủy gỡ đúng khi thắng sớm, `Dispose` báo lỗi các việc đang chờ ngoài khóa, `Finish` gỡ khỏi hàng đợi; **không phát hiện lỗi**. Th1 xong: README có ví dụ.
