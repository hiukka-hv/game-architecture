# Kế hoạch audit và đóng gói template

Mục tiêu: đưa mọi thành phần của `Assets/UnityArchitect`, `Assets/Game` và `Tools` về cùng một chuẩn trước khi đóng gói thành template. Mọi thay đổi đi theo một quy trình: audit, báo cáo, sửa phạm vi nhỏ, build bằng `dotnet`, chạy test bằng Unity batch. Người duy trì tự commit.

## 0. Nguyên tắc chấm

Mọi mục chấm theo **mục tiêu**, không theo một cách làm cố định. Các tên cụ thể trong bảng (`SafeEventInvoker`, `EditorUi`, `Tools/Unity Architect`, các con số dòng) là **mặc định của dự án**, dùng làm mốc so sánh. Module làm khác mà đạt cùng mục tiêu thì không bị ghi là Sai; phiếu chỉ ghi lý do. Không ghi mặc định vào module như một ràng buộc bắt buộc.

## 1. Bốn trục đánh giá

Mỗi đơn vị (module, provider, công cụ) được chấm ở bốn trục. Mỗi mục trong trục ghi một kết luận, không ghi "có/không".

### Trục 1: Kiến trúc và cách viết code

Câu hỏi: cách làm hiện tại đã ổn chưa. Mỗi phát hiện ghi đúng một trong ba nhãn.

| Nhãn | Nghĩa | Hành động |
|---|---|---|
| **Sai** | Làm chưa đúng: sai chiều phụ thuộc, sai thread, lỗi bị nuốt, vòng đời hở, API dễ dùng sai | Sửa, ghi cách sửa |
| **Thừa** | Làm được nhưng không cần: lớp bọc không giá trị, interface một cài đặt không có ranh giới, đường cài trùng, code chết, option chưa ai dùng | Bỏ, ghi cái gì thay thế (nếu có) |
| **Ổn** | Đúng và vừa đủ | Giữ nguyên, ghi một dòng lý do để lần sau không xét lại |

Các mục cần xét (mỗi mục ra nhãn trên):

| Mã | Mục | Xét cái gì |
|---|---|---|
| A1 | Ranh giới lớp | Core, Systems (Domain), Platforms.Unity, GameFlow, Game: đúng chiều, không tham chiếu ngược |
| A2 | Trách nhiệm | Mỗi kiểu có một trách nhiệm; không có lớp "làm mọi thứ"; chia file có lý do |
| A3 | Vòng đời | Initialize, chạy, Shutdown; idempotent; cancel; thứ tự dọn dẹp |
| A4 | Thread và sự kiện | API chỉ-main-thread ghi rõ; lỗi của người nghe sự kiện không làm hỏng bên phát; không `async void` ngoài handler |
| A5 | Lỗi | Không nuốt lỗi; lỗi tạm thời và lỗi vĩnh viễn tách nhau; kết quả trả về hoặc ném có quy ước |
| A6 | Đường cài DI | Một đường duy nhất; module tự đăng ký thứ nó cần; không installer trùng; `Dependencies` đủ và không dư |
| A7 | API công khai | Tên, tham số, giá trị mặc định hợp lý; không lộ chi tiết nội bộ; tương thích khi nâng cấp |
| A8 | Độ phức tạp | Trừu tượng, option, lớp tổng quát hóa chưa có nhu cầu (nhãn **Thừa**) |
| A9 | Hiệu năng cơ bản | Cấp phát mỗi frame, khóa, polling không cần thiết |

### Trục 2: Đủ chức năng (module có đủ lớp, API và luồng chưa)

Câu hỏi: để làm đúng việc của nó, hiện tại và về sau, module cần những lớp và API nào, và đã có đủ chưa. Trục này đọc cả module, không đọc từng lớp riêng lẻ. Tiêu chí chốt: sau này người dùng chỉ phải **thêm API**; mô hình trạng thái và luồng chạy **không phải đổi**.

