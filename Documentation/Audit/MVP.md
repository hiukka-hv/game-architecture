# Phiếu audit: MVP (M5a-9)

Ngày: 2026-12-03. Phạm vi: `Modules/MVP` (Runtime 8 file ~900, Editor `ViewRootEditor` 448, README 135 dòng, test 1201 ở 4 file). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `Presenter<TView>`, `PresenterCollection`, README. Chưa đọc thân: `ViewRoot` (272), `PresenterBinder`, `ViewRootEditor` (448). Module này đã được đụng ở Đợt trước (Core `ExceptionCollector` thay phần gom lỗi của `ViewRoot`).

## 1. Luồng (C3)
`UnitySceneRoot` hoặc `UnityUIScope` (qua `UnityMvpUiScopeParticipant`) -> `ViewRoot` (tham gia vòng đời Core) -> dựng presenter bằng các `PresenterBinder` serialize trên cùng cây -> `PresenterCollection` khởi tạo/kích hoạt theo thứ tự soạn, hủy/dọn theo thứ tự ngược. `Presenter<TView>` đảm bảo idempotent, **hoàn tác khi khởi tạo/kích hoạt lỗi** (gọi `OnDispose`/`OnDeactivate`), `LifetimeToken` bị hủy sau `OnDispose`. Lỗi dọn dẹp được gom bằng `AggregateException`, lỗi gốc đứng đầu. Collection đưa cả presenter đang lỗi vào hoàn tác ngược. Đồng bộ, main thread, không vòng lặp mỗi khung.
Luồng ổn, nguyên tắc "không để lộ trạng thái nửa chừng" được áp dụng nhất quán.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| M1 | **Cần sửa** | `Presenter.ReleaseLifetime()` gọi `_lifetimeSource.Cancel()` trong `finally` của `Dispose`/`Initialize`. `Cancel()` ném `AggregateException` khi callback đăng ký trên `LifetimeToken` ném lỗi; lỗi này thay thế lỗi vòng đời đang chờ ném và bỏ qua `Dispose()` của nguồn | Bọc `Cancel()` trong try/catch, gom vào lỗi vòng đời (`ExceptionCollector`) hoặc ghi vào lỗi đang chờ; luôn `Dispose` nguồn; thêm test (callback hủy ném lỗi) |
| M2 | Nhẹ | README không có ví dụ mã (view + presenter + binder) | Thêm ví dụ tối thiểu ~25 dòng |
| M3 | Nhẹ | `ViewRootTests.cs` 498 dòng sát giới hạn; `ViewRootEditor.cs` 448 | Theo dõi |
| M4 | Chưa kiểm | `ViewRoot` (thứ tự khởi tạo, binder lồng nhau, hủy), `ViewRootEditor` (collect binder, làm mới kiểm tra hoãn, khóa khi Play/compile) | Đọc thân `ViewRoot` khi sửa; Editor thuộc lượt Editor có giao diện |
| M5 | Ổn | Ranh giới: MVP không phụ thuộc Presentation hay Scene, dùng hợp đồng vòng đời Core | Giữ |

## 3. Cần quyết định
Không có. Đề xuất sửa M1 (kèm test), M2 và đọc M4 phần `ViewRoot`.

## 4. Kết quả sửa (2026-12-03)
- M1 xong: `ReleaseLifetime()` trả lỗi của callback hủy thay vì ném trong `finally`; `Dispose`/`Initialize` gộp lỗi đó vào lỗi vòng đời (AggregateException) và luôn dispose nguồn token. +2 test. M2 xong (ví dụ README). M4: đã đọc `ViewRoot` và `PresenterBinder`, không phát hiện lỗi; `ViewRootEditor` chưa đọc. MVP.Tests 33/33, Presentation.MVP.Tests 8/8.
