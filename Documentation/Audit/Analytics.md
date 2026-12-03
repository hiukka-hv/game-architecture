# Phiếu audit: Analytics (M-Analytics, kèm provider Firebase P-Firebase)

Ngày: 2026-12-03. Phạm vi: `Modules/Analytics` (Runtime/Domain, Runtime/Unity, Editor), `Providers/Firebase`. Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: mọi interface và model Domain, `AnalyticsOptions`, `AnalyticsModule`, `AnalyticsService.cs` (phần khung, `Track`, `Dispose`, đăng ký nguồn), cấu trúc `AnalyticsService.Operations` và `.UserProperties`, `UnityAnalyticsModule`, `UnityAnalyticsEventBridge`, README module, cách Game dùng (`AnalyticsServiceInstaller`, hai coordinator). Chưa đọc từng dòng: thân các phương thức epoch/gate trong `AnalyticsService.Operations` (690 dòng), `FirebaseAnalyticsDebugModeController`, `AnalyticsConfigEditor`, các file test lớn. Kết luận về các phần chưa đọc dựa trên README và số liệu cấu trúc, không dựa trên đọc mã.

## 1. Luồng xuyên lớp (C3)

Mục đích: nhận sự kiện và thuộc tính người dùng từ game, kiểm hợp lệ, xếp hàng có giới hạn, gửi theo lô qua một provider, tôn trọng bật/tắt thu thập.

```
Cấu hình   AnalyticsConfig (ScriptableObject) -> UnityAnalyticsModule: AnalyticsOptions, provider (qua factory asset),
           observer Editor, nguồn user property (Scriptable Variable), cầu nối sự kiện (AnalyticsEventRequestChannel)
Dựng       AnalyticsModule -> AnalyticsService(provider, options, flushTrigger?, userPropertySource?, eventSource?, observer?)
Game       AnalyticsServiceInstaller dựng persistent; AnalyticsCollectionPolicyCoordinator áp consent;
           AnalyticsConnectivityRecoveryCoordinator thử khởi tạo lại khi có mạng; StartOptionalServicesGameFlowStep gọi InitializeAsync
Gửi        Track / AnalyticsEventRequest -> AnalyticsEvent (bất biến, hợp nhất default) -> provider.ValidateEvent -> hàng đợi
           đủ BatchSize hoặc Pause/Focus/LowMemory/Quit -> FlushAsync -> provider.SendBatchAsync (thành công mới rời hàng đợi)
Tắt/bật    SetCollectionEnabledAsync -> đổi "epoch": tắt thì hủy gửi đang chạy, đếm hàng đợi là dropped; bật lại thì áp lại user property
```

Kiểm từng bước: mỗi bước có chủ (service giữ hàng đợi và epoch, provider do container giải phóng, coordinator của Game giữ chính sách), có đường lỗi (trạng thái `Degraded`, giữ sự kiện chưa gửi, không retry vòng), có đường hủy (token vòng đời + token epoch). **Không có bước nào thiếu chủ.** Luồng ổn.

