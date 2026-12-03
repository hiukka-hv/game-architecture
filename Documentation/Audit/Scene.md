# Phiếu audit: Scene (M17)

Ngày: 2026-12-03. Phạm vi: `Modules/Scene` (Domain, Unity, Editor). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `SceneService`, `UnitySceneOperation`, `UnityAddressableSceneLoader`, `UnitySceneServiceRegistry`, các interface và model Domain, `ISceneRoot`, `UnitySceneServiceInstaller`, `GameScene`, `SceneCatalog`, phần khung của `UnitySceneRoot` (Initialize, Shutdown) và `UnitySceneServiceScope`; Editor đọc ở mức cấu trúc (menu, Undo, cache, validate). Chưa đọc từng dòng: `SceneAuthoringService` và `SceneAuthoringWizard` (thân), `UnitySceneRoot.EnterAsync` và `ValidateConfiguration`, các file test.

## 1. Luồng xuyên lớp (C3)

Mục đích: nạp, chuẩn bị, chuyển và gỡ scene theo id; mỗi scene tự có phạm vi dịch vụ riêng và vòng đời Initialize, Enter, Exit, Shutdown.

Luồng chính từ lời gọi tới scene chạy được:

```
ISceneService.LoadAsync(request)
  SceneService       chờ gate (một thao tác tại một thời điểm), liên kết token với shutdown
  ISceneLoader       UnityAddressableSceneLoader: LoadSceneAsync(Additive, không kích hoạt), báo tiến độ, tự dọn khi lỗi/hủy
  ISceneOperation    UnitySceneOperation giữ handle Addressables
  Prepare            ActivateAsync -> tìm ISceneRoot -> (tạm đặt scene active) -> root.InitializeAsync
                       UnitySceneRoot -> UnitySceneServiceScope: dựng provider, chạy các ISceneServiceLifetime, presenter
  SetActive          scene cũ.Exit -> SetActiveScene -> scene mới.Enter; lỗi thì đưa scene cũ về như trước
UnloadAsync / Shutdown
  root.Shutdown (Exit, dispose participant, giải phóng scope) -> Addressables.UnloadSceneAsync
```

Kiểm từng bước: có chủ rõ ràng (service giữ operation, operation giữ handle, root giữ scope), có đường lỗi (dọn rồi ném `AggregateException` khi dọn cũng lỗi), có đường hủy (token liên kết với shutdown; riêng bước `ActivateAsync` của Unity không hủy được, cố ý dùng `CancellationToken.None`). **Không có bước nào thiếu chủ.** Luồng ổn.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Nơi dùng | Kết luận |
|---|---|---|---|
| `SceneDefinition`, `SceneRegistry`, `SceneRequest`, `SceneRequestBuilder` | Mô hình và tra cứu scene theo id | Service, Game | Ổn |
| `ISceneService`, `SceneService` | Điều phối tuần tự, trạng thái, shutdown | Game | Ổn về lõi; **Thừa** khung lặp (xem 4) |
| `ISceneLoader`, `IProgressSceneLoader` | Điểm mở rộng cách nạp | Service | Ổn |
| `ISceneOperation`, `UnitySceneOperation` | Một scene đã nạp và các bước đưa vào/ra sử dụng | Service | Ổn; file 541 dòng |
| `UnityAddressableSceneLoader` | Nạp Addressables, tiến độ, dọn khi lỗi | Module | Ổn |
| `ISceneRoot`, `UnitySceneRoot` | Điểm vào trong scene, khởi tạo participant và scope | Scene asset | Ổn; file 517 dòng |
| `UnitySceneServiceScope` (+ Local, Shared) | Dịch vụ riêng của scene; Shared công bố sang scene khác | Scene asset | Ổn |
| `UnitySceneServiceRegistry` | Danh sách provider chia sẻ giữa scene | Scope, root | Ổn |
| `ISceneServiceLifetime`, `UnitySceneServiceInstaller` | Cách một dịch vụ scene khởi tạo và gỡ; cách đăng ký dịch vụ vào scope | Game, module khác | Ổn |
| `GameScene`, `SceneCatalog` | Dữ liệu cấu hình và validate | Game, Editor | Ổn |
| `SceneTimingTrace` | Ghi thời gian từng bước nạp | Operation, loader | Ổn (chẩn đoán, chi phí thấp) |
| Editor: window, wizard, inspector, drawer, transaction, toolbar, play-mode coordinator | Soạn thảo, tạo scene có Undo và rollback | Người dùng | Xem mục 5 |

