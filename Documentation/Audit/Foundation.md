# Phiếu audit: Foundation (F1–F6)

Ngày: 2026-12-03. Phạm vi: `Assets/UnityArchitect/Foundation`: Core (67 file, 6574 dòng, gồm Editor/PackageManagement), GameFlow (46 file, 5591 dòng), Platforms/Unity/Bootstrap (13 file), EditorUi (7 file), Automation (11 file). Trạng thái: **chờ duyệt, chưa sửa**. Các đơn vị này đã qua R1 (duyệt kiến trúc), R2 (sửa lỗi thật) và T (test); phiếu này chỉ chấm lại phần còn lại (Q2, README, Editor).
Đã đọc kỹ thân: `ServiceResolver`, `Application`, `ApplicationBuilder`, `ModuleDependencyResolver`, `UnityApplicationBootstrap` (khởi động, vòng đời, hủy, shutdown), `GameFlow.RuntimePhase.Attempt` (đoạn timeout/abandon). Đã đo: kích thước file, README, nơi gọi `Debug.*`. Đã đọc thêm: `UnityAutomationRequestProcessor`. Chưa đọc kỹ: `ModuleCollection`, `ServiceCollection`, `GameFlowRunner`, `GameFlowProgress`, `GameFlowDiagnostics`, PackageManagement (installer, queue, scoped registry), Automation (protocol, test callback), EditorUi, `GameFlowPipelineAuthoringView` (1159).

## 1. Luồng xuyên lớp (C3)

```
Dựng      ApplicationBuilder: Modules (sắp xếp tô-pô theo Dependencies, phát hiện thiếu/trùng/vòng) -> ServiceCollection -> ServiceResolver
Chạy      UnityApplicationBootstrap (MonoBehaviour duy nhất): tìm installer -> build -> khởi tạo scope scene -> bắt đầu consumer
          GameFlowRunner: pipeline bước theo pha, timeout, hủy, chính sách lỗi (Fail/Skip/Retry), tiến độ, chẩn đoán
Đóng      Bootstrap.ShutdownAsync -> Application.ShutdownAsync (handler theo thứ tự ngược, chờ dọn còn dang dở) -> resolver.Dispose ngược thứ tự tạo
Tác giả   EditorUi (chuẩn vẽ chung), PackageManagement (cài gói, scoped registry), Automation (cầu nối Python, cần Editor mở)
```

Kiểm từng bước: DI kiểm vòng/thiếu/trùng lúc build, khóa một lần cho mọi resolve, hoàn tác khi dựng lỗi (hủy singleton đã tạo, dispose ngược thứ tự, gộp lỗi dọn thành `AggregateException`), từ chối transient `IDisposable`; shutdown không bao giờ báo xong giả (`HasPendingCleanup`); Bootstrap xử lý hủy, lỗi đồng bộ trong `Awake`, lặp lại play session khi tắt domain reload. **Không bước nào thiếu chủ.** Đây là lớp chặt chẽ nhất của repo, không có lỗi mới ở phần đã đọc.

## 2. Kiểm kê lớp (C1)

| Đơn vị | Kết luận |
|---|---|
| F1 Core: DI (`ServiceResolver` 447, collection/extensions), Application (218), Modules (resolver 301), Async (`SafeEventInvoker`, `TaskCancellation`), Diagnostics (DebugPage…), Lifecycle | Ổn; không file nào vượt 500 |
| F2 Bootstrap (13 file, 1178 dòng) | Ổn |
| F3 GameFlow Runtime (46 file nhỏ, lớn nhất 337) | Ổn |
| F3 GameFlow Editor: `GameFlowPipelineAuthoringView` **1159**, `…ValidationUtility` **618**, `…AuthoringUtility` **551** | Vượt 500 (Q2) |
| F4 EditorUi (7 file, lớn nhất 444) | Ổn |
| F5 PackageManagement (nằm trong `Core/Editor`, 18 file, lớn nhất 464) | Ổn |
| F6 Automation (11 file, lớn nhất 467) | Ổn |

Không có lớp thừa hay sai chỗ. Lưu ý đặt tên: F5 "PackageManagement" thực ra nằm trong `Core/Editor/PackageManagement`, không phải một assembly riêng; chấp nhận.

## 3. Chức năng thiếu hoặc thừa (C2)

Foundation là lõi nên không đặt thêm khả năng mới. Hai điểm quan sát:

