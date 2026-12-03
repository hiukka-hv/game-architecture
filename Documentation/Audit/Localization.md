# Phiếu audit: Localization (M-Localization)

Ngày: 2026-12-03. Phạm vi: `Modules/Localization` (Runtime/Domain, Runtime/Unity, Editor); phần UI nằm ở `PresentationLocalizationUGUI` và thuộc đợt sau. Trạng thái: **đã duyệt; bước 1–6 xong (xem STATUS.md), bước 7 chờ Editor**.
Đã đọc kỹ: toàn bộ Runtime (Domain 4 file + Unity 4 file, khoảng 700 dòng), `LocalizationConfig`, README, danh sách và kích thước file Editor. Chưa đọc: thân các file Editor (khoảng 6000 dòng), chỉ biết cấu trúc, kích thước và mô tả của README. Mọi nhận xét về Editor dưới đây là **cấu trúc và độ phủ test**, chưa phải đánh giá giao diện; phần giao diện cần mở trong Editor để xem (mục 5).

## 1. Luồng xuyên lớp (C3)

Mục đích: tra cứu chuỗi theo khóa cho ngôn ngữ hiện tại, có ngôn ngữ dự phòng, đổi ngôn ngữ khi chạy và định dạng theo văn hóa.

```
Soạn      LocalizationManagerWindow (Editor) -> LocalizationConfig (ScriptableObject: bảng theo locale, default, fallback)
          CSV / Google Translate / kiểm glyph font đều làm việc trên config này
Dựng      UnityLocalizationModule(config) -> config.Validate() + CreateTables() -> AddLocalization -> LocalizationService (singleton)
Dùng      ILocalizationService.Get / TryGet / Format  (đọc một LocaleState bất biến, không khóa)
Đổi       SetLocale -> ghi LocaleState mới -> xếp hàng thông báo -> mọi người nghe được gọi, lỗi đầu tiên ném lại cho người gọi SetLocale
UI        UnityLocalizationScope (gói UGUI) nghe LocaleChanged và vẽ lại các UnityLocalizedText
Game      Settings giữ lựa chọn ngôn ngữ và gọi SetLocale (module không biết Settings)
```

Kiểm từng bước: mỗi bước có chủ, có đường lỗi (config sai thì `Validate` ném lỗi nêu khóa/locale), khóa thiếu thì rơi về fallback rồi về chính khóa. Đọc là lock-free, đổi là tuần tự. **Không có bước nào thiếu chủ.** Luồng ổn.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Nơi dùng | Kết luận |
|---|---|---|---|
| `ILocalizationService`, `LocalizationService` | Tra cứu, đổi locale, thông báo | Game, UI | Lõi ổn (303 dòng) |
| `LocalizationTable` | Giá trị bất biến của một locale | Service, Config | Ổn |
| `LocalizationModule`, `AddLocalization` | Đăng ký service | Game | Ổn; hai đường đăng ký chồng nhau nhưng mỏng |
| `LocalizationConfig` | Dữ liệu cấu hình, kiểm hợp lệ, phủ fallback | Unity layer, Editor | Ổn |
| `UnityLocalizationModule` | Đăng ký từ config | Game | Ổn |
| `LocalizationKeyAttribute` | Chọn khóa trong Inspector | Mọi module có khóa | Ổn |
| Editor: `LocalizationManagerWindow` (+ 7 partial), `LocalizationCsvUtility`, `GoogleCloudTranslationClient`, `LocalizationFontCoverageUtility` (+ profile, validator), `LocalizationConfigEditor` (+ Utility), `LocalizationKeyDrawer`, `LocalizationLocalePicker` | Soạn khóa, ngôn ngữ, CSV, dịch, phủ glyph | Người dùng Editor | Phạm vi đầy đủ; **lớn và gần như không có test riêng** (mục 6) |

