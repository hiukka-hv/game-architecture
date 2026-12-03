# Phiếu audit: Game mẫu (G1–G4)

Ngày: 2026-12-03. Phạm vi: `Assets/Game` (471 file `.cs`). Runtime: ApplicationRouting 17 file/2459 dòng, Bootstrap 13/1293, Debugging 26/3676, Flow 24/1254, Loading 12/1386, Menu 5/587, **Persistent 133/14355**, Settings 20/2777, Shop 4/621, Splash 12/1271; Features/Gameplay 44/4866; Editor 44/8508; README 754 dòng, 0 khối mã. Trạng thái: **chờ duyệt, chưa sửa**.
Mức đọc: **thấp hơn các phiếu module**. Đã đọc kỹ: `RemoteConfigResumeRefresher` (262), `AdvertisingRecoveryCoordinator` (phần chính), `EnterSplashGameFlowStep`. Đã đo: kích thước mọi nhóm, README (mục lục, số khối mã), `Persistent/README.md` (quy ước), nơi dùng `ISceneServiceLifetime`, nơi nền tảng tham chiếu `Game`. Chưa đọc thân: ApplicationRouting, Debugging, Loading, Splash, Menu, Settings, Shop, Identity, PlayerProgress, Features/Gameplay, Editor. Kết luận về các phần này chỉ là sơ bộ.

## 1. Luồng xuyên lớp (C3)

```
Bootstrap  GameApplicationCompositionRoot (duy nhất) -> các installer Game theo InstallAfter -> Foundation Bootstrap dựng ứng dụng
Khởi động  GameFlow (Configs/Flow): bước tuần tự -> Splash -> Loading -> LoadPersistentServices -> Menu
Persistent <Module>ServiceInstaller (UnitySceneServiceInstaller) trong scene Persistent: module + synchronizer + coordinator của Game
Định tuyến ApplicationRouting: route do Game sở hữu (navigator, retention, contributor, lifecycle)
Giao diện  Splash/Loading/Menu/Settings/Shop: Presenter + View, dùng UINavigation/Presentation
Gameplay   Features/Gameplay: nhiệm vụ, popup kết quả
Debug      Runtime/Debugging: trang debug và trình sửa dữ liệu QA, chỉ bật ở chế độ Sandbox
```

Kiểm các điểm đã đọc: các coordinator nối nhiều module (RemoteConfig + Lifecycle + Connectivity; Advertising + Connectivity + Lifecycle) chứa **chính sách của game** (12 giờ, 30 giây, "điểm an toàn" = màn hình menu) nên đặt ở Game là đúng; chúng dùng `ILogService`, hủy theo `lifetime`, shutdown gom lỗi. Luồng khởi động/đóng của Persistent theo `ISceneServiceLifetime` có quy ước viết rõ trong `Persistent/README.md`. Chưa kiểm được: chuỗi route/retention, Settings persistence, cloud progress (nhiều test lớn xác nhận hành vi nhưng tôi chưa đọc thân).

## 2. Kiểm kê (C1)

| Nhóm | Nhận xét |
|---|---|
| G1 Bootstrap/ApplicationRouting/Flow | Ranh giới rõ trong README; navigator đã tách partial (lớn nhất 413). Không file runtime nào vượt 500 |
| G2 Persistent (18 thư mục module) | Một thư mục mỗi module, quy ước thống nhất. Lớn: PlayerProgress 31 file/3830, Identity 27/2302, ApplicationUi 25/2815, Analytics 9/1313, Settings 11/1577. File lớn nhất 496 (`UnityCloudCodeProgressQaLookupProvider`), sát giới hạn |
| G3 Giao diện (Menu, Loading, Splash, Settings, Shop) | Presenter/View tách; `Settings` presenter 420 |
| G4 Gameplay + Editor | Gameplay 44 file (mission, result popup); Editor 44 file/8508 dòng (Architecture analyzer, Settings, Identity); file lớn nhất 449 |

Không file `.cs` runtime hay Editor nào của Game vượt 500 dòng. Ngược lại: **mười test của Game vượt 500 dòng** (xem G-3).

## 3. Chức năng (C2) và ranh giới nền tảng

Game là mẫu tham chiếu; điều cần xem là phần nào lẽ ra thuộc module.