Hai điểm cần nói rõ khi xét luồng:
- Hàng đợi chỉ nằm trong bộ nhớ: tiến trình bị kill thì mất những sự kiện chưa gửi. Lifecycle flush giảm rủi ro nhưng không loại bỏ.
- Không có flush theo thời gian (README ghi cố ý: không `Update`, không timer). Sự kiện dưới `BatchSize` chỉ được gửi khi pause/quit hoặc khi gọi `FlushAsync`.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Nơi dùng | Kết luận |
|---|---|---|---|
| `IAnalyticsService`, `AnalyticsService` (3 file partial) | Hàng đợi, lô, epoch thu thập, user property, trạng thái | Game, module khác | Lõi ổn; **file quá lớn** (622 + 690 + 411 dòng) |
| `AnalyticsEvent`, `AnalyticsValue`, `AnalyticsParameter`, `AnalyticsUserProperty`, `AnalyticsEventRequest` | Mô hình bất biến, kiểm hợp lệ | Service, provider, Game | Ổn |
| `AnalyticsOptions` | Giới hạn kiểm hợp lệ, mặc định | Service, Config | Ổn |
| `AnalyticsServiceSnapshot`, `AnalyticsServiceState`, `AnalyticsTrackResult`, `AnalyticsTrackStatus` | Trạng thái và kết quả quan sát được | Game, debug | Ổn; **enum `AnalyticsTrackStatus` nhảy từ 1 sang 3** (thiếu giá trị 2, xem mục 4) |
| `IAnalyticsProvider` | Điểm mở rộng backend | Service, Firebase | Ổn |
| `IAnalyticsFlushTrigger`, `IAnalyticsEventSource`, `IAnalyticsUserPropertySource`, `IAnalyticsEventObserver` | Bốn điểm gắn tùy chọn, service lấy bằng `GetService` | Unity layer | Ổn, nhất quán |
| `AnalyticsModule` | Đăng ký service | Game | Ổn |
| `UnityAnalyticsModule`, `AnalyticsConfig`, `UnityAnalyticsProviderFactoryAsset` | Cấu hình và factory theo project | Game | Ổn |
| `UnityAnalyticsLifecycleFlushTrigger` | Flush khi Pause/Focus/LowMemory/Quit | Module | Ổn |
| `UnityAnalyticsUserPropertySource`, `AnalyticsUserPropertyBinding` | Ràng buộc Variable với user property, hỗ trợ đổi tên/xóa | Config | Ổn |
| `AnalyticsEventRequestChannel`, `UnityAnalyticsEventBridge` | Gửi sự kiện kiểu mạnh qua ScriptableObject | Config | Ổn; **Game mẫu không có sự kiện nào dùng đường này** |
| `AnalyticsConsoleEventObserver` | Log sự kiện trong Editor | Config | Ổn |
| `FirebaseAnalyticsProvider`, `FirebaseAnalyticsProviderFactoryAsset` | Adapter Firebase, kiểm tên/giới hạn Firebase | Game | Ổn; 483 dòng sát giới hạn |
| Editor: `AnalyticsConfigEditor`, `FirebaseAnalyticsDebugViewWindow` (+ Commands, Settings), `FirebaseAnalyticsDebugModeController`, build validator, iOS postprocessor | Soạn cấu hình, bật DebugView, chặn build thiếu cấu hình | Người dùng Editor | Ổn ở mức cấu trúc; chưa đọc thân |
| Game: `AnalyticsServiceInstaller`, `AnalyticsCollectionPolicyCoordinator`, `AnalyticsConnectivityRecoveryCoordinator` | Ghép service, consent, thử lại khi có mạng | Game | Đặt đúng chỗ: ghép với Privacy và RemoteConfig là việc của project |

