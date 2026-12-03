# Phiếu audit: Privacy (M29)

Ngày: 2026-12-03. Phạm vi: `Modules/Privacy` (Runtime/Domain, Runtime/Unity, Providers/AppOwned, Editor, Tests) và nơi Game dùng nó. Trạng thái: **đã duyệt; đã đọc thân và sửa (2026-12-03)**.
Đã đọc kỹ: README đầy đủ, `IPrivacyConsentService`, `IPrivacyConsentProvider`, `IPrivacyConsentDecisionService`, danh sách file và kích thước, nơi các module khác tham chiếu Privacy. **Chưa đọc thân**: `PrivacyConsentService` (3 file), `CompositePrivacyConsentProvider` (369 dòng), `AppOwnedPrivacyConsentProvider`, toàn bộ Editor (khoảng 2000 dòng) và test (khoảng 1700 dòng). Đây là module có mã nhiều nhất trong sáu module của Đợt 2 và là module nhạy cảm về pháp lý; phiếu này mới là phiếu **cấu trúc và hợp đồng**, cần một lượt đọc thân trước khi sửa (xem mục 7, bước 1).

## 1. Luồng xuyên lớp (C3)

Mục đích: một cổng duy nhất trả lời "có được thu thập dữ liệu cho mục đích X không", an toàn khi chưa biết.

```
Soạn      Privacy Manager (Editor): PrivacyConfiguration + PrivacyConsentCatalog (danh sách mục đích, ví dụ analytics) + provider (App-Owned, Composite, Disabled, CMP khác)
Dựng      Game: PrivacyServiceInstaller -> UnityPrivacyModule(PrivacyConfiguration) -> PrivacyConsentService(provider)
          Tắt luồng consent trong cấu hình: mọi mục đích là NotRequired
Khởi động InitializePrivacyConsentGameFlowStep (trong Game) khởi tạo service, đặt trước Analytics và các dịch vụ thu thập tùy chọn
Dùng      CanCollect(purposeId): true chỉ khi service Ready và mục đích Granted/NotRequired; còn lại (chưa khởi tạo, lỗi, Unknown, Denied) đều false
          RequestConsentAsync / ShowPrivacyOptionsAsync: tuần tự, tác vụ tương tranh bị từ chối ngay với thông báo rõ
          App-Owned: màn hình của dự án gọi IPrivacyConsentDecisionService.SetConsentAsync(Granted|Denied); policyVersion tăng thì quyết định cũ thành Unknown
Game      AnalyticsConsentRequirement / AnalyticsCollectionPolicyCoordinator nối kết quả với Analytics (module Analytics không biết Privacy)
```

Kiểm từng bước theo README và chữ ký: nguyên tắc **fail-closed** nhất quán (chưa biết = không thu thập); snapshot nguyên tử phải có đúng một bản ghi cho mỗi mục đích; hủy trước khi hiện UI không đổi trạng thái. **Chưa kiểm bằng đọc thân mã.** Về thiết kế, không thấy bước thiếu chủ.

## 2. Kiểm kê lớp (C1)

| Nhóm | Lớp | Trách nhiệm | Kết luận |
|---|---|---|---|
| Hợp đồng | `IPrivacyConsentService`, `IPrivacyConsentProvider`, `IPrivacyConsentDecisionProvider`, `IPrivacyConsentDecisionService`, `IPrivacyConsentCatalog` | Cổng quyết định, nguồn quyết định, ghi quyết định do app sở hữu, danh mục | Ổn; năm interface cho một chủ đề, phân biệt rõ vai trò |
| Giá trị | `PrivacyPurposeId`, `PrivacyConsentDefinition`, `PrivacyConsentRecord`, `PrivacyConsentStatus`, `PrivacyConsentProviderSnapshot`, `PrivacyConsentServiceSnapshot`, `PrivacyConsentServiceState`, `PrivacyConsentSnapshotCopy` | Dữ liệu bất biến | Ổn theo tên; `PrivacyConsentSnapshotCopy` cần xem vai trò khi đọc thân |
| Dịch vụ | `PrivacyConsentService` (+Operations, +Decisions) | Tuần tự hóa, trạng thái, `CanCollect` | 341 + 346 + 57 dòng; chưa đọc |
| Ghép | `CompositePrivacyConsentProvider`, `CompositePrivacyConsentProviderRegistration` | Chia mục đích rời nhau cho nhiều provider con | 369 dòng; chưa đọc |
| Đăng ký | `PrivacyModule`, `UnityPrivacyModule`, `PrivacyConfiguration` | Dựng service từ cấu hình | Ổn theo tên |
| Provider | `AppOwnedPrivacyConsentProvider` (+ factory asset), `DisabledPrivacyConsentProvider`, `UnityPrivacyConsentProviderFactoryAsset`, `CompositePrivacyConsentProviderFactoryAsset`, `PrivacyConsentProviderFactoryValidation` | Nguồn quyết định và nhà máy tạo chúng | Phạm vi đủ; chưa đọc |
| Catalog | `PrivacyConsentCatalog`, `PrivacyConsentEntry`, `PrivacyPurposeReference`, `PrivacyPurposeIdAttribute`, `PrivacyConsentInteractionMode` | Chọn mục đích trong Inspector, không gõ chuỗi tay | Ổn theo README |
| Editor | `PrivacyManagerWindow` (+2), `PrivacyManagerEditorUtility` (+Scenes), `PrivacyProviderEditor`, `PrivacyPrimaryCmpEditor*`, `PrivacyPurposeReferenceDrawer` (+2) | Soạn cấu hình, chọn provider/CMP, chọn mục đích | Phạm vi đủ; chưa xem giao diện |

