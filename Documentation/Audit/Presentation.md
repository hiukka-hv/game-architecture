# Phiếu audit: Presentation (M21)

Ngày: 2026-12-03. Phạm vi: `Modules/Presentation` (Runtime/Domain, Runtime/UGUI, Runtime/Unity, Editor, Tests). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (181 dòng), `UnityUIScope`, `AsyncInteractionGate`, `IUiScopeParticipant`, `IUiSensoryFeedbackService`, `UiSensoryFeedbackCue`, `UGuiButtonSensoryFeedback`. Chỉ lướt cấu trúc: các view UGUI (ActionButton, Slider, Toggle, Switch, Dropdown, VirtualizedList, ToggleVisualState, Motion), safe area, canvas scaler, Editor `UGuiToggleVisualStateViewEditor`, test (21 file, 2651 dòng).

## 1. Luồng xuyên lớp (C3)

Mục đích: cho UI một vòng đời thống nhất (khởi tạo, vào, ra, giải phóng) và các hợp đồng điều khiển không dính công nghệ UI.

```
Soạn      Prefab UGUI: view (ActionButton/Slider/Toggle/Switch/Dropdown/List) + participant (sensory feedback, localization, MVP)
Dựng      UnityUIScope trên gốc Screen/Popup: tìm IUiScopeParticipant dưới scope gần nhất (kể cả đối tượng tắt), xếp theo Order rồi tên kiểu
Vào       Initialize(serviceProvider) -> Enter theo thứ tự tăng; lỗi giữa chừng: hoàn tác ngược các bước đã chạy, gộp AggregateException
Dùng      Presenter ghi qua IActionButtonView/IToggleView/...; ghi từ model không bắn sự kiện người dùng; AsyncInteractionGate chặn thao tác bất đồng bộ chồng nhau
          Click -> UGuiButtonSensoryFeedback -> IUiSensoryFeedbackService.PlayAsync(cue) (Game ánh xạ sang audio/haptics)
Ra        Exit, Dispose theo thứ tự ngược; Navigation gọi vòng đời này qua adapter (Presentation không biết Navigation)
```

Kiểm từng bước: mỗi participant có chủ (scope), có đường lỗi, hủy ngay khi Exit (token hủy cho phản hồi giác quan). Thứ tự `Order` ghi rõ (0 localization, 100 MVP, 200 sensory). **Không bước nào thiếu chủ.**

## 2. Kiểm kê lớp (C1)

| Nhóm | Lớp | Trách nhiệm | Kết luận |
|---|---|---|---|
| Hợp đồng | `IActionButtonView`, `ISliderView`, `IToggleView`, `IOptionSelectorView`, `IUiTextContent`, `ILocalizedUiTextContent` | Điều khiển UI không dính công nghệ | Ổn |
| Vòng đời | `IUiScopeParticipant`, `UnityUIScope` | Điều phối participant theo thứ tự | Ổn (265 dòng, xử lý lỗi vào/ra kỹ) |
| Đồng bộ | `AsyncInteractionGate` | Một thao tác bất đồng bộ một lúc, lease trả đúng một lần | Ổn |
| Phản hồi | `IUiSensoryFeedbackService`, `UiSensoryFeedbackCue` | Cue ngữ nghĩa, Game ánh xạ | Ổn; **module không có bản cài mặc định**, Game phải tự đăng ký (README ghi rõ) |
| UGUI | `UGuiActionButtonView/Motion/MotionConfig`, `UGuiSliderView`, `UGuiToggleView`, `UGuiSwitchView`, `UGuiToggleVisualStateView`, `UGuiDropdownView`, `UGuiVirtualizedListView`, `UGuiTextContent`, `UGuiLoadingSpinner`, `UGuiButtonSensoryFeedback`, safe area, canvas scaler | Bộ điều khiển UGUI | Phạm vi đủ; `UGuiToggleVisualStateView` 447 dòng sát ngưỡng 500 |
| Editor | `UGuiToggleVisualStateViewEditor` | Xem trước trạng thái Off/On/Disabled có Undo | Ổn theo README |

