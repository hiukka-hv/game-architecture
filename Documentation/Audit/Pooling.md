# Phiếu audit: Pooling (M5a-5)

Ngày: 2026-12-03. Phạm vi: `Modules/Pooling` (Domain 5 file, Unity 8 file ~1500 dòng, README, test 651 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `IObjectPool`, `ObjectPool` (tới `DestroyItems`), `IUnityGameObjectPoolService`, `UnityGameObjectPoolService.cs` (hàm dựng, low-memory, `Dispose`, `ShutdownCore`, `ReleaseAllCore`), README. Chưa đọc thân: `PreloadAsync/RentInternalAsync/ReturnAsync/TryRent/TryReturn`, `.Instances`, `.State`, `.Support`, `.Types`.

## 1. Luồng (C3)
Hai lớp độc lập: `IObjectPool<T>` (thuần C#, an toàn thread, kiểm sở hữu/trả trùng/đang thuê, callback create/rent/return/destroy) và `UnityGameObjectPoolService` (theo khóa Addressables; mỗi instance giữ `IUnityResourceInstanceHandle`; hai cổng: cổng tạo tuần tự và cổng trạng thái; đường nhanh `TryRent/TryReturn` không tạo task). Low-memory (qua `IUnityLifecycle` tùy chọn) xả instance rảnh. Tắt: dừng việc mới, chờ tạo, gỡ trạng thái, đợi giải phóng handle trên main thread; `Dispose` là dự phòng.
Mỗi instance có chủ rõ (bên thuê hoặc pool); trả instance đã bị hủy vẫn dọn mục. Luồng ổn theo phần đã đọc.

## 2. Phát hiện
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| P1 | **Cần sửa** | `UnityGameObjectPoolService.cs` 610 dòng, vượt 500 | Tách `.LowMemory.cs` (OnLowMemory, ReleaseIdleOnLowMemory, ClearAllInactive, DetachLowMemory ~70 dòng) và `.Shutdown.cs` (ReleaseAll, Shutdown, Dispose, ShutdownCore, ReleaseAllCore ~130 dòng); còn khoảng 400 |
| P2 | **Cần sửa** | Lỗi xả low-memory ghi bằng `Debug.LogException`; lớp có thể nhận `ILogService` tùy chọn như Presentation/Diagnostics | Thêm tham số `ILogService` tùy chọn (module lấy bằng `GetService`), dự phòng `Debug` khi không có |
| P3 | Nhẹ | `ObjectPool.Rent` gọi hàm `create` của người dùng **khi đang giữ khóa**; nếu `create` gọi lại pool sẽ không deadlock (khóa tái nhập) nhưng chặn thread khác trong lúc tạo | Ghi vào XML doc của `IObjectPoolFactory` (hàm create nên nhẹ); không đổi mã |
| P4 | Nhẹ | README rất đầy đủ nhưng không có ví dụ mã | Thêm ví dụ: pool tổng quát, thuê GameObject (`RentInactiveAsync` rồi cấu hình rồi kích hoạt, `ReturnAsync`) |
| P5 | Chưa kiểm | Thân Rent/Return/Preload và các partial `.Instances/.State/.Support` | Đọc trước khi sửa; ghi vào phiếu |
| Q1 | Đạt một phần | Test 651 dòng (453 + 198); `UnityGameObjectPoolServiceTests.cs` 453 gần giới hạn | Theo dõi |

## 3. Cần quyết định
Không có. Đề xuất sửa P1, P2, P3 (ghi chú), P4 và đọc P5.

## 4. Kết quả sửa (2026-12-03)
- P1 xong: `UnityGameObjectPoolService.cs` 610 -> 420 dòng; thêm `.LowMemory.cs` (91) và `.Shutdown.cs` (142). P2 xong: `ILogService` tùy chọn (tham số cuối của hàm dựng, extension truyền `GetService<ILogService>()`, asmdef + csproj thêm Systems.Logging); không có service thì dùng `Debug`. P3 xong: XML doc `create` chạy khi pool đang giữ khóa. P4 xong: README có ví dụ. Pooling.Tests 26/26. P5 (thân Rent/Return/Preload và các partial `.Instances/.State/.Support`) chưa đọc.