Không có lớp thừa hoàn toàn. Không có lớp sai chỗ.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: cho mọi chỗ trong game lấy đúng chuỗi của ngôn ngữ người chơi, và cho người làm game soạn được chuỗi đó.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Tra cứu theo khóa, fallback, định dạng theo culture | Ngay | `Get`, `TryGet`, `Format` | Đủ |
| Đổi locale khi chạy, danh sách locale theo thứ tự cấu hình | Ngay | `SetLocale`, `AvailableLocales`, `LocaleChanged` | Đủ |
| Kiểm khóa thiếu ở fallback ngay lúc dựng | Ngay | `Validate` | Đủ |
| **Biết khóa nào bị thiếu khi chạy** | Ngay | `Get` âm thầm trả về chính khóa | **Thiếu.** Người làm game chỉ thấy "ui.shop.title" hiện trên màn hình mà không có log. Thêm điểm gắn tùy chọn `ILocalizationMissingKeyObserver` (cùng kiểu điểm gắn của Analytics), gọi một lần cho mỗi khóa. Không đổi luồng |
| **Thêm hoặc thay bảng khi chạy** (gói ngôn ngữ tải về, cập nhật nóng) | Sau | Bảng cố định lúc dựng; README nói cần "table provider" riêng | **Thiếu điểm mở rộng.** `LocalizationService` giữ `_locales` bất biến nên một provider bất đồng bộ không có chỗ đưa bảng vào service đang chạy. Thêm `AddOrReplaceTable(LocalizationTable)` đổi nguyên khối từ điển (copy-on-write). Lookup vẫn lock-free vì mỗi `LocaleState` đã bất biến. Không đổi hợp đồng đồng bộ |
| **Dự phòng theo vùng** (`pt-BR` rơi về `pt` rồi mới về fallback) | Sau | Chỉ một fallback toàn cục | **Chưa cần**, nhưng nên thêm vì ngôn ngữ vùng rất thường gặp. Làm trong `TryGet`: thử cha của culture trước fallback; không đổi API |
| Tên hiển thị của locale (cho màn chọn ngôn ngữ) | Ngay | Chỉ mã locale; Editor có danh sách tên chuẩn nhưng runtime không | **Thiếu.** Game phải tự viết bảng "vi" -> "Tiếng Việt". Thêm trường tên hiển thị tùy chọn trong `LocalizationTable` hoặc trong config; thêm API đọc |
| Số nhiều theo ngôn ngữ | Sau | `Format` chỉ ghép chuỗi | **Chưa cần.** Thêm hàm riêng `FormatPlural` hoặc tiện ích; không đổi tra cứu |
| Chọn locale ban đầu theo ngôn ngữ thiết bị | Ngay | `defaultLocale` cố định trong config | **Thiếu nhẹ.** Game đang tự quyết qua Settings. Thêm tiện ích ở lớp Unity (`SystemLanguage` -> locale gần nhất trong `AvailableLocales`) để mọi dự án dùng chung |
| Chiều chữ phải sang trái | Sau | Không | **Chưa cần**, thuộc lớp UI |
| Tải locale theo yêu cầu cho danh mục lớn | Sau | README ghi ranh giới | Đã nêu rõ; phụ thuộc điểm "thêm bảng khi chạy" ở trên |

