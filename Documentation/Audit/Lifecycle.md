# Phiếu audit: Lifecycle (M5a-4)

Ngày: 2026-12-03. Phạm vi: `Modules/Lifecycle` (Unity 5 file, README, 1 file test 501). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `IUnityLifecycle`, `UnityLifecycle`, `UnityLifecycleDriver`, đầu `UnityLifecycleModule`, README. Chưa đọc: nửa sau module (tạo driver, kiểm trùng).

## 1. Luồng (C3)
Driver `MonoBehaviour` (trên host bền vững) chuyển `Update/LateUpdate/FixedUpdate/Focus/Pause/Quit` và `Application.lowMemory` vào `UnityLifecycle`. `UnityLifecycle` giữ trạng thái (focus, pause, quitting) và phát sự kiện chỉ khi giá trị đổi; handler lưu dạng mảng sao chép-khi-ghi nên đường mỗi khung không khóa, không cấp phát. Dispose xóa mọi đăng ký, ngắt driver và `Application.lowMemory`. Validation không thêm MonoBehaviour.
Luồng ổn; lỗi người nghe ghi qua `ILogService`, riêng đường mỗi khung tự bắt lỗi thay vì `SafeEventInvoker` vì delegate lỗi sẽ cấp phát mỗi khung (có chủ ý).

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| L1 | **Cần sửa** | README mục "Low-memory responsibility" ghi "chỉ Analytics đăng ký; Resource, Pooling, Audio chưa". Mã hiện tại: Analytics, Pooling, Resource (`UnityLowMemoryAssetUnloader`), UINavigation đều dùng `LowMemory`; Audio thì không | Sửa đoạn theo hiện trạng, ghi Audio còn chưa (xem phiếu Audio) |
| L2 | Nhẹ | README không có ví dụ mã | Thêm ví dụ đăng ký/hủy `Updated`, `FocusChanged`, `LowMemory` |
| L3 | Nhẹ | Đăng ký sự kiện sau khi Dispose ném `ObjectDisposedException`, gỡ đăng ký thì im lặng | Ghi rõ trong README (không đổi hành vi) |
| L4 | Ổn | `Disposed`/`lowMemory` ngắt ở mọi đường hủy | Giữ |

## 3. Cần quyết định
Không có. Đề xuất sửa L1, L2, L3.

## 4. Kết quả sửa (2026-12-03)
- L1 xong (README nêu đúng các nơi dùng `LowMemory`, Audio còn thiếu), L2 xong (ví dụ), L3 xong (ghi hành vi sau Dispose). Không đổi mã.