| Phần trong Game | Lẽ ra | Kết luận |
|---|---|---|
| `RemoteConfigResumeRefresher` (làm mới khi quay lại sau 12h, chờ điểm an toàn) | Chính sách của game, nhưng cơ chế (chờ điều kiện mỗi frame) chung | Giữ ở Game; ghi README là **mẫu** để template người dùng biết có thể sao chép |
| `AdvertisingRecoveryCoordinator`, `AnalyticsConnectivityRecoveryCoordinator`, `ConnectivityPresentationCoordinator` | Chính sách thử lại và hiển thị | Giữ ở Game. `RemoteConfigResumeRefresher`, `AdvertisingRecoveryCoordinator` (đọc kỹ) và `AnalyticsConnectivityRecoveryCoordinator` (chỉ lướt cấu trúc) lặp cùng khung: CTS vòng đời, đăng ký `Connectivity.Changed`/`PauseChanged`, "một lần thử tại một thời điểm", dừng có chờ. Xem G-2 |
| `PlayerProgress` Game (31 file) vs module PlayerProgress | Module giữ hợp đồng; Game giữ dịch vụ cụ thể, QA, cloud progress | Chưa đọc, cần xác nhận không trùng logic với module (phiếu `PlayerProgress.md` đã nêu) |
| Settings (Game) vs module Settings? | Settings nằm ở Game (không có module) | Hợp lý nếu mục tiêu là mẫu; cần quyết định có đưa lên module hay không ở Đợt 7 (K1) |

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| G-1 | Nhẹ | `EnterSplashGameFlowStep.cs:74` ghi log `[SplashTiming] …` (Editor/Development build). **Không phải đồ thừa**: `ArchitectureStartupTimingMonitor` (Editor) đọc chuỗi này bằng `StartsWith("[SplashTiming] ")` và có test (`ArchitectureStartupTimingMonitorTests`), README ghi công cụ "Editor Startup Timing". Điểm yếu: hợp đồng giữa Runtime và Editor là một chuỗi log được phân tích bằng văn bản | Giữ. Nếu muốn chắc hơn, thay bằng một sự kiện/ghi nhận có kiểu (ví dụ sự kiện tĩnh chỉ-Editor); chỉ làm khi bạn muốn, không cần cho template |
| G-2 | **Cần quyết** | Ba coordinator Persistent (RemoteConfigResume, AdvertisingRecovery, AnalyticsConnectivityRecovery) lặp cùng khung vòng đời (`ISceneServiceLifetime` + CTS + đăng ký sự kiện + một lần thử + dừng có chờ). Sửa lỗi dọn dẹp ở một nơi dễ bỏ sót nơi khác. Phiên bản `RemoteConfigResumeRefresher.ShutdownAsync` dài gấp đôi bản của Advertising để làm cùng việc | Rút một lớp nền nhỏ trong Game (ví dụ `RetryingSceneServiceLifetime`: quản CTS, đăng ký/hủy, gom lỗi dừng, chạy một tác vụ tại một thời điểm), áp dụng cho ba lớp, giữ test hiện có làm lưới an toàn. **Chỉ làm khi bạn muốn**: là tái cấu trúc Game, không đổi hành vi; không bắt buộc cho template |
| G-3 | **Cần sửa** | Test của Game vượt 500: `ApplicationRouteNavigatorTests` **2291**, `GamePlayerCloudProgressTests` 1281, `UnityRuntimeDebugHostTests` 1163, `GameplayRouteContributorTests` 1067, `ApplicationStartupFlowTests` 1048, `MissionRuntimeIntegrationTests` 996, `SettingsPopupCompositionTests` 934 (+3 khác) | Tách theo nhóm (để cuối như đã thống nhất) |
| G-4 | **Cần sửa** | Game README 754 dòng, không có khối mã; trộn: quyền runtime, cấu trúc thư mục, luồng khởi động, định tuyến, Scene catalog editor, "Debugging and validation" (265 dòng), "Base presentation proof", số liệu ngân sách và chứng cứ từng đợt ("Core infrastructure budgets", "Editor Startup Timing") | Tách: README ngắn (mục đích, cấu trúc, cách chạy/mở rộng, ví dụ thêm một installer và một route) và các tài liệu tham chiếu riêng (Debugging, Startup budgets) dưới `Documentation/`; bỏ số đo cụ thể gắn với lần chạy cũ |
| G-5 | **Cần quyết (liên K1)** | Hai assembly nền tảng khai `InternalsVisibleTo("UnityArchitect.Game.Tests")`: `Diagnostics/RuntimeDebugPageRegistry.cs`, `PlayerProgress/UnityCloudSaveCandidateReader.cs`. Gói nền tảng biết tên assembly test của Game, trái nguyên tắc "không file nào trong `UnityArchitect` tham chiếu `Game`" | Chuyển hai test đó sang test assembly của module (như đã làm cho test Cloud Unity ở Đợt 3) rồi bỏ IVT, hoặc mở một API công khai tối thiểu |
| G-6 | Nhẹ | `UINavigationPopupAuthoringWindow` đặt mặc định namespace `"Game.UI.Popups"` | Đổi thành giá trị trung tính hoặc lấy từ cấu hình dự án (gói UINavigation không nên biết tên namespace của Game) |
| G-7 | Chưa kiểm | ApplicationRouting, Debugging (3676 dòng, trang debug), Identity, PlayerProgress, Settings, Gameplay, Editor architecture analyzer | Đọc thân từng nhóm trước khi kết luận; mỗi nhóm một lượt riêng |
| G-8 | Nhẹ | `Debug.LogException` ở Game runtime (14 chỗ, ở Splash/Loading/Boot/PlayerProgress) | Phần lớn trong MonoBehaviour/static (quy tắc cho phép); kiểm từng chỗ khi đọc nhóm tương ứng |