Điểm mở rộng, test và mở rộng không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | **Đạt một phần** | Có `LocalizationModule` với bảng dựng sẵn nên không cần Unity. Thiếu điểm gắn cho khóa thiếu và cho bảng đến sau |
| C5 Thay thế khi test | Đạt | Service không phụ thuộc engine; dựng từ bảng trong bộ nhớ; có `LocalizationServiceContractTests` |
| C6 Thêm không đổi luồng | Đạt nếu thêm hai điểm trên | Các khả năng "Sau" còn lại thêm được bằng API hoặc tiện ích |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Domain không phụ thuộc Unity; UI tách thành gói riêng | Giữ |
| A3 | Ổn | Trạng thái locale bất biến, đọc lock-free, đổi tuần tự, thông báo xếp hàng theo thứ tự cam kết | Giữ |
| A4 | **Cần quyết** | `SetLocale` đã đổi trạng thái rồi mới gọi người nghe, và **ném lại lỗi đầu tiên cho người gọi**. Người gọi (màn Settings) thấy lỗi dù ngôn ngữ đã đổi. Quy tắc chung (D5) là sự kiện đi qua `SafeEventInvoker`: lỗi người nghe được báo, không làm hỏng người phát. README và test (`LocaleChanged_WhenOneTextFails...`) đang ghim hành vi ném lại | Xem mục 8 |
| A5 | **Cần xem xét** | `ResolveCulture` im lặng chuyển sang `InvariantCulture` khi mã locale không phải culture hợp lệ, nên định dạng số và ngày đổi mà không ai biết | Giữ hành vi (locale tùy biến hợp lệ), nhưng ghi nhận trong README và cho phép đọc culture đang dùng |
| A8 | Nhẹ | `LocalizationModule` và `UnityLocalizationModule` không có bảo vệ đăng ký trùng như `AnalyticsModule` | Thêm cho nhất quán khi sửa |
| A2 | Ổn | Ghép khóa `Trim` một chỗ (`RequireKey`) | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Chưa kiểm** | Quy trình tách rõ Languages, Text & Keys, Tools, Fonts (theo README và cấu trúc partial). Chưa xem giao diện | Mở Editor, đi qua từng tab, ghi lại chỗ khó dùng. Không thể làm từ dòng lệnh |
| E2 | Đạt | Menu `Tools/Unity Architect/Localization/Localization Manager` đúng quy ước | Giữ |
| E3 | Đạt theo README | Hỗ trợ người dùng: xem trước trước khi áp dụng CSV/dịch, bảo vệ thay đổi chưa lưu, chặn sửa tay từng locale để không lệch khóa | Giữ |
| E4 | Đạt theo README | Undo cho thay đổi font; dịch không ghi đè bản đã duyệt | Cần test chứng minh (mục 6) |
| E5 | Chưa kiểm | `LocalizationKeyDrawer` 562 dòng được dùng khắp Inspector: cần kiểm cache danh sách khóa và không quét trong `OnGUI` | Đọc khi sửa |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | **Cần sửa** | Runtime có `LocalizationServiceContractTests` (160 dòng). **Editor khoảng 6000 dòng gần như không có test riêng**: không có test nào cho `LocalizationCsvUtility` (419 dòng, nhập CSV, có nhánh "bỏ dòng", "chỉ điền chỗ thiếu"), `GoogleCloudTranslationClient`, `LocalizationFontCoverageUtility` (701), hay `LocalizationConfigEditorUtility` (702). Chỉ có ba file test của gói UGUI chạm vào Editor. Đây là rủi ro lớn nhất của module vì phần này thao tác dữ liệu dịch của người dùng |
| Q2 | **Cần sửa** | File vượt 500: `LocalizationFontCoverageUtility` 701, `LocalizationConfigEditorUtility` 702, `LocalizationManagerWindow.Keys` 610, `.Fonts` 582, `LocalizationKeyDrawer` 562 |
| Q3 | Đạt một phần | README đầy đủ, có ví dụ đăng ký; thiếu ví dụ lấy chuỗi, đổi ngôn ngữ và dựng màn chọn ngôn ngữ |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. Chốt hành vi lỗi người nghe của `SetLocale` (mục 8), cập nhật test và README tương ứng.
2. Runtime: `AddOrReplaceTable` (copy-on-write) với test đồng thời đọc và thêm; dự phòng theo vùng trong `TryGet`; `ILocalizationMissingKeyObserver` tùy chọn (mỗi khóa một lần); bảo vệ đăng ký trùng.
3. Tên hiển thị của locale (config và API đọc) và tiện ích chọn locale theo `SystemLanguage` ở lớp Unity.
4. Test Editor cho phần làm thay đổi dữ liệu: nhập CSV (cập nhật, thêm mới, bỏ dòng, chỉ điền chỗ thiếu), áp dụng bản dịch không ghi đè giá trị đã có, thêm/xóa/sắp xếp ngôn ngữ giữ khóa đồng bộ, kiểm phủ glyph. Dùng lớp tiện ích có sẵn, không cần mở cửa sổ.
5. Tách partial các file Editor trên 500 dòng theo trách nhiệm.
6. README: ví dụ lấy chuỗi và dựng màn chọn ngôn ngữ.
7. Giao diện: bạn hoặc mình cùng mở Editor đi qua bốn tab, ghi lại vấn đề dễ dùng (không tự làm được từ dòng lệnh).

## 8. Cần bạn quyết định

- `SetLocale` khi một người nghe ném lỗi: giữ như hiện nay (đổi xong, chạy hết người nghe, ném lại lỗi đầu cho người gọi) hay đổi sang báo lỗi qua `SafeEventInvoker` và không ném (người gọi thấy đổi thành công)? Đề xuất: **báo lỗi, không ném**, vì trạng thái đã đổi nên báo thất bại là sai; lỗi vẫn thấy trên console. Cần sửa test và README.
- Thêm API công khai mới (`AddOrReplaceTable`, tên hiển thị locale, `ILocalizationMissingKeyObserver`)? Đề xuất: thêm, chỉ thêm, không đổi luồng.
- Dự phòng theo vùng (`pt-BR` -> `pt`): bật mặc định hay cần tùy chọn? Đề xuất: bật mặc định, vì chỉ áp dụng khi khóa thiếu ở locale vùng.
