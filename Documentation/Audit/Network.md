# Phiếu audit: Network

Ngày: 2026-12-03. Phạm vi: `Modules/Network` (Runtime/Domain 11 file, Runtime/Unity 11 file, Editor 1, Tests 5; 2071 dòng). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: toàn bộ mã Runtime (RetryExecutor, RetryOptions, UnityConnectivityMonitor + Probing + Scheduling, UnityWebRequestConnectivityProbe, UnityNetworkStatus, hai Module, extensions, Config, ProbeOptions), `UnityNetworkConfigEditor`, README. Chưa đọc kỹ thân test (chỉ kích thước).

## 1. Luồng xuyên lớp (C3)

```
Cấu hình   UnityNetworkConfig (mode Disabled | LocalInterface | BackendConnectivity) -> Validate()
Dựng       UnityNetworkModule(config?) -> NetworkModule (Retry) + UnityNetworkStatus (+ probe + monitor khi BackendConnectivity)
Giao diện  UnityNetworkStatus: đọc Application.internetReachability theo chu kỳ Updated + khi focus/pause -> Changed
Kết nối    UnityConnectivityMonitor: probe UnityWebRequest tới endpoint, trạng thái Unknown/Checking/Online/...,
           lùi mũ khi probe lỗi (tối đa 60 s), probe lại khi mạng đổi hoặc app trở lại
Thử lại    IRetryExecutor.ExecuteAsync(op, RetryOptions): lùi mũ + jitter, phân loại lỗi do người gọi
```

Kiểm từng bước: mỗi bước có chủ; một probe dùng chung cho mọi người gọi (`_activeProbe`), hủy của người gọi không hủy probe chung; Dispose hủy probe và hoàn tất TCS; kết quả về luồng chính qua dispatcher, dispatcher dừng thì hoàn tất bằng lỗi/hủy rõ ràng. **Không bước nào thiếu chủ.**

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `INetworkStatus`, `IConnectivityMonitor`, `IConnectivityProbe`, `IRetryExecutor`, snapshot/options/enum | Hợp đồng và dữ liệu | Ổn, nhỏ |
| `RetryExecutor` (110) | Vòng thử lại, lùi mũ, jitter | Ổn |
| `RetryOptions` | Chính sách kiểm tra đầy đủ khi dựng | Ổn |
| `UnityNetworkStatus` (121) | Đọc kiểu kết nối của Unity | Ổn (N1) |
| `UnityConnectivityMonitor` + 2 partial (208/219/126) | Trạng thái kết nối, probe dùng chung, lịch | Ổn (N1) |
| `UnityWebRequestConnectivityProbe` (241) | Một request, phân loại phản hồi | Ổn, nhưng không có test (N3) |
| `UnityNetworkModule`, `UnityConnectivityModule`, extensions | Đăng ký DI theo chế độ | Ổn (N4) |
| `UnityNetworkConfig` + `UnityNetworkConfigEditor` | Dữ liệu và Inspector có kiểm tra | Ổn |

Không có lớp thừa hay sai chỗ.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: biết máy có mạng và dịch vụ có với tới được không, và thử lại việc thoáng qua một cách có kiểm soát.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Kiểu kết nối cục bộ, sự kiện đổi | Ngay | Có | Đủ |
| Probe tới backend, lùi mũ khi lỗi, nhận biết captive portal (phản hồi không như kỳ vọng) | Ngay | Có | Đủ |
| Thử lại có lùi mũ, jitter, hủy | Ngay | Có | Đủ |
| Dùng probe/retry thật trong module khác (Remote Config, Cloud Save, IAP) | Ngay | `IRetryExecutor` chỉ Game debug page tham chiếu; các module mạng khác tự có cơ chế riêng | Ghi README cách các module nên dùng chung; không ép thay |
| Nhiều endpoint, ưu tiên dự phòng | Sau | Không | Chưa cần |
| Circuit breaker, giới hạn tốc độ | Sau | Không | Chưa cần; thêm sau là lớp bọc quanh `IRetryExecutor` |
| Đo băng thông, độ trễ | Sau | Không | Chưa cần |
| Ghi log lỗi probe | Ngay | Không; lỗi nằm trong `Snapshot.Detail` | Đủ, xem N1 |

