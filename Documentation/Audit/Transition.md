# Phiếu audit: Transition (M24)

Ngày: 2026-12-03. Phạm vi: `Modules/Transition` (Runtime/Unity, Editor, Tests). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: `ITransitionService`, `UnityTransitionService` (200 dòng đầu, luồng Transition và SetImmediate), `UnityTransitionVisual`, `TransitionConfig`, `TransitionCompositionValidator`, `UnityTransitionModule`, `UnityTransitionInputBlocker`, README. Chỉ lướt cấu trúc: phần còn lại của `UnityTransitionService` (khoảng 200 dòng cuối: begin/finish, khôi phục, dispose), `UnityCanvasGroupFadeTransitionVisual`, `UnityTransitionSetup`, toàn bộ Editor (khoảng 690 dòng) và test. Nhận xét về phần chưa đọc là về cấu trúc.

## 1. Luồng xuyên lớp (C3)

Mục đích: một lớp phủ toàn màn hình nằm trong ứng dụng, che màn hình khi chuyển cảnh hoặc khởi động và chặn input trong lúc đó.

```
Soạn      Inspector UnityTransitionSetup: Create Missing Setup (config + Canvas/Overlay + Fade visual + blocker), Repair, Validate
Dựng      Installer của dự án gọi setup.Configure(builder, context.Root)
          UnityTransitionModule: kiểm hierarchy thuộc application root + config -> đăng ký ITransitionService (singleton)
          TransitionCompositionValidator: yêu cầu resolve service trước frame đầu để áp trạng thái "khởi động đã che"
Dùng      GameFlow: Cover -> đổi nội dung -> Reveal
            TransitionAsync: lấy cổng tuần tự -> bật blocker -> visual chạy fade -> commit trạng thái -> (Reveal) tắt blocker
            Lỗi/hủy: khôi phục trạng thái trước đó chỉ khi presentation còn hợp lệ, lỗi khôi phục chỉ log
Tắt       Dispose: hủy việc đang chạy và đang chờ, giải phóng cổng sau khi mọi thao tác dọn xong
```

Kiểm từng bước: mỗi bước có chủ, có đường lỗi và hủy; blocker bật trước khi che và chỉ tắt sau khi lộ xong. **Không bước nào thiếu chủ.** Luồng ổn.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `ITransitionService` | Cổng công khai: Cover/Reveal (có và không có thời lượng), Immediate, `IsCovered`, `IsTransitioning` | Ổn |
| `UnityTransitionService` (409 dòng) | Tuần tự hóa, blocker, khôi phục, tắt máy | Ổn, lớn nhưng một trách nhiệm |
| `UnityTransitionVisual` | Lớp cơ sở thay được cho hiệu ứng (Animator, Spine) | Ổn: là điểm mở rộng chính |
| `UnityCanvasGroupFadeTransitionVisual` | Fade bằng alpha | Ổn |
| `UnityTransitionInputBlocker` | Chặn raycast, kiểm Canvas/GraphicRaycaster/Graphic | Ổn; kiểm hợp lệ chi tiết |
| `TransitionConfig` | Che sẵn khi khởi động, thời lượng cover/reveal | Ổn |
| `UnityTransitionModule`, `UnityTransitionSetup` | Đăng ký và dựng hierarchy | Ổn; thiếu bảo vệ đăng ký trùng |
| `TransitionCompositionValidator` | `Validate()` rỗng, tồn tại để ép tạo service sớm | Dùng đúng mục đích nhờ constructor; xem A3 |
| Editor: `UnityTransitionSetupEditor` (+Presentation, +Resolution) | Tạo/sửa/kiểm setup | Phạm vi đủ |

