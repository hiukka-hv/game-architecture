# Việc còn mở của template level-base

Chỉ ghi việc chưa xong của `template/level-base`. Việc của core và shell nằm trong `Documentation/Backlog.md` của
`main`. Làm xong mục nào thì xóa mục đó.

- Menu chưa có màn chọn mode: `IGameplayModeSelector` và điều kiện mở khóa đã có, chưa có UI và trạng thái khóa.
- `GameplayConfig` mặc định của template còn trỏ catalog tới mode Mission (nay là ví dụ); đổi sang catalog trống để
  phần Flow không phụ thuộc Examples.
- `Gameplay/Tests` và `Gameplay/Editor` nằm trong scene; theo D13 là `Tests/Editor/<Function>` và `Editor/<Function>`
  của project. Chuyển bằng `asset.move` (cần Editor mở template), rồi sửa `excludedDirectories` trong
  `Tools/UnityArchitect.Packaging/packages/levelbase.json`.
- 12 file partial đặt tên theo việc (`partialByJob` trong baseline): `GameplayRouteContributor`, `GameplayLevelFlow`,
  `MissionSession` và test của chúng cần tách thành lớp.
- Chưa thử trong Editor có giao diện: *Copy Example To Game*, nút *Apply Default Font To Prefabs*, `IconButton`.
- `LevelResultPopup.prefab` viết bằng YAML, chưa duyệt bằng mắt.
- Khóa tiến độ đã đổi sang `gameplay.campaign.<modeId>`; game đã phát hành với khóa cũ cần chuyển dữ liệu.
- Chưa có test tự động (cần Editor có giao diện): Play This Level, menu Level Data > Export/Import JSON.
- `MissionEntryPlayModeTests.Level_MenuPlayOwnsTheAttemptAndReleasesItOnReturn` hỏng khi chạy trong Editor có giao
  diện, qua khi chạy batch (slot).