Không có lớp thừa hoàn toàn. Không có lớp sai chỗ. Thiếu: không có ví dụ sự kiện kiểu mạnh nào trong Game mẫu (mục 3).

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: gửi sự kiện và thuộc tính người dùng tới backend theo lô, không chặn game, tôn trọng việc bật/tắt thu thập.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Ghi sự kiện tên + thuộc tính, mặc định hợp nhất, kiểm hợp lệ trước khi xếp hàng | Ngay | `Track`, `SetDefaultProperties`, `ValidateEvent` | Đủ |
| Sự kiện kiểu mạnh | Ngay | `AnalyticsEventRequest` + channel | Đủ, thiếu ví dụ |
| Hàng đợi có giới hạn, lô, FIFO, at-least-once | Ngay | Có, README mô tả rõ | Đủ |
| Bật/tắt thu thập khi chạy (consent) | Ngay | `SetCollectionEnabledAsync`, epoch, fail-closed | Đủ |
| Thuộc tính người dùng, đổi tên/xóa | Ngay | `SetUserProperty(ies)`, binding Variable | Đủ |
| Flush khi Pause/Quit | Ngay | `UnityAnalyticsLifecycleFlushTrigger` | Đủ |
| Quan sát trạng thái, chẩn đoán | Ngay | `Current`, `Changed`, observer | Đủ |
| **Track sau khi service bị dispose** | Ngay | `ObjectDisposedException` | **Cần xem xét.** Analytics nên không làm hỏng luồng tắt game: một lời gọi `Track` ở `OnDestroy` hay lúc quit có thể ném lỗi. Giá trị 2 bị bỏ trống trong `AnalyticsTrackStatus` gợi ý từng có một trạng thái (có thể "dropped disposed") đã bị bỏ. Cần bạn quyết (mục 8) |
| **User id của backend** (`SetUserId`) | Sau | Chỉ có user property | **Thiếu.** Firebase và phần lớn backend phân biệt user id với property. Thêm bằng interface tùy chọn `IAnalyticsUserIdProvider` mà provider cài thêm, service kiểm bằng `is` như các điểm gắn khác. Không đổi luồng |
| Flush theo thời gian | Sau | Không (cố ý) | **Chưa cần.** Điểm mở rộng đã có: viết thêm một `IAnalyticsFlushTrigger` dùng timer. Ghi vào README thay vì thêm vào lõi |
| Flush khi có mạng trở lại | Ngay | Chỉ ở Game (`AnalyticsConnectivityRecoveryCoordinator`, 322 dòng, gắn với RemoteConfig) | Đặt ở Game là hợp lý vì nó ghép ba module. Nhưng dự án mới sẽ phải tự viết lại; cân nhắc một `IAnalyticsFlushTrigger` dựa trên `IConnectivityGate` ở lớp Unity khi audit Network |
| Hàng đợi bền qua lần kill | Sau | Không | **Chưa cần.** Thêm bằng một `IAnalyticsQueueStore` tùy chọn nạp lúc khởi tạo và ghi khi xếp hàng; luồng không đổi vì service đã tuần tự hóa bằng gate |
| Lọc hoặc lấy mẫu sự kiện (giảm chi phí) | Sau | Không | **Chưa cần.** Thêm `IAnalyticsEventFilter` tùy chọn gọi trước khi xếp hàng |
| Nhiều backend cùng lúc | Sau | `IAnalyticsProvider` đơn | **Chưa cần.** Một `CompositeAnalyticsProvider` bọc nhiều provider, không đổi service |
| Giới hạn tốc độ một loại sự kiện | Sau | Không | **Chưa cần.** Cùng điểm với bộ lọc |