## 3. Chức năng thiếu hoặc thừa (C2)

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Nút, thanh trượt, công tắc, dropdown, danh sách ảo cố định chiều cao | Ngay | Có | Đủ |
| Vùng an toàn, canvas thích nghi dọc/ngang | Ngay | Có | Đủ |
| Phản hồi giác quan theo cue | Ngay | Hợp đồng + cầu nối nút; không có cài mặc định | Đủ cho template nếu Game có mẫu (Game có) |
| Nhập chữ (input field), tab, lưới, danh sách chiều cao thay đổi | Sau | Không | Chưa cần; README nói rõ là chính sách của consumer |
| UI Toolkit | Sau | Không | Đúng: chờ consumer thật |
| Theme/typography tập trung | Không | Cố ý không | Đúng ranh giới (prefab sở hữu) |

C4 Đạt (view thay được theo hợp đồng). C5 Đạt (hợp đồng test được không cần Unity UI). C6 Đạt.

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Phụ thuộc một chiều: Navigation/MVP/Localization phụ thuộc Presentation, không ngược lại | Giữ |
| A2 | **Cần quyết** | `UGuiButtonSensoryFeedback.OnClicked` báo lỗi bằng `Debug.LogException` (async void, không qua `ILogService`). Lỗi của dịch vụ giác quan chỉ hiện trong Console, không theo cấu hình Logging | Theo quy tắc log đã duyệt (Logging.md): lấy `ILogService` tùy chọn qua `serviceProvider` ở `Initialize`, dùng nó khi có, dự phòng `Debug.LogException`. Hỏi vì chạm hành vi |
| A3 | Nhẹ | `UnityUIScope.OnDestroy -> Dispose` có thể ném `AggregateException` từ message Unity; Unity chỉ ghi log. Chấp nhận được, nhưng nên ghi trong README để consumer biết lỗi dọn dẹp xuất hiện ở Console | Ghi README |
| A4 | Nhẹ | `DiscoverParticipants` gọi `GetComponentInParent` cho mỗi `MonoBehaviour` (O(n·độ sâu)), một lần mỗi scope | Giữ; ghi chú không gọi trong frame |
| A5 | Nhẹ | `UGuiToggleVisualStateView` 447 dòng; Motion 328 | Chưa vượt 500; theo dõi |
| A6 | Nhẹ | `UnityUIScopeTests` đã có ca: khởi tạo lỗi, vào lỗi (hoàn tác ngược), Dispose lặp, thứ tự, scope lồng. Chưa thấy ca Exit lỗi gom `AggregateException` | Bổ sung một ca |

## 5. Editor

| Mã | Kết luận | Phát hiện |
|---|---|---|
| E1 | Chưa kiểm | Inspector của `UGuiToggleVisualStateView` (xem trước, Undo, khóa trong Play): cần mở Editor |
| E2 | Đạt theo README | Các control khác dùng Inspector mặc định, đủ vì chỉ có trường trực tiếp |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt theo tên | 21 file test: hợp đồng, từng view, scope, cue |
| Q2 | Đạt | Không file nào vượt 500 |
| Q3 | Đạt một phần | README rất đầy đủ (181 dòng); thiếu ví dụ mã ngắn (đặt `UnityUIScope`, tạo participant mới, đăng ký `IUiSensoryFeedbackService`) |

## 7. Đề xuất sửa (mỗi bước build và test riêng)
1. A6: thêm ca Exit lỗi.
2. A2 theo quyết định; A3 ghi README.
3. README: ví dụ mã ngắn (scope, participant tùy chỉnh, đăng ký phản hồi giác quan).
4. E1 trong lượt Editor có giao diện.

## 8. Cần bạn quyết định
- A2: `UGuiButtonSensoryFeedback` dùng `ILogService` tùy chọn khi có? Đề xuất: **có**, đúng quy tắc log đã chốt.
