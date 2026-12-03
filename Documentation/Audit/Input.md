# Phiếu audit: Input (M5a-8)

Ngày: 2026-12-03. Phạm vi: `Modules/Input` (Domain 18 file, Unity 8 file, Editor 5 file ~1200, README 122 dòng, test 614 ở 3 file). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `InputService` (+Suspension, +Mutation), `UnityInputMap`, `UnityInputAction`, README. Chỉ lướt: `UnityInputSource`, `UnityInputValueAction/Reader`, handle, Editor (drawer map/action, `InputReferenceEditorUtility`, `InputReferencePicker`).

## 1. Luồng (C3)
Dự án cung cấp `InputActionAsset`; `UnityInputModule` nhân bản asset một lần khi dựng service (không đụng asset gốc hay `PlayerInput`), dựng `UnityInputMap/Action` (kiểm tên trùng/rỗng, rollback nếu lỗi giữa chừng). `InputService` (Domain, không phụ thuộc Unity) quản lý **chủ sở hữu bật map**: handle `AcquireMap` (đếm), yêu cầu bật tường minh `EnableMap`, và `AcquireSuspension` (đếm) tạm tắt mọi map rồi chỉ khôi phục map còn chủ. `DisableAll` hủy tất cả. Giá trị đọc theo kiểu (`bool/float/Vector2/Vector3`) qua reader cache, `ValueChanged` đọc từ `CallbackContext`.
Kiểm: lỗi giữa chừng khi tạm dừng/khôi phục đều có hoàn tác và `AggregateException`; Dispose bất biến; thứ tự "đăng ký trước, rồi mới tắt map" để người nghe thấy trạng thái đã tạm dừng. Luồng ổn.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| I1 | **Cần quyết** | `UnityInputAction` (Started/Performed/Canceled) và giá trị gọi người nghe bằng `Event?.Invoke()` trực tiếp: một người nghe ném lỗi sẽ chặn các người nghe sau và lỗi đi vào callback của Input System (Unity chỉ ghi log). `SafeEventInvoker` sẽ cấp phát mảng mỗi lần gọi (`GetInvocationList`), phá cam kết "không cấp phát" của README | Xem mục 3 |
| I2 | Nhẹ | `UnityInputMap` kiểm tên action hai lần (`ValidateActions` rồi `AddAction`) | Giữ (kiểm trước giúp không tạo wrapper nửa chừng); không đổi |
| I3 | Nhẹ | README đầy đủ về chủ sở hữu/suspension nhưng không có ví dụ mã (`AcquireMap`, đọc `Vector2`, `AcquireSuspension`) | Thêm ví dụ ngắn |
| I4 | Nhẹ | Hai file Editor 418 dòng (`InputReferenceEditorUtility`, `InputActionIdPropertyDrawer`) sát giới hạn 500 | Theo dõi |
| I5 | Chưa kiểm | Drawer chọn map/action theo `InputActionAsset` ngữ cảnh (Undo, nhiều đối tượng, cache) là GUI | Gộp vào lượt Editor có giao diện |
| I6 | Ổn | Không nối Save, rebinding để Game quyết (đúng README) | Giữ |

## 3. Cần quyết định
- **I1**: giữ gọi trực tiếp và ghi rõ hành vi trong README ("người nghe nên tự bắt lỗi; một người nghe ném lỗi chặn các người nghe sau") hay thay bằng vòng lặp mảng bắt lỗi không cấp phát (giữ mảng handler sao chép-khi-ghi như `UnityLifecycle`)? Đề xuất: **giữ gọi trực tiếp + ghi README**; chuyển sang mảng sao chép-khi-ghi là việc lớn hơn lợi ích hiện tại, làm khi có nhu cầu thật.

## 4. Kết quả sửa (2026-12-03)
- I1 giữ gọi trực tiếp; README ghi mục "Callback failures". I3 xong: ví dụ mã. Không đổi mã. Editor (I5) chưa đọc thân.
