# Phiếu audit: Advertising (phần module lõi)

Ngày: 2026-12-03. Phạm vi: `Modules/Advertising` ngoài `Providers` (đã audit riêng: AdMob, MAX ở Đợt 4). Gồm Runtime/Domain, Runtime/Unity, Editor, Tests; khoảng 17k dòng kể cả provider. Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `IAdvertisingService`, `AdvertisingService` (thân, vòng đời, dispose, sự kiện, bản sao placement) và `AdvertisingService.Operations` (Preload, Show, SetDisplayVisible, Destroy, đánh giá truy cập). Đã đo: nơi gọi `Debug.*`, kích thước file. Chỉ lướt cấu trúc: `AdvertisingGatewayRouter` (483), `UnityAdvertisingComponent` (477), `SimulationAdvertisingGateway` (431), `UnityAdvertisingNativeView` (320), `UnityAdvertisingView`, Editor (Manager, catalog utility, placement drawer/popup/asset editor, simulation preview), test. Chưa đọc thân Router và các phần Gateway snapshot/consent.

## 1. Luồng xuyên lớp (C3)

```
Soạn      Catalog placement (id, loại full-screen/display, giới hạn phiên, khoảng nghỉ) + Manager window, picker, simulation
Dựng      UnityAdvertisingModule/Component -> AdvertisingService(gateway|router, placements, accessPolicy, consent, guard, clock, dispatcher)
Khởi tạo  InitializeAsync: consent trước, rồi gateway (AdMob/MAX/Simulation qua Router)
Truy cập  CanShow/Preload/Show: removed? vận hành? consent cho phép request? chính sách truy cập? sẵn sàng? giới hạn phiên? cooldown? -> quyết định
Show      TryReserveShow (một full-screen tại một thời điểm) -> gateway.ShowAsync -> kết quả, đếm phiên, ShowCompleted
Display   banner/native: ShowDisplay, SetDisplayVisible, UpdateNativeOverlay, Destroy
Sự kiện   impression/click/revenue/failure từ gateway chuyển ra, Changed/ShowCompleted về luồng chính qua dispatcher
Đóng      Dispose: hủy lifetime, hoàn tất show đang chờ bằng Failed, gỡ đăng ký, đếm worker, dọn chính sách
```

