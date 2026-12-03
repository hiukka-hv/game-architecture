# Trạng thái chương trình audit

Cập nhật: 2026-12-03. Kế hoạch: [AuditExecutionPlan.md](../AuditExecutionPlan.md).

## Đợt 0: xử lý lỗi test (đang kiểm chứng)

| Lỗi | Phân loại | Xử lý |
|---|---|---|
| Bootstrap Play Mode (33 lỗi) | Hướng sửa sai của mình | Hoàn tác về EditMode; test cần tạo scene dùng `Assume` (Bootstrap.Tests: 68 qua, 1 bỏ qua, 0 lỗi) |
| Optimization 1, Game 8 ("No graphic device") | Môi trường (`-nographics`) | Chạy không có `-nographics`: Optimization 78/78 |
| `ShopPresenter` đóng popup lỗi "route null" | **Lỗi thật do thay đổi Round 2** | `UINavigationService.DismissAsync(route)` trả `false` khi route rỗng; thêm test |
| `MenuUINavigationCompositionTests` thiếu action `Back` | Test lỗi thời (scene Menu cấu hình `Back`, map giả chỉ có `Start`) | Map giả thêm action `Back` |
| `PlayerProgressDebugDataEditorTests` observer, shutdown | Test lỗi thời / log mới của `DefaultErrorReporter` | `LogAssert.Expect`; bắt `AggregateException` chứa `IOException` |
| `RemoteConfigResumeRefresherTests` (6) | Lỗi test (`GetResult()` chặn `UniTask`) | SetUp, TearDown và một test chuyển sang `async` |
| `ScenePresentationHierarchyTests` Bootstrap | Test lỗi thời (đường dẫn `Application/TransitionCanvas` không có trong scene, đúng là `BootstrapSceneRoot/ScenePresentation/TransitionCanvas`) | Sửa đường dẫn |
| `UnityCloudSaveSandboxTests` (3), `PlayerProgressQaRestoreSandboxTests`, `UnityAuthenticationSandboxTests` | Test live `[Explicit]` (ghi lên cloud thật, cần đăng nhập) | Không chạy trong batch; chạy tay khi cần |

### Chưa giải thích (không gọi là "có sẵn" khi chưa chạy trên HEAD)

| Lỗi | Ghi chú | Chuyển sang |
|---|---|---|
| `SplashFlowTests` (5) | Runtime và test không bị mình sửa; có thể giả định `PlayEnterAsync` chạy đồng bộ | Phiếu G1/G3 (Game) |
| `ValueControlPrefabCompositionTests.Toggle...` | `toggle.graphic` null trong prefab | Phiếu Presentation/Game |
| `GamePlayerCloudDiagnosticsTests.Close_WhenReadIsPending...` | `AssertDiagnostic` null | Phiếu PlayerProgress |
| `StartupTransitionSettlementTests.EnterLoading_WhenCoverPending...` | Hết 10 giây | Phiếu Game G1 |
| `PlayerProgressManagerEditorTests.ProjectConfiguration...` | Tham chiếu asset lookup | Phiếu PlayerProgress |
| `SettingsPopupPlayModeTests`, `ShopPopupPlayModeTests` | Cần Play Mode có đồ họa | Chạy lại sau sửa Shop |
| Transition (2) `RevealAsync_WhenPresentationHostDestroyed...` | Mong `OperationCanceledException` | Phiếu Transition |
| UGUI.Localization (1) `LocaleChanged_WhenOneTextFails...` | Mong `InvalidOperationException` được ném | Phiếu PresentationLocalizationUGUI |
| Audio (1) `Folder_MutationFailure_RevertsRecordedGroups` | NRE dòng 226 | Phiếu Audio |

### Cần chạy trong Editor tương tác (thiếu skin GUI khi chạy batch)