C4/C5/C6: **Đạt**. Probe, status, retry đều là interface; monitor test được với probe và lifecycle giả (đã có `UnityConnectivityMonitorTests`).

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| N1 | Nhẹ | `UnityNetworkStatus.Refresh` và `UnityConnectivityMonitor.Publish` gọi `InvokeSafely(..., null, UnityEngine.Debug.LogException)`: truyền thẳng `Debug.LogException` thay vì dùng `SafeEventInvoker.DefaultErrorReporter` (Bootstrap đã gán, và các module đã sửa dùng reporter chung) | Đổi sang overload không `onError`, để lỗi người nghe đi qua reporter chung như các module khác. Không đổi hành vi khi Bootstrap đã gán |
| N2 | Nhẹ | `RetryExecutor`: nếu `ShouldRetry` ném, ngoại lệ của classifier thay thế lỗi gốc | Giữ; ghi README (classifier không được ném) |
| N3 | **Cần sửa** | `UnityWebRequestConnectivityProbe.ClassifyResponse` (phân loại Online/InternetUnreachable/ServiceUnavailable/UnexpectedResponse/Failed) là logic quyết định, nhưng không test được vì gọi thẳng `UnityWebRequest`. Test hiện có: retry, monitor (probe giả), backoff, config | Tách phần phân loại thành hàm tĩnh nhận `(result, responseCode, error, expected)` internal và test các nhánh. Không test request thật |
| N4 | Nhẹ | `UnityNetworkModule`, `UnityConnectivityModule` không có bảo vệ đăng ký trùng; `UnityConnectivityModule` và `UnityNetworkModule` (mode Backend) cùng gọi `AddUnityConnectivity` nên dùng cả hai sẽ đăng ký hai lần | Kiểm tra cách module khác chống trùng; thêm bảo vệ cho nhất quán (hỏi nếu API khác nhau) |
| N5 | Ổn | Dependencies của `UnityNetworkModule` thay đổi theo mode (Disabled không phụ thuộc gì) | Giữ, README đã ghi |
| N6 | Nhẹ | `UnityNetworkStatus` chưa có test (poll, focus, pause, Changed) | Thêm test với `IUnityLifecycle` giả; `Application.internetReachability` chưa tiêm được, chỉ kiểm vòng đăng ký/hủy |

## 5. Editor

`UnityNetworkConfigEditor` 145 dòng: chọn mode, hiện trường theo mode, nút Validate, `IsAuthoringBusy` khóa khi compile. Nhất quán với `EditorUiLayout` chung. **Đạt**; xem Inspector thật trong lượt Editor có giao diện.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt một phần | Có test retry, monitor, backoff, config, service; thiếu probe (N3), status (N6) |
| Q2 | Đạt | Không file nào vượt 500 (lớn nhất 241) |
| Q3 | Đạt | README 130 dòng, 8 khối mã, mô tả mode/probe/retry; thêm mục lỗi người nghe và ví dụ dùng chung (N2) |

## 7. Đề xuất sửa

1. N1: bỏ `UnityEngine.Debug.LogException` truyền tay ở hai chỗ.
2. N3: tách phân loại phản hồi, thêm test nhánh.
3. N6: test `UnityNetworkStatus` đăng ký/hủy lifecycle (nếu seam đọc reachability đơn giản thì thêm).
4. N4: bảo vệ đăng ký trùng theo mẫu module khác.
5. README: ghi chú N2 và hướng dẫn dùng chung.

## 8. Cần bạn quyết định

- **N4**: nếu cách chống trùng trong repo chưa thống nhất, tôi chỉ ghi nhận và không thêm. Chấp nhận?
- Các mục còn lại là sửa nhỏ nội bộ, không đổi API công khai.
