# Phiếu audit: Diagnostics (M31)

Ngày: 2026-12-03. Phạm vi: `Modules/Diagnostics` (Runtime/Unity 2452 dòng, 11 file; không có Editor, không có Tests; README 213 dòng) và nơi Game dùng (`DebugFeatureInstaller`, `Game/Runtime/Debugging/Pages`). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README đầy đủ, danh sách `Debug.Log*`, nơi tham chiếu. Chỉ lướt cấu trúc: `UnityRuntimeDebugHost` (+Controls 570, +Panel 468, +Layout, +Launcher), `RuntimeDebugPageRegistry`, `UnityRuntimeLogBuffer`, `DiagnosticsUiConfig`. Chưa đọc thân host.

## 1. Luồng xuyên lớp (C3)
Mục đích: bảng debug trong game cho dev/QA, gồm trang do dự án cung cấp, nhật ký, FPS.
```
Hợp đồng  Core.Diagnostics: DebugPageBuilder, IDebugPageProvider, DebugActionRow/Choice/TextArea (module chỉ là host Unity)
Dựng      Game.DebugFeatureInstaller: đăng ký IDebugPageProvider (collection), gắn UnityRuntimeDebugHost, Configure(DiagnosticsUiConfig, isAllowed)
Quyền     isAllowed do Game quyết (GameRuntimeConfig: Sandbox + EnableDiagnostics); mặc định từ chối
Chạy      Registry kiểm ID trùng, sắp xếp; trang tạo khi chọn/sao chép và được cache; lỗi tạo trang -> trang lỗi cache
          Host IMGUI: launcher FPS + huy hiệu lỗi, hub có tìm kiếm/sao chép/nạp lại; thao tác tuần tự; nút phá hủy cần chạm hai lần
Đóng      ShutdownAsync: từ chối việc mới, hủy, tắt vẽ, đợi việc đang chạy; UnityRuntimeLogBuffer.StopCapture
```
Kiểm theo README: cổng quyền, tuần tự hóa, dọn dẹp rõ chủ. **Chưa kiểm bằng đọc thân.**

## 2. Kiểm kê lớp (C1)
| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `UnityRuntimeDebugHost` (+4 partial) | IMGUI host, điều hướng, thao tác | 373+570+468+234+108; **Controls 570 > 500** |
| `RuntimeDebugPageRegistry` (289), `RuntimeDebugNavigationState` (133) | Nhà cung cấp, thứ tự, trạng thái điều hướng | Ổn theo tên |
| `UnityRuntimeLogBuffer`, `UnityRuntimeLogEntry` | Đệm nhật ký 200 dòng, che thông tin xác thực | Ổn theo README |
| `DiagnosticsUiConfig` (109), `RuntimeDebugCorner` | Cấu hình hiển thị | Ổn |

## 3. Chức năng (C2)
| Khả năng | Cần ngay / sau | Kết luận |
|---|---|---|
| Host trang, nhật ký, FPS, quyền mặc định từ chối | Ngay | Đủ |
| Trang cụ thể (Save, Remote Config, Scene, Audio, Time, Health, Pool) | Ngay (cho game mẫu) | Nằm ở Game, đúng chỗ |
| Chặn input gameplay khi mở panel | Sau | Hoãn (D8) |
| Đường cài (installer) trong module | Sau | Hoãn (D8): hiện ở Game |
| Xuất nhật ký ra file, tải lên | Sau | Cố ý không có; chưa cần |
C4 Đạt (provider cắm thêm). **C5 Chưa đạt:** module không có test riêng (xem Q1).

## 4. Phát hiện kiến trúc
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | README trộn hai lớp: phần host (module) và phần "Dev/QA data and logs" mô tả các trang, trình sửa dữ liệu, nhiệm vụ thưởng, Remote Config, bản chụp lưu của **Game** (dài, cụ thể game) | Tách phần Game sang `Game/Runtime/Debugging/README.md`; README module chỉ nói host, đăng ký, quyền, nhật ký, cấu hình |
| A2 | **Cần sửa** | Module **không có test**; test host nằm ở `Game.Tests` (`UnityRuntimeDebugHostTests`, PlayMode). Người dùng template chỉ có module không có bằng chứng kiểm thử | Thêm test assembly cho module (registry: ID trùng, trang lỗi cache; buffer: giới hạn 200, che xác thực, `StopCapture`; navigation state). Không cần Game |
| A3 | Cần sửa | `UnityRuntimeDebugHost.Controls.cs` 570 dòng | Tách partial theo nhóm điều khiển |
| A4 | **Cần quyết** | 3 chỗ `Debug.LogException` trong host (MonoBehaviour); registry nhận `Debug.LogException` làm hàm báo lỗi | Theo quy tắc log: lấy `ILogService` tùy chọn khi `Configure`, dự phòng `Debug.LogException` |
| A5 | **Cần xem xét** | README dài 213 dòng với nhiều chi tiết đã thay đổi theo thời gian ("former build-enable fields … have been removed", "no longer registered") | Viết lại gọn; bỏ câu lịch sử |
| A6 | Nhẹ | Phụ thuộc IMGUI (không phải UGUI) cho host dev | Ghi lý do trong README (không phụ thuộc prefab, dùng được khi UI hỏng) |