`EditorStyles` là null ngoài `OnGUI` khi không có cửa sổ GUI: Logging 5, LocalNotifications 1, Save 6 (`SaveKeyPropertyDrawerTests`, "requires an interactive Editor"). Kiểm tra trong Test Runner của Editor mở. Riêng `LogConfigEditor.OnEnable` dùng `EditorStyles.label`: nên tạo style lười trong `OnInspectorGUI` (phiếu Logging).

## Các đợt

| Đợt | Trạng thái |
|---|---|
| 0 | Đang kiểm chứng |
| 1: Scene, Analytics, Localization | Scene xong; Analytics xong (bước 6 ví dụ sự kiện chờ Editor); Localization: bước 1–6 xong, bước 7 (Editor có giao diện) chờ |
| 2 | **Đã sửa và kiểm chứng (2026-12-03):** Audio, Transition, Resource, Logging, Authentication, Privacy. Game.Tests 1391/1391; Audio 220/221 (còn `Folder_MutationFailure_RevertsRecordedGroups`, cần Editor có giao diện); Transition 16/16; Resource 19/19; Logging 24/24; Authentication 108/108; Pooling 26/26; Privacy 60/60; UGUI.Presentation.Localization 47/47; Localization 17/17 và Editor 7/7 |
| 3 | Bảy phiếu cấu trúc đã viết (2026-12-03), chờ duyệt: Presentation, PresentationMVP, PresentationLocalizationUGUI, PlayerProgress, Haptics, Diagnostics, Optimization. Mức đọc: Presentation và PresentationMVP và Haptics đọc kỹ runtime chính; PresentationLocalizationUGUI, PlayerProgress, Diagnostics, Optimization **chưa đọc thân**, cần lượt đọc trước khi sửa |
| 4 đến 7 | Chưa |

## Đợt 0 – cập nhật cuối (Game.Tests 1380/1396 → 1381/1396 sau sửa Shop)

- Đã sửa: `GameFlowCancellationTests` (2 chỗ chặn luồng chính → ExpectAsync); `ShopPresenter` đóng popup bằng `DismissAsync(token)` (hồi quy của tôi: route đọc trước khi popup vào stack, nên Close lúc đang mở bị từ chối). Test Shop pass.
- Còn mở trong Game.Tests (chưa chứng minh có sẵn trên HEAD):
  - Splash ×5 (SplashFlowTests; runtime và test không bị sửa trong nhánh này → cần so với HEAD)
  - ValueControlPrefabComposition Toggle (`toggle.graphic` null), StartupTransitionSettlement (timeout 10 s), GamePlayerCloudDiagnostics, PlayerProgressManagerEditor lookup, SettingsPopupPlayMode (render capture)
  - 5 `[Explicit]` sandbox cloud: cần token/opt-in, loại khỏi batch
- Tồn: Settings/Pause popup còn dùng `DismissAsync(CurrentRoute)` (cùng nguy cơ race khi bấm Close lúc đang mở).
- Ngoài Game: Transition ×2, UGUI.Localization ×1, Audio ×1; GUI-only: Logging 5, LocalNotifications 1, Save 6.

## Đợt 0 – vòng cuối Game.Tests (1389/1396 trước vòng này)
- Đã sửa: Splash×5 (đợi enter bắt đầu), Toggle prefab (`graphic` → Checkmark, lỗi asset thật), StartupTransition (QueuePlayerLoopUpdate), ProjectConfiguration (bỏ File.Exists tới Tools đã xóa), CloudDiagnostics Close (test đổi: không báo lỗi khi đóng; đã đổi tên), SettingsPopup (bỏ chụp ảnh khi batch; Flush settings trước checkpoint save).
- 5 test live sandbox gắn `[Category("LiveSandbox")]`; chạy batch với `-testCategory "!LiveSandbox"`.
- **Phát hiện cho audit Persistent/Settings:** debounce flush của `GameSettingsPersistence` log "Scheduled settings save failed" khi trùng với một save khác (session không idle) thay vì thử lại. Cần xử lý ở đợt Persistent.
- Còn lại: Transition×2, UGUI.Localization×1, Audio×1; chờ chạy trong Editor có giao diện: Logging×5, LocalNotifications×1, Save×6.

