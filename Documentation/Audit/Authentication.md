# Phiếu audit: Authentication (M27)

Ngày: 2026-12-03. Phạm vi: `Modules/Authentication` (Runtime/Domain, Runtime/Unity, Tests) và cách Game dùng nó (`Game/Runtime/Persistent/Identity`). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ Runtime/Domain (7 file), `IUnityAuthenticationSignInProvider`, `UnityPlayerAuthenticationConfig`, README (cả phần ranh giới, hủy, đóng, ghi chú xác thực). Đã đo: ai tham chiếu module này. Chỉ lướt cấu trúc: `UnityPlayerAuthenticationService` (+Execution, +Types), `UnityPlayerAuthenticationRuntime`, `UnityPlayerAccountsLoginProvider`, `UnityPlayerAccountsSignInProvider`, `UnityAuthenticationLoginAdapter`, `UnityAuthenticationSessionStore`, test (khoảng 1700 dòng). Module không có thư mục Editor.

## 1. Luồng xuyên lớp (C3)

Mục đích: đăng nhập, đăng xuất và khôi phục phiên của người chơi qua một nhà cung cấp danh tính, không dính vào lưu tiến trình.

```
Cấu hình  UnityPlayerAuthenticationConfig (chỉ tên môi trường; project và client ID do SDK Unity giữ)
Dựng      Game (PlayerCloudRuntime / PlayerAccountInstaller) -> UnityPlayerAuthenticationRuntime: khởi tạo UGS, kiểm project không đổi
          -> UnityPlayerAuthenticationService (+ provider đăng nhập, ví dụ UnityPlayerAccountsSignInProvider)
Đăng nhập IPlayerAuthenticationService.SignInAsync(providerId): tuần tự; đã có tài khoản thì trả RequiresSignOut
          provider lấy credential (trình duyệt UPA) -> đổi lấy phiên UGS -> kiểm IsSignedIn/IsAuthorized/chưa hết hạn/PlayerId/token
          -> PlayerAuthenticationSession (authority, environment, subject, providerId; không có token)
Khôi phục IPlayerAuthenticationSessionRestorer.RestoreSessionAsync (tùy chọn): chỉ phiên đã có, không mở UI
Đăng xuất SignOutAsync: xóa phiên provider và thông tin UGS (SignOut(true))
Đóng      CloseAsync: chặn lệnh mới, hủy ý định, đợi việc đang chạy, giải phóng
Game      GamePlayerAccountService quyết định lưu, xả cloud, nhập/tải tiến trình; module không tự lưu hay tải gì
```

