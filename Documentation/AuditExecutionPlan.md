# Kế hoạch thi hành audit và đóng gói template

Tài liệu này là kịch bản chạy. Bảng check (trục A, C, E, Q) và danh sách 53 đơn vị nằm ở [TemplateReadinessPlan.md](TemplateReadinessPlan.md). Phiếu của từng đơn vị lưu ở `Documentation/Audit/<tên>.md`. Tiến độ ghi ở `Documentation/Audit/STATUS.md`.

## 1. Quy tắc chạy

| Mục | Quy tắc |
|---|---|
| Quyền tự làm | Đọc code, viết phiếu, sửa lỗi đã được duyệt trong phiếu, thêm test, `dotnet build`, chạy test Unity, cập nhật tài liệu |
| Phải hỏi trước | Đổi hoặc bỏ API công khai mà còn nơi gọi; đổi dữ liệu serialize; đụng `ProjectSettings`, `Packages`; thêm tính năng mới ngoài phiếu; mọi thứ mục 2 đánh dấu "cần quyết" |
| Không bao giờ | Commit, đụng `RobotoSDF.asset`, `google-services-desktop.json.meta`, `packages-lock.json`, `ProjectSettings.asset`, `ProjectVersion.txt`, `AdvertisingSimulationView.cs`, `IAPPurchaseSimulationView.cs`, `UnityLiveBridge`; gửi email người dùng ra ngoài; tạo `.editorconfig` mới |
| Định dạng | Dòng mềm 120, sửa khi trên 140; method khoảng 60 dòng; file dưới 500; Allman, 4 space; làm việc trên file CRLF (ghi bằng Python); file `.cs` mới có `.meta` hai dòng với GUID chưa dùng (kiểm bằng `git grep`) và dòng trong csproj |
| Mỗi sửa | Build assembly bằng `dotnet build <tên>.csproj -v q`; không dừng khi có lỗi biên dịch |
| Test | Unity phải đóng; mình báo trước khi chạy và báo khi xong; mỗi assembly một lần gọi, có timeout; sau khi Unity chạy phải build lại bằng `dotnet build` (không `--no-restore`) vì csproj bị tạo lại |
| Lỗi test | Phân loại trước khi sửa: **môi trường**, **lỗi test** (viết lại bằng skill, giữ nguyên kỳ vọng), **lỗi thật** (sửa code, nêu trong phiếu). Gọi một lỗi là "có sẵn" chỉ khi đã chạy lại trên HEAD để chứng minh |
| Ba lần thất bại | Thất bại lần thứ ba cùng một lỗi thì dừng, báo bạn, không thử lần thứ tư |
| Báo cáo | Tiếng Việt ngắn; mỗi lần sửa code có dòng `Gate:` theo skill; luôn nói rõ cái gì chưa kiểm |

## 2. Nguyên tắc chấm và mặc định

Phiếu chấm theo **mục tiêu**, không theo một cách làm cố định. Mỗi mục dưới đây có ba phần: mục tiêu (đây là thứ được chấm), mặc định (cách làm quen thuộc của dự án, dùng khi không có lý do khác) và khi nào được lệch. Một module làm khác mặc định mà đạt được mục tiêu thì **không bị ghi là Sai**; phiếu chỉ ghi lý do. Mặc định không phải yêu cầu bắt buộc và không được viết cứng vào module như một ràng buộc.

