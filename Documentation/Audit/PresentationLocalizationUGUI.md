# Phiếu audit: PresentationLocalizationUGUI (M23)

Ngày: 2026-12-03. Phạm vi: `Modules/PresentationLocalizationUGUI` (Runtime 547 dòng, Editor 3500 dòng, Tests 1233 dòng, README 124 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (phần Runtime ownership, Adoption, Migration), khung vòng đời của `UnityLocalizationScope` (trường và chữ ký). Chỉ lướt cấu trúc: `UnityLocalizedText`, `LocalizedFontProfile`, toàn bộ Editor (Migration service ×4, Migration window ×2, các Editor Inspector), test. Chưa đọc thân.

## 1. Luồng xuyên lớp (C3)
Mục đích: gắn nhãn TMP với Localization qua khóa, tự đổi chữ và phông khi đổi ngôn ngữ.

```
Soạn   UnityLocalizedText cạnh nhãn TMP (chọn khóa bằng Inspector có tìm kiếm); LocalizedFontProfile ánh xạ locale -> phông
Dựng   UnityUIScope (gốc) + UnityLocalizationScope (Order 0, IUiScopeParticipant) lấy ILocalizationService
Chạy   Đổi locale -> scope thông báo các UnityLocalizedText gần nhất -> cập nhật chữ + chọn phông
Di cư  Tools > ... > Migrate Existing UI: quét nhãn TMP chữ cứng -> xem trước -> áp dụng có sao lưu
```
Kiểm theo README và chữ ký: sở hữu rõ (mỗi nhãn tự có binding, không chuyển tiếp qua prefab trung gian), thứ tự 0 trước MVP. **Chưa kiểm bằng đọc thân.**

## 2. Kiểm kê lớp (C1)
| Nhóm | Lớp | Kết luận |
|---|---|---|
| Runtime | `UnityLocalizedText` (205), `UnityLocalizationScope` (261), `LocalizedFontProfile` (81) | Ổn theo cấu trúc |
| Editor Inspector | `UnityLocalizedTextEditor` (289), `UnityLocalizationScopeEditor` (138), `LocalizedFontProfileEditor` (319) | Chưa xem giao diện |
| Editor Migration | `LocalizationMigrationService` (+Scan 407, +Apply 356, +Snapshot), `LocalizationMigrationBackup`, `LocalizationMigrationWindow` (+Candidates) | Công cụ lớn (≈1,5 nghìn dòng) so với runtime 547 dòng; cần đọc để chắc có sao lưu và khôi phục |

## 3. Chức năng (C2)
| Khả năng | Cần ngay / sau | Kết luận |
|---|---|---|
| Khóa, tham số định dạng, ghi đè chữ cứng, phông theo locale | Ngay | Đủ |
| Di cư dự án cũ | Ngay (có giá trị cho người dùng template có UI sẵn) | Có |
| Hỗ trợ UI Toolkit, TMP Dropdown tự bản địa hóa các mục | Sau | Chưa cần; Dropdown do presenter lo (README Presentation) |
| Bản địa hóa hình ảnh/sprite theo locale | Sau | Chưa có; thêm component mới được, không đổi luồng |

C4–C6 Đạt theo cấu trúc.

## 4. Phát hiện kiến trúc
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần xem xét** | `ILocalizationService.SetLocale` đã sửa ở Đợt 1 (Localization) nhưng binding ở đây chưa đối chiếu với `ILocalizationCatalog` mới (`DisplayName`, kiểm khóa) | Đọc `UnityLocalizedText` và so với thay đổi Localization, nhất là phản ứng khi khóa thiếu (`ILocalizationMissingKeyObserver`) |
| A2 | **Cần xem xét** | Migration service lớn, thao tác ghi hàng loạt prefab/scene | Đọc thân; xác nhận: kiểm trước, sao lưu, từ chối khi scene đang mở, hủy giữa chừng không ghi dở |
| A3 | Nhẹ | `UnityLocalizationScope` lặp khung vòng đời participant (xem PresentationMVP A2) | Theo quyết định đó |
| A4 | Nhẹ | README đã nêu lý do không có trang debug | Giữ |

## 5. Editor
| Mã | Kết luận | Phát hiện |
|---|---|---|
| E1 | Chưa kiểm | Inspector khóa có tìm kiếm, phông; cần mở Editor |
| E2 | Chưa kiểm | Luồng Migration: quét, xem trước, chọn, áp dụng, sao lưu. Phải đi hết bằng tay |
| E3 | Cần kiểm | Tính nhất quán với Localization Manager (menu, bố cục, Undo) |

## 6. Giao hàng
Q1 Đạt theo tên (4 file, 1233 dòng). Q2 Đạt (lớn nhất 407). Q3 Đạt một phần: README tốt, thiếu ví dụ mã cho `ILocalizedUiTextContent` từ presenter.

## 7. Đề xuất sửa
1. Đọc thân runtime (A1) và Migration (A2); ghi kết quả vào phiếu trước khi sửa.
2. Bổ sung test thiếu theo kết quả.
3. Lượt Editor có giao diện cho E1–E3.

## 8. Cần bạn quyết định
- Không có quyết định mới ở mức cấu trúc; phiếu này cần một lượt đọc thân trước khi duyệt sửa. Đề xuất: **tôi đọc thân runtime và Migration rồi cập nhật phiếu**.

## 9. Kết quả đọc thân nhóm 1: runtime (2026-12-03)

Đã đọc: `UnityLocalizedText` (toàn bộ), `UnityLocalizationScope` (vòng đời, đăng ký, `RefreshAll`). Chưa đọc: `LocalizedFontProfile`, Migration (Scan/Apply/Backup/Window) và các Inspector.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| B1 | Ổn | Vòng đời đúng hợp đồng: Enter đăng ký `LocaleChanged` và hoàn tác khi `RefreshAll` lỗi; `RefreshAll` chạy hết các nhãn rồi ném gộp, nên một khóa hỏng không giữ cả màn hình ở ngôn ngữ cũ; kiểm luồng chính; Dispose tách binding | Giữ |
| B2 | Nhẹ (A1 cũ) | `Render` gọi `localization.Get/Format` và không biết về thay đổi `ILocalizationMissingKeyObserver`: khóa thiếu được xử lý hoàn toàn bên Localization, ở đây không cần đổi | Đóng A1 cũ |
| B3 | Nhẹ | `SetLiteralText` xóa khóa nhưng không gọi `scope.Refresh`: phông theo locale không được áp dụng lại ngay (chỉ chữ được ghi). Không ảnh hưởng khi khóa trống vì `Render` vẫn chọn phông ở lần làm mới sau | Chấp nhận; ghi README rằng chữ cứng không đổi phông tới lần đổi locale kế |
| B4 | Nhẹ | Namespace của gói này là `UnityArchitect.Platforms.Unity.Localization` (trùng namespace của module Localization Unity) dù assembly khác | Giữ (đổi namespace là đổi API); ghi README để khỏi nhầm khi tìm |
| B5 | Nhẹ | `Initialize` ném nếu thiếu `ILocalizationService` (`GetRequiredService`): đúng cho ràng buộc cứng, nhưng thông báo nên nêu rằng cần module Localization trong container | Giữ nguyên hành vi; thêm một câu vào README |

## 10. Kết quả đọc thân nhóm 2: Migration Apply (2026-12-03)

Đã đọc: `LocalizationMigrationService.Apply` (150 dòng đầu: `Apply`, `WriteAll`, `ValidateSelected`, `ValidateAsset`). Chưa đọc: Scan, Snapshot, Backup, Window, các Inspector, `LocalizedFontProfile`.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| C1 | Ổn | `Apply` chặn khi Editor bận (`EnsureIdle`), đòi cấu hình đã lưu, kiểm toàn bộ lô trước khi ghi (khóa rỗng, xung đột giá trị dự phòng trong cấu hình và trong lô), kiểm từng asset (đã đóng, ảnh chụp khớp, chữ còn đúng) rồi chụp sao lưu; lỗi giữa chừng thì `RestoreAfterFailure`; kiểm lại `EnsureIdle` và cấu hình trước mỗi asset và trước khi ghi cấu hình | Giữ |
| C2 | **Cần chạy lại test** | Migration ghi fallback qua `LocalizationConfigEditorUtility` (đã đổi ở Đợt 1: `displayName`, `LocalizationEditorDocument`). Assembly test UGUI.Localization (47/47) được chạy **trước** các thay đổi đó | Chạy lại `UnityArchitect.Platforms.Unity.UGUI.Presentation.Localization.Tests` sau Game.Tests |
| C3 | Nhẹ | Scene được mở bằng `OpenPreviewScene` để xác thực rồi đóng trong `finally` | Giữ |
