# Việc còn mở

Chỉ ghi việc chưa xong và quyết định còn hiệu lực. Làm xong mục nào thì xóa mục đó; hết mục thì xóa file.
Phiếu audit chi tiết đã được gỡ khỏi cây mã, vẫn xem được trong git tại commit `19e122d` (`Documentation/Audit/`).

## Bắt buộc trước khi phát hành

- Thay hoặc gỡ cấu hình Firebase đang được git theo dõi (`Assets/google-services.json`,
  `Assets/StreamingAssets/google-services-desktop.json`,
  `Assets/Plugins/Android/FirebaseApp.androidlib/res/values/google-services.xml`); lịch sử git vẫn giữ bản cũ.
- Đặt lại bundle ID, tên công ty và Cloud Project ID trong `ProjectSettings`.
- Rà giấy phép nội dung bên thứ ba (MaxSdk, Plugins, GeneratedLocalRepo, font).

## Template

- Thêm một template (vd. levelbase) vào game đã có save thì khởi động dừng ở `LoadLocalGuestProfileGameFlowStep`:
  "A required progress section is missing". Cần tạo mặc định cho section bắt buộc mới thay vì từ chối save cũ, trước
  khi một game đang phát hành nhận thêm tính năng có section tiến trình.

- `.github/workflows/checks.yml` (kiểm mã nguồn, luật template, merge thử) chưa chạy trên GitHub lần nào.
- CI chưa biên dịch và chạy test Unity: cần runner có Unity và license.
- Dashboard kiến trúc chỉ liệt kê scene trong `SceneCatalog`, chưa gồm scene do feature set thêm.
- Examples chưa phủ API: core không có thư mục `Examples` nào, `level-base` chỉ có `Gameplay/Examples/Mission`.
  Nguyên tắc: core là phần chung, template là phần chung của thể loại, project là phần riêng; Examples là chỗ xem cách
  dùng API của core và template, game muốn thì copy về. Cần lập danh sách module, ví dụ cho từng module và chỗ đặt.
- Tách core thành gói UPM hoặc repo riêng (hoãn).
- Game chưa tắt được một service của Persistent (ví dụ không dùng IAP): installer nằm sẵn trong `Persistent.unity`.
  Hướng: cờ bật/tắt trong config của từng service, game đặt qua Configs của feature set. Chưa game nào cần.

Việc riêng của một template nằm trong `Assets/Game/<Template>/Backlog.md` của nhánh template đó.

## Quyết định kiến trúc chưa làm (2026-12-02)

- Unity RemoteConfig còn tham chiếu `UnityArchitect.Platforms.Unity.Save`; chỉ nên dùng `Systems.Save`.
- Cầu nối ScriptableObject của Analytics và RemoteConfig chưa tách assembly riêng: cả hai còn tham chiếu
  `UnityArchitect.Platforms.Unity.Events`.
- Chưa thấy cảnh báo khi một service trong scene scope che service dùng chung cùng kiểu.

## Editor và công cụ

- D36 (`unity_files.py`) báo cả sprite chỉ dùng làm texture của particle hay material, nơi atlas không giúp gì. Khi
  game đầu tiên áp dụng: quyết định cho chúng vào atlas hay thêm ngoại lệ có lý do (vd. `Art/Effects` của particle).

- `unity_files.py` chưa kiểm reference trỏ tới GUID không còn tồn tại (cần quét cả GUID của package trong
  `Library/PackageCache`).
- Chưa có `.gitattributes`: git đang `autocrlf=true`, chưa chốt line ending và cách merge file YAML của Unity (B7).
- `asset.set` chưa sửa được file trong `ProjectSettings` (sorting layer theo C19, physics layer); hoãn vì sửa sai ảnh
  hưởng cả project. Chưa có `prefab.apply` gỡ component, chưa sửa được object bên trong prefab lồng.
- Nút mở popup dùng chung trong core (một `[PopupRoute]`, gọi `PresentAsync`), để mở popup không cần viết binder
  riêng; hiện chỉ có `ShopOpenButton` và binder của từng màn hình.
- `play.run` chưa chọn được kích thước Game view (chụp theo cửa sổ đang mở), chưa bấm được object 2D ngoài UI, chưa
  kéo/vuốt; bước `measure` chỉ ghi số tổng hợp, chưa lưu file Profiler `.data` để mở lại trong Profiler.