| # | Mục tiêu (được chấm) | Mặc định hiện có | Khi nào lệch được |
|---|---|---|---|
| D1 | API mới chỉ thêm, không đổi hành vi cũ | Thêm thuộc tính, phương thức, sự kiện, lớp | Đổi hành vi cũ thì hỏi bạn |
| D2 | Không mất khả năng chính đáng của module | Giữ API mà module cần dù Game mẫu chưa gọi | Chỉ đề xuất bỏ khi trùng chức năng với API khác hoặc mâu thuẫn mô hình trạng thái; mọi đề xuất bỏ đều hỏi bạn |
| D3 | Người dùng tìm được công cụ của module một cách nhất quán trong Editor | Menu gom dưới `Tools/Unity Architect/<Module>` | Module có lý do (menu động, thao tác nhanh) thì ở chỗ khác, miễn có lối vào dễ tìm; không bắt buộc một hằng số hay lớp chung nào |
| D4 | File dễ đọc và dễ sửa: mỗi file một trách nhiệm | Khoảng 500 dòng là tín hiệu để xem xét, 60 dòng cho method | File dài mà mạch lạc (ví dụ bảng dữ liệu, mã sinh tự động) thì giữ, ghi lý do; chỉ tách khi có ranh giới trách nhiệm rõ |
| D5 | Lỗi của người nghe sự kiện không làm hỏng bên phát, và sự kiện không phát trong vùng khóa | Dùng `SafeEventInvoker` có sẵn | Cơ chế khác đạt cùng hai điều trên thì chấp nhận |
| D6 | Mỗi provider phụ thuộc đúng module chủ, không trùng lặp | Provider chấm theo module chủ; trùng thì gộp về một nơi | Đổi namespace hoặc asmdef công khai thì hỏi bạn |
| D7 | Test chạy ổn định trong môi trường batch | Test cần GUI chạy không có `-nographics`; test cần đăng nhập dùng `Assume` | Phân loại từng lỗi trước khi chọn |
| D8 | Chương trình không phình ra ngoài phạm vi | Hoãn: Optimization restore từng dòng và dependency hash, Diagnostics chuyển đường cài và input suspension, ghim UniTask (K3) | Ghi vào backlog |
| D9 | Người dùng template biết cách dùng API mới | README cập nhật khi thêm API | Không |

Nếu bạn muốn đổi dòng nào thì nói; còn không, mình áp dụng đúng tinh thần trên.

## 3. Đợt 0: Xử lý lỗi test hiện có

Nguồn: lượt chạy toàn bộ vừa rồi. Còn các assembly cuối chưa có kết quả; thêm vào danh sách khi có.

| # | Lỗi | Phân loại (dự kiến) | Hành động |
|---|---|---|---|
| 0.1 | `Bootstrap.PlayModeTests` 33/33 lỗi (21 lỗi "startup has already begun") | **Lỗi hướng sửa của mình**: Play Mode tự gọi `Awake` khi `AddComponent` | Hoàn tác: chuyển `UnityApplicationBootstrapLifecycleTests` về `Tests/Editor` (dùng `git mv` ngược, giữ `.meta`), xóa asmdef và thư mục PlayMode, khôi phục `EditorSceneManager`. Test `...PreparationPending...` dùng `Assume.That(Application.isPlaying)` kèm lý do; ghi vào phiếu Bootstrap |
| 0.2 | `EditorStyles` null khi chạy `-nographics`: Logging 5, LocalNotifications 1, Optimization 1, Game khoảng 8 (No graphic device), Save, Transition, UGUI.Localization (cần xác nhận) | **Môi trường** | Chạy lại các assembly này không có `-nographics`; nếu vẫn lỗi thì phân loại lại |
| 0.3 | Game: 3 test cần Services access token | **Môi trường** | `Assume` bỏ qua khi thiếu token (D7) |
| 0.4 | Save: "Save Key interaction requires an interactive Editor" (3) | **Môi trường** | Như 0.2; nếu vẫn lỗi thì thêm `Assume` |
| 0.5 | `RemoteConfigResumeRefresherTests`: TearDown ném "not yet completed" (5 test) | **Lỗi test** (nghi) | Đọc test, sửa TearDown không chặn task chưa hoàn thành |
| 0.6 | `GamePlayerCloudDiagnosticsTests.Close_WhenReadIsPending...`: `AssertDiagnostic` nhận null | Chưa rõ | Đọc test và `GamePlayerCloudDiagnostics`; chạy lại trên HEAD nếu cần |
| 0.7 | `ScenePresentationHierarchyTests`: không thấy root `Application` trong `Bootstrap.unity` | Chưa rõ | Kiểm scene; so với HEAD (mình đã sửa `Persistent.unity`, không sửa `Bootstrap.unity`) |
| 0.8 | Audio `Folder_MutationFailure_RevertsRecordedGroups` NRE dòng 226 | Chưa rõ | Đọc test; có thể phụ thuộc Addressables settings |
| 0.9 | Các assembly chưa có kết quả | Chưa rõ | Thêm vào bảng khi có |