| Điểm | Kết luận |
|---|---|
| Foundation chỉ dùng `Debug.*` trực tiếp (GameFlow 9, Bootstrap 8, Core 0 ngoài Editor): đúng quy tắc log đã duyệt (lớp tĩnh/MonoBehaviour/trước khi Logging khởi tạo/reporter dự phòng của Core) | Giữ |
| Chưa có điểm gắn `ILogService` cho GameFlow (lỗi bước, timeout bị bỏ rơi chỉ đi qua `Debug`) | Chưa cần; GameFlow chạy trước khi người dùng cấu hình Logging, và `GameFlowFailureLogger` đã gom lỗi một chỗ |

C4/C5/C6: **Đạt** (module, resolver, bước GameFlow, consumer đều cắm được; test 14k dòng).

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| FN1 | **Cần sửa** | `GameFlowPipelineAuthoringView.cs` 1159 dòng (gấp 2,3 lần giới hạn), `ValidationUtility` 618, `AuthoringUtility` 551 | Đọc kỹ rồi tách partial theo vùng (vẽ danh sách, vẽ chi tiết bước, kéo thả, kiểm tra) giữ nguyên hành vi; test `GameFlowEditorAuthoringTests` (926) làm lưới an toàn |
| FN2 | **Cần sửa** | Test vượt 500: Bootstrap lifecycle **1374**, `GameFlowFailurePolicyTests` 1009, `GameFlowEditorAuthoringTests` 926, `DependencyInjectionTests` 639, `BootstrapCompositionTests` 577, `ApplicationTests` 555 | Tách theo nhóm hành vi (partial), không đổi ca |
| FN3 | **Cần sửa** | Chỉ GameFlow (260 dòng) và Bootstrap có README; **Core không có README**, README của Bootstrap, GameFlow, PackageManagement không có khối mã. Core là gói người dùng template đọc đầu tiên: `ApplicationBuilder`, `IModule`, `ServiceCollection`, `SafeEventInvoker`, `TaskCancellation`, `DebugPage` | Viết `Core/README.md` (dựng ứng dụng, module và phụ thuộc, vòng đời DI, ví dụ module nhỏ, quy tắc `SafeEventInvoker`), thêm ví dụ vào ba README còn lại |
| FN4 | Nhẹ | `TrackOwnedDisposable` quét tuyến tính toàn danh sách mỗi lần tạo disposable (O(n²) lúc khởi động) | Chấp nhận: n là vài trăm, một lần. Không đổi |
| FN5 | Nhẹ | `UnityApplicationBootstrap.ReportObserverFailuresToConsole` gán thẳng `Debug.LogException` cho `SafeEventInvoker.DefaultErrorReporter` (phiếu Logging A2 đề xuất trỏ vào `ILogService` khi có) | Làm cùng lúc với bước Logging đã duyệt A2 (chưa làm); liên kết hai phiếu |
| FN6 | Ổn | `Application.ShutdownAsync` giữ nguyên thứ tự ngược, chờ dọn dang dở, gộp lỗi; `Dispose` từ chối khi shutdown chưa xong | Giữ |
| FN7 | Nhẹ | Đã đọc `UnityAutomationRequestProcessor`: máy trạng thái chặt (yêu cầu -> active -> import -> chờ biên dịch -> chạy test), hết hạn theo token, khôi phục callback sau khi nạp lại assembly. Điểm cần lưu ý: kiểm tra hết hạn chỉ chạy khi Editor không biên dịch/cập nhật/Play (`Poll` thoát sớm), nên khi Unity kẹt ở trạng thái đó yêu cầu vẫn treo (đó là trạng thái Unity, không phải lỗi của máy trạng thái). Giao thức qua tệp cục bộ, không có xác thực: chỉ dùng trên máy dev | Ghi vào README Automation (hiện không có); chưa đọc PackageManagement, EditorUi |

## 5. Editor

EditorUi là chuẩn chung (test 625 dòng). PackageManagement có cửa sổ cài đặt, hàng đợi cài, nhập archive cục bộ, scoped registry. GameFlow có Pipeline Authoring (FN1). **Chưa kiểm giao diện thật**.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | ~14k dòng test cho Foundation |
| Q2 | **Cần sửa** | FN1, FN2 |
| Q3 | **Cần sửa** | FN3 |

## 7. Đề xuất sửa

