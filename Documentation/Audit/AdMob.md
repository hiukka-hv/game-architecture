# Phiếu audit: Advertising – AdMob (P1)

Ngày: 2026-12-03. Phạm vi: `Modules/Advertising/Providers/AdMob` (30 file Runtime ~2700 dòng, 2 Editor, Tests). Tài liệu provider nằm trong `Modules/Advertising/README.md`, không có README riêng. Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `AdMobAdvertisingGateway` (chính), `.Loading`, `.Operations` (tới `UpdateNativeOverlay`), cấu trúc `GoogleUmpAdvertisingConsentService`. Chỉ lướt: `.Events`, `AdMobUnityMainThread`, các asset/placement, Editor, test.

## 1. Luồng (C3)

```
Cấu hình  AdMobAdvertisingProviderFactoryAsset: placement + ad unit Android/iOS + retry + vị trí
Khởi tạo  Gateway.InitializeAsync (một lần, chia sẻ task): dựng placement -> MobileAds.Initialize trên main thread
          -> nếu sở hữu consent: CanRequestAds + ConsentStatus (UMP) -> Snapshot; chưa có consent = degraded, không tải
Tải       PreloadAsync: một TCS cho mỗi placement, LoadGeneration chống kết quả muộn; thất bại -> backoff -> thử lại
Hiện      ShowAsync: preload nếu chưa sẵn -> một chỗ toàn màn hình (_pendingShow) -> ShowMainThread; kết quả qua sự kiện SDK
Hiển thị  SetDisplayVisible/DestroyDisplay/UpdateNativeOverlay cho banner, MREC, native
Đóng      Dispose: hủy lifetime, hoàn tất show/load treo bằng Failed, hủy quảng cáo trên main thread
```
Mỗi bước có chủ; kết quả muộn bị loại bằng generation. Luồng ổn.

## 2. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | `GoogleUmpAdvertisingConsentService` nuốt mọi lỗi người nghe bằng `catch {}` (dòng ~197), trong khi Core đã có `SafeEventInvoker` (gateway đã dùng) | Dùng `SafeEventInvoker` để lỗi người nghe được báo |
| A2 | Nhẹ | Năm hàm `Handle*Loaded` (interstitial, rewarded, rewarded interstitial, app open, native) lặp cùng khung (null/lỗi, `AcceptLoaded`, thay ad cũ, đăng ký sự kiện, `CompleteLoad`) | Gom khung chung; chỉ phần gán và đăng ký sự kiện khác nhau |
| A3 | Nhẹ | `Dispose` gọi `_lifetime.Dispose()` rồi các tác vụ nền (`RetryLoadAsync`, `ObservePreloadAsync`) còn có thể đọc `_lifetime.Token` (ném `ObjectDisposedException` trên token đã dispose) | Chỉ `Cancel()`, không `Dispose()` (CTS không giữ tài nguyên không quản lý ở đây), hoặc lấy token vào biến lúc khởi tạo |
| A4 | **Cần xem xét** | `ShowAsync` hủy giữa lúc gọi `ShowMainThread`: `catch (Exception)` coi như thất bại hiển thị, hủy ad và đặt lại tải | Phân biệt hủy của người gọi với lỗi SDK (không hủy ad khi người gọi chỉ hủy chờ) |
| A5 | Nhẹ | Gateway không dùng `ILogService`; lỗi đi qua `FailureReported` | Giữ: Advertising có kênh lỗi riêng; ghi vào README |
| A6 | Ổn | Generation chống kết quả muộn, một chỗ toàn màn hình, idempotent đóng | Giữ |
| Q1 | Chưa kiểm | Tests: 102 dòng ở `Tests` là test quy tắc/consent; **gateway (SDK static) chưa có test**. Cần khảo sát trước khi quyết có tách seam như P6 | Hỏi sau khi đọc test |
| Q2 | Đạt | File lớn nhất 441 | - |

## 3. Chức năng (C2)
Đủ cho banner, MREC, interstitial, rewarded, rewarded interstitial, app open, native (Android), UMP, retry. Thiếu/để sau: mediation, thanh toán test device cấu hình trong asset (cần xác nhận), tải đồng thời nhiều placement toàn màn hình (cố ý một).

## 4. Cần bạn quyết định
- A4: đổi hành vi hủy trong `ShowAsync`? Đề xuất: **có**.
- Q1: thêm seam để test gateway như P6? Đề xuất: **chỉ nếu đọc `.Events`/test cho thấy chưa phủ** (làm ở lượt sửa).

## 5. Kết quả sửa (2026-12-03)
- A1 xong: `GoogleUmpAdvertisingConsentService.Publish` dùng `SafeEventInvoker`.
- A4 xong: `ShowAsync` khi bị hủy trước lúc đăng lên main thread thì giải phóng chỗ toàn màn hình, giữ ad đã tải (`ReleaseUnstartedShow`), rồi ném hủy; lỗi SDK vẫn đi qua `FailShowAsync`. Lý do an toàn: `AdMobUnityMainThread.RunAsync` bỏ qua hành động khi đã hủy.
- **Chưa biên dịch, chưa test**: dự án chưa cài Google Mobile Ads SDK (define `UNITYARCHITECT_ADMOB` tắt, Unity không sinh csproj), nên mã AdMob không được build trong repo này. Hai sửa trên chỉ qua đọc mã; cần build và chạy test khi có SDK.
- Chưa làm theo quyết định: A2 (gom `Handle*Loaded`), A3 (không `Dispose` CTS), Q1 (seam test) — A2/A3 để sau vì không thể biên dịch; xem lại khi có SDK.
- Khác biệt giữa provider (ghi nhận, chưa đổi): `ShowAsync` của AdMob tự preload và chờ; của MAX trả `NotReady` và bắt đầu tải nền. Khởi tạo SDK thất bại: AdMob ném, MAX ở trạng thái degraded không ném.
