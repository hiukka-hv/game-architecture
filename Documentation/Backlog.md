# Việc còn mở

Chỉ ghi việc chưa xong và quyết định còn hiệu lực. Làm xong mục nào thì xóa mục đó; hết mục thì xóa file.
Phiếu audit chi tiết đã được gỡ khỏi cây mã, vẫn xem được trong git tại commit `19e122d` (`Documentation/Audit/`).

## Đang làm

- **Logging:** lỗi từ người nghe sự kiện đi qua `ILogService` (đã viết, chưa commit). Logging.Tests 26/26. Chạy cả bộ
  `UnityArchitect.Game.Tests` bị treo cả khi tạm bỏ thay đổi này, nên không phải do nó.
- **Game.Tests treo (batch mode):** 1304/1304 đạt lúc 16:42 ngày 2026-12-03, ba lượt sau đó đều đứng sau
  `StartupTransitionSettlementTests` (chạy riêng lớp này đạt 12/12). Chưa rõ test nào.
- **IAP, đã duyệt:** thêm dịch vụ đọc quyền lợi (`GameIAPEntitlementRepository.IsGrantedAsync` chưa có nơi gọi), dùng
  mẫu ở Shop.
- **Đã duyệt, sửa nhỏ:** chú thích cho `catch` rỗng trong `GamePlayerAccountService.RecordFailure`;
  `SaveDataDebugPageProvider.Decode` giải mã envelope trước khi cắt phần hiển thị.

## Chưa đọc mã

- Game: các trang Debugging còn lại, `SettingsPresenter`, `AccountSettings*`, Menu, Loading, Splash, Identity còn lại,
  PlayerProgress, phần lớn Features/Gameplay, Editor, phần sau `ApplicationRouteNavigator.RouteState`,
  `ApplicationRoutingConfig`.
- Foundation: `UnityArchitectPackageSetupWindow`, EditorUi.
- Module: UINavigation target provider, target, bridge, Screens/Popups; phần Unity của RemoteConfig; Editor của
  Events, Input, MVP, Quality; partial Pooling `.Instances`, `.State`, `.Support`.

## Công cụ

- Chạy `dotnet run --project Tools/UnityArchitect.PublicApi -- --check` (phạm vi ghi 100 assembly, đếm tay được 101).
- `Tools/UnityArchitect.Packaging/Proof/ConsumerCustomizationProof.cs` và `StarterAuthoringRecoveryProof.cs` không được
  script hay README nào nhắc tới: ghi cách chạy hoặc xóa.
- `bin/` và `obj/` của `Tools/UnityArchitect.PublicApi` đang bị git theo dõi.

## Sửa nhỏ

- `using` thừa trong các partial của `ApplicationRouteNavigator`.
- `GameFlowRunner`: `[Conditional]` và `#if` cùng điều kiện; `UnityArchitectPackageInstallationQueue` còn đọc định dạng
  hàng đợi cũ; thừa dấu cách ở `new MutableEntry(` trong `GameFlowProgress`.
- `PlayerCloudRuntime` chưa chuyển tiếp `SessionChanged`.
- `Debug.Log*` trực tiếp còn lại ở những nơi nhận được `ILogService`.
- Localization Manager chưa có ô nhập `displayName`; chưa có test áp dụng bản dịch, thêm/xóa/sắp xếp ngôn ngữ, kiểm phủ
  glyph.
- README IAP còn mã và số test của các đợt kiểm cũ ("Campaign 5C1/5C2/5C3"), cần viết lại thành mô tả hiện trạng.

## Tách file (làm cuối cùng)

- File mã và test trên 500 dòng: GameFlow Editor authoring, Bootstrap/GameFlow tests, test Audio, test Game
  (`ApplicationRouteNavigator`, `GamePlayerCloudProgress`, `UnityRuntimeDebugHost`, ...), PublicApi, Packaging tests.
- README Game.
- Chuyển các test cloud save còn ở Game sang assembly test của PlayerProgress để bỏ `InternalsVisibleTo` cuối cùng.

## Chưa kiểm được trong batch mode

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
