# Phiếu audit: Events & Variables (M5a-6)

Ngày: 2026-12-03. Phạm vi: `Modules/Events` (Runtime 33 file, Editor 8 file ~1100, README, test 798 dòng ở 4 file). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `ScriptableSignal<T>`, `ScriptableVariable<T>`, `ScriptableEventChannelListener`, README. Chỉ lướt cấu trúc (tên/kích thước): các kênh sự kiện/biến cụ thể, listener theo kiểu, toàn bộ Editor (`ScriptableAssetCreationUtility` + 3 partial, các drawer, `ScriptableEventChannelEditor`).

## 1. Luồng (C3)
Kênh sự kiện và biến là ScriptableObject. `ScriptableSignal<T>` giữ mảng đăng ký sao chép-khi-ghi, sắp theo ưu tiên rồi thứ tự đăng ký; `Raise` chạy đồng bộ trên thread gọi theo ảnh chụp, thử hết người nghe rồi ném `AggregateException` gom lỗi. `ScriptableVariable<T>` có giá trị khởi tạo (serialize) và giá trị chạy (không serialize, tự đặt lại mỗi phiên Play kể cả khi tắt Domain Reload qua `ScriptableSignalSession`); `SetValue` chỉ phát khi giá trị đổi, và dừng chuỗi phát nếu người nghe đã đặt giá trị mới hơn (số phiên bản). Listener component đăng ký trong `OnEnable`, hủy ở `OnDisable`.
Luồng ổn: đăng ký hủy idempotent, tham chiếu được giải phóng khi hủy, snapshot ổn định khi thêm/bớt giữa lúc phát.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Cần quyết** | `Raise` ném `AggregateException` về người phát khi có người nghe lỗi. Phần còn lại của bộ (Scene, Localization, Time…) dùng `SafeEventInvoker` để lỗi người nghe không làm hỏng người phát. README ghi rõ hành vi này là chủ ý | Xem mục 3 |
| E2 | Nhẹ | `Debug.LogError(..., this)` trong listener khi thiếu kênh: MonoBehaviour không có đường lấy service, có ngữ cảnh đối tượng để bấm chọn | Giữ (hợp lệ theo quy tắc log) |
| E3 | Nhẹ | README không có ví dụ mã (đăng ký/hủy, gán biến, mã dùng listener) | Thêm ví dụ ngắn |
| E4 | Chưa kiểm | Editor (tạo asset từ ô gán trống, Undo, kiểm chủ sở hữu cũ, `TypeCache`), chưa mở thân; một phần là GUI nên thuộc lượt Editor có giao diện | Đọc thân Editor ở lượt sau; thử bằng Editor có giao diện |
| E5 | Ổn | Giá trị chạy đặt lại theo phiên, không phát khi không đổi, chuẩn hóa qua `NormalizeValue` | Giữ |

## 3. Cần quyết định
- **E1**: giữ `Raise` ném `AggregateException` (người phát tự quyết) hay đổi sang báo cáo qua reporter như phần còn lại? Đề xuất: **giữ** (đã ghi README, test hiện có dựa vào), chỉ thêm một câu so sánh với `SafeEventInvoker` vào README để người dùng template biết chọn; không đổi hành vi.

## 4. Kết quả sửa (2026-12-03)
- E1 giữ nguyên hành vi; README có mục "Error handling" so sánh với `SafeEventInvoker`. E3 xong: ví dụ mã. Không đổi mã. E4 (Editor) chưa đọc thân.