Không thấy lớp thừa hoàn toàn nào theo tên. Việc phân biệt `Disabled` provider với `PrivacyConsentInteractionMode`/công tắc "Consent Flow" ở cấu hình cần xác nhận khi đọc thân (hai đường cho cùng kết quả `NotRequired`?).

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: không thu thập dữ liệu tùy chọn khi chưa có sự đồng ý hợp lệ, và cho người chơi đổi ý.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Cổng `CanCollect` fail-closed, snapshot nguyên tử, sự kiện `Changed` | Ngay | Có | Đủ |
| Provider tự lưu quyết định có phiên bản chính sách | Ngay | App-Owned | Đủ |
| Ghép nhiều provider (mỗi mục đích một chủ) | Ngay | Composite | Đủ |
| CMP thật (Google UMP và tương tự) | Sau | Điểm gắn là `IPrivacyConsentProvider`; Editor có "primary CMP coordinator" | Chưa có provider cụ thể; ghi rõ là việc của dự án |
| **Thu hồi và xóa quyết định** (người chơi rút lại đồng ý, xóa dữ liệu) | Ngay | Cho phép đặt `Denied`; xuất/xóa dữ liệu tài khoản "thuộc dự án" | Đúng ranh giới; cần chắc `Denied` sau `Granted` có test |
| **Nơi dữ liệu tiêu thụ biết consent đổi** | Ngay | `Changed` + coordinator ở Game | Đủ |
| Hiển thị màn hình đồng ý mặc định | Sau | Cố ý không có UI cố định | Đúng (mỗi game một UI) |
| Vùng/tuổi tự động | Sau | Thuộc provider cụ thể | Đúng ranh giới |

Điểm mở rộng, test, thêm không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | Provider, composite, factory asset, mục đích do dự án định nghĩa |
| C5 Thay thế khi test | Đạt theo tên test | Test dịch vụ, composite, cấu hình, Editor, drawer |
| C6 Thêm không đổi luồng | Đạt | Provider mới và mục đích mới là dữ liệu và lớp mới |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Phụ thuộc đúng chiều: Analytics không biết Privacy; ghép nối nằm ở Game (`AnalyticsConsentRequirement`) | Giữ |
| A2 | **Cần sửa** | README gọi lớp ghép là `CompositePrivacyProvider`, nhưng tên thật là `CompositePrivacyConsentProvider` (chỉ tên file asset nhà máy dùng `CompositePrivacyProvider`) | Sửa README cho đúng tên lớp |
| A3 | **Cần sửa** | README (bước 5) yêu cầu thêm `InitializePrivacyConsentGameFlowStep`, nhưng lớp này nằm ở **Game** (`Game/Runtime/Flow/Steps`), không thuộc module. Người dùng template chỉ có module sẽ không tìm thấy nó. README cũng nói "the reusable module does not provide a title-specific installer" | Ghi rõ đây là mẫu của Game và nêu cách viết step tương đương; hoặc đưa step lên module nếu bạn muốn (mục 8) |
| A4 | **Cần quyết** | Bước khởi tạo consent cần GameFlow, nên module hoặc phụ thuộc GameFlow (không nên, vì GameFlow ở lớp trên) hoặc để Game làm. Hiện Game làm | Giữ như hiện nay, nhưng tài liệu hóa (A3) |
| A5 | Nhẹ | Chưa rõ có hai đường dẫn đến `NotRequired` (provider `Disabled` và cờ tắt consent trong cấu hình) | Xác nhận khi đọc thân; hợp nhất nếu trùng (hỏi bạn trước) |
| A6 | Nhẹ | Chưa đọc: có bảo vệ đăng ký trùng module không | Kiểm khi đọc thân |
| A7 | Ổn | Quy tắc "không log payload, mã định danh, bằng chứng đồng ý" ghi rõ | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Chưa kiểm** | Manager gồm ba phần (Assets, Providers, Scenes); chọn chủ sở hữu cấu hình, provider, CMP chính | Mở Editor đi qua toàn bộ quy trình tạo cấu hình, mục đích, provider, kiểm hợp lệ |
| E2 | Đạt theo README | Chỉ tự chọn khi không mơ hồ; giữ lựa chọn đã xóa; Undo; kiểm lại chủ sở hữu trước khi gán | Giữ |
| E3 | Chưa kiểm | Drawer chọn mục đích (`PrivacyPurposeReferenceDrawer`, 250 dòng + 2 partial): cần kiểm cache, không quét trong `OnGUI` | Đọc khi sửa |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt theo tên | Có test dịch vụ, composite, cấu hình, Editor utility, provider editor, tham chiếu mục đích. Chưa thấy test riêng cho `AppOwnedPrivacyConsentProvider` (gói con `Providers/AppOwned` không có thư mục Tests riêng) |
| Q2 | Đạt | Không file nào vượt 500 (lớn nhất 404) |
| Q3 | Đạt một phần | README rõ quyền sở hữu và quy tắc nhưng không có ví dụ mã ngắn (đăng ký, `CanCollect`, ghi quyết định) và có hai chỗ lệch tên (A2, A3) |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. **Đọc thân** `PrivacyConsentService` (3 file), `CompositePrivacyConsentProvider`, `AppOwnedPrivacyConsentProvider`, `DisabledPrivacyConsentProvider` và đối chiếu từng quy tắc fail-closed trong README với mã. Ghi kết quả vào phiếu trước khi sửa.
2. Test cho `AppOwnedPrivacyConsentProvider` nếu thiếu: lưu, đổi `policyVersion`, thiếu thời gian hoặc giá trị sai thành `Unknown`, `Denied` sau `Granted`.
3. README: sửa tên lớp (A2), ghi rõ step ở Game (A3), thêm ví dụ mã ngắn.
4. Xử lý A5, A6 theo kết quả bước 1.
5. Giao diện: lượt Editor có giao diện.

