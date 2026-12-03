# Phiếu audit: RemoteConfig (phần module lõi)

Ngày: 2026-12-03. Phạm vi: `Modules/RemoteConfig` (Runtime/Domain 11 file, Runtime/Unity 6 file, Editor 8 file, Tests 3 file; 6720 dòng gồm provider Firebase). Provider Firebase đã audit riêng ở `RemoteConfigFirebase.md` (Đợt 4). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (đủ), `IRemoteConfigService`, `RemoteConfigService` (+Cache, +Overrides). Chỉ lướt cấu trúc/kích thước: `RemoteConfigValue`, `RemoteConfigSnapshot`, `RemoteConfigConfig/Entry/ProviderKeyMap`, `UnityRemoteConfigModule`, `RemoteConfigVariableApplier`, Editor (Manager window 5 partial, key drawer, key cache, config editor), test.

## 1. Luồng xuyên lớp (C3)

```
Soạn      RemoteConfigConfig (mục khai báo: khóa logic, kiểu, mặc định, khóa riêng theo nền tảng, Variable đầu ra, nguồn, cache)
          Manager window / key drawer [RemoteConfigKey] / config Inspector
Dựng      UnityRemoteConfigModule -> RemoteConfigService(defaults, source?, applier?, cache)
Làm mới   RefreshAsync (tuần tự, cổng): nạp cache một lần -> fetch nguồn -> đối chiếu schema mặc định -> ghi cache -> commit một điểm
Commit    base snapshot + override -> Current/LastError -> applier ghi Variable (main thread) -> Changed nếu giá trị đổi
Đọc       IRemoteConfigService.Current (bất biến) + getter có kiểu; Variable cho giao diện
Override  IRemoteConfigOverrides.SetOverrideAsync/ClearOverrideAsync (Debug/QA), cùng cổng, commit lại
```

Kiểm từng bước: mỗi bước có chủ; hủy chỉ trước commit, sau khi ghi cache xong thì commit dù bị hủy (nhất quán bộ nhớ và tệp); lỗi nhà cung cấp commit fallback rồi ném; lỗi ghi cache không làm mất giá trị từ xa; lỗi applier được ghi vào `LastError` và ném. **Không bước nào thiếu chủ.**

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IRemoteConfigService`, `IRemoteConfigSource`, `IRemoteConfigSnapshotApplier`, `IRemoteConfigOverrides`, snapshot/value/payload/extension | Hợp đồng, giá trị có kiểu bất biến | Ổn |
| `RemoteConfigService` + Cache + Overrides (378/182/70) | Giao dịch làm mới, cache, override | Ổn |
| `RemoteConfigModule`, `RemoteConfigServiceCollectionExtensions` | Đăng ký, cache tùy chọn không kéo `SaveModule` | Ổn |
| `UnityRemoteConfigModule`, `RemoteConfigConfig`, `RemoteConfigEntry`, `RemoteConfigProviderKeyMap`, `RemoteConfigVariableApplier` | Cấu hình Unity, Variable đầu ra | Ổn theo cấu trúc |
| Editor (Manager 523 + 4 partial, KeyCache 367, KeyDrawer 322, ConfigEditor 280) | Công cụ tác giả | Manager window vượt 500 (R4) |
| Provider Firebase | Đã audit ở Đợt 4 | Xem `RemoteConfigFirebase.md` |

Không có lớp thừa.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: đổi giá trị cấu hình của game từ xa an toàn, với giá trị mặc định đáng tin khi mất mạng.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Mặc định, cache, từ xa theo thứ tự ưu tiên; schema kiểu cố định | Ngay | Có | Đủ |
| Làm mới tuần tự, hủy, đóng an toàn | Ngay | Có | Đủ |
| Override cho QA/debug | Ngay | Có (`IRemoteConfigOverrides`) | Đủ |
| Đẩy vào Variable cho giao diện | Ngay | Có | Đủ |
| Thông báo đổi | Ngay | `Changed` qua `SafeEventInvoker`; nói rõ không đảm bảo luồng chính | Đủ |
| Làm mới định kỳ/khi quay lại app | Sau | Không; GameFlow gọi một lần khi khởi động | Chưa cần; Game gọi `RefreshAsync` khi cần |
| A/B testing, phân nhóm người dùng, điều kiện | Sau | Không; thuộc backend (Firebase) | Chưa cần |
| Nguồn thứ hai (HTTP/JSON riêng) | Sau | `IRemoteConfigSource` cắm được | Đủ |
| Trang Runtime Debug | Sau | Không; README ghi không bắt buộc | Chưa cần |

C4/C5/C6: **Đạt**. Test dùng nguồn/applier/save giả.

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| R1 | Nhẹ | `RemoteConfigService.cs` chứa `[assembly: InternalsVisibleTo("...RemoteConfig.Tests")]` giữa file lớp; các module sửa gần đây (Firebase, MAX) đặt trong `AssemblyInfo.cs` | Chuyển sang `Runtime/AssemblyInfo.cs` cho nhất quán (không đổi hành vi) |
| R2 | Nhẹ | Khi applier lỗi, `Current` đã đổi nhưng `Changed` không bắn (cố ý, `_lastNotifiedSnapshot` giữ cũ) nên người nghe chỉ biết ở lần đổi sau | Ghi README ("Changed không bắn khi applier lỗi; đọc `LastError`/`Current`") |
| R3 | Nhẹ | Lỗi người nghe `Changed` đi qua `SafeEventInvoker` mặc định: đúng | Giữ |
| R4 | **Cần sửa** | `RemoteConfigManagerWindow.cs` 523 dòng; test `RemoteConfigServiceTests.cs` 878 dòng; `RemoteConfigConfigTests.cs` 455 | Tách window thêm một partial; tách test service theo nhóm (làm mới/hủy, cache, override, đóng) |
| R5 | Nhẹ | README có một ví dụ đọc giá trị; thiếu ví dụ dựng module, làm mới ở GameFlow, override, nghe `Changed` | Thêm ví dụ ngắn |
| R6 | Ổn | `CommitSnapshotAsync` đặt trạng thái dưới khóa, applier gọi ngoài khóa, `_lastNotifiedSnapshot` chỉ đổi dưới `_refreshGate` | Giữ |
| R7 | Chưa kiểm | Đường Unity (`UnityRemoteConfigModule`, applier lên main thread, `RemoteConfigConfig.Validate`) chỉ lướt cấu trúc | Đọc thân trước khi sửa; không có dấu hiệu lỗi |

## 5. Editor

Manager window (thiết lập, danh sách tìm kiếm, chi tiết, bản nháp, provider), key drawer/cache, config Inspector điều hướng sang Manager. README mô tả chặn khi Play/compile, không quét project khi repaint. **Chưa kiểm giao diện thật** (lượt Editor có giao diện). Kích thước: R4.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Test service (878), config (455), save key asset (143); Firebase có test riêng |
| Q2 | **Cần sửa** | Manager window 523; test 878 |
| Q3 | Đạt một phần | README sâu về giao dịch; ví dụ thiếu (R5), ghi chú R2 |

## 7. Đề xuất sửa

1. R4: tách Manager window; tách `RemoteConfigServiceTests` thành partial/file theo nhóm; build + chạy `UnityArchitect.RemoteConfig.Tests`.
2. R1: chuyển `InternalsVisibleTo` sang `AssemblyInfo.cs`.
3. R5, R2: README.
4. R7: đọc thân các lớp Unity trước, báo lại nếu có lỗi.

## 8. Cần bạn quyết định

Không có quyết định kiến trúc; chỉ chờ bạn duyệt các sửa nhỏ trên.
