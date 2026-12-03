# Phiếu audit: Resource (M25)

Ngày: 2026-12-03. Phạm vi: `Modules/Resource` (Runtime/Domain, Runtime/Unity, Editor, Tests). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ Runtime/Domain (5 file), `IUnityResourceService`, `IUnityResourceInstanceHandle`, `UnityResourceService`, README. Chỉ lướt cấu trúc: `UnityAddressableResourceLoader`, các handle (`UnityResourceHandle`, `UnityOwnedHandle`, `UnityResourceInstanceHandle`), `UnityResourceOperations`, `UnityLowMemoryAssetUnloader`, diagnostics, toàn bộ Editor (khoảng 800 dòng) và test (592 dòng). Chưa đọc thân các phần này; nhận xét về chúng là về cấu trúc.

## 1. Luồng xuyên lớp (C3)

Mục đích: tải asset và dựng prefab theo địa chỉ Addressables, trả về tay cầm sở hữu để giải phóng đúng một lần.

```
Soạn      [ResourceAddress] trên trường string -> drawer/picker lọc theo kiểu asset và tiền tố địa chỉ (không tạo entry Addressables)
Dựng      ResourceModule -> ResourceService(IResourceLoader)   UnityResourceModule -> loader Addressables + UnityResourceService + diagnostics + validator
Dùng      IResourceService.LoadAsync<T>(key, ct): kiểm key, tải qua loader, nếu đã hủy thì giải phóng handle rồi ném, từ chối handle null hoặc đã giải phóng
          IUnityResourceService.InstantiateHandleAsync: tải trên main thread, đóng gói vào handle sở hữu instance
          Handle.Release/Dispose: idempotent; từ thread khác thì đăng việc giải phóng lên main thread
Bộ nhớ    IUnityAssetMemory.UnloadUnusedAssetsAsync (gọi khi màn hình đang che); UnityLowMemoryAssetUnloader khi hệ điều hành cảnh báo thiếu bộ nhớ (tối đa 30 giây một lần)
Chẩn đoán IUnityResourceDiagnostics: số handle asset và instance đang giữ (phát hiện rò)
Dùng bởi  Audio (clip), Pooling (instance), Game (Gameplay route, Menu, Settings popup)
```