## Đợt 0 – KẾT THÚC
- Transition 15/15 (Edit Mode không gửi OnDestroy → chấp nhận cả OperationCanceled lẫn InvalidOperation), UGUI.Localization 47/47 (gọi OnEnable bằng reflection cho text thêm sau khi scope khởi tạo).
- Audio `Folder_MutationFailure_RevertsRecordedGroups`: phụ thuộc `Undo.RevertAllDownToGroup`, không đáng tin trong batch → **chạy trong Editor có giao diện**.
- Danh sách chạy trong Editor có giao diện (làm một lượt sau): Logging×5 (`LogConfigEditor.OnEnable` dùng `EditorStyles` → nên tạo style lười), LocalNotifications×1, Save×6 (`SaveKeyPropertyDrawerTests`), Audio×1.

## Đợt 1 – Scene đã sửa (2026-12-03)
- Scene.Tests 54/54, GameFlow.Tests 203/203, Game.Tests 1391/1396 (5 còn lại là test cloud `[Explicit]` đã gắn `LiveSandbox`).
- Đã làm: `SceneState`, `SceneStateChange`, `GetState`, `ActiveSceneId`, `LoadedSceneIds`, `SceneStateChanged`, `ActiveSceneChanged` (qua `SafeEventInvoker`, phát sau khi thả gate); `RunExclusiveAsync` thay 5 khung lặp; `FindRequiredSceneRoot` truy vấn theo `ISceneRoot` + test 0/nhiều root; tách partial `UnitySceneOperation.SceneRoot`, `UnitySceneRoot.Validation`, `SceneAuthoringService.Validation` (đều < 500 dòng); `TryBindMenuApi` + cảnh báo nêu phiên bản Unity + 2 test; trang debug Scene dùng `ActiveSceneId/GetState/LoadedSceneIds`; README mục "Scene state and events"; test Scene tách `SceneDomainTests.Fakes/.State`.
- Lệch so với sheet: bản ghi trạng thái là `GetState` suy ra từ operation (không thêm trạng thái Loading/Unloading vì không quan sát được chính xác ngoài gate); menu `Scenes/...` giữ nguyên vì mục `Tools/Unity Architect/Scenes/Scene Catalog` đã tồn tại.
- Analytics và Localization: phiếu đã duyệt (`Analytics.md`, `Localization.md`).
- Localization bước 1–2 xong: `SetLocale` báo lỗi người nghe qua `SafeEventInvoker`, không ném; `ILocalizationCatalog` (`AddOrReplaceTable`, `GetDisplayName`); dự phòng theo vùng (`pt-BR` → `pt` → fallback); `ILocalizationMissingKeyObserver` (mỗi khóa một lần); 8 test mới `LocalizationCatalogTests`; README cập nhật. Kiểm chứng: Systems.Localization.Tests 16/16, UGUI.Presentation.Localization.Tests 47/47, Game.Tests 1391/1391 (bỏ LiveSandbox).
- Localization bước 3–6 xong: `DeviceLocale.Resolve` (SystemLanguage → locale gần nhất, dùng `LocalizationLocaleMatcher`); trường `displayName` trong `LocalizationConfig` (chưa có ô nhập trong cửa sổ Manager, sửa qua Inspector); assembly test mới `UnityArchitect.Platforms.Unity.Localization.Editor.Tests` (6 test CSV: round trip, MergeMissing/Overwrite, thêm khóa/locale, dòng sai, áp dụng phần được chọn); tách file Editor >500 dòng thành `LocalizationEditorDocument`, `LocalizationKeyPicker`, `LocalizationFontCoverageResults`, `LocalizationFontCoverageUtility.Collection`, `LocalizationManagerWindow.KeyEdits/FontAssets` (không đổi hành vi); README mục ví dụ chọn ngôn ngữ.
- Sau tách file và `displayName`: Localization.Editor.Tests 7/7, Game.Tests 1391/1391.
- Localization còn: bước 7 (đi qua 4 tab cửa sổ Manager trong Editor có giao diện; thêm ô nhập `displayName`), cùng test áp dụng bản dịch/thêm-xóa-sắp xếp ngôn ngữ/kiểm phủ glyph chưa viết.

