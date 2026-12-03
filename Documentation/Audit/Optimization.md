# Phiếu audit: Optimization (M32)

Ngày: 2026-12-03. Phạm vi: `Modules/Optimization` (Editor-only: 70 file, 13212 dòng; Tests 10 file, 2836 dòng; README 250 dòng; không có Runtime). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (phần First use, Verify, Import policy), đầu `OptimizationAssetPostprocessor`, danh sách file và kích thước, asmdef. Chưa đọc thân: Analysis, Apply, Restore, Import, Config, UI. Phiếu này là phiếu **cấu trúc**; module quá lớn để kết luận chất lượng khi chưa đọc.

## 1. Luồng xuyên lớp (C3)
Mục đích: giảm chi phí nhập asset và kích thước build bằng quy trình có hồ sơ, xem trước, áp dụng có điểm khôi phục.
```
Soạn      OptimizationProjectConfig (Tools > Unity Architect > Optimizer): hồ sơ, luật theo đường dẫn, ngân sách kích thước, chế độ nhập (Disabled mặc định)
Phân tích Analyze / Preview Policy: kiểm kê, texture/audio analyzer, build report -> findings (không ghi asset, hủy được, không có kết quả dở)
Kế hoạch  PlanBuilder: từng trường: Safe / Review Required / Manual
Áp dụng   Apply Safe / Apply Approved: preflight, fingerprint, ghi importer, xác minh, tạo restore point (+Rollback)
Nhập      OptimizationAssetPostprocessor: Disabled / New Assets Only / Enforce Policy (chỉ khi cấu hình bật)
Đo        Size Intelligence: nguồn, bộ nhớ Editor, ước lượng, đóng gói đo được; baseline và delta theo build report
Khôi phục RestoreService: lịch sử thay đổi, khôi phục điểm gần nhất
```
Kiểm theo README: mặc định an toàn (Disabled, "Safe" tách khỏi "Review"), có restore point cho thao tác tay, tự động nhập **không** tạo restore point (README nói rõ, khuyên dùng version control). **Chưa kiểm bằng đọc thân.**

## 2. Kiểm kê lớp (C1)
| Nhóm | Số file / dòng | Kết luận |
|---|---|---|
| Domain mô hình (`OptimizationModels.*`, snapshot, resolver) | ~18 file | Nhiều lớp nhỏ, đặt tên nhất quán; ổn theo cấu trúc |
| Analysis | 8 file | Texture, Audio, BuildReport, Size, Inventory, Audit |
| Apply/Restore | ~17 file | Phần nhạy cảm nhất (ghi importer, rollback); cần đọc |
| Import | 2 file (Postprocessor 419, Policy 222) | Chạy trong mọi lần nhập; cần đọc kỹ chi phí và an toàn |
| Config | 4 file (`OptimizationProjectConfig` 495 sát ngưỡng) | Cần đọc |
| UI | `OptimizerWindow` ×6 partial | Cần xem trong Editor |

## 3. Chức năng (C2)
| Khả năng | Cần ngay / sau | Kết luận |
|---|---|---|
| Texture và audio importer, ngân sách, baseline build | Ngay | Có |
| Mesh, animation, shader variant, Addressables group | Sau | Chưa có; thêm analyzer/writer mới được |
| Restore từng dòng (thay vì cả điểm), dependency hash | Sau | **Hoãn (D8)**, đã ghi backlog |
| Phân tích nền tảng ngoài Android/iOS | Sau | README: "supported targets come from verified importer adapters" |
C4–C6 Chưa kết luận (cần đọc).

## 4. Phát hiện kiến trúc
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần quyết** | Công cụ Editor 13k dòng, nằm trong `Modules` cùng module runtime, không phụ thuộc Game; giá trị cao nhưng bề mặt lớn để duy trì | Giữ trong template nhưng **tắt theo mặc định** (Disabled đã có); ghi rõ là tùy chọn trong README gốc và có thể xóa nguyên thư mục |
| A2 | **Cần xem xét** | `OptimizationAssetPostprocessor` chạy mỗi lần nhập khi bật; có cơ chế "suppression" ghi file ở `Library/UnityArchitect/Optimization/ImportSuppression` kèm PID | Đọc thân: chi phí khi `Disabled` (phải thoát sớm không đọc config nặng), tránh ghi file khi không cần |
| A3 | Nhẹ | `OptimizationProjectConfig` 495 dòng sát ngưỡng | Tách partial khi sửa |
| A4 | Nhẹ | README 250 dòng, nhiều chi tiết "legacy" (`importAutomationEnabled`, `ApplyRulesOnImport`, ngưỡng thời lượng bị ẩn) | Chuyển phần tương thích cũ xuống cuối, ghi rõ chỉ cho dự án cũ; template mới không cần |
| A5 | **Cần xem xét** | Test `OptimizationApplyRestoreIntegrationTests.cs` 1049 dòng vượt 500; một test cần Editor có đồ họa (`EditorStyles`, ghi nhận ở kế hoạch 0.2) | Tách partial; xử lý style lười như Logging nếu liên quan |

## 5. Editor
Là cả công cụ. E1: Chưa kiểm: cửa sổ Optimizer (6 trang), `OptimizationProjectConfigEditor`, hiệu năng khi dự án lớn (README: tải asset đồng bộ, có tiến độ và hủy), thẩm mỹ và nhất quán với các Manager khác. Cần lượt Editor có giao diện.