Kiểm từng bước: mỗi handle có chủ (bên gọi), có đường lỗi và hủy (giải phóng khi hủy sau khi tải xong); không có bước nào thiếu chủ. Luồng ổn.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IResourceService`, `ResourceService` | Cổng công khai; kiểm key, kiểm kết quả loader | Ổn, mỏng (50 dòng) |
| `IResourceLoader` | Nền tảng tải asset, **chữ ký trùng `IResourceService`** | Ổn: là điểm thay nền (Addressables, Resources, bundle riêng); service thêm kiểm tra |
| `IResourceHandle`, `IResourceHandle<T>` | Sở hữu một asset; `Value` ném khi đã giải phóng | Ổn |
| `UnityAddressableResourceLoader`, `UnityResourceHandle`, `UnityOwnedHandle` | Cài đặt Addressables | Ổn theo cấu trúc |
| `IUnityResourceService`, `UnityResourceService` | Dựng prefab trên main thread | Ổn, **có hai họ API** (mục A2) |
| `IUnityResourceInstanceHandle`, `UnityResourceInstanceHandle` | Sở hữu GameObject | Ổn |
| `IUnityAssetMemory`, `UnityAssetMemory`, `UnityLowMemoryAssetUnloader` | Gỡ asset không dùng | Ổn |
| `IUnityResourceDiagnostics`, `UnityResourceDiagnostics` | Đếm handle đang giữ | Ổn |
| `UnityResourceModule`, `ResourceModule`, `UnityResourceCompositionValidator`, `UnityResourceServiceExtensions` | Đăng ký | Ổn; hai module chồng nhau mỏng, thiếu bảo vệ đăng ký trùng |
| `ResourceAddressAttribute` + Editor (`ResourceAddressPropertyDrawer`, `Picker`, `EditorUtility`) | Chọn địa chỉ trong Inspector | Phạm vi đủ |

Không có lớp thừa hoàn toàn, không có lớp sai chỗ.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: tải và giữ asset an toàn theo địa chỉ, giải phóng đúng lúc, không rò.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Tải theo khóa có hủy, handle sở hữu, idempotent | Ngay | Có | Đủ |
| Dựng prefab có handle sở hữu | Ngay | `InstantiateHandleAsync` | Đủ |
| Giải phóng từ thread khác | Ngay | Đăng lên main thread | Đủ |
| Đếm handle để bắt rò | Ngay | Diagnostics | Đủ |
| **Hỏi khóa có tồn tại không** (kiểm địa chỉ trước khi tải, báo lỗi dễ hiểu) | Ngay | Không có; địa chỉ sai chỉ lộ lỗi Addressables khi tải | **Thiếu nhẹ.** Thêm `ExistsAsync(key)` hoặc `TryGetLocation`, giúp validator lúc khởi động và thông báo lỗi tốt hơn; không đổi luồng |
| Tải theo nhãn hoặc nhiều khóa một lượt | Sau | Chỉ một khóa | Chưa cần; thêm phương thức mới được |
| Tải scene qua Addressables | Sau | Thuộc module Scene | Đúng chỗ |
| Tải trước và tiến độ, tải bản cập nhật nội dung từ xa | Sau | Không | Chưa cần; là một khả năng riêng (catalog, tải xuống) có thể là module sau, không đổi hợp đồng handle |
| Dựng instance không phải GameObject (ScriptableObject nhân bản, v.v.) | Sau | Chỉ GameObject | Chưa cần |
| Nguồn không phải Addressables (Resources, file) | Sau | `IResourceLoader` thay được | Điểm mở rộng đã có |

Điểm mở rộng, test, thêm không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | `IResourceLoader` thay nền; chữ ký handle ổn định |
| C5 Thay thế khi test | Đạt | Domain test bằng loader giả; Audio/Pooling/Game dựng bản giả của `IResourceService` |
| C6 Thêm không đổi luồng | Đạt | Các khả năng "Sau" thêm bằng phương thức mới |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Domain không phụ thuộc Unity; handle idempotent; hủy sau khi tải thì giải phóng | Giữ |
| A2 | **Cần quyết** | `IUnityResourceService` còn `InstantiateAsync` và `ReleaseInstance` ("để chuyển đổi code cũ"). Mã production của repo **không gọi** chúng (chỉ còn bốn bản giả trong test cài đặt chúng). Hai cách làm cùng một việc, và cách cũ cho phép tách instance khỏi thao tác phải giải phóng | Xem mục 8 |
| A3 | Nhẹ | `UnityResourceService.InstantiateInternalAsync` và `InstantiateHandleInternalAsync` lặp phần khởi tạo và dọn lỗi; sẽ gọn lại nếu A2 được chốt | Làm cùng A2 |
| A4 | Nhẹ | `ResourceModule`/`UnityResourceModule` chưa có bảo vệ đăng ký trùng | Thêm cho nhất quán |
| A5 | **Cần xem xét** | `UnityResourceModule` phụ thuộc UniTask và Addressables; README ghi rõ yêu cầu. Quyết định pin UniTask còn mở | Gộp vào quyết định UniTask chung |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Chưa kiểm** | Drawer/picker chọn địa chỉ, tìm kiếm, kiểm lại trước khi ghi | Mở Editor, thử với trường có tiền tố và kiểu asset khác nhau |
| E2 | Đạt theo README | Không tạo entry Addressables (tránh gây tác dụng phụ), Undo cho nhiều đối tượng, cache theo sự kiện | Giữ |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt một phần | Có test domain (178), drawer (201), low-memory (76), Unity service (137). Tệp `UnityResourceServiceTests` (137 dòng) khá nhỏ cho đường hủy/giải phóng chéo thread; chưa mở nên chưa kết luận độ phủ |
| Q2 | Đạt | Không file nào vượt 500 (lớn nhất 433) |
| Q3 | Đạt một phần | README rõ về sở hữu, bộ nhớ, hủy. Thiếu ví dụ mã ngắn cho `LoadAsync` và `InstantiateHandleAsync` kèm giải phóng |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. Chốt A2 (mục 8). Nếu bỏ API cũ: xóa hai phương thức, dọn bản giả trong 4 test, gộp phần lặp trong `UnityResourceService`, cập nhật README.
2. `ExistsAsync(key)` (hoặc tương đương) trên `IResourceService` và loader; test với loader giả; dùng trong thông báo lỗi tải khóa không tồn tại.
3. Rà test đường hủy và giải phóng chéo thread của `UnityResourceService`; bổ sung nếu thiếu.
4. README: ví dụ mã ngắn.
5. Bảo vệ đăng ký trùng cho hai module.

## 8. Cần bạn quyết định

- `InstantiateAsync` và `ReleaseInstance` (API cũ): xóa hay giữ? Đây là API công khai trùng với `InstantiateHandleAsync` và không có nơi gọi trong repo. Đề xuất: **xóa** (template mới không có code cũ cần chuyển đổi); nếu giữ thì đánh dấu `[Obsolete]`.
- Thêm `ExistsAsync(key)` vào `IResourceService` và `IResourceLoader`? Đề xuất: **thêm**; mọi bản cài `IResourceLoader` ngoài repo phải thêm thành viên mới.