Hoàn thành khi: mọi dòng ở trên được phân loại, lỗi test và lỗi thật đã sửa, test chạy lại xanh hoặc có `Assume` có lý do; không còn lỗi chưa giải thích.

## 4. Quy trình mỗi đợt

Mỗi đợt có các bước giống nhau, theo thứ tự:

| Bước | Việc | Ra gì |
|---|---|---|
| S1 | Đọc từng module trong đợt đủ cho C1–C6, A, E, Q. Phiếu ghi rõ file đã đọc và chưa đọc | Nháp phiếu |
| S2 | Tìm nơi gọi của mọi API muốn đổi hoặc bỏ (`grep` toàn `Assets`) | Danh sách ảnh hưởng trong phiếu |
| S3 | Gửi bạn các phiếu của đợt; nêu riêng các dòng Sai, Thiếu và Cần quyết định | Duyệt |
| S4 | Sửa theo đúng phiếu đã duyệt, từng module một, build ngay | Code và test mới |
| S5 | Chạy test của mọi assembly trong đợt (mục 5) | Bảng kết quả |
| S6 | Phân loại và xử lý lỗi theo mục 1 | Xanh, hoặc lỗi giải thích rõ |
| S7 | Cập nhật `STATUS.md`, cột "Đã làm" của bảng đơn vị, ghi nhớ của dự án | Tiến độ |
| S8 | Báo cáo đợt: đã sửa gì, test thế nào, còn gì, việc cần bạn quyết | Báo cáo |

Hoàn thành một đơn vị khi: phiếu đủ mục, các dòng đã duyệt đều sửa xong hoặc ghi lý do hoãn, build sạch, test của assembly đó xanh, README cập nhật, không file nào vượt 500 dòng nếu trước đó đã nằm trong phiếu.

## 5. Các đợt và assembly test

| Đợt | Đơn vị | Assembly test chạy |
|---|---|---|
| **1** | M17 Scene (phiếu đã duyệt, sửa ngay), M18 Analytics, M19 Localization | Scene.Tests, Systems.Analytics.Tests, Analytics.Firebase.Tests, Systems.Localization.Tests, Game.Tests (vì Game gọi Scene) |
| **2** | M20 Audio, M24 Transition, M25 Resource, M26 Logging, M27 Authentication, M29 Privacy | Audio.Tests, Transition.Tests, Resource.Tests, Logging.Tests, Authentication.Tests, Privacy.Tests |
| **3** | M21 Presentation, M22 PresentationMVP, M23 PresentationLocalizationUGUI, M28 PlayerProgress, M30 Haptics, M31 Diagnostics, M32 Optimization | Systems.Presentation.Tests, Presentation.MVP.Tests, UGUI.Presentation.Localization.Tests, Systems.PlayerProgress.Tests, Haptics.Tests, Optimization.Editor.Tests; Diagnostics thêm test mới |
| **4** | P1 AdMob, P2 MAX, P3 Analytics Firebase, P4 RemoteConfig Firebase, P5 Privacy AppOwned, P6 AppLovinMAX, P7 Firebase | Advertising.AdMob.Tests, Advertising.MAX.Tests, Analytics.Firebase.Tests, RemoteConfig.Firebase.Tests |
| **5a** | M1–M5 Time, Scheduling, Threading, Lifecycle, Pooling; M10 Events; M11 Quality; M12 Input; M16 MVP | Time.Tests, Scheduling.Tests, Threading.Tests, Lifecycle.Tests, Pooling.Tests, Events.Tests, Events.PlayModeTests, Quality.Editor.Tests, Input.Tests, MVP.Tests |
| **5b** | M6 Network, M7 LocalNotifications, M8 Save, M9 RemoteConfig, M13 IAP, M14 Advertising, M15 UINavigation | Systems.Network.Tests, LocalNotifications.Tests, Save.Tests, RemoteConfig.Tests, IAP.Tests, Systems.Advertising.Tests, UINavigation.Tests |
| **6** | G1–G4 Game mẫu; T1–T4 Tools; phần còn lại của F1–F6 (Q2, Editor) | Game.Tests, Core.Tests, GameFlow.Tests, EditorUi.Tests, PackageManagement.Editor.Tests, Automation.Editor.Tests, Bootstrap.Tests |
| **7** | K1–K7 đóng gói | Chạy lại toàn bộ; dự án trống thử nghiệm |

