# Việc còn mở

Chỉ ghi việc chưa xong và quyết định còn hiệu lực. Làm xong mục nào thì xóa mục đó; hết mục thì xóa file.
Phiếu audit chi tiết đã được gỡ khỏi cây mã, vẫn xem được trong git tại commit `19e122d` (`Documentation/Audit/`).

## Editor và công cụ

- Drawer "chọn ID" mới chuyển `ResourceAddress` sang `EditorUiSelectorDrawer`. Còn Audio, RemoteConfig, IAP, Privacy,
  Localization (ba cái sau cần thêm hàng chọn config trên lớp nền). SaveKey, Advertising, Input giữ riêng.
- Bump phiên bản gói `editor-ui` trước bản phát hành: nội dung đã đổi.
- Chưa rà bằng mắt: inspector, khung chỉ hiện khi có dữ liệu, giao diện sáng, Hierarchy và Asset Finder.

## Test còn hỏng khi chạy cả bộ (4032 ca, batch mode)

- `SaveKeyPropertyDrawerTests` 6 ca: 3 đòi Editor tương tác, 3 `NullReferenceException` vì `EditorStyles` ngoài GUI.
- `AudioAddressableEditorUtilityTests.Folder_MutationFailure_RevertsRecordedGroups`: `NullReferenceException`, chưa rõ.
- `UnityLifecycleTests.HostContracts_WhenIsolatedPlayMode_VerifiesCallbacksAndCleanup`: đòi scene đã lưu để vào Play.
- Test có thể để lại `Assets/StartupSceneReferenceTest*.unity` nếu bị ngắt, và làm đầy atlas font trong `Assets/Game/Fonts`.

## Chưa đọc mã

- Game: các trang Debugging còn lại, `AccountSettings*`, Identity còn lại, PlayerProgress, phần lớn
  Features/Gameplay, Editor, phần sau `ApplicationRouteNavigator.RouteState`, `ApplicationRoutingConfig`.
- Foundation: EditorUi.
- Module: UINavigation target provider, target, bridge, Screens/Popups; phần Unity của RemoteConfig; Editor của
  Events, Input, MVP, Quality; partial Pooling `.Instances`, `.State`, `.Support`.

## Sửa nhỏ

- `UnityArchitectPackageInstallationQueue` còn đọc định dạng hàng đợi cũ.
- `PlayerCloudRuntime` chưa chuyển tiếp `SessionChanged`.
- `SettingsPresenter.RefreshView` ném khi ngôn ngữ đã lưu không còn trong Localization; ngoại lệ đi ngược qua
  `GameSettings` tới nơi gọi, chỉ xảy ra khi cấu hình ngôn ngữ sai.
- `Debug.Log*` trực tiếp còn lại ở những nơi nhận được `ILogService`.
- Localization Manager chưa có ô nhập `displayName`; chưa có test áp dụng bản dịch, thêm/xóa/sắp xếp ngôn ngữ, kiểm phủ
  glyph.

## Tách file (làm cuối cùng)

- File mã và test trên 500 dòng: GameFlow Editor authoring, Bootstrap/GameFlow tests, test Audio, test Game
  (`ApplicationRouteNavigator`, `GamePlayerCloudProgress`, `UnityRuntimeDebugHost`, ...), PublicApi, Packaging tests.
- README Game.
- Chuyển các test cloud save còn ở Game sang assembly test của PlayerProgress để bỏ `InternalsVisibleTo` cuối cùng.

## Chưa kiểm được trong batch mode

- Lưu ý khi chạy: cả bộ `UnityArchitect.Game.Tests` (1307 ca) mất khoảng 8 phút; trường `duration` của `test-run`
  trong file kết quả không phải thời gian đó.
- Cần Editor có giao diện: các cửa sổ, inspector, drawer, picker của mọi module; ca
  `ScheduleDrawer_InvalidCalendarDateUsesResponsiveErrorHeight` của LocalNotifications (lỗi `EditorStyles`);
  `ShutdownAsync_WhenPreparationPending_WaitsBeforeNeutralSceneAndHandlers` cần Play Mode.
- Cần SDK: adapter AdMob chưa từng biên dịch trong repo.
- Cần thiết bị hoặc sandbox: quảng cáo, mua hàng, thông báo, cloud save, `File.Replace` khi lưu, build IL2CPP, đo hiệu
  năng.

## Quyết định còn hiệu lực

- Unity ghim 6000.3.10f1, UniTask ghim tag 2.5.11. Giấy phép MIT.
- Phân phối bằng gói UPM và Starter. Hai file cấu hình Firebase của repo không đi theo bản phát hành; `.gitignore` giữ
  mức tổng quan.
- Gói `privacy.app-owned` và `diagnostics` còn pending, phải xong trước bản ổn định.
- `ScriptableEvent.Raise` giữ ném `AggregateException`; Input giữ gọi callback trực tiếp.