| Mã | Mục | Làm gì | Ra gì |
|---|---|---|---|
| C1 | Kiểm kê lớp | Đọc từng file của module (Domain, Unity, Editor). Mỗi lớp ghi: trách nhiệm, ai dùng nó, nhãn | Bảng lớp, nhãn **Ổn / Thừa / Sai / Gộp** (hai lớp nên là một) và **Thiếu** (lớp chưa có mà cần, ghi tên và nơi đặt) |
| C2 | Chức năng thiếu hoặc thừa | Ghi mục đích module một câu; lập danh sách khả năng chia **Cần ngay** (căn cứ nơi Game và module khác đang gọi) và **Cần về sau** (theo kinh nghiệm chung của template game hoàn chỉnh) | Mỗi khả năng một nhãn: **Đủ / Thiếu / Thừa / Chưa cần** (luồng đã có chỗ, chỉ thêm API khi cần) |
| C3 | Luồng xuyên lớp | Lần theo luồng chính từ lời gọi API tới kết quả, qua mọi lớp (và Game nếu có); lặp cho luồng hủy, lỗi, shutdown | Sơ đồ luồng; mỗi bước ghi chủ sở hữu, đường lỗi, đường hủy; ghi bước nào cần đổi |
| C4 | Điểm mở rộng | Thêm một cài đặt mới (loader, provider, backend) thì sửa chỗ nào | Đạt khi thêm mà không sửa module |
| C5 | Khả năng thay thế khi test | Có seam để dùng bản giả lập | Đạt khi test không cần Unity hoặc dịch vụ thật cho phần Domain |
| C6 | Khả năng mở rộng không đổi luồng | Với mỗi khả năng "Cần về sau": (a) mô hình trạng thái và luồng có chỗ cho nó không; (b) thêm nó chỉ là thêm phương thức, sự kiện, lớp mới, không sửa thứ tự bước hay quy tắc đang chạy | Khả năng nào thêm mà phải đổi luồng thì ghi **Thiếu (ảnh hưởng luồng)** và xếp ưu tiên cao, vì sửa sau tốn kém hơn |

### Trục 3: Editor (giao diện và hỗ trợ người dùng)

Câu hỏi: người dùng mới có dùng được mà không đọc code không. Chỉ áp cho đơn vị có assembly Editor.

| Mã | Mục | Đạt khi |
|---|---|---|
| E1 | Dễ dùng | Việc chính làm được trong vài bước; thứ tự bố cục theo luồng làm việc; không có nút vô tác dụng; trạng thái rỗng có hướng dẫn |
| E2 | Đồng bộ | Cảm giác nhất quán giữa các module: cùng ngôn ngữ, bố cục, cách báo lỗi, cách đặt menu; mặc định dùng bộ `EditorUi` chung, lệch thì có lý do |
| E3 | Hỗ trợ người dùng | Lỗi cấu hình hiển thị ngay trong Inspector, nói rõ sai gì và cách sửa; có nút sửa nhanh khi làm được; tooltip cho trường không hiển nhiên; liên kết tới README |
| E4 | Độ bền | Đổi selection, compile lại, Undo/Redo, play mode không làm mất trạng thái hay ném lỗi |
| E5 | Hiệu năng | Không quét asset mỗi lần vẽ; thao tác nặng có tiến trình và hủy được |

### Trục 4: Chất lượng giao hàng (chung cho mọi đơn vị)

| Mã | Mục | Đạt khi |
|---|---|---|
| Q1 | Test | Có test luồng chính, lỗi, cancel; chạy được trong batch; không `Assert.*Async` chặn main thread |
| Q2 | Kích thước và định dạng | Đọc và sửa được dễ: tín hiệu xem xét là dòng trên 140, method trên khoảng 60 dòng, file trên khoảng 500 dòng (file dài mà mạch lạc thì giữ, ghi lý do); có `.meta` và csproj |
| Q3 | Tài liệu | README: mục đích, cách cài, ví dụ, lỗi thường gặp; kiểu public có một câu về trách nhiệm, vòng đời, thread |

## 2. Danh sách đầy đủ các đơn vị audit

Nguồn: toàn bộ asmdef của `Assets` và `Tools`. Bỏ qua (bên thứ ba hoặc đã để riêng): `MaxSdk`, `Plugins`, `GeneratedLocalRepo`, `UnityLiveBridge`.
Cột "Editor" cho biết đơn vị có assembly Editor (áp trục 2). Cột "Đã làm" là việc đã xong trước bảng này: **R1** = đã duyệt kiến trúc (chỉ đọc), **R2** = đã sửa lỗi thực, **T** = đã chạy test.

### Nhóm F: Nền tảng (6)

| # | Đơn vị | Editor | Đã làm | Điểm cần chú ý |
|---|---|---|---|---|
| F1 | Core (Domain, DI, Application, Async) | Có | R1, R2, T | Xong phần runtime |
| F2 | Bootstrap | Có | R1, R2, T | Test Lifecycle vừa chuyển sang Play Mode |
| F3 | GameFlow | Có | R1, R2, T | `GameFlowPipelineAuthoringView` 1159 dòng (Q2) |
| F4 | EditorUi | Không | R1, R2, T | Là chuẩn để chấm E2 cho mọi module |
| F5 | PackageManagement | Có | R1, R2, T | |
| F6 | Automation (cầu nối Editor) | Có | R1, R2, T | |

### Nhóm M: Module (32 đơn vị, chia theo mức độ sẵn sàng)

Đợt M-A: đã sửa lỗi thực ở Round 2, còn lại là chấm lại ba trục và Editor.

