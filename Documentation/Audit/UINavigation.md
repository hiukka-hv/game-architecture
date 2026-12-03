# Phiếu audit: UINavigation

Ngày: 2026-12-03. Phạm vi: `Modules/UINavigation` (Runtime/Domain 20 file, Runtime/Unity 12+ file, Editor 25+ file, Tests 10+ file; 15012 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (kiến trúc popup, trách nhiệm, vòng đời/lỗi, hiệu năng), `UINavigationService.cs` (thân, khởi tạo, PushAsync/Replace/Pop/Back, PresentAsync, Dismiss, snapshot), `UINavigationService.Operations.cs` (phần tuần tự hóa, BeginOperation/EndOperation, AcquireEntryAsync). Đã đo: kích thước file, nơi gọi `Debug.*` (không có trong Runtime), cách phát `Changed` (qua `SafeEventInvoker.DefaultErrorReporter`). Chỉ lướt cấu trúc: `UINavigationService.Screens/Popups/Entries`, `UnityUINavigationTargetProvider` (+Leases), `UnityUINavigationTarget`, `UnityUINavigationScopeLifecycleBridge`, installer, catalog, Editor (route drawer, popup authoring window/service/coordinator, catalog editor, route rename/migration), test.

## 1. Luồng xuyên lớp (C3)

```
Soạn      UINavigationCatalog (route popup -> Addressable GUID + chính sách nạp), [ScreenRoute]/[PopupRoute] picker,
          Create Popup (Navigation Only | MVP | Custom Target) -> prefab + UnityUIScope + lifecycle bridge
Dựng      UnityUINavigationInstaller trong UnitySceneServiceScope: provider (màn hình thường trú + popup Addressable),
          service dựng "trì hoãn", scene lifetime kích hoạt lease màn hình đầu khi scope khởi tạo
Màn hình  PushAsync/ReplaceAsync/PopAsync/BackAsync: tuần tự -> provider.AcquireAsync(lease) -> vào target -> commit stack
          lỗi/hủy: khôi phục target trước, hủy dọn dẹp bị tắt
Popup     PresentAsync(Enqueue|Stack|Replace): FIFO mặc định; hàng đợi hoàn tất khi popup hiện; Dismiss/DismissAll
Vòng đời  bridge vào/ra UnityUIScope + participant cũ theo thứ tự đối xứng, hoàn tác nguyên tử, tiếp tục dọn khi một bước lỗi
Đóng      Dispose hủy thao tác chạy và hàng đợi, giải phóng cổng sau khi dọn xong
```

Kiểm từng bước: mọi thay đổi tuần tự qua `_operationGate`; stack chỉ commit sau khi hình ảnh vào xong; lỗi dọn dẹp gộp thành `AggregateException` giữ lỗi chính; `Changed` không bắn sau khi dispose, lỗi người nghe đi qua reporter chung. **Không bước nào thiếu chủ.** Thiết kế nhất quán với Scene/Transition: không sở hữu việc tải scene.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IUIScreenNavigator`, `IUIPopupService`, `IUINavigationTargetProvider`, `IUINavigationTarget(Lease)`, `IUINavigationPreloader`, request/route/snapshot | Hợp đồng | Ổn |
| `UINavigationService` + Entries/Operations/Popups/Screens (439/439/487/347) | Ngăn xếp, hàng đợi, serial hóa | Ổn; `Popups` 487 sát giới hạn |
| `UINavigationModule` | Đăng ký cho đường không phải Unity | Ổn |
| `UnityUINavigationTargetProvider` (**575**) + Leases (332) | Khóa lease, cache, Addressable | Vượt 500 (U1) |
| `UnityUINavigationTarget` (430), `UnityUINavigationScopeLifecycleBridge` (397), screen/popup/installer/catalog | Hoạt ảnh CanvasGroup, vòng đời scope, composition | Ổn theo cấu trúc |
| Editor: `UINavigationPopupAuthoringCoordinator` (**553**), AuthoringService (+Validation), RegistrationService 444, RouteEditorUtility 454, RouteMigrationUtility 396, RouteRenameWindow 369, catalog editor | Tạo popup, đăng ký, đổi tên route an toàn | Coordinator vượt 500 |

Không có lớp thừa.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: chuyển màn hình và hiện popup có thứ tự, hủy được và không để UI nửa chừng khi lỗi.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Stack màn hình, popup FIFO/stack/replace, back, dismiss | Ngay | Có | Đủ |
| Hoạt ảnh CanvasGroup hủy được, UI scope tự quản participant | Ngay | Có | Đủ |
| Màn hình thường trú + popup Addressable, chính sách nạp | Ngay | Có | Đủ |
| Tạo popup theo mô hình (Navigation Only/MVP/Custom) | Ngay | Có | Đủ |
| Đổi tên route an toàn (migration) | Ngay | Có (RouteRenameWindow + migration) | Đủ |
| Deep link/route từ ngoài, truyền tham số kiểu mạnh | Sau | `UINavigationRequest` + payload; README mục Payloads | Đủ |
| Chuyển cảnh giữa hai màn hình có hoạt ảnh tùy biến | Sau | Hoạt ảnh gắn theo target | Chưa cần |
| Hỗ trợ UI Toolkit | Sau | README: seam sẵn, chưa cài | Chưa cần |
| Trang debug runtime | Sau | Không; README nêu rõ chủ ý | Đúng |

C4/C5/C6: **Đạt**. Provider thay được (`IUINavigationTargetProvider`); test có provider giả.

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| U1 | **Cần sửa** | Vượt 500: `UnityUINavigationTargetProvider` 575, `UINavigationPopupAuthoringCoordinator` 553; test `UnityUINavigationScopeLifecycleBridgeTests` 599, `SceneLifetimeTests` 597, `ResidentScopeLifecycleTests` 558. Sát: `UINavigationService.Popups` 487 | Tách partial theo chức năng (provider: khóa/cache; coordinator: tạo prefab / đăng ký), tách test theo nhóm |
| U2 | Nhẹ | README có hai tiêu đề H1 (`# UI Navigation`, `# Route authoring` ở dòng 270) và mục "Route authoring" đứng cuối tách rời "Authoring"; mục "Popup architecture" nằm trước "Responsibilities" khiến người đọc phải đọc chi tiết bridge trước khi biết module làm gì | Sắp xếp lại: tóm tắt trách nhiệm, ví dụ dùng, rồi chi tiết kiến trúc; hạ H1 phụ thành H2 |
| U3 | Nhẹ | README chỉ 4 khối mã (dòng, không có ví dụ gọi `PushAsync`/`PresentAsync`/`BackAsync` và xử lý hủy) | Thêm ví dụ ngắn cho màn hình, popup, back, hủy |
| U4 | Nhẹ | `Changed` là `Action` không tham số với `add/remove` tự viết (sao chép mảng): đúng và an toàn luồng, nhưng khác các module dùng `event Action<T>` thường | Giữ (đổi là đổi API công khai) |
| U5 | Ổn | Khởi tạo trì hoãn, hoàn tác nguyên tử, dọn dẹp tiếp tục khi lỗi, bảo vệ thao tác lúc dispose | Giữ |
| U6 | Chưa kiểm | Thân `UnityUINavigationTargetProvider`, `...Target`, bridge, Screens/Popups; Addressable thật; hoạt ảnh | Đọc trước khi sửa U1; cần Editor có giao diện cho kiểm trực quan |

## 5. Editor

Create Popup (3 mô hình), đăng ký prefab hiện có, catalog editor, picker route, đổi tên/migration route, kiểm tra tạo script. README mô tả chặn Play/compile. **Chưa kiểm giao diện thật**; nhiều file 440–550 dòng (U1).

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Test khởi tạo, vòng đời bridge, scene lifetime, resident scope, route editor |
| Q2 | **Cần sửa** | 2 file Runtime/Editor và 3 file test vượt 500 |
| Q3 | Đạt một phần | README đầy đủ nhưng thứ tự khó đọc, thiếu ví dụ (U2, U3) |

## 7. Đề xuất sửa

1. U1: đọc thân hai file lớn, rồi tách partial; tách ba file test; build + chạy `UnityArchitect.UINavigation.Tests` (và Game.Tests phần dùng UINavigation).
2. U2, U3: README.

## 8. Cần bạn quyết định

Không có quyết định kiến trúc; chỉ chờ duyệt các sửa trên. Lưu ý U1 chạm file Runtime lớn (provider) nên tôi sẽ đọc kỹ thân trước khi tách.
