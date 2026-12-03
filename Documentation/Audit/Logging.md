# Phiếu audit: Logging (M26)

Ngày: 2026-12-03. Phạm vi: `Modules/Logging` (Runtime/Domain, Runtime/Unity, Editor, Tests) và cách các module khác dùng nó. Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `ILogService`, `LogLevel`, `LogServiceExtensions` (danh sách API), `UnityLogger` (140 dòng đầu: lọc, tiền tố, ghi), `LogConfig` (API công khai), README. Đã đo bằng tìm kiếm toàn repo: nơi gọi `Debug.Log*` trực tiếp và nơi dùng `ILogService`. Chỉ lướt cấu trúc: `LogConfigEditor`, `LogConfigBuildValidator`, `UnityLoggingModule`, test.

## 1. Luồng xuyên lớp (C3)

Mục đích: ghi log có mức, có nguồn, lọc theo cấu hình, khác nhau giữa Editor, development build và release.

```
Soạn      LogConfig (ScriptableObject): công tắc tổng, mỗi mức có bật/tag/màu, tag ứng dụng, mức tối thiểu cho bản release
          Inspector LogConfigEditor: preset Development / Release / Errors Only / Disabled (Undo, khóa khi Play)
          LogConfigBuildValidator: cảnh báo khi bản release vẫn xuất mức dưới Information
Dựng      UnityLoggingModule(config?) -> UnityLogger (ảnh chụp bất biến của config: mảng bật/tắt và tiền tố dựng sẵn)
Dùng      ILogService.Information/Warning/... (hoặc For<T>() / ForSource) -> UnityLogger.Log: kiểm bật, ghép tiền tố, Debug.Log/LogWarning/LogError
Build     bản không phải development: cắt stack trace của Log/Warning ngay lúc khởi động
```

Kiểm từng bước: mỗi bước có chủ; mức không hợp lệ ném `ArgumentOutOfRange`; tắt log không tốn công ghép tiền tố. **Luồng của chính module này ổn.** Vấn đề nằm ở chỗ khác: **không phải mọi log của dự án đi qua luồng này** (A1).

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `ILogService`, `LogLevel`, `LogServiceExtensions` | Hợp đồng và API gọi tiện | Ổn, gọn (124 dòng) |
| `UnityLogger` | Lọc, tiền tố, ghi ra `UnityEngine.Debug` | Ổn (256 dòng) |
| `UnityLoggingModule` | Đăng ký, nhận `LogConfig` tùy chọn | Ổn; chưa có bảo vệ đăng ký trùng |
| `LogConfig` | Dữ liệu cấu hình, đồng bộ khi enum `LogLevel` thêm giá trị | Ổn; có bí danh `EnableAllLogs` (A3) |
| Editor: `LogConfigEditor`, `LogConfigBuildValidator` | Preset, cảnh báo build | Ổn theo mô tả; 5 test cần Editor có giao diện (A4) |

Không có lớp thừa, không có lớp sai chỗ.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: để người làm game thấy đúng thông tin cần thiết ở đúng môi trường, và tắt phần còn lại.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Mức, nguồn, lọc theo cấu hình, tiền tố ổn định, màu Editor | Ngay | Có | Đủ |
| Bản release lọc mức và cắt stack trace | Ngay | Có | Đủ |
| **Mọi module ghi log qua cùng một đường** | Ngay | Không: 56 chỗ gọi `Debug.Log*` trực tiếp (A1) | **Thiếu nhất quán**, là phát hiện chính |
| Đẩy log ra nơi khác (file, crash reporting, Firebase Crashlytics, bảng debug trong game) | Sau | Không; README nêu rõ chủ ý không có sink | **Chưa cần**, nhưng nên chốt điểm gắn: `UnityLogger` hiện ghi thẳng vào `Debug`. Thêm sau này một `ILogSink` tùy chọn (cùng kiểu điểm gắn của Analytics) là bổ sung, không đổi hợp đồng `ILogService` |
| Mức riêng cho từng nguồn (bật Debug chỉ cho `Settings`) | Sau | Một cấu hình chung | Chưa cần; thêm bảng mức theo nguồn vào config được |
| Log có cấu trúc (thuộc tính khóa-giá trị) | Sau | Chuỗi | Chưa cần; thêm overload sau được |
| Lịch sử log trong bộ nhớ cho trang debug | Sau | Không, ghi rõ trong README | Chưa cần; là một sink |
| Mức `Trace/Debug/Information` kèm exception | Ngay | Chỉ Warning/Error/Critical có overload exception, `Log(level, msg, ex)` dùng được cho mọi mức | Đủ |

