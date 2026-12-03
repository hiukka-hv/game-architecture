# Phiếu audit: IAP

Ngày: 2026-12-03. Phạm vi: `Modules/IAP` (Runtime/Domain 25 file, Runtime/Unity 20 file, Editor 20+ file, Tests 10 file; 14287 dòng gồm 4973 dòng test). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (mục Ownership, Validation boundary), `IIAPService`, `IAPService.Purchases.cs` (toàn bộ, 600 dòng: mua, nhận đơn, xử lý, xác nhận, hoàn tất yêu cầu). Chỉ lướt cấu trúc/kích thước: `IAPService.cs` (421), `IAPService.Initialization.cs`, `UnityIAPStore` (+Orders/Products/Fetching/Confirmation/Support), `UnityIAPModule`, catalog/config, Editor (Manager, catalog editor, product drawer/picker, simulation), test. Provider thật là Unity IAP v5 (`StoreController`) nên không kiểm được sandbox/thiết bị ở đây.

## 1. Luồng xuyên lớp (C3)

```
Soạn      IAPCatalog (+ entry) / IAPConfiguration; Manager window, picker ID sản phẩm; mô phỏng mua trong Editor
Dựng      UnityIAPModule -> IAPService(store, processor, verifier?) ; store = UnityIAPStore (StoreController)
Khởi tạo  InitializeAsync: kết nối store, nạp chi tiết sản phẩm, nhận đơn chưa xử lý -> trạng thái Ready/Degraded
Mua       PurchaseAsync(productId): kiểm sẵn sàng + sản phẩm có sẵn + mỗi sản phẩm một yêu cầu; store.Purchase; chờ kết quả (có thể hết hạn chờ -> Deferred)
Đơn       store báo đơn -> HandleOrderDiscovered -> ghi pending -> ProcessOrderAsync
          (xác minh máy chủ tùy chọn) -> processor của Game cấp quyền, idempotent -> Fulfilled mới Confirm với store
Lỗi       Deferred/Rejected/hủy/lỗi xác nhận để đơn pending; RetryPendingAsync xử lý lại
Khôi phục RestoreAsync: store phát lại đơn cũ, đi cùng đường xử lý đơn
```

