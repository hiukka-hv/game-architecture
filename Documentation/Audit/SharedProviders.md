# Phiếu audit: Providers dùng chung P6 AppLovinMAX + P7 Firebase

Ngày: 2026-12-03. Phạm vi: `Assets/UnityArchitect/Providers/AppLovinMAX` (2 file Runtime, 2 README) và `Providers/Firebase` (1 file Runtime, README, `package-requirements.json`). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ mã và README cả hai (tổng ~330 dòng), cùng nơi gọi trong module.

## 1. Luồng và vai trò (C3)

Hai thư mục này là **chủ sở hữu duy nhất** của việc khởi tạo SDK toàn tiến trình, để nhiều module cùng dùng một SDK không khởi tạo hai lần.

```
AppLovinMaxRuntime.InitializeAsync(adUnitIds)   <- Advertising.MAX (Gateway.Initialization), Privacy MAX (qua ConsentService)
AppLovinMaxCmpCoordinator.ShowForExistingUserAsync  <- MaxAdvertisingConsentService
FirebaseRuntime.InitializeAsync                 <- Analytics.Firebase, RemoteConfig.Firebase
```

Mẫu chung: khóa `Sync`, người gọi đầu tiên sở hữu việc, người sau chờ cùng một `TaskCompletionSource`, hủy của từng người gọi không hủy việc chung (`WaitForCallerAsync`). Firebase thất bại thì xóa task để thử lại; MAX thất bại thì xóa completion, gỡ callback.

**Không trùng với P2/P3/P4**: các provider module chỉ gọi, không tự khởi tạo (đã grep `MaxSdk.InitializeSdk`, `CheckAndFixDependenciesAsync`, `FirebaseApp.DefaultInstance`: chỉ xuất hiện trong hai file này). Phần Firebase Analytics và RemoteConfig dùng alias `FirebaseRuntimeHost` đúng một lối vào.

## 2. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | Cả ba lớp là mã đồng bộ hóa nhiều bên (lock, TCS, hủy, thử lại) nhưng **không có test nào** (không có thư mục Tests ở cả hai). Đây là chỗ dễ sai nhất về đua luồng | Thêm test cho phần không phụ thuộc SDK. Khó vì gọi thẳng `MaxSdk`/`FirebaseApp` (static): xem A2 |
| A2 | **Cần quyết** | Lớp tĩnh gọi thẳng SDK nên không test được ngoài thiết bị | Tách một đường nhỏ: nhận delegate khởi tạo (internal, mặc định là SDK thật) để test cho các nhánh: đồng thời, hủy giữa chừng, thất bại rồi thử lại, đã khởi tạo | 
| A3 | Nhẹ | `FirebaseRuntime` ghi trạng thái hai nơi (`_initialized`, `_initializationTask`); MAX dùng `MaxSdk.IsInitialized()`. Hai cách khác nhau cho cùng ý | Giữ (mỗi SDK có nguồn sự thật khác nhau); ghi chú trong README |
| A4 | Nhẹ | `AppLovinMaxRuntime`: khi SDK đã khởi tạo thì trả `GetSdkConfiguration()` mà không kiểm hủy sau `SwitchToMainThread`; hủy đã kiểm ở đầu nên chấp nhận được | Giữ |
| A5 | Nhẹ | Cả hai lỗi khởi tạo ném ngoại lệ thô ra module gọi; module tự ghi log. Không có `ILogService` trong lớp tĩnh (đúng quy tắc: lớp tĩnh không có đường lấy service) | Giữ |
| A6 | Ổn | README rõ ranh giới, thứ tự CMP; `package-requirements.json` khai UniTask, EDM4U, Firebase App (archive cục bộ) | Giữ; ví dụ dùng ngắn thêm vào README (Q3) |
| A7 | **Cần xem xét** | `AppLovinMAX/README.md` nói "single `com.unityarchitect.advertising.applovin-max` package" nhưng thư mục nằm riêng `Providers/AppLovinMAX`; cần đối chiếu cách đóng gói ở lượt K (packaging) | Chuyển sang đợt 7 |

## 3. Editor, giao hàng

Không có Editor. Q1: **thiếu test** (A1). Q2: file nhỏ. Q3: README đủ về ranh giới, thiếu ví dụ gọi.

## 4. Đề xuất sửa

1. A2: thêm điểm tiêm delegate nội bộ ở hai runtime (không đổi API công khai).
2. A1: assembly test mới cho mỗi bên (IVT), kiểm nhánh đồng thời, hủy, thất bại-thử lại.
3. README: ví dụ gọi và ghi chú A3.

## 5. Cần bạn quyết định

- **A2**: chấp nhận thêm điểm tiêm nội bộ để có test? Đề xuất: **có** (mã đồng bộ hóa không test được là rủi ro lớn nhất của hai gói này).