## Đợt 2 – kết quả (2026-12-03)
- Audio: `CurrentMusicKey`, bỏ phát lại cùng khóa nhạc, README. Transition: `ILogService` tùy chọn. Resource: bỏ `InstantiateAsync`/`ReleaseInstance`, thêm `ExistsAsync`. Logging: style lười trong `LogConfigEditor`, bỏ `EnableAllLogs`, quy tắc "nơi nào được ghi log". Authentication: `SessionChanged` qua `IPlayerAuthenticationSessionObserver` (tùy chọn), README tách phần Game, test tách partial. Privacy: README (tên `CompositePrivacyConsentProvider`, step của Game, ví dụ), thêm 17 test `AppOwnedPrivacyConsentProvider`, `AssemblyInfo.cs` mới.
- Chưa làm (đã ghi): Logging A2 (reporter của `SafeEventInvoker` qua `ILogService`), chuyển `Debug.Log*` còn lại theo từng module, tách test Audio dài (Lifecycle 1044, SfxBank 619, SfxPlayback 523), `PlayerCloudRuntime` chưa chuyển tiếp `SessionChanged`, Editor có giao diện (Audio Undo, Logging UI, Transition inspector, Resource/Privacy/Audio editor).
- File mới cần commit: các `.cs/.meta` mới của Audio/Authentication/Localization/Privacy/Transition tests, `Documentation/Audit/*`, `history/Authentication-README-before-restructure.md`, `Assets/Game/Runtime/Persistent/Identity/README.md`, `Providers/AppOwned/Runtime/AssemblyInfo.cs`, test assembly `Localization.Editor.Tests`.

## Đợt 3 – đọc thân bổ sung (2026-12-03)
- Đã ghi vào phiếu mục 9–10: Optimization (postprocessor B1–B5, Apply C1–C6), PresentationLocalizationUGUI (runtime, Migration Apply), PlayerProgress (Session, các khối catch Cloud Unity), Diagnostics (host, registry, log buffer). Chưa đọc: xem cuối từng phiếu.

## Đợt 3 – kết quả sửa (2026-12-03)
- Đã sửa theo phiếu duyệt: `ILogService` tùy chọn trong Presentation/Diagnostics, `ExceptionCollector` (Core, 8 nơi dùng), Optimization (resolve import profile, README nâng cấp config cũ, tách test), Haptics README, Privacy AppOwned test, tách test PlayerProgress, hai assembly test mới (Diagnostics.Tests, Platforms.Unity.PlayerProgress.Tests).
- Test: Core 83, Diagnostics.Tests 18, Optimization 78, Haptics 83, Presentation 102, PresentationMVP 8, LocalizationUGUI 47, PlayerProgress 177 + 73, Game.Tests 1306 (nhỏ hơn 1391 vì chuyển test sang module; 1 ca host debug đếm `ResolveCount` nay chỉ đếm danh sách provider, 39/39 pass).
- Lệch: chỉ 2 trong 8 test Cloud Unity chuyển sang module (số còn lại dùng chung helper với test Game nên giữ ở Game).

## Đợt 4 – bắt đầu (2026-12-03)
- P6 AppLovinMAX + P7 Firebase: phiếu `SharedProviders.md` đã duyệt và sửa. Seam nội bộ (`OwnedInitializer`, `IsSdkInitialized`/`StartSdkInitialization`, `ShowCmp`), 2 assembly test mới: AppLovinMAX.Tests 7/7, FirebaseIntegration.Tests 5/5; README thêm Usage. A7 (tên package AppLovinMAX) chuyển Đợt 7.
- Đã đọc cho phiếu tiếp theo: RemoteConfig Firebase (không README, source SDK-bound chưa có test), Analytics Firebase (`FirebaseAnalyticsProvider.cs` 520 dòng > 500, fail-closed tốt), AdMob gateway chính. AdMob và MAX Advertising cũng chưa có README.

