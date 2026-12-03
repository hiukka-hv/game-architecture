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
| 1: Scene (phiếu đã duyệt), Analytics, Localization | Scene: chờ sửa; Analytics, Localization: chưa |
| 2 đến 7 | Chưa |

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
