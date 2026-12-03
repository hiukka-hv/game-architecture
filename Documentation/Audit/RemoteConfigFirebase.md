# Phiếu audit: RemoteConfig – Firebase (P4)

Ngày: 2026-12-03. Phạm vi: `Modules/RemoteConfig/Providers/Firebase` (Runtime 3 file ~310, Editor 2 file ~140, Tests 96). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `FirebaseRemoteConfigSource`, `FirebaseRemoteConfigFetchPolicy`. Chỉ lướt: Asset, Editor, test.

## 1. Luồng (C3)
`FetchAsync`: `FirebaseRuntime.InitializeAsync` (P7) -> main thread -> `ConfigSettings` (timeout, khoảng tối thiểu) -> `SetDefaults` -> `FetchAndActivate` -> kiểm `LastFetchStatus` -> đọc từng khóa theo kiểu mong đợi, báo tên khóa khi chuyển kiểu lỗi -> `RemoteConfigPayload(values, fetchedAtUtc)`. Hủy qua `WaitForCallerAsync` và `ObserveFault` (không bỏ lỗi task bị bỏ rơi). Luồng ổn.

## 2. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần sửa** | Không có README riêng và README module RemoteConfig chưa chắc nêu chính sách fetch (`Production/Development/Custom`) | Thêm README ngắn: cài đặt, chính sách fetch, giới hạn throttle Firebase, ví dụ |
| A2 | **Cần xem xét** | Khóa chưa có giá trị từ server vẫn trả giá trị mặc định (Firebase `GetValue` trả mặc định) mà payload không đánh dấu nguồn (`Source`) | Hỏi: có cần phân biệt "từ server" và "mặc định" không (ảnh hưởng chẩn đoán); đề xuất **chưa** làm |
| A3 | Nhẹ | `ConfigSettings` được đặt lại mỗi lần `FetchAsync` | Giữ (an toàn, rẻ) |
| Q1 | **Cần sửa** | Source (SDK-bound) chưa có test; test hiện có chỉ cho asset (96 dòng) | Cân nhắc seam như P6; vì Firebase RC API là instance (`FirebaseRemoteConfig.DefaultInstance`) khó giả; đề xuất: test phần thuần túy (chuyển kiểu `ReadValue`/`ToFirebaseValue`, `ToMilliseconds`) bằng cách đưa chúng sang lớp nội bộ không phụ thuộc SDK nếu có thể, nếu không thì ghi "chỉ kiểm bằng sandbox" |

## 3. Cần bạn quyết định
- A2: giữ nguyên (không đánh dấu nguồn)? Đề xuất: **giữ**.
- Q1: chấp nhận phạm vi test như trên? Đề xuất: **có**.

## 4. Kết quả sửa (2026-12-03)
- A1 rút lại: README module `RemoteConfig` đã có mục "Firebase provider" (3 chính sách fetch, giới hạn timeout, cài đặt, validate build); không cần README riêng.
- Q1: `ToFirebaseValue` và `ToMilliseconds` thành `internal`, thêm `AssemblyInfo.cs` (IVT) và `FirebaseRemoteConfigSourceConversionTests` (4 ca: chuyển kiểu, mili giây, từ chối âm, đối số hàm dựng). RemoteConfig.Firebase.Tests 10/10. `ReadValue` (nhận `ConfigValue` của SDK) vẫn chỉ kiểm bằng sandbox.