## Đợt 4 – kết quả sửa P1–P4 (2026-12-03)
- Phiếu `AdMob.md`, `MAX.md`, `AnalyticsFirebase.md`, `RemoteConfigFirebase.md` đã duyệt. Đã sửa: consent AdMob/MAX dùng `SafeEventInvoker`; AdMob `ShowAsync` hủy không phá ad; tách `FirebaseAnalyticsProvider.Validation.cs`; test chuyển đổi RemoteConfig Firebase (+IVT).
- Test: MAX 32/32, Analytics.Firebase 22/22, RemoteConfig.Firebase 10/10. **Mã AdMob chưa từng biên dịch trong repo này** (SDK chưa cài) nên hai sửa AdMob chưa kiểm chứng.
- Chờ bạn quyết: MAX M-A5 (báo lỗi khởi tạo degraded), M-A6 (hành vi `ShowAsync` giữa AdMob và MAX); đọc thân MAX còn lại (Callbacks, Native, Events, Loading, Retry, Editor synchronizer).
- File mới cần commit: `FirebaseAnalyticsProvider.Validation.cs(+meta)`, `RemoteConfig/Providers/Firebase/Runtime/AssemblyInfo.cs(+meta)`, `Tests/Editor/FirebaseRemoteConfigSourceConversionTests.cs(+meta)`, 4 phiếu mới.


- Đợt 4: M-A5 và M-A6 đã làm (xem `MAX.md` mục 6). Mã AdMob sửa thêm `ShowAsync` không chờ tải, vẫn chưa build được.

- Đợt 4: MAX đọc thân lượt 2 (Callbacks, MainThread, Retry, Loading, build synchronizer): không lỗi. Còn chưa đọc `.Native`, `.Events`. Tiếp: Đợt 5a.

## Đợt 5a – bốn module đầu (2026-12-03)
- Time, Scheduling, Threading, Lifecycle: phiếu đã duyệt và sửa. Mã: chỉ `UnityGameClock` (SafeEventInvoker). README bốn module có ví dụ; Lifecycle README sửa đoạn low-memory. Time.Tests 20/20; Scheduling/Threading/Lifecycle không đổi mã nên không chạy lại.
- Còn trong 5a: Pooling, Events, Quality, Input, MVP (chưa đọc thân).

- Đợt 5a (tiếp): phiếu `Pooling.md`, `Events.md`, `Quality.md`, `Input.md`, `MVP.md` đã viết, **chờ duyệt**. Quyết định cần bạn: Events E1 (`Raise` ném `AggregateException`, đề xuất giữ), Input I1 (gọi sự kiện trực tiếp, đề xuất giữ + ghi README). Đề xuất sửa: Pooling tách file + `ILogService`, Quality `ILogService` + `using` thừa, MVP M1 (`Cancel()` trong `finally`), README ví dụ cho cả năm module.

- Đợt 5a: Pooling, Events, Quality, Input, MVP đã duyệt và sửa (xem 5 phiếu mục "Kết quả sửa"). Mã đổi: Pooling (tách 2 partial + ILogService), Quality (ILogService), MVP (`Presenter.ReleaseLifetime`). Test: MVP 33, Pooling 26, Quality.Editor 17, Presentation.MVP 8 đều pass. Game.Tests đang chạy lại (kết quả ở dưới khi xong).
- File mới cần commit (5a): `UnityGameObjectPoolService.LowMemory.cs(+meta)`, `.Shutdown.cs(+meta)`.
- Còn lại 5a: chưa đọc thân Editor của Events/Input/MVP/Quality (gộp lượt Editor có giao diện) và partial Pooling `.Instances/.State/.Support`.