## 5. Editor (G4)

44 file/8508 dòng: Architecture analyzer (`ArchitectureProjectAnalyzer`), Settings, Identity (config cloud code). Chưa đọc. README mục "Scene catalog editor" mô tả công cụ. Chưa kiểm giao diện thật.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Game.Tests 1306 ca đạt |
| Q2 | **Cần sửa** | Mười test vượt 500 (G-3); không có file mã vượt |
| Q3 | **Cần sửa** | README 754 dòng không ví dụ (G-4) |

## 7. Đề xuất sửa (theo thứ tự rủi ro tăng dần)

1. G-6 (namespace mặc định): sửa nhỏ.
2. G-5: chuyển hai test sang module để bỏ IVT tên Game.
3. G-4: tách README (không đổi mã).
4. G-3: tách file test (cuối cùng).
5. G-2: chỉ nếu bạn đồng ý.
6. G-7: đọc thân các nhóm chưa đọc, bổ sung phiếu.

## 8. Cần bạn quyết định

- **G-1**: giữ log `[SplashTiming]` (có Editor đọc). Đề xuất: **giữ**; chỉ làm kênh có kiểu nếu bạn muốn.
- **G-5**: chuyển hai test sang test assembly của module và bỏ IVT? Đề xuất: **có** (cùng lý do chuyển test Cloud ở Đợt 3).
- **G-2**: rút lớp nền cho ba coordinator? Đề xuất: **không làm bây giờ** (giá trị thấp so với rủi ro đổi mã đang chạy tốt; ghi nhận làm backlog).
- Bạn có muốn tôi đọc thân từng nhóm Game (G-7) trước khi duyệt, hay duyệt phần đã rõ trước?

## 9. Kết quả sửa (2026-12-03)
- **G-6 xong:** `UINavigationPopupAuthoringWindow` mặc định namespace `Popups` (không còn tên `Game`).
- **G-5 xong một nửa (Diagnostics):** bỏ `InternalsVisibleTo("UnityArchitect.Game.Tests")` khỏi `RuntimeDebugPageRegistry.cs`. Hai test bố cục (`FpsRect_…`, `HostLayout_…`) chuyển từ `UnityRuntimeDebugHostTests` sang `Diagnostics/Tests/Editor/UnityRuntimeDebugHostLayoutTests.cs(+meta)`; csproj đã cập nhật.
- **G-5 phần PlayerProgress hoãn:** thử bỏ IVT ở `UnityCloudSaveCandidateReader.cs` thì lỗi biên dịch ở 5 file test Game (`UnityCloudSaveCandidateReaderTests` 809, `UnityCloudSaveSessionOwnerTests` 383, `UnityCloudSaveProgressSessionTests`, `UnityCloudSaveCandidateWriterTests`, `GamePlayerCloudProgressTests` 1281) vì dùng nhiều kiểu internal (transport, writer, codec, session owner). Đã hoàn tác; cần chuyển nhóm test này sang test assembly PlayerProgress, gộp vào bước chuyển/tách test cuối.
- G-2: không làm (backlog). G-7: chưa đọc thân các nhóm, còn mở.

## 10. Đọc thân nhóm ApplicationRouting (G-7, 2026-12-03)

Đã đọc: `ApplicationRouteNavigator` (chính, Navigation, Operations, Restart, Initial, nửa đầu RouteState, tới dòng 230). Chưa đọc: nửa sau RouteState, `ApplicationRoutingConfig` (325), `ApplicationRoute`, các hợp đồng nhỏ.

