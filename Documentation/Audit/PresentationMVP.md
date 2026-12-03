# Phiếu audit: PresentationMVP (M22)

Ngày: 2026-12-03. Phạm vi: `Modules/PresentationMVP` (1 file Runtime 187 dòng, 1 test 273 dòng, README 26 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ `UnityMvpUiScopeParticipant` và README. Chưa đọc: test.

## 1. Luồng xuyên lớp (C3)

Mục đích: nối `ViewRoot` của MVP vào `UnityUIScope` để presenter theo vòng đời màn hình.

```
Soạn   Thêm UnityMvpUiScopeParticipant cạnh ViewRoot (RequireComponent); Navigation tự thêm khi cài gói MVP
Vào    UnityUIScope.Initialize -> participant.Initialize: ResolveOwnedViewRoot (cùng GameObject) -> ViewRoot.Initialize(serviceProvider)
       Enter -> ViewRoot.Enter (Order 100: sau localization 0, trước sensory 200)
Ra     Exit -> ViewRoot.Exit (finally đặt _entered=false); Dispose gom lỗi thoát và giải phóng, ném AggregateException
```

Kiểm từng bước: mỗi bước có chủ; khởi tạo lỗi để lại `_runtimeViewRoot` đã gán nhưng `_initialized=false`, và `UnityUIScope` gọi `Dispose` participant đã khởi tạo lỗi nên ViewRoot vẫn được giải phóng. **Luồng ổn.**

## 2. Kiểm kê lớp (C1)
Một lớp, đúng một trách nhiệm (adapter). Ổn. Lặp mẫu vòng đời (`_initialized/_entered/_disposed`, `AddException`) với `UnityUIScope`, `UGuiButtonSensoryFeedback` và các participant khác: ba nơi cùng một khung.

## 3. Chức năng (C2)
Mục đích một câu: để presenter MVP theo đúng vòng đời UI mà không phải tự đăng ký.
Đủ cho hiện tại. Sau: không có gì cần thêm (không thêm chức năng). C4–C6 Đạt (adapter nhỏ, test được).

## 4. Phát hiện kiến trúc
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Phụ thuộc một chiều, đúng README | Giữ |
| A2 | **Cần xem xét** | Hàm `AddException(ref List<Exception>, Exception)` được chép riêng trong 8 file (Audio ×2, MVP/ViewRoot, Pooling ×2, Presentation/UnityUIScope, PresentationMVP, Scene, UINavigation bridge); khung `_initialized/_entered/_disposed` lặp ở participant (SensoryFeedback, LocalizationScope, MVP participant) | Đề xuất một helper `ExceptionCollector` nhỏ trong Core (không đổi API công khai, chỉ thay thân private). Khung vòng đời: không gom (đổi lớp cơ sở là đổi API) |
| A3 | Nhẹ | README 26 dòng, chưa có ví dụ mã | Thêm ví dụ ngắn (thêm component, thứ tự) |

## 5. Editor
Không có công cụ Editor riêng (`Reset` tự gán ViewRoot). E1: Chưa kiểm hành vi Inspector.

## 6. Giao hàng
Q1 Đạt theo tên (273 dòng test). Q2 Đạt. Q3 Đạt một phần (A3).

## 7. Đề xuất sửa
1. Đọc test, bổ sung ca thiếu (ViewRoot ở GameObject khác, Initialize lỗi rồi Dispose).
2. README ví dụ.

## 8. Cần bạn quyết định
- A2: thêm helper gom ngoại lệ vào Core và thay 8 bản sao? Đề xuất: **có** (thay thân private, không đổi API). Khung vòng đời participant: **không gom**.
