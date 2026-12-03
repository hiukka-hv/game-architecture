# Phiếu audit: LocalNotifications

Ngày: 2026-12-03. Phạm vi: `Modules/LocalNotifications` (Runtime/Domain 21 file, Runtime/Unity 11 file, Editor 13 file, Tests 1; 6824 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README, `ILocalNotificationService`, toàn bộ `LocalNotificationService` (+Core, +Operations, +Opened), `UnityLocalNotificationProvider` (phần chính và nhánh không gói) và `.Opened.cs` phần lifecycle. Chỉ lướt cấu trúc: `LocalNotificationRequest/Schedule`, provider `.Authorization/.Scheduling`, config, template/preset/reference, toàn bộ Editor, test (1092 dòng, 37 ca). Provider thật bị `#if UNITYARCHITECT_MOBILE_NOTIFICATIONS`, nên không biên dịch/chạy được trên máy này.

## 1. Luồng xuyên lớp (C3)

```
Soạn      LocalNotificationTemplate (asset) + LocalNotificationReference -> Manager window (tạo, kiểm trùng ID, áp cấu hình Unity)
Dựng      Game: LocalNotificationsServiceInstaller (ngoài module) -> UnityLocalNotificationsModule -> LocalNotificationService(provider, ISaveService, key)
Khởi tạo  nạp registry từ Save -> provider.Initialize (NotificationCenter, kênh Android) -> refresh quyền -> truy vấn thông báo đã mở
Lên lịch  ScheduleAsync: kiểm quyền -> ghi registry (sở hữu) TRƯỚC -> provider.Schedule; lỗi thì hoàn tác bộ nhớ, hủy native nếu id mới, lưu lại
Hủy       Cancel/CancelGroup/CancelAllOwned: chỉ native ID trong registry; không gọi hủy-toàn-bộ của nền tảng
Mở        provider báo Opened -> service tra registry -> xóa sở hữu nếu không lặp -> phát Opened + Changed
Đóng      Dispose: hủy lifetime, gỡ sự kiện provider; provider gỡ sự kiện focus/quit tĩnh
```

Kiểm từng bước: mọi lệnh tuần tự qua `_operationGate`; hủy của người gọi không hủy việc chung; ghi sở hữu trước thay đổi native nên crash chỉ để lại ánh xạ thừa vô hại; Editor và nền tảng không phải di động trả `Unsupported`, không giả thành công. **Không bước nào thiếu chủ.** Luồng được xử lý kỹ.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `ILocalNotificationService`, `ILocalNotificationProvider`, DTO/enum | Hợp đồng nhỏ, tài liệu đủ | Ổn |
| `LocalNotificationService` + 3 partial (405/162/374/87) | Registry, tuần tự, hoàn tác, sự kiện | Ổn; `LocalNotificationService.cs` 405 nhưng còn dưới 500 |
| `LocalNotificationRequest` (179), `LocalNotificationSchedule` (121) | Kiểm tra id/group/lịch | Ổn |
| `UnityLocalNotificationProvider` + 3 partial | Gọi gói Unity, quyền, mở, focus | Ổn theo cấu trúc, **chưa kiểm được** (L5) |
| Config, Template, Preset, Reference, extensions | Dữ liệu tác giả, nạp trực tiếp không catalog toàn cục | Ổn |
| Editor: Manager window (536 + 2 partial), ListGUI 449, drawer, asset utility, build guard | Công cụ tác giả, chặn build iOS auto-authorization | Manager window vượt 500 (L6) |

Không có lớp thừa hoàn toàn.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: nhắc người chơi quay lại hoặc báo sự kiện đã hẹn, offline, mà không xâm phạm thông báo của SDK khác.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Hẹn giờ ngay/trễ/tuyệt đối/hằng ngày, nhóm, hủy theo id/nhóm/tất cả của mình | Ngay | Có | Đủ |
| Quyền: hỏi, làm mới, mở cài đặt; mở thông báo, payload | Ngay | Có | Đủ |
| Tác giả tái dùng: template, preset, tham chiếu trực tiếp | Ngay | Có | Đủ |
| Hẹn lại sau khi khởi động lại máy, đổi múi giờ | Ngay | Giao cho gói Unity (cài đặt Android restart recovery qua Manager); README yêu cầu kiểm trên thiết bị | Không kiểm được ở đây |
| Danh sách thông báo đang chờ cho UI | Sau | Chỉ `IsOwnedAsync(id)` | Chưa cần; thêm `GetOwnedAsync` sau là bổ sung |
| Push từ xa | Sau | Không, nêu rõ ngoài phạm vi | Chưa cần (module riêng) |
| Ghi log | Ngay | Chỉ `Debug.LogException` ở một chỗ lifecycle (L4) | Xem L4 |

C4/C5/C6: **Đạt**. Provider thay được (test dùng `RecordingNotificationProvider`, `InMemorySaveService`).

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| L1 | Nhẹ | `CancelGroupAsync`/`CancelAllOwnedAsync` hủy native từng cái rồi mới bỏ khỏi registry; nếu hủy giữa chừng lỗi, các cái đã hủy vẫn nằm trong registry (thừa, vô hại; lần hủy sau lặp lại an toàn). Nếu lưu registry lỗi sau khi native đã hủy, bộ nhớ báo "còn sở hữu" dù native đã mất | Giữ; ghi README "hủy có thể báo Failed và vẫn lặp lại an toàn". Test hai tình huống |
| L2 | Nhẹ | Người nghe `Opened`/`Changed` chạy khi còn giữ `_operationGate`; trình xử lý chặn đồng bộ (`.Wait()`) vào service sẽ treo | Ghi README: xử lý `Opened` không chặn đồng bộ. Không đổi mã |
| L3 | Nhẹ | `SetSnapshotLocked` đọc `_entriesById.Count` dưới `_sync`, trong khi từ điển được đổi dưới `_operationGate` (khác khóa). Chỉ đọc một số nguyên, không hỏng dữ liệu nhưng không đúng nghiêm ngặt | Cho `RemoveEntry/AddEntry` cập nhật một biến đếm hoặc đọc đếm trong `_sync`; sửa nhỏ nếu bạn đồng ý, nếu không chỉ ghi chú |
| L4 | Nhẹ | `UnityLocalNotificationProvider.Opened.cs:131` `Debug.LogException` khi truy vấn thông báo mở thất bại (chạy nền, mất lỗi nếu không ai quan sát). Provider không nhận `ILogService` | Cho provider nhận `ILogService` tùy chọn (ctor/extension như Pooling/Quality) và báo lỗi qua `Error`, dự phòng `Debug` |
| L5 | **Cần quyết** | Provider thật không biên dịch/chạy được ở đây (cần gói `com.unity.mobile.notifications` và thiết bị). Test chỉ phủ service, template, validate với provider giả | Giữ; ghi rõ "chưa kiểm trên thiết bị" ở báo cáo. Có thể thêm test seam cho phần chọn thông báo mở/Intent Android sau |
| L6 | **Cần sửa** | `LocalNotificationsManagerWindow.cs` 536 dòng (vượt 500); `LocalNotificationListGUI.cs` 449; test 1092 dòng trong một file | Tách partial của Manager theo tab (đã có `.Templates`, `.UnitySettings`); tách test thành các file theo nhóm (service, schedule, template, editor) |
| L7 | Nhẹ | README có ví dụ tốt nhưng không có mục "Lỗi/hủy/kết quả" nêu `OperationResult.Status` các giá trị (`Unsupported`, `NotAuthorized`, `NotFound`, `Failed`) và cách xử lý | Thêm bảng ngắn |
| L8 | Ổn | Ghi sở hữu trước thay đổi native, hoàn tác khi lỗi, hủy native cho id mới khi lập lịch lỗi; không dùng hủy-toàn-bộ nền tảng | Giữ |

## 5. Editor

Có Manager window (tab Notifications, Unity Settings), inspector template, drawer preset/reference, build guard. README nói đã có kiểm trùng ID, Repair cho iOS auto-authorization, áp cài đặt Android có xác nhận. **Chưa kiểm giao diện thật** (lượt Editor có giao diện đã lên lịch). Cần: L6 (kích thước).

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt một phần | 37 ca cho service/template/validate; thiếu hủy lỗi giữa chừng (L1); provider chưa phủ (L5) |
| Q2 | **Cần sửa** | Manager window 536, test 1092 |
| Q3 | Đạt một phần | README sâu về ranh giới, ví dụ lịch tốt; thiếu bảng kết quả (L7) và ghi chú L1/L2 |

## 7. Đề xuất sửa

1. L6: tách `LocalNotificationsManagerWindow` thêm một partial; tách test thành 3–4 file; build + chạy `UnityArchitect.LocalNotifications.Tests`.
2. L1: thêm hai test (hủy giữa chừng lỗi, lưu registry lỗi sau hủy native), kiểm hành vi thật rồi mới quyết sửa.
3. L4: `ILogService` tùy chọn cho provider.
4. L3: đếm trong `_sync` (nếu đồng ý).
5. L7, L1, L2: README.

## 8. Cần bạn quyết định

- **L3**: sửa (tăng độ chặt luồng, thay đổi nhỏ trong `LocalNotificationService.cs`) hay chỉ ghi chú? Đề xuất: **sửa**, vì thông số `ScheduledCount` được UI đọc từ luồng khác.
- **L5**: chấp nhận không kiểm trên thiết bị trong audit này, ghi vào "chưa kiểm" của báo cáo? Đề xuất: **chấp nhận**.