Kiểm từng bước: mọi thao tác kiểm quyền/consent/chính sách trước khi gọi gateway; chỉ một full-screen đang hoạt động; lỗi chính sách tùy chỉnh chặn quảng cáo thay vì làm lỗi người gọi; Dispose tập hợp lỗi dọn thành `AggregateException`; sự kiện không bắn sau Dispose. **Không bước nào thiếu chủ.**

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IAdvertisingService`, `IAdvertisingGateway`, `IAdvertisingConsentService`, `IAdvertisingAccessPolicy`, `IAdvertisingPresentationGuard`, DTO/enum | Hợp đồng, XML doc có | Ổn |
| `AdvertisingService` (+Operations 391/396, +các partial khác) | Điều phối, đếm phiên, cooldown | Ổn |
| `AdvertisingGatewayRouter` (483) | Chọn gateway theo cấu hình | Ổn theo cấu trúc, sát 500 |
| `SimulationAdvertisingGateway` (431) | Gateway mô phỏng Editor | Ổn |
| `UnityAdvertisingComponent` (477), `UnityAdvertisingView`, `UnityAdvertisingNativeView` | MonoBehaviour gắn quảng cáo hiển thị | Ổn; `Debug.LogException(…, this)` hợp lệ theo quy tắc log (MonoBehaviour) |
| Editor: `AdvertisingSimulationView` **660**, `AdvertisingPlacementIdPropertyDrawer` **590**, `AdvertisingPlacementCreatePopup` **557**, `AdvertisingEditorSimulationPresenter` **532**, Preview window 488 | Công cụ tác giả và mô phỏng | Bốn file vượt 500 (G1) |
| Provider AdMob / MAX | Đã audit | Xem `AdMob.md`, `MAX.md` |

Không có lớp thừa.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: hiển thị quảng cáo đúng chỗ, đúng lúc, tôn trọng đồng ý của người dùng và giới hạn tần suất, không phụ thuộc một nhà cung cấp.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Rewarded/interstitial/banner/native, preload, kết quả trạng thái rõ | Ngay | Có | Đủ |
| Consent fail-closed, chính sách truy cập cắm được (IAP gỡ quảng cáo qua `SetRemoved`) | Ngay | Có | Đủ |
| Giới hạn phiên, cooldown, một full-screen cùng lúc | Ngay | Có | Đủ |
| Doanh thu/impression/click ra sự kiện (nối Analytics) | Ngay | Có | Đủ |
| Nhiều provider, chọn qua router, mô phỏng Editor | Ngay | Có | Đủ |
| Giới hạn tần suất theo ngày hoặc giữa các phiên | Sau | Chỉ theo phiên | Chưa cần; thêm thành chính sách truy cập (điểm gắn đã có) |
| Mediation/waterfall tự quản | Sau | Giao cho provider (MAX/AdMob) | Đúng ranh giới |
| Ghi log chẩn đoán | Ngay | Không có `ILogService` trong service; lỗi gateway đi qua `FailureReported`; chính sách lỗi bị nuốt thành Block không dấu vết (G2) | Xem G2 |

C4/C5/C6: **Đạt** (gateway, policy, consent, guard, clock, dispatcher đều tiêm được; có test cho router, vòng đời, thao tác, consent, scope Unity).

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| G1 | **Cần sửa** | Vượt 500: `AdvertisingSimulationView` 660, `PlacementIdPropertyDrawer` 590, `PlacementCreatePopup` 557, `EditorSimulationPresenter` 532; test `UnityAdvertisingScopeTests` 746, `AdvertisingServiceOperationTests` 593, `AdvertisingServiceLifecycleTests` 592 | Tách thành partial theo vùng chức năng (vẽ, trạng thái, hành động) giữ nguyên hành vi; tách test theo nhóm |
| G2 | Nhẹ | `EvaluateAccessPolicy` bắt mọi `Exception` và trả `Block("...evaluation failed.")` không ghi dấu nào: lỗi của chính sách tùy chỉnh khó phát hiện (quảng cáo chỉ "không hiện") | Báo qua `FailureReported` (đã có kênh lỗi cho gateway/service) kèm placement và thông điệp, giữ nguyên quyết định Block; không thêm phụ thuộc `ILogService` vào Systems |
| G3 | Nhẹ | README không có khối mã nào; có ghi chú MAX/AdMob nhưng người dùng template chưa thấy cách gọi `ShowAsync` và xử lý từng `AdvertisingShowStatus` | Thêm ví dụ: hiện rewarded + nhận thưởng khi `Completed`, preload, display banner, `SetRemoved` sau mua IAP, nghe `RevenuePaid` |
| G4 | Nhẹ | `Debug.LogException` ở ba MonoBehaviour (Component, NativeView, View) | Giữ (quy tắc log cho phép); không đổi |
| G5 | Ổn | `SetRemoved(true)` tự ẩn display đang hiện; đếm worker để giải phóng CTS an toàn khi dispose | Giữ |
| G6 | Chưa kiểm | Thân `AdvertisingGatewayRouter`, phần consent/initialization trong service, `UnityAdvertisingComponent` | Đọc trước khi sửa; các lỗi provider AdMob A2/A3 đã ghi ở phiếu AdMob (không kiểm được vì SDK vắng) |

## 5. Editor

Manager, catalog editor/utility (Validation, Options), placement drawer/popup/asset editor, simulation view + presenter + preview window. **Chưa kiểm giao diện thật**; kích thước xem G1.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Test router, vòng đời, thao tác, consent/privacy khởi tạo, scope Unity, simulation gateway |
| Q2 | **Cần sửa** | 4 file Editor và 3 file test vượt 500 |
| Q3 | Đạt một phần | README có ghi chú nhưng không ví dụ (G3) |

## 7. Đề xuất sửa

1. G1: tách 4 file Editor và 3 file test, build + chạy `UnityArchitect.Advertising.Tests` (Systems.Advertising 105 ca đang pass).
2. G2: phát `FailureReported` khi chính sách ném, có test.
3. G3: README.
4. G6: đọc thân Router/Component trước, bổ sung phiếu nếu có lỗi.

## 8. Cần bạn quyết định

- **G2**: chấp nhận thêm một lần `FailureReported` (thay đổi hành vi quan sát được: người nghe sẽ thấy thêm sự kiện lỗi khi chính sách ném)? Đề xuất: **có**.