Quy ước đợt 5a: các module nhỏ gần như chỉ cần phiếu ngắn nhưng vẫn đủ mã mục; Time, Scheduling, Threading, Lifecycle dùng chung quy trình đo tick (kiểm một lần, ghi vào cả bốn phiếu).

## 6. Cách chạy test (đã chứng minh)

1. Báo bạn: "Sắp chạy test, hãy đóng Unity" và chờ không còn tiến trình Unity.
2. Một assembly mỗi lần gọi `Unity.exe -batchmode -runTests -testPlatform EditMode -assemblyNames <tên>`; các assembly cần GUI chạy không có `-nographics`.
3. Timeout 420 giây mỗi assembly (Game.Tests 900); hết giờ thì dừng tiến trình Unity còn sót.
4. Kết quả đọc từ file XML; lỗi phân loại theo mục 1.
5. Chạy lại **chỉ các assembly lỗi** sau khi sửa.
6. Sau khi xong, build lại bằng `dotnet build` các assembly mình đã sửa (csproj đã bị Unity tạo lại).
7. Báo bạn: "Xong, mở Unity được".

Tập lệnh `runall.sh` trong thư mục tạm là mẫu; tạo lại nếu bị xóa.

## 7. Theo dõi tiến độ

`Documentation/Audit/STATUS.md` có một dòng cho mỗi đơn vị: trạng thái (`chưa`, `đang đọc`, `chờ duyệt`, `đang sửa`, `đang test`, `xong`), ngày, số dòng Sai/Thừa/Thiếu đã sửa, test (số qua/lỗi), việc hoãn. Sau mỗi đợt mình cập nhật file này và ghi nhớ của dự án, nên nếu phiên làm việc bị ngắt vẫn tiếp tục đúng chỗ.

## 8. Khi nào mình dừng và hỏi bạn

- Phát hiện cần bỏ hoặc đổi API công khai, hoặc đổi dữ liệu serialize.
- Một luồng cần đổi (không chỉ thêm API) để đạt C6.
- Lỗi thật ở module khác với module đang audit.
- Lỗi test lặp lại sau ba lần sửa.
- Cần đụng file cấm hoặc `Packages`, `ProjectSettings`.
- Hai quy tắc trong tài liệu mâu thuẫn nhau.

## 9. Ước tính

| Đợt | Khối lượng | Chạy test |
|---|---|---|
| 0 | khoảng 40–60 lần gọi công cụ | 1–2 lượt nhỏ |
| 1 | Scene sửa (30–50), Analytics và Localization (mỗi cái 80–120) | 1 lượt khoảng 15 phút |
| 2 | 6 module vừa, mỗi cái 40–60 | khoảng 10 phút |
| 3 | 7 đơn vị, mỗi cái 30–60 | khoảng 10 phút |
| 4 | 7 provider, mỗi cái 15–30 | khoảng 5 phút |
| 5a, 5b | 16 module, mỗi cái 25–60 | khoảng 30 phút |
| 6 | 8 đơn vị, 30–60 | toàn bộ khoảng 40 phút |
| 7 | K1–K7 | toàn bộ khoảng 40 phút |

Đây là ước tính khối lượng, không phải giờ làm; thời gian thật phụ thuộc vào tốc độ bạn duyệt phiếu và số lỗi thật tìm thấy.

> Bổ sung (Đợt 0): khi chạy batch thêm `-testCategory "!LiveSandbox"` để bỏ các test cloud thật; không dùng `-nographics` cho test PlayMode/Optimization.