Kiểm từng bước: lệnh tuần tự (`Busy`/`CleanupPending`), hủy giữ quyền sở hữu tới khi SDK ổn định, kết quả đăng nhập muộn bị dọn và không công bố, đóng không bao giờ báo xong giả. **Không bước nào thiếu chủ.** Luồng ổn, và là phần được xử lý kỹ nhất của repo về đường hủy và đóng.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IPlayerAuthenticationService` | Cổng lệnh: Sign in/out, phiên hiện tại, bận, cần khôi phục, đóng | Ổn |
| `IPlayerAuthenticationSessionRestorer` | Khả năng tùy chọn khôi phục phiên đã có | Ổn |
| `IPlayerLoginProvider`, `PlayerLoginCredential` | Lấy credential ngoài, credential không in ra, xóa khi Dispose | Ổn |
| `PlayerAuthenticationSession`, `PlayerAuthenticationResult`, `PlayerAuthenticationOutcome` | Danh tính không chứa bí mật, kết quả có kiểm bất biến | Ổn |
| `IUnityAuthenticationSignInProvider` | Điểm gắn thêm provider trong cùng authority Unity | Ổn |
| `UnityPlayerAuthenticationService` (+2 partial) | Thực thi lệnh trên SDK, tuần tự, hủy | Ổn (283 + 326 + 33) |
| `UnityPlayerAuthenticationRuntime` | Khởi tạo UGS, nhận quyền sở hữu SDK, đóng | Ổn (310) |
| `UnityPlayerAccountsLoginProvider`, `UnityPlayerAccountsSignInProvider`, `UnityAuthenticationLoginAdapter` | Adapter Unity Player Accounts | Ổn theo cấu trúc; ba lớp tên gần giống nhau, dễ nhầm (A4) |
| `UnityAuthenticationSessionStore` | Lưu phiên đã xác thực | Ổn |
| `UnityPlayerAuthenticationConfig` | Tên môi trường | Ổn |

Không có lớp thừa hoàn toàn. Không có lớp `AuthenticationModule`: khác mọi module khác, việc đăng ký do Game làm (A1).

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: biết người chơi là ai (hoặc chưa là ai) một cách có thể tin được, mà không tự quyết định số phận dữ liệu của họ.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Đăng nhập qua provider cắm thêm được, đăng xuất, khôi phục phiên | Ngay | Có (UPA; provider khác qua `IUnityAuthenticationSignInProvider`) | Đủ |
| Hủy và đóng an toàn | Ngay | Rất kỹ | Đủ |
| **Đăng ký vào DI như module khác** | Ngay | Không; Game tự dựng | Xem A1 |
| **Biết phiên đổi** (đăng nhập, hết hạn, đăng xuất bởi SDK) mà không phải hỏi lại | Ngay | Không có sự kiện; README nói đọc lại `CurrentSession`, SDK có sự kiện nội bộ làm vô hiệu bản chụp | **Thiếu.** UI và Game phải hỏi lại khi cần; thêm `SessionChanged` (qua `SafeEventInvoker`) là bổ sung, không đổi lệnh |
| Đăng nhập khách (anonymous) | Sau | Không (README ghi "chưa làm: silent guest login") | Chưa cần; Game hiện cho chơi cục bộ khi không đăng nhập |
| Liên kết hoặc gộp tài khoản | Sau | Không | Chưa cần; là khả năng riêng, có tác động dữ liệu nên đừng nhét vào lệnh hiện tại |
| Provider Google/Facebook/Apple, máy chủ tùy chỉnh | Sau | Điểm gắn đã có; cài đặt chưa | Chưa cần |
| Làm mới token tự động | Sau | SDK lo | Không cần |

Điểm mở rộng, test, thêm không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | Thay cả service (`IPlayerAuthenticationService`) hoặc thêm provider trong authority Unity |
| C5 Thay thế khi test | Đạt | Test dùng provider và dispatcher điều khiển được, 1700 dòng |
| C6 Thêm không đổi luồng | Đạt | Sự kiện phiên, provider mới thêm được |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần quyết** | Module không có `IModule` và không đăng ký DI; chỉ Game (`PlayerCloudRuntime`, `GamePlayerAccountService`) dựng nó. README nói đây là chủ ý ("no MonoBehaviour, static hook, global locator, scene installer"). Nhưng người dùng template khác phải tự viết phần dựng, trong khi mọi module còn lại có `XxxModule` | Xem mục 8 |
| A2 | **Cần sửa** | README trộn hai lớp: phần đầu "Current Game setup" mô tả `PlayerCloudConfig`, `PlayerAccountInstaller`, `UnityCloudConfig`, trong khi cũng khẳng định module độc lập với PlayerProgress/Cloud Save/Game. Người dùng template đọc README module sẽ không biết đâu là phần của module | Tách phần "Game setup" sang tài liệu của Game (hoặc phần cuối ghi rõ "thuộc Game"); README module chỉ nói phần module làm |
| A3 | **Cần sửa** | README mục "Validation boundary" ghi "49/49 tests passed on 2026-10-03" và các câu mô tả chứng cứ cũ; số test thực tế và ngày đã khác | Cập nhật theo lần chạy hiện tại, hoặc bỏ số liệu để khỏi lệch |
| A4 | Nhẹ | Ba lớp `UnityPlayerAccountsLoginProvider`, `UnityPlayerAccountsSignInProvider`, `UnityAuthenticationLoginAdapter` có vai trò khác nhau nhưng tên gần giống; người đọc phải mở cả ba mới phân biệt | Thêm bảng "lớp nào làm gì" ở README (không đổi tên, đổi tên là đổi API công khai) |
| A5 | **Cần xem xét** | Phụ thuộc `IEnvironmentId` nằm trong namespace `Internal` của SDK; README đã ghi cần xem lại mỗi lần nâng package | Giữ; thêm test hoặc kiểm tra tự động khi nâng version nếu công cụ cho phép |
| A6 | Nhẹ | Chưa có bảo vệ đăng ký trùng (không áp dụng nếu không có module; xem A1) | Quyết theo A1 |
| A7 | Ổn | Credential không bao giờ ghi log hay serialize; `ToString` bị che | Giữ |

## 5. Editor

Module không có công cụ Editor. Cấu hình môi trường nằm ở `UnityPlayerAuthenticationConfig` (`SetHostValidationError` do Editor phía Game cấp). Danh sách môi trường và liên kết dịch vụ lấy từ Inspector của Game (`UnityCloudConfig`).

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Chưa kiểm** | Cách người dùng chọn môi trường và kiểm cấu hình nằm ngoài module (Game) | Xem khi audit nhóm Game |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Test cho dịch vụ, runtime, provider UPA, adapter, kho phiên; chỉ chạy với đối tượng giả, không đăng nhập thật |
| Q2 | **Cần sửa** | `UnityPlayerAuthenticationServiceTests.cs` 787 dòng, vượt 500 |
| Q3 | Đạt một phần | README rất sâu về ranh giới SDK nhưng thiếu ví dụ ngắn (dựng, đăng nhập, đăng xuất, đóng) và lẫn nội dung Game (A2) |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. A2, A3, A4: tái cấu trúc README (phần module; phần Game; bảng lớp; số liệu kiểm chứng theo lần chạy hiện tại; ví dụ ngắn).
2. Tách `UnityPlayerAuthenticationServiceTests.cs` thành các partial theo nhóm (đăng nhập, hủy, đóng, ngữ cảnh).
3. `SessionChanged` trên `IPlayerAuthenticationService` nếu bạn đồng ý (mục 8), qua `SafeEventInvoker`, có test.
4. Quyết định A1 và làm theo.

## 8. Cần bạn quyết định

- **A1**: thêm `UnityAuthenticationModule` đăng ký service từ config và provider, hay giữ nguyên "Game tự dựng"? Đề xuất: **giữ nguyên** vì nó cần runtime sở hữu SDK và khởi tạo UGS theo GameFlow, đúng như README đã lập luận; thay vào đó ghi rõ trong README module cách Game dựng, coi đây là ngoại lệ có chủ ý.
- **SessionChanged**: thêm sự kiện đổi phiên vào `IPlayerAuthenticationService`? Đề xuất: **thêm**. Mọi bản cài `IPlayerAuthenticationService` ngoài repo (và fake trong test của Game) phải thêm thành viên mới; nếu chỉ muốn tương thích ngược, đưa vào một interface tùy chọn riêng như `IPlayerAuthenticationSessionRestorer`.