## 8. Cần bạn quyết định

- `InitializePrivacyConsentGameFlowStep` (nằm ở Game) có cần đưa vào module để template dùng ngay không? Đề xuất: **giữ ở Game** (module không nên phụ thuộc GameFlow), nhưng viết rõ trong README module cách tạo step tương đương, kèm lý do chọn `LocalOperation`, `WaitsForPlayer` hay `BoundedInternally`.
- Phiếu này mới dựa trên hợp đồng và README. Bạn có muốn tôi đọc thân hai file lớn (`PrivacyConsentService`, `CompositePrivacyConsentProvider`) rồi cập nhật phiếu **trước khi** bạn duyệt? Đề xuất: **có**, vì đây là mã quyết định pháp lý; kết quả có thể thay đổi mục A và Q.

## 9. Kết quả đọc thân và sửa (2026-12-03)

Đã đọc: `PrivacyConsentService` (+Decisions, phần đầu và cuối Operations), `CompositePrivacyConsentProvider`, `AppOwnedPrivacyConsentProvider`, `DisabledPrivacyConsentProvider`, `PrivacyModule`, `UnityPrivacyModule`. Chưa đọc thân: Editor (khoảng 2000 dòng; thuộc lượt Editor có giao diện).

- **Fail-closed khớp README**: `CanCollect` ném cho mục đích ngoài catalog, chỉ true khi `Ready` và bản ghi Granted/NotRequired; snapshot yêu cầu đúng một bản ghi cho mỗi mục đích, trùng hoặc thiếu bị từ chối; `Unknown` làm `Degraded`; lỗi provider khi chưa có snapshot thành `Failed`, đã có thành `Degraded`. Composite kiểm sở hữu rời nhau, một provider có UI, phủ đủ catalog, bản ghi thừa hoặc thiếu.
- **A5 (hai đường tới NotRequired)**: không trùng. Chỉ có một đường: cờ Consent Flow tắt → `UnityPrivacyModule` dựng `DisabledPrivacyConsentProvider` (internal). Giữ nguyên.
- **A6 (đăng ký trùng)**: container đã ném lỗi rõ khi đăng ký trùng; không thêm bảo vệ riêng (cùng kết luận với các module khác).
- **A2, A3**: README sửa `CompositePrivacyConsentProvider`; thêm mục "GameFlow step" (step nằm ở Game, kèm mẫu mã và cách chọn `LocalOperation`/`WaitsForPlayer`/`BoundedInternally`) và "Using the gate" (đăng ký, `CanCollect`, `SetConsentAsync`, `Changed`).
- **Q1**: thêm `AppOwnedPrivacyConsentProviderTests` (17 ca: không có dữ liệu → Unknown; lưu và đọc lại bằng provider mới; đổi `policyVersion` → Unknown; Denied sau Granted; thiếu hoặc sai kiểu thời gian, giá trị 0/1/99 → Unknown; trạng thái không phải quyết định, mục đích lạ, danh mục sai, sự kiện `Changed`, Dispose, tham số khởi tạo). Cần `InternalsVisibleTo` từ assembly AppOwned tới test (file `AssemblyInfo.cs` mới).
- Privacy.Tests: **60/60** (trước 43).