| # | Đơn vị | Editor | Đã làm | Điểm cần chú ý |
|---|---|---|---|---|
| M1 | Time | Không | R1, R2, T | Ít test (Q1) |
| M2 | Scheduling | Không | R1, R2, T | Ít test (Q1) |
| M3 | Threading | Không | R1 | Ít test (Q1) |
| M4 | Lifecycle | Không | R1, R2, T | Ít test (Q1) |
| M5 | Pooling | Không | R1, R2, T | `UnityGameObjectPoolService` 609 dòng; ít test |
| M6 | Network | Có | R1, R2 | Editor chỉ 1 file (E1, E3) |
| M7 | LocalNotifications | Có | R1, R2 | 1 test; file lớn (Q1, Q2) |
| M8 | Save | Có | R1, R2 | |
| M9 | RemoteConfig | Có | R1, R2 | Provider Firebase xem ở nhóm P |
| M10 | Events | Có | R1, R2 | |
| M11 | Quality | Có | R1, R2 | Vừa thêm service test |
| M12 | Input | Có | R1, R2 | |
| M13 | IAP | Có | R1, R2 | `IAPService.Purchases` 600 dòng |
| M14 | Advertising | Có | R1, R2 | 4 file lớn; so sánh AdMob với MAX trước khi bật |
| M15 | UINavigation | Có | R1, R2 | Editor 34 file, rà E2; 2 file lớn |
| M16 | MVP | Có | R1, R2 | Vừa thêm `LifetimeToken` |

Đợt M-B: mới duyệt kiến trúc ở mức đọc, chưa sửa và chưa soi luồng chi tiết.

| # | Đơn vị | Editor | Đã làm | Điểm cần chú ý |
|---|---|---|---|---|
| M17 | Scene | Có | R1 | `SceneService` 783 dòng, 4 file lớn; luồng load/unload/cancel |
| M18 | Analytics | Một phần | R1 | `AnalyticsService` 622 và `.Operations` 690; consent, hàng đợi, thread |
| M19 | Localization | Có | R1 | 5 file Editor trên 500 dòng; chỉ 1 test; Editor 21 file, rà E1, E2 |
| M20 | Audio | Có | R1 | Addressables, vòng đời backend |
| M21 | Presentation (Domain, UGUI) | Có | R1 | Ranh giới với MVP |
| M22 | PresentationMVP | Không | R1 | 1 file, 1 test; xét có cần tách riêng không (A8) |
| M23 | PresentationLocalizationUGUI | Có | R1 | |
| M24 | Transition | Có | R1 | |
| M25 | Resource | Có | R1 | |
| M26 | Logging | Có | R1 | |
| M27 | Authentication | Không | R1 | |
| M28 | PlayerProgress | Không | R1 | Không có Editor (E trống); 37 file Domain |
| M29 | Privacy | Có | R1 | |
| M30 | Haptics | Không | R1 | |
| M31 | Diagnostics | Không | R1 | Không có test (Q1); đường cài do Game quyết định |
| M32 | Optimization | Có | R1 | 60 file Editor; rà E1, E2, E5; "Apply Safe" đã gỡ wrapper chết |

### Nhóm P: Provider và tích hợp SDK (7)

Những thứ này trước đây bị gộp chung với module. Mỗi provider chấm A1 (chỉ phụ thuộc module chủ), A5 (lỗi SDK), A6 (cách cài), Q1.

| # | Đơn vị | Editor | Điểm cần chú ý |
|---|---|---|---|
| P1 | Advertising / AdMob | Có | Đối chiếu hành vi với MAX |
| P2 | Advertising / MAX | Có | |
| P3 | Analytics / Firebase | Có | |
| P4 | RemoteConfig / Firebase | Có | |
| P5 | Privacy / AppOwned | Không | |
| P6 | `Providers/AppLovinMAX` (tầng tích hợp cấp cao nhất) | Không | Xét trùng với P2 (A8) |
| P7 | `Providers/Firebase` (tầng tích hợp cấp cao nhất) | Không | Xét trùng với P3, P4 (A8) |

### Nhóm G: Game mẫu (`Assets/Game`, 4)

Game chỉ là ví dụ tham chiếu của template, nên chấm thêm: phần nào là mẫu, phần nào lẽ ra thuộc nền tảng.

| # | Đơn vị | Editor | Điểm cần chú ý |
|---|---|---|---|
| G1 | Game Runtime: Bootstrap, ApplicationRouting, Flow | Không | 269 file; navigator đã tách partial |
| G2 | Game Runtime: Persistent (Advertising, Analytics, PlayerProgress, Settings, Mobile) | Không | Nhiều đường cài; xem lại trùng với module |
| G3 | Game Runtime: giao diện (Menu, Loading, Splash, Settings, Shop, Debugging) | Không | Presenter đã dùng `LifetimeToken` |
| G4 | Game Gameplay (feature) và Game Editor | Có | Game Editor 44 file; `ArchitectureProjectAnalyzer` |