Kết luận: **thiết kế chặt, không thấy lỗi hành vi**. Mọi thao tác đi qua một cổng và bộ đếm thao tác; shutdown hủy rồi chờ drain; điều hướng lỗi thì khôi phục route nguồn hoặc hoàn tất nếu đã commit, lỗi dọn dẹp gộp `AggregateException`; chuẩn bị route lỗi thì rollback lease; khởi động lại giữ màn hình loading cho đến khi retry xong; tạm dừng input và thời gian được nhả ở cả đường lỗi.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| R-1 | Nhẹ | `ApplicationRouteNavigator.cs:106-111` có hai khối comment không đứng trên mã nào (sót sau khi tách partial): một cái mô tả bước xả bộ nhớ sau khi thoát route (thuộc `UnloadReleasedRouteAssetsAsync` ở `RouteState.cs`), cái kia nói về so sánh route theo tham chiếu (thuộc việc tìm route đã đăng ký) | Chuyển comment về đúng chỗ hoặc xóa; sửa sau khi test Unity đang chạy xong |
| R-2 | Nhẹ | Cả khối 14-17 dòng `using` giống nhau được chép vào mọi partial, nhiều dòng không dùng (`System.Diagnostics`, `ExceptionServices`, `Collections.Generic`…) | Dọn `using` thừa theo từng file, không đổi hành vi |
| R-3 | Ghi nhận | Khung vòng đời (đếm thao tác, chuẩn bị shutdown, drain, `AwaitWithCancellationAsync`) là bản thứ ba của cùng mẫu cùng với `RemoteConfigResumeRefresher` và `AdvertisingRecoveryCoordinator` | Liên quan G-2 (chưa làm) |

Còn chưa đọc thân: Debugging (3676 dòng), Loading, Splash, Menu, Settings, Shop, Identity, PlayerProgress của Game, Features/Gameplay, Editor.

## 11. Đọc G-7, đợt 1 (2026-12-03)

Đã đọc: Debugging (`SaveDataDebugPageProvider`, `DebugDataEditorRegistry`, `DebugDataDocument`, `RuntimeDebugDataEditor`, `PlayerProgressDebugDataEditor`, `DebugServiceAccessor`, nửa sau `PlayerProgressDebugPageProvider`), `DebugFeatureInstaller`, cấu hình runtime và `GameRuntimeConfigBuildValidator`, IAP (3 file), `GamePlayerAccountService`, `ShopPresenter`, `NotificationSettingsPresenter`, `GameSettings`, luồng thưởng rewarded ad, các trình xử lý `async void` ở popup Gameplay.

Chưa đọc: các trang Debugging còn lại, `SettingsPresenter`, `AccountSettings*`, Menu, Loading, Splash, Identity còn lại, Game PlayerProgress, phần lớn Features/Gameplay, Editor, phần sau `RouteState`, `ApplicationRoutingConfig`.

Kết luận cho phần đã đọc: **không thấy lỗi hành vi**.
- Menu debug sửa dữ liệu không lọt vào bản phát hành: Diagnostics chỉ bật ở chế độ Sandbox, và build không phải Development bị chặn nếu config chưa là Production.
- Thưởng rewarded ad: khóa tuần tự, ghi theo `LastClaimedSequence` nên không cộng hai lần; sau khi giao cho nhà cung cấp quảng cáo thì không hủy giữa chừng.
- Các `async void` ở popup và Shop đều bắt và ghi lỗi.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| G-8 | **Cần quyết** | Quyền lợi IAP được lưu nhưng không có chỗ đọc: `GameIAPEntitlementRepository.IsGrantedAsync` không được gọi ở đâu, repository tạo riêng bên trong factory. Người dùng template mua xong không biết đọc quyền lợi thế nào | Đăng ký một dịch vụ đọc quyền lợi (và một chỗ dùng mẫu), hoặc ghi rõ trong README đây là phần game tự nối |
| G-9 | Nhẹ | `GamePlayerAccountService.RecordFailure` có `catch` rỗng không chú thích | Thêm một dòng lý do (lỗi của nơi ghi log không được đổi luồng tài khoản) |
| G-10 | Nhẹ | `SaveDataDebugPageProvider.Decode`: dữ liệu lớn hơn 16 KiB bị cắt trước khi giải mã envelope nên chỉ hiện dạng thô | Giải mã trước, cắt phần hiển thị sau |