- Chưa có lệnh `asset.delete`: bridge không thấy asset bị xóa ngoài Editor.
- Chưa có lệnh build player; hướng dẫn `SettingsAndBuild.md` để người dùng build trong Editor.
- Kiểm tra thư mục trong `check_source` theo D13: thư mục loại asset ở sai cấp, thư mục `Popups`.
- Shell `Persistent` còn xếp loại asset trước chức năng (`Persistent/Runtime/<X>`, `Persistent/Prefabs/<X>`); theo D13
  là `Persistent/<X>/{Runtime,Prefabs}`. Chuyển giữ GUID, commit riêng (D34).

- Drawer "chọn ID": `ResourceAddress`, Audio, RemoteConfig dùng `EditorUiSelectorDrawer`. IAP, Privacy, Localization,
  SaveKey, Advertising, Input giữ riêng theo quyết định ngày 2026-12-04.
- Bump phiên bản các gói đã đổi nội dung (`editor-ui`, `scene`, `localization`, `audio`) trước khi xuất gói.
- Chưa rà bằng mắt: inspector, khung chỉ hiện khi có dữ liệu, giao diện sáng, Hierarchy và Asset Finder.

## Test trong batch mode

- Lượt nhanh ngày 2026-12-06: `template/level-base` 4095 ca, 0 hỏng; assembly template 139/139.
  Các ca bỏ qua hoặc không kết luận cần Editor có giao diện hoặc Play Mode.
- Test bị ngắt giữa chừng có thể để lại `Assets/StartupSceneReferenceTest*.unity`; lượt đầy đủ làm đầy atlas font
  trong `Assets/Game/Shell/Shared/Fonts` (bỏ thay đổi đó, đừng commit).

## Chưa đọc mã

- Game: các trang Debugging còn lại, `AccountSettings*`, Identity còn lại, PlayerProgress, phần lớn
  LevelBase/Gameplay (template), Editor, phần sau `ApplicationRouteNavigator.RouteState`, `ApplicationRoutingConfig`.
- Foundation: EditorUi.
- Module: UINavigation target provider, target, bridge, Screens/Popups; phần Unity của RemoteConfig; Editor của
  Events, Input, MVP, Quality; partial Pooling `.Instances`, `.State`, `.Support`.

## Sửa nhỏ

- `ad_request` chưa có `load_time` (module quảng cáo chưa đo thời gian tải); quảng cáo fullscreen chưa gửi `ad_request`.
- `UnityArchitectPackageInstallationQueue` còn đọc định dạng hàng đợi cũ.
- `PlayerCloudRuntime` chưa chuyển tiếp `SessionChanged`.
- `SettingsPresenter.RefreshView` ném khi ngôn ngữ đã lưu không còn trong Localization; ngoại lệ đi ngược qua
  `GameSettings` tới nơi gọi, chỉ xảy ra khi cấu hình ngôn ngữ sai.
- `Debug.Log*` trực tiếp còn lại ở những nơi nhận được `ILogService`.
- Localization Manager chưa có ô nhập `displayName`; chưa có test áp dụng bản dịch, thêm/xóa/sắp xếp ngôn ngữ, kiểm phủ
  glyph.

- Audio chưa giải phóng clip đã cache khi nhận `LowMemory` (Lifecycle README liệt kê các phần đã làm).

## Tách file (làm cuối cùng)

- File mã và test trên 500 dòng: GameFlow Editor authoring, Bootstrap/GameFlow tests, test Audio, test Game
  (`ApplicationRouteNavigator`, `UnityRuntimeDebugHost`, ...), PublicApi, Packaging tests.
- README Game.
- Chuyển các test cloud save còn ở Game sang assembly test của PlayerProgress để bỏ `InternalsVisibleTo` cuối cùng.

## Chưa kiểm được trong batch mode

- Chạy nhanh hằng ngày: `python -B Tools/UnityArchitect.Validation/run_unity_tests.py` (bỏ nhóm `Integration`);
  chạy `--profile full` trước khi merge vào `main`.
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
- Phân phối bằng bundle qua git tag `upm/<bundle>/<version>` (xem Packaging README) và Starter. Hai file cấu hình
  Firebase của repo không đi theo bản phát hành; `.gitignore` giữ mức tổng quan.
- `ScriptableEvent.Raise` giữ ném `AggregateException`; Input giữ gọi callback trực tiếp.