1. FN3: viết `Core/README.md` và ví dụ cho Bootstrap/GameFlow/PackageManagement (không đổi mã, rủi ro thấp).
2. FN1: đọc `GameFlowPipelineAuthoringView` và tách (Editor, chạy `GameFlowEditorAuthoringTests` + GameFlow.Tests).
3. FN2: tách file test (để cuối cùng như các đợt trước).
4. FN5: gắn với Logging A2.
5. FN7: đọc PackageManagement và Automation, bổ sung phiếu nếu có lỗi.

## 8. Cần bạn quyết định

Không có quyết định kiến trúc. Chỉ cần bạn xác nhận FN5 đi cùng Logging A2 (chưa làm), và thứ tự: FN3 (README) làm ngay, FN1/FN2 (tách file) để cuối như đã thống nhất.

## 9. Kết quả sửa (FN3, 2026-12-03)
- Đã viết `Core/README.md(+meta)` (dựng ứng dụng, dịch vụ, shutdown, `SafeEventInvoker`, `TaskCancellation`); ví dụ Core đã chạy thử bằng dự án tạm (in "Hello, world", shutdown và dispose thành công).
- Thêm vào README: Bootstrap (Quick start: installer, consumer, lifetime), GameFlow (Example step), PackageManagement (Example manifest), và `Platforms/Unity/Automation/README.md(+meta)` (giao thức tệp, các giai đoạn, lưu ý treo).
- Chưa chạy được: biên dịch ví dụ Bootstrap/GameFlow (cần Unity); tên kiểu và chữ ký đã đối chiếu với mã nguồn.
- Còn lại: FN1, FN2 (tách file, để cuối), FN5 (cùng Logging A2), đọc PackageManagement/EditorUi.

## 10. Đọc thân phần còn lại (2026-12-03)

Đã đọc: `GameFlowRunner` (toàn bộ), `GameFlowProgress` (200/323 dòng đầu), `UnityArchitectPackageInstallationQueue` (toàn bộ), `UnityArchitectPackageInstaller` (200/369 dòng đầu). Chưa đọc: `GameFlowDiagnostics`, nửa sau `GameFlowProgress` và `UnityArchitectPackageInstaller`, `UnityArchitectScopedRegistryManifest` (464), `UnityArchitectPackageSetupWindow` (446), `UnityArchitectLocalArchiveImporter`, EditorUi (7 file).

Kết luận cho phần đã đọc: **không thấy lỗi hành vi**.
- `GameFlowRunner`: khởi động chỉ chạy một lần, lời gọi sau dùng chung kết quả; hủy và lỗi đi qua `TaskCompletionSource`; đo hiệu năng chỉ trong Editor/development build, lỗi của bộ đếm không chặn khởi động.
- `GameFlowProgress`: thao tác có khóa, tiến độ chỉ tăng, báo cáo của lần thử cũ bị bỏ qua, người nghe sự kiện được chụp thành mảng để gọi ngoài khóa.
- PackageManagement: chỉ cài khi Editor rảnh và đã có ảnh chụp gói; kiểm lại trạng thái sau hộp thoại xác nhận; cấu hình scoped registry cần xác nhận và bị chặn ở batch mode; hàng đợi cài lưu trong `SessionState`, bản ghi lỗi được giữ riêng để chẩn đoán và không tự chạy lại.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| FN8 | Nhẹ | `GameFlowRunner` gắn `[Conditional]` lên phương thức rồi còn bọc thân bằng `#if` cùng điều kiện: hai lớp bảo vệ trùng nhau | Giữ một lớp (bỏ `#if` trong thân hoặc bỏ `[Conditional]`) khi có dịp chạm file |
| FN9 | Nhẹ | `UnityArchitectPackageInstallationQueue.ReadLegacy`/`ResolveLegacySource` đọc định dạng hàng đợi cũ, mà hàng đợi sống trong `SessionState` (chỉ tồn tại trong một phiên Editor) | Có thể xóa khi chắc không còn phiên nào mang định dạng cũ; không gấp |
| FN10 | Nhẹ | `GameFlowProgress.cs`: chỗ `new MutableEntry( phaseName, ...)` thừa dấu cách | Sửa khi chạm file |

## 11. Đọc thêm (2026-12-03)
Đã đọc: `GameFlowDiagnostics`, nửa sau `GameFlowProgress` và `UnityArchitectPackageInstaller`, `UnityArchitectScopedRegistryManifest`, `UnityArchitectLocalArchiveImporter`. Không thấy lỗi hành vi (ghi manifest có kiểm thay đổi từ lúc người dùng xem, thay thế nguyên tử, báo rõ khi kết quả không chắc). Chưa đọc: `UnityArchitectPackageSetupWindow`, EditorUi.