Không có lớp thừa hoàn toàn, không có lớp sai chỗ.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: che và lộ màn hình một cách tuần tự và an toàn khi chuyển cảnh.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Cover, Reveal, Immediate, trạng thái, hủy, tắt máy | Ngay | Có | Đủ |
| Thay hiệu ứng mà không đổi GameFlow | Ngay | `UnityTransitionVisual` | Đủ |
| Chặn input suốt thời gian che | Ngay | Blocker | Đủ |
| **Biết khi nào bắt đầu/kết thúc che hoặc lộ** | Sau | Không có sự kiện, chỉ có `IsTransitioning` | Chưa cần: GameFlow tự await. Thêm sự kiện sau này không đổi luồng |
| Chọn hiệu ứng theo từng lần gọi (vào game một kiểu, lỗi khởi động kiểu khác) | Sau | Một visual duy nhất | Chưa cần; thêm tham số tùy chọn hoặc nhiều visual được đặt tên là bổ sung API |
| Chỉ báo tiến độ (loading bar) khi đang che | Sau | Không | Chưa cần; thuộc UI của dự án, đặt dưới Canvas overlay |
| Lớp phủ khác Canvas (3D, shader toàn màn hình) | Sau | Visual kế thừa MonoBehaviour tự quyết | Đủ cho điểm mở rộng |
| Cover khi đã che sẵn | Ngay | Chạy lại visual như bình thường (chưa xác minh nhánh tắt đi) | **Cần xác minh** bằng test: gọi Cover khi `IsCovered` có phát lại fade không, có đổi trạng thái blocker không |

Điểm mở rộng, test, thêm không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | Visual thay được, config và blocker tách riêng |
| C5 Thay thế khi test | Đạt một phần | Service là `internal` và test dùng InternalsVisibleTo; không có bản giả `ITransitionService` công khai cho consumer (consumer tự viết, như Game đang làm) |
| C6 Thêm không đổi luồng | Đạt | Sự kiện, tham số tùy chọn đều thêm được |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Module Unity-only đúng bản chất (CanvasGroup, MonoBehaviour) | Giữ |
| A2 | **Cần quyết** | `ITransitionService` công khai trả `UniTask`, nên mọi consumer buộc phải dùng UniTask. Quyết định pin UniTask còn mở từ trước | Gộp vào quyết định UniTask chung, không riêng module |
| A3 | Nhẹ | `TransitionCompositionValidator.Validate()` rỗng; tác dụng nằm ở việc constructor yêu cầu `ITransitionService` | Giữ, nhưng ghi rõ trong tài liệu để người sau không xóa vì tưởng thừa (đã có comment trong code) |
| A4 | **Cần xem xét** | Lỗi khôi phục chỉ `Debug.LogException`, không đi qua module Logging | Quyết cùng phiếu Logging (M26): service lõi nên dùng `UnityEngine.Debug` hay logger của module |
| A5 | Nhẹ | `UnityTransitionModule` chưa có bảo vệ đăng ký trùng | Thêm cho nhất quán |
| A6 | Nhẹ | Test Đợt 0 đã nới để chấp nhận cả `OperationCanceledException` lẫn `InvalidOperationException` do Edit Mode không gửi `OnDestroy`. Hợp đồng đúng vẫn chỉ có một kết quả khi chạy thật | Ghi vào phiếu test để PlayMode xác nhận sau |
| A7 | Ổn | Fade mỗi frame tối đa 1/30 s, không `Update` rảnh | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Chưa kiểm** | Inspector `UnityTransitionSetup` với Create Missing Setup, Repair Presentation, Validate Setup | Mở Editor, thử trên scene trống và scene đã có setup |
| E2 | Đạt theo README | Idempotent, Undo, tắt khi Play, nâng cấp từ beta.1 | Giữ |
| E3 | Đạt theo README | Cảnh báo khi Setup là root scene | Giữ |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt một phần | Có `UnityTransitionServiceTests` (531 dòng) và `UnityTransitionCompositionTests` (170). Không thấy test cho Editor Setup và cho fade visual riêng (theo tên file; chưa mở) |
| Q2 | **Cần sửa** | `UnityTransitionServiceTests.cs` 531 dòng, vượt 500 |
| Q3 | Đạt một phần | README tốt về vòng đời; có ví dụ installer nhưng **thiếu ví dụ dùng `ITransitionService`** (Cover, đổi nội dung, Reveal) và ví dụ viết visual tùy biến |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. Test xác minh Cover khi đã che và Reveal khi đã lộ (xem mục 3); sửa service nếu hành vi gây phát lại hoặc đổi blocker.
2. Tách `UnityTransitionServiceTests.cs` thành hai partial theo nhóm (vòng đời, hủy/khôi phục).
3. README: ví dụ dùng service và ví dụ visual tùy biến.
4. Bảo vệ đăng ký trùng cho `UnityTransitionModule`.
5. Giao diện: lượt Editor có giao diện cho Setup Inspector.

## 8. Cần bạn quyết định

- Không có quyết định riêng cho module. Hai điểm dùng chung: UniTask trong API công khai (A2) và đường log lỗi khôi phục (A4) sẽ chốt một lần cho cả bộ ở phiếu Logging.