Điểm mở rộng, test, thêm không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt một phần | Thay được qua `ILogService`; chưa có điểm gắn sink (không cần ngay) |
| C5 Thay thế khi test | Đạt | `ILogService` nhỏ, dễ làm bản giả; test module và config có sẵn |
| C6 Thêm không đổi luồng | Đạt | Sink, mức theo nguồn, log có cấu trúc đều thêm được |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần quyết** | Tìm toàn repo: **56 chỗ** gọi `Debug.Log/LogWarning/LogError/LogException` trực tiếp trong mã chạy thật (không tính Editor và test): Game 14, GameFlow 9, Transition 4, Scene 4, Analytics/Diagnostics/Advertising/Platforms.Unity mỗi nơi 3, các module còn lại 1–2. Trong khi đó chỉ 50 file dùng `ILogService`. Hệ quả: `LogConfig` (tắt log, tag nguồn, mức release) **không điều khiển được những log này**, tag `[UA][Nguồn]` không có, bản release vẫn xuất chúng. Một số chỗ có lý do hợp lệ (MonoBehaviour không qua DI, lớp tĩnh, lỗi trước khi Logging khởi tạo, `SafeEventInvoker.DefaultErrorReporter = Debug.LogException` trong Bootstrap) | Xem mục 8: đặt quy tắc dùng, rồi chuyển các chỗ có dịch vụ sẵn sang `ILogService` |
| A2 | **Cần xem xét** | `SafeEventInvoker.DefaultErrorReporter` (Core) được Bootstrap gán thẳng `Debug.LogException`, nên lỗi người nghe sự kiện của mọi module (Scene, Analytics, Localization vừa sửa…) đi ngoài `ILogService` | Sau khi Logging đã đăng ký, trỏ reporter vào `ILogService` (Error + exception), giữ `Debug.LogException` làm dự phòng khi Logging chưa có. Không đổi Core |
| A3 | Nhẹ | `LogConfig.EnableAllLogs` là bí danh cũ, chú thích ghi "giữ cho tương thích nguồn". Tìm toàn repo: **không còn nơi dùng** | Hỏi bạn (mục 8): API công khai trùng, quy tắc yêu cầu hỏi trước khi xóa |
| A4 | Cần xử lý | `LogConfigEditor.OnEnable` khởi tạo `GUIStyle` từ `EditorStyles.label`; 5 test của nó fail ở batch vì `EditorStyles` chưa sẵn sàng | Tạo style lười (khi vẽ lần đầu), không cần chạy trong Editor có giao diện nữa |
| A5 | Nhẹ | `UnityLoggingModule` thiếu bảo vệ đăng ký trùng | Thêm cho nhất quán |
| A6 | Ổn | Ảnh chụp cấu hình bất biến, tiền tố dựng sẵn, tắt log không tốn công; README ghi rõ phải tự bọc `IsEnabled` khi ghép chuỗi đắt | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | Đạt theo README | Preset có Undo, khóa trong Play/compile/import, cảnh báo build không chặn | Giữ |
| E2 | **Cần xử lý** | Xem A4 | Sửa style lười, chạy lại 5 test trong batch |
| E3 | Chưa kiểm | Giao diện Inspector | Mở Editor xem bố cục (nằm trong lượt Editor có giao diện đã lên lịch) |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Test: module, config, extension, editor (có 5 ca đang chờ A4) |
| Q2 | Đạt | Không file nào vượt 500 (lớn nhất 300) |
| Q3 | Đạt | README đầy đủ, có ví dụ; sẽ thêm quy tắc "khi nào dùng `Debug` trực tiếp" sau khi bạn chốt A1 |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. A4: style lười trong `LogConfigEditor`; chạy lại 5 test.
2. Chốt quy tắc A1 (mục 8) và ghi vào README.
3. Chuyển các chỗ gọi `Debug.Log*` có sẵn `ILogService` hoặc có thể nhận nó (đầu tiên: Transition, Scene, GameFlow, Analytics, Advertising, Diagnostics) sang `ILogService`, dùng điểm gắn tùy chọn `GetService(typeof(ILogService))` ở nơi không thể khai báo phụ thuộc cứng. Làm theo từng module trong phiếu của module đó, không làm một lượt lớn.
4. A2: trỏ `DefaultErrorReporter` vào `ILogService` sau khi Logging sẵn sàng.
5. Bảo vệ đăng ký trùng cho `UnityLoggingModule`.
6. Giao diện: xem Inspector trong lượt Editor có giao diện.

## 8. Cần bạn quyết định

- **Quy tắc log chung** (áp dụng cho cả bộ): mã chạy thật phải ghi qua `ILogService` khi có thể nhận được nó; chỉ gọi `UnityEngine.Debug` trực tiếp ở (a) MonoBehaviour/lớp tĩnh không có đường lấy service, (b) lỗi trước khi Logging khởi tạo, (c) reporter dự phòng của Core. Đề xuất: **chốt quy tắc này** và chuyển dần theo từng phiếu module; không chuyển hàng loạt một lượt.
- `LogConfig.EnableAllLogs` (bí danh cũ, không nơi dùng): xóa hay giữ? Đề xuất: **xóa**.
- Có thêm `ILogSink` ngay không? Đề xuất: **không**; chỉ ghi điểm gắn trong README, thêm khi có nhu cầu thật (file, Crashlytics).