## 6. Giao hàng
Q1 Đạt theo tên (10 file test, 2836 dòng, gồm tích hợp Apply/Restore). Q2 **Cần sửa** (1049 dòng, config 495 sát ngưỡng). Q3 Đạt một phần: README đầy đủ nhưng dài, nhiều phần tương thích.

## 7. Đề xuất sửa
1. Đọc thân theo nhóm: Postprocessor và Policy trước (rủi ro cao nhất: chạy mọi lần nhập), rồi Apply/Restore, Config. Ghi kết quả vào phiếu từng nhóm, không làm một lượt.
2. A5 tách test.
3. A4 gọn README.
4. Lượt Editor có giao diện cho cửa sổ.

## 8. Cần bạn quyết định
- A1: giữ Optimization trong template (tắt mặc định)? Đề xuất: **giữ**, vì đã tách riêng và mặc định không tác động; ghi rõ cách gỡ.
- Cho phép tôi đọc thân theo nhóm (Postprocessor trước) rồi cập nhật phiếu? Đề xuất: **có**.

## 9. Kết quả đọc thân nhóm 1: `OptimizationAssetPostprocessor` (2026-12-03)

Đã đọc toàn bộ (419 dòng). Chưa đọc: `OptimizationImportPolicy`, Apply, Restore, Config, Analysis.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| B1 | **Cần sửa** | Khi chế độ nhập là `Disabled` (mặc định), mỗi lần nhập texture/audio vẫn gọi `IsSuppressed(assetPath)` **trước** `config.ShouldApplyImport`: tính `Hash128` và `File.Exists` trên đĩa cho từng asset. Chi phí vô ích trên dự án lớn, ở cấu hình mặc định | Đổi thứ tự: `config == null \|\| !ShouldApplyImport` trước, `IsSuppressed` sau. Hành vi không đổi (cả hai đều dẫn tới "bỏ qua") |
| B2 | Nhẹ | Hai khối kiểm `EditorUtility.IsDirty(config)` giống hệt nhau liên tiếp (một trước, một sau `TryValidate`) trong cả hai phương thức; khối sau không có việc nào chen giữa làm đổi `IsDirty` | Xóa khối trùng |
| B3 | Nhẹ | `OnPreprocessTexture` và `OnPreprocessAudio` lặp gần như nguyên thân (kiểm đường dẫn, config, dirty, validate, resolve, apply) | Gom phần chung thành một phương thức kiểm điều kiện, giữ hai nhánh áp dụng theo kiểu importer |
| B4 | Ổn | Đăng ký phụ thuộc (`DependsOnCustomDependency`, `DependsOnArtifact`) để đổi config buộc nhập lại; bỏ qua trong Play; chỉ xử lý dưới `Assets/`; marker khóa có PID, hạn 2 giờ, dọn khi quá hạn hoặc tiến trình đã thoát | Giữ |
| B5 | Nhẹ | `_suppressionCount` là trường tĩnh không đồng bộ | Chấp nhận: gọi từ luồng chính của Editor; ghi chú |

## 10. Kết quả đọc thân nhóm 2: `OptimizationApplyService` (2026-12-03)

Đã đọc: `OptimizationApplyService` (toàn bộ, 376 dòng) và `.Rollback`. Chưa đọc: Preflight, Validation, `OptimizationImporterGateway` (7 file), `OptimizationRestoreService` (4 file), `OptimizationImportPolicy`, Config, Analysis, UI.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| C1 | Ổn | Giao dịch áp dụng đúng thứ tự an toàn: kiểm Editor sẵn sàng, kiểm ngữ cảnh và tài sản trước khi ghi, **kiểm lại ngữ cảnh sau preflight** (đổi build target), tạo điểm khôi phục bắt buộc (không tạo được thì không ghi gì: `FailedBeforeMutation`), ghi với `Suppress` bộ xử lý nhập, xác minh từng asset, kiểm ngữ cảnh lần nữa, rồi mới cam kết điểm khôi phục | Giữ |
| C2 | Ổn | Lỗi bất kỳ sau khi ghi thì `RollBackAndReport`: ghi lại giá trị "Before", xác minh dấu vân tay trước khi áp dụng, gom mọi lỗi, đánh dấu điểm khôi phục thất bại; kết quả phân biệt `FailedRolledBack` và `FailedRollbackIncomplete` | Giữ |
| C3 | Ổn | `ApplyApprovedReviewChanges` từ chối khóa chọn rỗng, trùng, không thuộc kế hoạch, hoặc không phải `ReviewRequired`; `ApplySafe` chỉ lấy `Safe` | Giữ |
| C4 | Nhẹ | `WriteAssets` bắt `Exception` và chỉ trả `exception.Message` (mất loại và stack khi chẩn đoán lỗi ghi importer) | Thêm tên kiểu ngoại lệ vào thông báo (Editor, không có vấn đề riêng tư) |
| C5 | Nhẹ | Dùng `Suppress(paths)` bằng tệp marker ghi vào `Library` cho mỗi asset ghi; với kế hoạch hàng nghìn asset, là hàng nghìn lần tạo/xóa tệp nhỏ | Đo trước khi đổi; hiện đã có `Suppress()` toàn cục (đếm) có thể dùng cho giao dịch lớn. Hỏi bạn nếu muốn tối ưu |
| C6 | Ổn | Khoảng 40% phần lớn nhất của module (Apply, Restore) đã có test tích hợp riêng (1049 dòng) | Tách file test (đã ghi mục 4 A5) |

Kết luận tạm: phần ghi vào importer, rủi ro cao nhất của module, được thiết kế chặt và kiểm soát được; chưa thấy lỗi.
