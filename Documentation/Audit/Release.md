# Phiếu audit: Đóng gói (Đợt 7, K1–K7)

Ngày: 2026-12-03. Trạng thái: **làm một phần, còn quyết định của bạn**.

| Mã | Kết quả | Chứng cứ / ghi chú |
|---|---|---|
| K1 Ranh giới | Đạt, một ngoại lệ | Không mã runtime dưới `UnityArchitect` tham chiếu kiểu của `Game`. Chuỗi `Assets/Game/...` là đường dẫn mặc định cho nội dung người dùng. Còn `InternalsVisibleTo("UnityArchitect.Game.Tests")` ở PlayerProgress (5 file test Game cần chuyển, hoãn). Diagnostics đã bỏ |
| K2 Bí mật | **Đã quyết (2026-12-03)** | Hai file Firebase (`Assets/google-services.json`, `Assets/StreamingAssets/google-services-desktop.json`) không được mang theo khi phân phối: đã kiểm, không gói nào, script nào nhắc tới chúng và Starter tạo ra không chứa chúng. Theo ý bạn, `.gitignore` giữ ở mức tổng quan, không thêm quy tắc riêng và không gỡ file khỏi git. Nếu phát hành cả repo (không qua gói/Starter), file vẫn nằm trong đó |
| K3 Phiên bản gói | **Cần bạn quyết** | Manifest repo trỏ UniTask Git không ghim; Starter ghim `#2.5.11`. Starter ghim Unity 6000.3.12f1 (test giữ cứng), repo và máy dùng 6000.3.10f1 |
| K4 Phân phối | Mặc định UPM + Starter | Công cụ có sẵn; chờ bạn xác nhận |
| K5 Dự án trống | **Chưa đạt chính thức** | Đã sửa lỗi chặn: 6 phụ thuộc gói thiếu (tạo starter trước đó báo "Package source audit failed"). Sau sửa: audit ranh giới hợp lệ, tạo starter 7 gói thành công, import Unity sạch (0 lỗi biên dịch), tạo 4 scene. `verify_starter_release.py` hỏng ở assert phiên bản (cần 3.12f1, có 3.10f1). Chẩn đoán đổi số phiên bản trong thư mục tạm: khởi động đến Entry và tắt sạch, 1/1 đạt. Chưa kiểm bằng đúng 3.12f1; chưa build thiết bị |
| K6 Tài liệu | Đạt một phần | README gốc mới (39 gói), sửa `Assets/UnityArchitect/README.md` và `ProjectStructure.md`. Chưa có hướng dẫn "thêm module" riêng; README IAP/Advertising thiếu ví dụ |
| K7 Phiên bản | Đạt | `CHANGELOG.md` gốc; bốn gói tăng beta: transition 0.1.0-beta.7, presentation-ugui 0.1.0-beta.5, advertising 0.1.0-beta.27, firebase-integration 0.1.0-beta.6 |

Còn thiếu: giấy phép; gói `privacy.app-owned` và `diagnostics` đang "pending" trong catalog (`requiredBeforeStable`); `AGENTS.md` của gói Core còn đóng gói nhưng không còn mã đồng bộ.