Điểm mở rộng, test và mở rộng không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | Bốn điểm gắn tùy chọn cùng một kiểu (lấy bằng `GetService`); provider thay được; factory asset theo project |
| C5 Thay thế khi test | Đạt | `RecordingAnalyticsProvider`, `ManualAnalyticsFlushTrigger`, nguồn thủ công; không cần Unity hay Firebase |
| C6 Thêm không đổi luồng | Đạt | Mọi khả năng "Sau" thêm được bằng interface tùy chọn hoặc decorator |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Domain chỉ phụ thuộc Core; Firebase tách thành assembly và gói riêng, base không phụ thuộc SDK | Giữ |
| A3 | Ổn | Một gate cho provider, epoch token cho thu thập, một task sở hữu cho khởi tạo/flush/đồng bộ property; lỗi giữ lại sự kiện, không retry vòng | Giữ |
| A8 | **Thừa/lớn** | `AnalyticsService` chia ba partial nhưng hai file vượt 500 dòng (622, 690). `Operations` trộn khởi tạo, đổi thu thập và gửi lô | Tách `Operations` thành ba partial theo trách nhiệm: `.Initialization`, `.Collection`, `.Delivery`; `AnalyticsService.cs` đưa phần `Track`/`Dispose`/nguồn sang `.Tracking`. Không đổi hành vi |
| A9 | **Cần xem xét** | `Track` sau dispose ném lỗi; enum thiếu giá trị 2 | Xem mục 8 |
| A4 | Ổn | Sự kiện `Changed` đi qua dispatcher một luồng, lỗi observer bị cô lập (tương đương `SafeEventInvoker`) | Giữ; kiểm xem dispatcher có thể dùng `SafeEventInvoker` chung không khi sửa |
| A5 | Ổn | Thông báo lỗi nêu tên cấu hình và giới hạn | Giữ |
| A2 | Ổn | `AnalyticsOptions.RequireName` internal dùng chung, không lặp | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | Đạt | Tạo cấu hình từ menu asset; inspector `AnalyticsConfigEditor` | Giữ |
| E2 | Đạt | Menu `Tools/Unity Architect/Analytics/Firebase DebugView` đúng quy ước chung | Giữ |
| E3 | Đạt | Build validator chặn cấu hình Firebase thiếu file; observer log sự kiện ở Editor | Giữ |
| E4 | Chưa kiểm | Cửa sổ DebugView chạy lệnh ADB: cần xác nhận không chạy trong `OnGUI`, có phản hồi khi thiếu ADB | Đọc `FirebaseAnalyticsDebugViewWindow` và `FirebaseAnalyticsDebugModeController` khi sửa |
| E5 | Chưa kiểm | `AnalyticsConfigEditor` 286 dòng: kiểm cache và cách vẽ | Đọc khi sửa |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt một phần | Test dày (5294 dòng) và có giả lập; nhưng **`AnalyticsServiceTests` 1790 và `AnalyticsServiceLifecycleTests` 1338 dòng** vượt giới hạn rất xa. Chưa có test cho `Track` sau dispose (hành vi chưa chốt) |
| Q2 | **Cần sửa** | Nguồn: `AnalyticsService.cs` 622, `.Operations` 690. Test: hai file nêu trên |
| Q3 | **Cần sửa** | README dài và chính xác nhưng **không có ví dụ mã nào**: cách ghi một sự kiện, cách tạo `AnalyticsEventRequest` kiểu mạnh, cách đổi consent. Game mẫu không có sự kiện nào để người dùng sao chép |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. Chốt hành vi `Track` sau dispose (mục 8), thêm test.
2. Tách `AnalyticsService.Operations` và `AnalyticsService.cs` thành partial theo trách nhiệm (A8, Q2); chạy toàn bộ test Analytics sau bước này.
3. Tách hai file test lớn theo cùng cách (các nhóm đã rõ: Track/Queue, Collection, UserProperties, Lifecycle).
4. Thêm `IAnalyticsUserIdProvider` tùy chọn, `SetUserIdAsync` trên service, Firebase cài (C2). Làm sau khi bạn duyệt vì thêm API công khai.
5. README: thêm ba ví dụ ngắn (ghi sự kiện, sự kiện kiểu mạnh, đổi consent) và mục "mở rộng" liệt kê flush theo thời gian, hàng đợi bền, bộ lọc, composite như các điểm gắn đã có.
6. Game mẫu: thêm một `AnalyticsEventRequest` thật (ví dụ "level_start") bắn qua channel từ một nơi tự nhiên, kèm asset channel, để làm ví dụ sống (Q3).
7. Đọc nốt phần Editor chưa kiểm (E4, E5), sửa nếu có lỗi.

## 8. Cần bạn quyết định

- `Track` sau khi service đã dispose: giữ ném `ObjectDisposedException`, hay trả `AnalyticsTrackResult` với trạng thái mới `DroppedDisposed` (thêm giá trị 2, không ném)? Đề xuất: **trả trạng thái bỏ**, vì analytics không nên làm lỗi lúc tắt game, và enum đã chừa chỗ.
- Thêm API công khai mới (`SetUserIdAsync` qua `IAnalyticsUserIdProvider`)? Đề xuất: thêm, vì chỉ thêm, không đổi luồng.
- Thêm sự kiện mẫu vào Game (bước 6)? Đề xuất: thêm một sự kiện nhỏ làm ví dụ.