Không có lớp nào đáng bỏ ở mức lớp. Có **một lớp còn thiếu** ở Domain: xem mục 3.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: nạp, chuẩn bị, chuyển và gỡ scene theo id, với dịch vụ riêng cho từng scene.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Nạp cộng thêm, nạp trước không kích hoạt, báo tiến độ | Ngay | `LoadAsync`, `ActivateOnLoad`, `Progress` | Đủ |
| Kích hoạt, khởi tạo root, đặt active, Enter/Exit, gỡ | Ngay | `PrepareAsync`, `SetAsActiveSceneAsync`, `UnloadAsync` | Đủ |
| Cấm gỡ scene persistent | Ngay | `SceneDefinition.Persistent` | Đủ |
| Hủy, shutdown, dọn khi lỗi | Ngay | gate, token liên kết, rollback | Đủ |
| Hỏi trạng thái một scene | Ngay | Bốn hàm bool `IsLoaded/IsContentActivated/IsInitialized/IsEntered` | Đủ nhưng rời rạc: Game gọi `IsLoaded` 48 lần để biết trạng thái |
| **Biết scene nào đang active theo id** | Ngay | Không có; trang debug của Game gọi thẳng `SceneManager.GetActiveScene()` | **Thiếu** (chỉ thêm API: `ActiveSceneId`) |
| **Liệt kê scene đã nạp** | Ngay | Không có | **Thiếu** (chỉ thêm API: `LoadedSceneIds`) |
| **Trạng thái một scene dưới dạng một giá trị** (`Unloaded, Loading, Loaded, Activated, Initialized, Entered, Unloading`) | Sau | Bốn bool suy ra từ operation | **Thiếu, nhưng không ảnh hưởng luồng.** Thêm `GetState(id)` suy ra từ dữ liệu hiện có; trạng thái `Loading/Unloading` đã có sẵn trong lúc giữ gate, chỉ cần ghi lại |
| **Sự kiện đổi trạng thái** (đã nạp, đã gỡ, đổi active, nạp lỗi) | Ngay | Không có | **Thiếu, không ảnh hưởng luồng.** Mọi chuyển trạng thái đã diễn ra trong gate, chỉ thêm một điểm phát sự kiện qua `SafeEventInvoker` sau khi thả trạng thái. Cho phép UI loading, analytics, debug không phải hỏi từng scene |
| Nạp/gỡ theo nhóm scene (một màn gồm nhiều scene) | Sau | Không có | **Chưa cần.** Làm bằng lớp bọc phía trên `ISceneService` (danh sách `SceneRequest` chạy tuần tự); gate tuần tự đã đủ, không đổi luồng |
| Nạp lại một scene | Sau | Gỡ rồi nạp | **Chưa cần.** Tổ hợp hai lời gọi hiện có |
| Timeout, thử lại khi nạp Addressables lỗi mạng | Sau | Không có | **Chưa cần.** Làm như decorator của `ISceneLoader`, không đổi service. Tùy chọn đi qua `SceneRequestBuilder` |
| Nạp scene không dùng Addressables (build index) | Sau | Chỉ Addressables | **Chưa cần.** Cài đặt `ISceneLoader` khác; điểm mở rộng đã có |
| Dọn tài nguyên không dùng sau khi gỡ (`UnloadUnusedAssets`) | Sau | Không có | **Chưa cần.** Làm bằng sự kiện "đã gỡ" ở dòng trên, không đụng luồng |
| Điểm mở rộng và khả năng test | Ngay | `ISceneLoader`, `ISceneOperation` giả lập được; có test domain | Đủ |