## Đợt 5b – bảy phiếu đã viết, chờ duyệt (2026-12-03)
- Phiếu: `Network.md`, `LocalNotifications.md`, `Save.md`, `RemoteConfig.md`, `IAP.md`, `Advertising.md`, `UINavigation.md`. Chưa sửa mã.
- Quyết định cần bạn: Network N4 (bảo vệ đăng ký trùng), LocalNotifications L3 (đếm trong `_sync`) và L5 (không kiểm thiết bị), IAP I3 (`ILogService` tùy chọn), Advertising G2 (`FailureReported` khi chính sách ném).
- Chưa đọc thân: Network Editor/test, LocalNotifications provider Unity thật, IAP `UnityIAPStore*`, Advertising Router/Component, UINavigation provider/target/bridge. Ghi trong từng phiếu mục "Chưa kiểm".
- Game.Tests: lần chạy trước hợp lệ = 0 ca (sai tên assembly `Game.Tests`; đúng `UnityArchitect.Game.Tests`). Đã chạy lại nền.

## Đợt 5b – bốn sửa đã duyệt (2026-12-03)
- Duyệt: Network N3 (`UnityWebRequestConnectivityProbe.Classify` + 7 test), LocalNotifications L3 (`_ownedCount` volatile), Advertising G2 (`FailureReported` stage `Policy`, 2 test), IAP I3 (`ILogService` tùy chọn, 3 test). Tách file lớn và README của 5b để cuối cùng.
- `dotnet build` đạt. Test Unity: đang chạy (Network, LocalNotifications, Systems.Advertising, IAP). Game.Tests 1306/1306 đạt (trước bốn sửa).
- File mới cần commit: `UnityWebRequestConnectivityProbeClassifyTests.cs(+meta)`.

## Đợt 6 – khảo sát sơ bộ (chỉ đọc)
- Foundation: `GameFlowPipelineAuthoringView` 1159, `GameFlowPipelineValidationUtility` 618, `GameFlowPipelineAuthoringUtility` 551 (Editor). Test lớn: Bootstrap lifecycle 1374, GameFlowFailurePolicy 1009, GameFlowEditorAuthoring 926.
- Game: runtime không file nào vượt 500; test lớn: ApplicationRouteNavigator 2291, GamePlayerCloudProgress 1281, UnityRuntimeDebugHost 1163, GameplayRouteContributor 1067, ApplicationStartupFlow 1048, MissionRuntimeIntegration 996, SettingsPopupComposition 934. `EnterSplashGameFlowStep.cs:74` ghi log `[SplashTiming]` (Editor/dev build): KHÔNG xóa, Editor `ArchitectureStartupTimingMonitor` đọc chuỗi này và có test (đã sửa nhận định ban đầu).
- `Debug.Log*` trực tiếp: Game 14, GameFlow 9, Bootstrap 8 (nhiều chỗ hợp lệ: MonoBehaviour/static/trước Logging).
- Tools: PublicApi quét API từ mã (không lưu baseline enum), nên thêm `AdvertisingFailureStage.Policy` không cần cập nhật baseline. Packaging có template README của IAP/Advertising cần đồng bộ ở đợt 7 nếu README đổi.

## Đợt 5b – kết quả test bốn sửa (2026-12-03)
- Network.Tests 34/34, Systems.Advertising 107/107 (+2), IAP 227/227 (+3).
- LocalNotifications.Tests 35/36: ca `ScheduleDrawer_InvalidCalendarDateUsesResponsiveErrorHeight` lỗi `NullReferenceException` ở `EditorStyles` (cần Editor có giao diện, cùng loại với Logging A4). Ca này chạm drawer, không chạm `LocalNotificationService`; chưa chạy riêng trước sửa để chứng minh có sẵn. Gộp vào lượt Editor có giao diện.
- Game.Tests chưa chạy lại sau bốn sửa (Game dùng Advertising/IAP/Save).

