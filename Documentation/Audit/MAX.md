# Phiếu audit: Advertising – MAX (P2)

Ngày: 2026-12-03. Phạm vi: `Modules/Advertising/Providers/MAX` (Runtime ~3000 dòng, Editor 5 file ~660, Tests). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: nơi gọi `AppLovinMaxRuntime/CmpCoordinator`, các `catch` rộng. Chỉ lướt cấu trúc: Gateway (+Callbacks, +Callbacks.MainThread, +Initialization, +Operations, +Native, +Events, +Loading, +Retry), `MaxAdvertisingConsentService`, Editor synchronizer. **Chưa đọc thân**; nhận xét về cấu trúc.

## 1. Luồng (C3)
Khởi tạo qua `AppLovinMaxRuntime` (P6, chủ duy nhất); consent qua `AppLovinMaxCmpCoordinator`; callback MAX chỉ mang ad unit id nên gateway ánh xạ về placement và kiểm chủ sở hữu (README Advertising mục "MAX callback and lifetime ownership"). Editor: đồng bộ cài đặt consent vào dự án khi build.

## 2. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | `MaxAdvertisingConsentService` nuốt lỗi người nghe bằng `catch {}` (dòng ~238), giống AdMob UMP | Dùng `SafeEventInvoker` |
| A2 | Nhẹ | `MaxAdvertisingGateway.Native` nuốt lỗi hủy banner/MREC (`catch {}` dòng ~185) có comment "best effort" | Giữ, nhưng gửi về `FailureReported` nếu khả thi |
| A3 | **Cần sửa** | Editor: `MaxAdvertisingConsentBuildSynchronizer` (374 dòng) và `StartupSynchronizer` dùng `Debug.LogException/LogError` trực tiếp. Editor không có `ILogService`; hợp lệ theo quy tắc, nhưng ghi rõ | Giữ; ghi quy tắc trong README |
| A4 | **Cần xem xét** | `AdMob` và `MAX` gateway có cùng kiến trúc (generation, một chỗ toàn màn hình, retry, snapshot) và hai consent service ~ cùng khung (khóa chạy tuần tự, snapshot, quan sát). Trùng khung nhưng khác SDK | Không hợp nhất ngay (khác SDK, nhiều lớp riêng); xem lại sau khi sửa A1 xem phần chung có rút được vào Systems.Advertising không |
| Q1 | Chưa kiểm | Tests 195 dòng ở `Tests/Editor` (consent resolver, hợp đồng sự kiện). **Gateway chưa có test**; nhiều callback đua luồng, phần rủi ro nhất | Đọc thân Callbacks/MainThread/Initialization trước khi đề xuất seam |
| Q2 | Đạt | File lớn nhất 475 (Operations), gần 500 | Theo dõi |

## 3. Cần bạn quyết định
- A4: giữ hai gateway song song? Đề xuất: **giữ**, chỉ rút phần thật sự trùng nếu có sau A1.
- Cho phép tôi đọc thân MAX Gateway và Editor synchronizer trước khi chốt Q1? Đề xuất: **có**.

## 4. Đọc thân bổ sung (2026-12-03)
Đã đọc: `.Initialization` (toàn bộ), `.Operations` (Preload, Show, Fail, tới SetDisplayVisible). Chưa đọc: `.Callbacks`, `.Callbacks.MainThread`, `.Native`, `.Events`, `.Loading`, `.Retry`, Editor synchronizer.
- Tốt: mọi bước nhận lệnh và kiểm sở hữu làm trên main thread; hủy xử lý trong lock trước khi đặt chỗ toàn màn hình (`ReservePendingShow`), nên không có cửa hủy-làm-hỏng-ad như AdMob A4.
- M-A5 (**cần quyết**): `InitializeAsync` khi SDK trả về nhưng `IsSuccessfullyInitialized=false` đặt trạng thái degraded, **không** `ReportFailure` và không ném (AdMob ném). Đề xuất: gửi `FailureReported` (Initialization) khi `sdkReady` sai, không đổi việc không ném.
- M-A6 (**cần quyết**): `ShowAsync` MAX trả `NotReady` còn AdMob tự preload và chờ. Hợp đồng `IAdvertisingGateway` chưa nói; cần ghi rõ ở Systems.Advertising và chọn một hành vi. Đề xuất: **ghi rõ "không chờ tải"** theo MAX (gọi `PreloadAsync` trước), vì chờ ngầm khó đoán thời gian; AdMob nên đổi theo (tránh khi chưa build được SDK).

## 5. Kết quả sửa (2026-12-03)
- A1 xong: `MaxAdvertisingConsentService.Publish` dùng `SafeEventInvoker` có `isStopped` (kiểm dispose trước mỗi người nghe). MAX.Tests 32/32.
- Chưa làm: M-A5, M-A6 (chờ quyết), Q1, đọc các phần còn lại.

## 6. Quyết định M-A5/M-A6 đã làm (2026-12-03)
- M-A5: `CompleteInitialization` gửi `FailureReported` (Initialization, mã `SdkNotInitialized`) khi SDK không khởi tạo thành công; vẫn không ném.
- M-A6: hợp đồng ghi trong `IAdvertisingGateway.ShowAsync` và README Advertising: không chờ tải, trả `NotReady`. AdMob `ShowAsync` đổi theo (`ObservePreloadAsync` rồi `NotReady`); **AdMob chưa biên dịch**.
- MAX.Tests và Systems.Advertising.Tests: xem kết quả trong STATUS. Chưa đọc: `.Callbacks`, `.Callbacks.MainThread`, `.Native`, `.Events`, `.Loading`, `.Retry`, Editor synchronizer.

## 7. Đọc thân bổ sung lượt 2 (2026-12-03)
Đã đọc: `.Callbacks` (đăng ký/hủy đăng ký đối xứng, mọi callback chỉ chụp chủ rồi chuyển lên main thread), `.Callbacks.MainThread` (kiểm chủ theo generation và pending show; doanh thu không hợp lệ bị bỏ có chú thích; impression của Display tính từ sự kiện doanh thu vì MAX không có callback riêng), `.Retry`, `.Loading`, `MaxAdvertisingConsentBuildSynchronizer` (đến `IsHttpsUrl`).
- **Không phát hiện lỗi.** Gateway MAX là mã đua luồng được xử lý kỹ nhất của Advertising.
- Nhẹ: Editor synchronizer dùng tên chuỗi `"t:AdvertisingConfiguration"`, `"consentEnabled"`, `"primaryConsentProvider"` để đọc cấu hình; đổi tên sẽ lộ lỗi rõ khi build (ném `InvalidOperationException`) nên giữ. `BeginLoadMainThread` `default: throw new ArgumentOutOfRangeException()` thiếu tên tham số (không ảnh hưởng).
- Chưa đọc: `.Native`, `.Events`, phần cuối synchronizer, `ConsentEditorIntegration`.