Kiểm từng bước: mỗi trạng thái có chủ; đơn chỉ được xác nhận sau khi cấp quyền (`Fulfilled`) xong; lỗi mơ hồ luôn thành `Deferred` (giữ đơn) thay vì mất đơn; đơn trùng danh tính khác nhau bị đánh dấu xung đột (`IAPOrderIdentity.ConflictMessage`); dispose dừng ghi trạng thái sau cùng. **Không bước nào thiếu chủ.** Đây là máy trạng thái phức tạp nhất của repo và được thiết kế thận trọng (fail-closed).

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IIAPService`, `IIAPStore`, `IIAPPurchaseProcessor`, `IIAPPurchaseVerifier`, `IIAPProductCatalog` + DTO/enum | Hợp đồng và giá trị bất biến | Ổn |
| `IAPService` + Initialization + Purchases (421/162/600) | Điều phối mua, đơn, xử lý, snapshot | Ổn về thiết kế; `Purchases.cs` 600 dòng vượt 500 (I1) |
| `IAPOrderIdentity`, `IAPOrderOutcome`, `IAPVerifyingPurchaseProcessor` | Nhận dạng đơn, kết quả, bọc xác minh | Ổn |
| `UnityIAPStore` + 5 partial (461/461/315/…) | Adapter `StoreController` | Ổn theo cấu trúc; `UnityIAPStore.cs` và `.Orders.cs` sát 500 |
| `UnityIAPModule` (234), `IAPCatalog`, `IAPConfiguration`, `IAPEditorPurchaseSimulation` | Dựng, dữ liệu tác giả, mô phỏng | Ổn |
| Editor (Manager, catalog editor, utility 459, asset creator 403 + Generation, product list GUI 468) | Công cụ tác giả | Ổn; vài file sát 500 |

Không có lớp thừa.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: bán sản phẩm và cấp quyền đúng một lần, không mất đơn khi app/hệ thống/mạng gián đoạn.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Mua, khôi phục, đơn pending, xác nhận sau cấp quyền, thử lại | Ngay | Có | Đủ |
| Xác minh biên lai phía máy chủ (tùy chọn) | Ngay | Có (`IIAPPurchaseVerifier`, factory asset) | Đủ |
| Sản phẩm: consumable/non-consumable/subscription, giá địa phương | Ngay | `IAPProductType`, snapshot sản phẩm | Đủ (nên đối chiếu subscription ở đợt thiết bị) |
| Mô phỏng mua trong Editor, fail-closed | Ngay | Có | Đủ |
| Thử lại tự động đơn pending | Ngay | Chỉ khi gọi `RetryPendingAsync`; Game gọi lúc khởi động/quay lại | Đủ, ghi README thời điểm nên gọi |
| Theo dõi hoàn tiền/thu hồi, sửa đổi gói thuê bao từ xa | Sau | Không | Chưa cần; thuộc backend + provider |
| Analytics doanh thu | Sau | Không trong module; Game làm | Đúng ranh giới |
| Ghi log | Ngay | Không có `ILogService` hay `Debug`; lỗi nằm trong `Message`/`LastError` | Đủ, nhưng xem I3 |

C4/C5/C6: **Đạt**. Store/processor/verifier thay được; 2633 dòng test hợp đồng dùng store giả.

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| I1 | **Cần sửa** | `IAPService.Purchases.cs` 600 dòng; `IAPServiceContractTests.cs` **2633 dòng** (gấp 5 lần giới hạn); `IAPEditorWorkflowTests.cs` 563 | Tách `Purchases` thành `.Purchases` (mua/chờ), `.Orders` (nhận/xử lý/hoàn tất) giữ nguyên logic; tách test hợp đồng theo nhóm (khởi tạo, mua, đơn pending, khôi phục, xác minh, dispose) bằng partial hoặc file riêng |
| I2 | **Cần sửa** | README mục "Validation boundary" chứa mã yêu cầu, hash nguồn và số test của các "Campaign" cũ (5C1/5C2/5C3); chúng sẽ lệch ngay khi sửa mã, và người dùng template không hiểu "Campaign" | Thay bằng mô tả hiện trạng kiểm chứng (số test đang chạy, phần chưa kiểm: sandbox cửa hàng, biên lai thật, thiết bị); bỏ hash/ID |
| I3 | Nhẹ | Lỗi store/processor chuyển thành `Deferred` + `Message`, nhưng không có log nào ở đường xử lý đơn; khó chẩn đoán đơn kẹt trong build thật | Cho `IAPService` nhận `ILogService` tùy chọn và ghi Warning/Error cho: lỗi processor/xác nhận, đơn xung đột, đơn Rejected. Không đổi hành vi |
| I4 | Nhẹ | `_orderRequestOwners.ContainsValue` quét tuyến tính (nhỏ, hợp lý) | Giữ |
| I5 | Nhẹ | README 464 dòng, chỉ 2 khối mã (`Runtime usage`); thiếu ví dụ dựng module + processor + xử lý `PurchaseAsync` theo từng `IAPPurchaseStatus` | Thêm bảng trạng thái và ví dụ ngắn |
| I6 | **Cần quyết** | Hết hạn chờ mua (`_purchaseWaitTimeout`) trả `Deferred` dù đơn vẫn đang xử lý nền, rồi `PurchaseCompleted` bắn sau; Game phải xử lý hai nguồn kết quả | Giữ hành vi (an toàn), ghi README: nghe `PurchaseCompleted` làm nguồn sự thật |
| I7 | Chưa kiểm | `UnityIAPStore*` (Unity IAP v5), mua thật, biên lai, khôi phục thiết bị | Ghi "chưa kiểm trên thiết bị/sandbox" |

## 5. Editor

Có Manager window, catalog editor, picker ID, tạo asset triển khai (sinh mã fail-closed), mô phỏng mua với presenter/view. README mô tả rõ. **Chưa kiểm giao diện thật**. Nhiều file 400–470 dòng, chưa vượt 500.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | 4973 dòng test (hợp đồng dịch vụ, xác minh, giá trị, cấu hình, composition, workflow Editor, picker) |
| Q2 | **Cần sửa** | Purchases 600, test 2633/563 |
| Q3 | Đạt một phần | README đầy đủ về sở hữu và luồng khởi động; phần kiểm chứng lệch (I2), thiếu ví dụ trạng thái (I5) |

## 7. Đề xuất sửa

1. I1: tách `Purchases` và tách file test hợp đồng; build + chạy toàn bộ `UnityArchitect.IAP.Tests` (kỳ vọng số ca không đổi).
2. I2, I5, I6: README.
3. I3: `ILogService` tùy chọn cho `IAPService` (qua `UnityIAPModule`), ghi log ở các đường lỗi; thêm test với log giả.

## 8. Cần bạn quyết định

- **I3**: chấp nhận thêm `ILogService` tùy chọn vào `IAPService`? Đề xuất **có** (đơn kẹt là tình huống người dùng thật báo, cần dấu vết).
- Các mục còn lại là tái cấu trúc/ghi tài liệu, không đổi API.