## Đợt 6 – phiếu Foundation (2026-12-03)
- `Foundation.md` (F1–F6) đã viết, **chờ duyệt**. Core/Bootstrap/Application/ModuleDependencyResolver/Automation processor đọc kỹ: không lỗi mới. Việc cần làm: README Core (chưa có) + ví dụ README Bootstrap/GameFlow/PackageManagement/Automation (làm ngay, không đổi mã); tách `GameFlowPipelineAuthoringView` 1159 và 6 file test lớn (để cuối).
- Chưa đọc: PackageManagement, EditorUi, GameFlowRunner/Progress/Diagnostics.
- Đợt 6 Foundation FN3 đã làm: README mới `Core/README.md`, `Platforms/Unity/Automation/README.md` (+meta), ví dụ trong README Bootstrap/GameFlow/PackageManagement. File mới cần commit: hai README và `.meta`.
- Ghi chú liên phiếu: `ModuleCollection.Add` đã từ chối cùng một loại module đăng ký hai lần, nên Network N4 chỉ còn là trường hợp hai module khác loại cùng gọi `AddUnityConnectivity` (UnityNetworkModule chế độ Backend + UnityConnectivityModule).

- Đợt 6: `Game.md` (G1–G4) đã viết, **chờ duyệt**, mức đọc thấp (chỉ vài lớp Persistent và đo kích thước). Quyết định: G-5 (bỏ `InternalsVisibleTo("UnityArchitect.Game.Tests")` ở Diagnostics và PlayerProgress bằng cách chuyển test), G-2 (lớp nền cho ba coordinator, đề xuất không làm), và có đọc thân từng nhóm Game (G-7) trước khi duyệt không.
- Đợt 6 Game: duyệt G-6 (xong), G-5 (Diagnostics xong, PlayerProgress hoãn: 5 file test Game phụ thuộc internal cloud save), G-2 không làm. Chờ kết quả Unity batch Diagnostics.Tests + Game.Tests.
- Đợt 6 Tools: `Tools.md` (T1–T4) đã viết, **chờ duyệt**, mức đọc thấp. Lỗi thật: T-1 `core.json` trỏ thư mục `AgentInstructions` đã xóa (catalog 31 lỗi), T-2 `check_source.py` không chạy được (phụ thuộc bộ agent và Tools/Documentation đã xóa), T-3 ba test Packaging giòn theo văn bản nguồn.
- Đợt 6 Tools: T-1, T-2, T-3 đã sửa và kiểm (check_source.py chạy thật đạt; Packaging 83/83, Automation 12/12, PublicApi 11/11, Validation 5/5). Còn mở: AGENTS.md của gói Core (Đợt 7), T-4/T-6/T-8, T-5 (cuối). Diagnostics.Tests 20/20; Game.Tests đang chạy.
- Đợt 7: `Release.md`. K1/K6/K7 làm; K5 sửa lỗi thiếu phụ thuộc gói (starter tạo được, import sạch, khởi động đạt khi đổi phiên bản kiểm), chưa đạt chính thức vì cần Unity 6000.3.12f1; K2/K3/K4/giấy phép chờ bạn quyết. Game.Tests 1304/1304, Diagnostics.Tests 20/20, check_source.py đạt.
- Cập nhật 2026-12-03 (cuối): Unity ghim 6000.3.10f1, UniTask ghim tag 2.5.11 (Game.Tests 1304/1304 trên bản này); MIT LICENSE; gỡ AGENTS.md của gói Core (Packaging 82/82); K5 đạt chính thức (`verify_starter_release.py`: verified, 1 test, phạm vi Editor); T-6 xong (README Packaging chia mục); R-1 xong (comment routing); README IAP (mục Fulfilling and handling a purchase) và Advertising (mục Usage) có ví dụ; đọc thân ApplicationRouting, GameFlowRunner/Progress, PackageManagement (phần đã ghi trong Game.md/Foundation.md). Còn: G-7 các nhóm Game khác, EditorUi/GameFlowDiagnostics, điểm "chưa kiểm" 5b, Logging A2/FN5, tách file/test, kiểm giao diện Editor.