Điểm mở rộng, test và mở rộng không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | Thêm cách nạp mới chỉ cần cài `ISceneLoader`; thêm dịch vụ cho scene chỉ cần một `UnitySceneServiceInstaller` hoặc `ISceneServiceLifetime` |
| C5 Thay thế khi test | Đạt | `SceneService` chạy được với `ISceneLoader` và `ISceneOperation` giả, không cần Unity (có `SceneDomainTests`) |
| C6 Thêm không đổi luồng | Đạt, kèm ba thiếu nhỏ | Mọi khả năng "Sau" ở bảng trên thêm được bằng API, decorator hoặc lớp bọc; ba chỗ thiếu của khả năng "Ngay" cũng chỉ thêm API |

Kết luận trục này: luồng hiện tại chịu được mọi khả năng "sau" chỉ bằng cách thêm API, decorator hoặc lớp bọc. Chỗ **thiếu thật** gồm ba thứ nhỏ: `ActiveSceneId`, `LoadedSceneIds`, và sự kiện đổi trạng thái (kèm `GetState`). Cả ba cùng cần một lớp Domain còn thiếu: **`SceneState` và bản ghi trạng thái một scene** do `SceneService` giữ thay cho ba kết cấu rời (`_operations`, `_loadOrder`, `_activeSceneId`).

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Domain chỉ phụ thuộc Core; Unity phụ thuộc Domain, Addressables, UniTask; không tham chiếu Game | Giữ |
| A3 | Ổn | Tuần tự bằng một `SemaphoreSlim`; shutdown hủy việc đang chờ và gỡ ngược thứ tự, lỗi thì chạy lại được; rollback khi chuyển active thất bại; dọn khi nạp lỗi; không giải phóng handle hai lần khi Unity đã hủy scene | Giữ |
| A8 | **Thừa** | Năm phương thức công khai của `SceneService` lặp cùng khung (tạo token, chờ gate, thân, thả gate), khoảng 120 dòng | Rút thành `RunExclusiveAsync`; `SceneService.cs` còn khoảng 650 dòng |
| A8 | **Trùng** (cần quyết) | `ISceneService.ActivateContentAsync(string)` làm đúng việc của `PrepareAsync(id, false)`: cùng kích hoạt nội dung và khởi tạo root, `PrepareAsync` chỉ thêm bước kiểm tra root đã khởi tạo. Game chưa gọi nó, nhưng lý do để bỏ là **trùng**, không phải vì chưa ai dùng | Giữ hoặc bỏ do bạn quyết; mặc định giữ, ghi trong XML doc "bước đơn của `PrepareAsync`" và thêm test để API không bị bỏ quên |
| A9 | **Sai** (nhẹ) | `FindRequiredSceneRoot` gọi `GetComponentsInChildren<MonoBehaviour>(true)` rồi kiểm `is ISceneRoot` | Truy vấn trực tiếp `ISceneRoot` |
| A4 | Ổn | Sự kiện chưa có, nên chưa có rủi ro; khi thêm thì dùng `SafeEventInvoker` | Làm cùng mục 3 |
| A5 | Ổn | Thông báo lỗi nêu id scene; lỗi dọn dẹp gộp `AggregateException` | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | Đạt | Có cửa sổ Scene Catalog, wizard tạo scene, inspector `GameScene`/`SceneCatalog`; trạng thái rỗng có hướng dẫn | Giữ |
| E2 | **Cần xem xét** | Hai mục `Scenes/Play or Stop`, `Scenes/Open Scene Catalog` nằm ở menu cấp cao nhất, trong khi 8 menu của module khác nằm dưới `Tools/Unity Architect`. Mục tiêu là người dùng tìm được công cụ một cách nhất quán, không phải một đường dẫn bắt buộc | Thêm lối vào `Scene Catalog` ở nơi các module khác đặt menu; menu động `Scenes` vẫn giữ cho thao tác nhanh nếu bạn thấy tiện |
| E2 | Đạt một phần | 9/15 file Editor dùng `EditorUi` chung; còn lại dùng `HelpBox` và `EditorGUILayout` trực tiếp | Chuyển dần khi sửa các file đó |
| E3 | Đạt | Inspector hiện lỗi validate (trùng id, trùng address), wizard chặn khi đang Play Mode và nêu lý do | Giữ |
| E4 | **Cần sửa** | Menu động `SceneQuickAccessToolbar` dùng reflection vào `Menu.AddMenuItem` (API nội bộ Unity). Có nhánh dự phòng nhưng chưa có test | Cảnh báo một lần kèm phiên bản Unity; thêm test nhánh dự phòng |
| E4 | Đạt | Tạo scene dùng một nhóm Undo, rollback cả mục Addressables khi lỗi (`SceneAuthoringTransaction`) | Giữ |
| E5 | Đạt | `FindAssets` được cache và hủy cache khi project đổi (`InvalidateCaches`); không quét trong `OnGUI` | Giữ |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt một phần | 6 file test; có test shutdown, rollback, tuần tự, scope, root. Thiếu: nhánh `IProgressSceneLoader`, `FindRequiredSceneRoot` với 0 hoặc nhiều root, và test cho API mới ở mục 3 |
| Q2 | **Cần sửa** | File vượt 500: `SceneService` 783, `UnitySceneOperation` 541, `SceneAuthoringService` 520, `UnitySceneRoot` 517; test `SceneDomainTests` 915 |
| Q3 | Đạt | README 138 dòng; cần cập nhật khi thêm API |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. **Lớp trạng thái:** thêm `SceneState` và bản ghi trạng thái trong `SceneService`; thêm `ActiveSceneId`, `LoadedSceneIds`, `GetState(id)` (chỉ thêm API, bốn hàm bool giữ nguyên và suy ra từ trạng thái).
2. **Sự kiện:** `SceneStateChanged(sceneId, trạng thái)` qua `SafeEventInvoker`, phát sau khi trạng thái đã cập nhật và ngoài vùng khóa.
3. **Rút khung lặp** thành `RunExclusiveAsync` (A8, Q2). Không đổi hành vi; chạy lại toàn bộ test Scene sau bước này.
4. `FindRequiredSceneRoot`: truy vấn theo interface (A9); thêm test 0 hoặc nhiều root.
5. Tách partial: `UnitySceneOperation` (541), `SceneAuthoringService` (520), `UnitySceneRoot` (517) (Q2).
6. Đổi menu `Scenes/...` tĩnh (E2); cảnh báo một lần và test nhánh dự phòng của toolbar (E4).
7. Game: trang debug dùng `ActiveSceneId` thay vì gọi `SceneManager` trực tiếp.
8. Cập nhật README: API mới và mô hình trạng thái.

## 8. Cần bạn quyết định

- `ISceneService.ActivateContentAsync(string)` trùng với `PrepareAsync(id, false)`: giữ hay bỏ? Đề xuất mới: **giữ**, vì bỏ một API công khai của template cần lý do chắc hơn việc Game mẫu chưa gọi. Nếu bạn chọn bỏ, mình dùng `PrepareAsync` thay thế.
- Thêm API công khai mới (`ActiveSceneId`, `LoadedSceneIds`, `GetState`, `SceneStateChanged`)? Đề xuất: thêm, vì chỉ thêm, không đổi luồng.
- Giữ menu cấp cao nhất `Scenes` cho danh sách scene nhanh? Đề xuất: giữ riêng cho thao tác nhanh, chuyển hai mục tĩnh vào `Tools/Unity Architect/Scenes`.