### Nhóm T: Công cụ đóng gói (`Tools`, 4)

Đây là phần quyết định template có cài và dùng lại được không.

| # | Đơn vị | Điểm cần chú ý |
|---|---|---|
| T1 | `UnityArchitect.Packaging` (có `Starter/Game`) | Starter là mẫu game tối thiểu; kiểm tra nó đồng bộ với `Assets/Game` |
| T2 | `UnityArchitect.PublicApi` | Danh sách API công khai; dùng để phát hiện thay đổi phá vỡ khi nâng phiên bản |
| T3 | `UnityArchitect.Validation` | Bộ kiểm tra dự án |
| T4 | `UnityArchitect.Automation` (cầu nối Python) | Cần Editor mở; từng treo |

Tổng: 6 + 32 + 7 + 4 + 4 = **53 đơn vị**.

## 3. Phiếu chấm mỗi đơn vị

Mỗi đơn vị có một phiếu ngắn dạng này, lưu trong `Documentation/Audit/<tên>.md`:

```
Đơn vị: <tên>              Ngày: <ngày>
Chức năng (trục 2)
  C1 Kiểm kê lớp:   <lớp> | trách nhiệm | ai dùng | Ổn / Thừa / Sai / Gộp / Thiếu
  C2 Chức năng:     Mục đích: <một câu>
                    <khả năng> | Ngay/Sau | Có? | Đủ / Thiếu / Thừa / Chưa cần
  C3 Luồng:         <sơ đồ> + chủ, đường lỗi, đường hủy của từng bước
  C4 Mở rộng: <đạt/chưa>   C5 Test giả lập: <đạt/chưa>   C6 Thêm không đổi luồng: <đạt/chưa>
Phát hiện kiến trúc
  [Sai]   <mô tả> -> <cách sửa>             Mã: A3
  [Thừa]  <mô tả> -> <bỏ / thay bằng>       Mã: A8
  [Ổn]    <mô tả, một dòng lý do>           Mã: A1
Editor
  E1 <Đạt | Cần sửa: ...>   E2 ...   E3 ...   E4 ...   E5 ...
Giao hàng
  Q1 <số test, thiếu gì>   Q2 <file/dòng vượt>   Q3 <README thiếu gì>
Đã sửa: <danh sách>        Hoãn: <mục -> lý do>      Cần quyết định: <mục>
Gate: <dòng gate của skill>
```

## 4. Thứ tự thực hiện

1. **Đợt 1: M-B ưu tiên cao** (Scene, Analytics, Localization). Đây là các module lớn nhất, ít test nhất.
2. **Đợt 2: M-B còn lại** (Audio, Presentation nhóm, Transition, Resource, Logging, Authentication, PlayerProgress, Privacy, Haptics, Diagnostics, Optimization).
3. **Đợt 3: Provider** (P1–P7), gồm đối chiếu AdMob và MAX.
4. **Đợt 4: M-A** (M1–M16): chấm lại ba trục, tập trung Editor (E1–E3) và test còn thiếu.
5. **Đợt 5: Game mẫu** (G1–G4) và **Công cụ** (T1–T4).
6. **Đợt 6: Đóng gói** (mục 5).

Sau mỗi đợt: chạy test của các đơn vị đã đổi, cập nhật cột "Đã làm" ở bảng trên.

## 5. Đóng gói template

| Bước | Nội dung | Hoàn thành khi |
|---|---|---|
| K1 | Tách ranh giới nền tảng và Game mẫu | Không file nào trong `UnityArchitect` tham chiếu `Game` |
| K2 | Rà bí mật và cấu hình riêng dự án: `google-services.json`, khóa MAX/AdMob, keystore | Template không chứa giá trị thật; có hướng dẫn điền |
| K3 | Chốt package và phiên bản (UniTask, Input System, URP, Addressables) | Bạn đồng ý đụng `Packages/manifest.json` |
| K4 | Chọn cách phân phối: UPM package hay bản sao thư mục | Bạn chọn |
| K5 | Thử trên dự án trống: cài, build, chạy test | Cài sạch, không lỗi biên dịch, test xanh |
| K6 | Tài liệu: README tổng, `Architecture.md`, hướng dẫn thêm module, bảng module | Người mới dựng được game mẫu theo tài liệu |
| K7 | Phiên bản và ghi thay đổi | Có `CHANGELOG` và số phiên bản |

## 6. Việc cần bạn quyết định

- Optimization: có thêm restore từng dòng và dependency hash không.
- Diagnostics: giữ đường cài ở Game hay chuyển vào module; có thêm input suspension khi mở panel không.
- Ghim phiên bản UniTask (đụng `Packages`).
- Cách phân phối template (K4).
- P6 và P7: nếu trùng với provider trong module thì bỏ bên nào.