## 5. Editor
Không có công cụ Editor (README: Inspector đủ). E1 Chưa kiểm: bố cục `DiagnosticsUiConfig`, và hiển thị host trên thiết bị (README tự ghi "physical readability remains a device checkpoint").

## 6. Giao hàng
| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | **Chưa đạt** | Không có test trong module (A2) |
| Q2 | **Cần sửa** | Controls.cs 570 |
| Q3 | Đạt một phần | README đầy đủ nhưng lẫn Game (A1) và thiếu ví dụ dựng ngắn (một trang tối thiểu + `Configure`) |

## 7. Đề xuất sửa (mỗi bước build và test riêng)
1. A1 tách README; thêm ví dụ trang tối thiểu.
2. A3 tách `Controls.cs`.
3. A2 thêm test assembly cho registry, buffer, navigation.
4. A4 theo quyết định.

## 8. Cần bạn quyết định
- A4: dùng `ILogService` tùy chọn trong host và registry? Đề xuất: **có** (theo quy tắc đã chốt).
- Đường cài (installer) có chuyển vào module không? (đã hoãn ở D8.) Đề xuất: **giữ ở Game**, ghi trong README module cách tự dựng (`Configure` + đăng ký provider + shutdown handler).

## 9. Kết quả đọc thân (2026-12-03)

Đã đọc: `UnityRuntimeDebugHost.cs` (vòng đời, Configure/Initialize/Shutdown, Update, OnGUI, RunAsync), `RuntimeDebugPageRegistry` (hàm dựng và sắp xếp), `UnityRuntimeLogBuffer` (toàn bộ), asmdef. Chưa đọc: `.Controls`, `.Panel`, `.Layout`, `.Launcher`, `RuntimeDebugNavigationState`, phần còn lại của registry (`GetOrCreatePage`, trang lỗi).

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| B1 | Ổn | Host: bị từ chối thì `enabled=false` và không dựng registry; `Configure` chỉ một lần; `Shutdown` hủy rồi đợi việc đang chạy; `OnGUI` khôi phục toàn bộ trạng thái `GUI` trong `finally`; thao tác tuần tự bằng `_busy`; lỗi trong thao tác không thoát ra ngoài | Giữ |
| B2 | Ổn | `RuntimeDebugPageRegistry` là lớp thuần (nhận danh sách provider và hàm báo lỗi): kiểm null, ID rỗng, tên rỗng, ID trùng không phân biệt hoa thường, sắp xếp theo nhóm, thứ tự, tên | Test được ngay, không cần Unity UI (xem A2) |
| B3 | **Cần quyết** | Assembly tham chiếu thẳng `Unity.InputSystem` và dùng `Keyboard.current` cho phím Escape; không đi qua module Input. Dự án dùng Input Manager cũ sẽ không có Escape đóng panel (hoặc không biên dịch nếu thiếu gói) | Ghi trong README là phụ thuộc Input System. Hoặc kiểm `Keyboard.current != null` (đã có) và ghi rõ khi không có. Không đổi sang module Input (module Input không phải nguồn phím thuần) |
| B4 | Nhẹ | `UnityRuntimeLogBuffer.Receive` gọi `Redact` (Split theo dòng + StringBuilder) cho **mọi** log kể cả khi không có dấu hiệu nhạy cảm; cấp phát trên mỗi log (luồng ghi log, kể cả luồng phụ) khi đệm đang bật | Kiểm nhanh `IndexOf` các marker trên toàn chuỗi trước, chỉ tách dòng khi có marker. Không đổi hành vi |
| B5 | Nhẹ | `Receive` dựng entry rồi mới kiểm `_stopped` | Kiểm `_stopped` trước khi dựng (không đáng kể vì đã hủy đăng ký) |
| B6 | Nhẹ | Danh sách marker che nhạy cảm là tiếng Anh, cố định, không cấu hình | Chấp nhận; README đã nói chỉ che "common" và người gọi không được log bí mật |
| B7 | Nhẹ | Cấu hình hai bước (`Configure`, `ConfigureLogShortcut`) trước `Initialize`, thứ tự dễ sai; ném rõ khi thiếu `Configure` | Ghi thứ tự trong README (ví dụ ngắn, mục Q3) |
| B8 | Đã xác nhận | 3 chỗ `Debug.LogException` (stop, thao tác lỗi, báo lỗi điều khiển) và registry nhận `Debug.LogException` ở `Initialize` | Làm theo A4 (ILogService tùy chọn từ `serviceProvider`) |
