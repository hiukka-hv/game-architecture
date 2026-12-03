# Phiếu audit: PlayerProgress (M28)

Ngày: 2026-12-03. Phạm vi: `Modules/PlayerProgress` (Runtime/Domain 37 file, Runtime/Unity 14 file, Tests 4 file; README 421 dòng; không có Editor) và nơi Game dùng (`Game/Runtime/Persistent/PlayerProgress`, `Identity`, `Debugging`). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README (các phần: phiên cục bộ, quyền sở hữu, snapshot, chuẩn bị tải lên, bộ mã hóa Cloud Save, ranh giới phiên xác thực, ranh giới kiểm chứng), danh sách file và kích thước, asmdef, nơi tham chiếu. Chưa đọc thân: `PlayerProgressSession` (388), `PlayerProgressLocalSession` (+Journal, +Upload), `PlayerProgressRegistry`, `PlayerProgressSnapshotPreparer`, các lớp `UnityCloudSave*`. Đây là module lớn và nhạy cảm (dữ liệu người chơi), phiếu này là phiếu **cấu trúc và hợp đồng**; cần lượt đọc thân trước khi sửa mã.

## 1. Luồng xuyên lớp (C3)
Mục đích: giữ tiến trình người chơi theo phiên cục bộ có phiên bản, có nhật ký lên đám mây an toàn khi mất kết nối hoặc đổi tài khoản.
```
Khai báo  PlayerProgressDataDefinition<T> (ID, schema, mặc định, kiểm hợp lệ, di trú) -> PlayerProgressRegistry (đóng đăng ký khi tạo phiên)
Mở        PlayerProgressSession(registry, profile, IVersionedSaveService).OpenAsync: Missing là điểm quyết, không phải tiến trình rỗng; chỉ initializeIfMissing mới tạo mặc định
Sửa       BeginEdit -> Draft (byte bất biến) -> CommitAsync(persistBeforePublish): kiểm đủ, ghi, rồi công bố một tham chiếu
Journal   Schema 2: checkpoint + tham chiếu cloud + tối đa một lần tải lên đang chờ (MayHaveSubmitted trước khi gửi)
Cloud     IPlayerProgressCloudSession/ReadOperation (miền, không SDK); Unity: UnityCloudSaveSessionOwner + candidate reader/writer + envelope codec v1 + HTTP transport
Danh tính UnityServicesCloudSaveIdentitySource mượn IAuthenticationService đã khởi tạo; generation vô hiệu khi đổi tài khoản
Game      Quyết định nhập/tải/sao lưu/khởi động lại; hỏi xác nhận trước khi áp dụng bản cloud
```
Kiểm theo README: tách rõ miền, journal, cloud; ranh giới "không gọi mạng dưới cổng", "không mặc định khi cloud lỗi", "không gửi lại tự động". Thiết kế chặt, **chưa kiểm bằng đọc thân**.

## 2. Kiểm kê lớp (C1)
| Nhóm | Lớp | Kết luận |
|---|---|---|
| Phiên | `PlayerProgressSession` (388), `PlayerProgressDraft`, `PlayerProgressSnapshot`, `PlayerProgressSection`, `PlayerProgressRegistry`, `PlayerProgressDataDefinition` | Đúng chỗ; Session gần ngưỡng 500 |
| Nhật ký cục bộ | `PlayerProgressLocalSession` (+Journal, +Upload), `PlayerProgressCheckpoint`, `PlayerProgressPendingUpload`, `PlayerProgressUploadSubmission`, `PlayerProgressProfile` | Ổn theo cấu trúc |
| Hợp đồng cloud | `IPlayerProgressCloud*` (6 interface), các kết quả, `PlayerProgressCloudCandidate/Reference/Capacity` | Nhiều nhưng tách rõ đọc/ghi/phục hồi |
| Cloud Unity | `UnityCloudSave*` (Reader 374, Writer, EnvelopeCodec ×4, HttpTransport 303, ProgressSession 408, SessionOwner, LookupSession, Decoder), `ICloudSaveHttpTransport` | Triển khai cho Unity Cloud Save; phụ thuộc UGS Authentication và Newtonsoft |
| Chuẩn bị | `PlayerProgressSnapshotPreparer` (220) | Ổn |

## 3. Chức năng (C2)
| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Phiên có kiểu, commit nguyên tử, journal, mở lại | Ngay | Có | Đủ |
| Tải lên cloud an toàn, không gửi lại mù | Ngay | Có | Đủ |
| Backend cloud khác Unity Cloud Save | Sau | Điểm gắn qua interface miền; chưa có bản cài khác | Chưa cần |
| Gộp xung đột nhiều thiết bị theo trường | Sau | Chọn candidate, không gộp | Chưa cần; là chính sách của Game |
| Mã hóa dữ liệu cục bộ | Sau | Không (README: băm khóa, không mã hóa) | Ghi rõ là việc của dự án |
C4 Đạt (interface miền). C5 Đạt (test tách khỏi cloud). C6 Đạt.

## 4. Phát hiện kiến trúc
| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | **Cần quyết** | Module thật sự gồm hai thứ: (a) lõi tiến trình cục bộ + journal (độc lập SDK) và (b) bộ cài Unity Cloud Save (Newtonsoft, UGS Authentication). Người dùng template không dùng Unity Cloud Save vẫn phải kéo (b) (asmdef Unity `autoReferenced:false`, nên chỉ ảnh hưởng ai tham chiếu) | Giữ một module hai assembly (đã tách Domain/Unity), ghi rõ trong README cái nào cần gì |
| A2 | **Cần sửa** | README 421 dòng là nhật ký xác minh theo ngày (ví dụ "passes 75/75 … on 2026-10", "116/116", "77/77", "no Game registration or login UI yet"); nhiều câu đã sai (Game đã đăng ký và có UI đăng nhập) và lẫn mô tả Game (backup, xác nhận, Timing config trong Game) | Viết lại README: hợp đồng, quy trình dùng, ví dụ; chuyển phần Game sang `Game/Runtime/Persistent/PlayerProgress/README.md`; chuyển lịch sử xác minh sang `Documentation/Audit/history` |
| A3 | **Cần sửa** | `PlayerProgressLocalSessionTests.cs` 1401 dòng, `PlayerProgressSessionTests.cs` 1036 dòng vượt 500 | Tách partial theo nhóm (mở, commit, journal, upload, close) |
| A4 | **Cần xem xét** | Assembly Unity tham chiếu thẳng `Unity.Services.Authentication`, không qua module Authentication (`IPlayerAuthenticationService`) | Giữ nếu `IAuthenticationService` là cần thiết cho token Cloud Save; ghi lý do trong README. Kiểm khi đọc thân |
| A5 | **Cần xem xét** | Chưa đọc: có `Debug.Log*` trực tiếp không (đếm toàn repo chưa liệt kê chỗ này), và có `Task.Run`/khóa ngoài luồng chính không | Đọc khi sửa |
| A6 | Nhẹ | `PlayerProgressSession` 388 dòng và `UnityCloudSaveProgressSession` 408 dòng gần ngưỡng | Theo dõi |
| A7 | Ổn | Không mặc định khi chưa rõ danh tính; Missing là điểm quyết; Draft sở hữu byte bất biến | Giữ |

## 5. Editor
Module không có Editor (cấu hình Timing nằm ở asset của Game). E1: Chưa kiểm cách người dùng xem hoặc xóa dữ liệu cục bộ (Game có trang Debug và `PlayerProgressDebugDataEditor`); Save module có công cụ riêng. Xem khi audit Game.

## 6. Giao hàng
| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | **Cần sửa** | 4 file test của module đều thuộc miền (`Systems.PlayerProgress.Tests`). Các lớp Cloud Unity (Reader, Writer, EnvelopeCodec, SessionOwner, ProgressSession, SnapshotDecoder) chỉ có test ở `Game.Tests/PlayerProgress` (có `InternalsVisibleTo("UnityArchitect.Game.Tests")` trong module) nên template không dùng Game không có bằng chứng kiểm thử cho phần này |
| Q2 | **Cần sửa** | Hai file test vượt 500 (A3) |
| Q3 | **Cần sửa** | README quá dài và lỗi thời (A2), thiếu bản "bắt đầu nhanh" |

## 7. Đề xuất sửa
1. Đọc thân `PlayerProgressSession`, `LocalSession` và các lớp cloud; ghi kết quả vào phiếu trước khi sửa mã (A4, A5).
2. A2 viết lại README, di chuyển lịch sử.
3. A3 tách test (không đổi nội dung).
4. Chuyển test Cloud Unity (8 file ở Game.Tests) về assembly test của module `Platforms.Unity.PlayerProgress.Tests`, đổi `InternalsVisibleTo` tương ứng; Game chỉ giữ test tích hợp của Game. Hỏi bạn trước vì đổi chỗ test.
5. Bổ sung test thiếu theo kết quả đọc.

## 8. Cần bạn quyết định
- A2: di chuyển lịch sử xác minh sang `Documentation/Audit/history`? Đề xuất: **có**; README chỉ nêu hợp đồng và cách dùng.
- Chuyển 8 file test Cloud Unity từ Game.Tests về module? Đề xuất: **có** (template cần test đi cùng mã).
- Phiếu này mới dựa trên hợp đồng và README. Có cho tôi đọc thân hai lớp lớn trước khi bạn duyệt không? Đề xuất: **có**.

## 9. Kết quả đọc thân nhóm 1: `PlayerProgressSession` phần mở và nhập (2026-12-03)

Đã đọc 140 dòng đầu (`OpenAsync`, `PrepareImport`, `ImportAsync`). Chưa đọc: `Read`, `BeginEdit`, `CommitAsync`, `FlushAsync`, `CloseAsync`, `PlayerProgressLocalSession` (+Journal, +Upload), `PlayerProgressRegistry`, các lớp Cloud Unity.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| B1 | Ổn | `OpenAsync`: chỉ tạo mặc định khi `initializeIfMissing` **và** nhật ký thật sự thiếu; lỗi tải trả `LoadRejected` thay vì ghi đè; sau khi ghi bền vững, hủy muộn không bỏ dở việc công bố; `Closed` được kiểm hai lần | Giữ; khớp README |
| B2 | **Cần xem xét** | `ImportAsync` không yêu cầu phiên đã mở (`_current` null vẫn thành công và công bố, revision 1) trong khi README nói dùng trước khi mở thì ném. Có thể là chủ ý (nhập vào phiên mới khi khôi phục) | Xác nhận với luồng Game (restore từ cloud); nếu chủ ý, ghi README; nếu không, từ chối bằng trạng thái rõ ràng |
| B3 | Nhẹ | `ImportAsync` mở lại nhật ký (`_journal.OpenAsync`) mỗi lần dù phiên đã mở | Đọc `LocalSession.OpenAsync` xem có idempotent không; nếu đọc lại đĩa thì ghi chú chi phí |
| B4 | Nhẹ | Khi `WasMigrated`, nhập ghi hai lần (nhập rồi checkpoint đã di trú, token `None`); nếu dừng giữa hai lần, nhật ký giữ bản chưa di trú, lần mở sau di trú lại | Chấp nhận (an toàn); ghi trong README |
| B5 | Nhẹ | `ImportAsync` kiểm `Prepare` **trước** khi giữ cổng, nên chuẩn bị chạy song song với thao tác khác (chỉ đọc registry đã đóng) | Chấp nhận |

## 10. Kết quả đọc thân nhóm 2 (2026-12-03)

Đã đọc: `PlayerProgressSession` (toàn bộ), các khối `catch` của `UnityCloudSave*`; đã quét toàn Runtime tìm `Debug.*`, `Task.Run`, `.Result`, `.Wait(`. Chưa đọc từng dòng: `PlayerProgressLocalSession` (+Journal, +Upload), Registry, Preparer, Codec, Transport.

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| C1 | Ổn | Không có `Debug.Log*`, `Task.Run`, `.Result`, `.Wait(` trong Runtime: trả lời A5 (không vi phạm quy tắc log, không chặn luồng) | Giữ |
| C2 | Ổn | `PlayerProgressSession`: mọi thao tác đi qua một cổng `SemaphoreSlim`; `Commit` chụp draft trước `await`, kiểm bản sửa cũ, kiểm đóng hai lần, công bố sau khi ghi bền vững; `CloseAsync` thu hồi quyền gửi, xả dữ liệu, lỗi thì mở lại để thử lại; `WithJournalAsync` thu hồi submission nếu đang đóng | Giữ; khớp README |
| C3 | Cần xem xét | `ImportAsync` không gọi `RequireCurrent` (khác `Read`, `BeginEdit`, `WithJournalAsync`): xem B2 mục 9 | Xác nhận chủ ý |
| C4 | **Cần quyết** | Các lớp Cloud Unity (`Reader`, `Writer`, `Transport`, `SnapshotDecoder`) bắt `catch (Exception)` và trả trạng thái ổn định (`InvalidResponse`, `Unknown`, `Transport`) có chủ đích: tránh lộ URL, token, payload (đúng nguyên tắc riêng tư). Cái giá: lỗi lập trình (NullReference, bug codec) bị gộp vào trạng thái này, không để lại dấu vết nào | Giữ trạng thái ổn định; thêm điểm báo lỗi nội bộ tùy chọn chỉ ghi **tên kiểu ngoại lệ** (không thông điệp, không payload) qua `ILogService` khi có, mức Debug. Hỏi bạn vì chạm đường lỗi nhạy cảm |
| C5 | Ổn | `Writer` coi mọi ngoại lệ (kể cả hủy) là `Unknown` nghĩa là "có thể đã ghi, không tự gửi lại", đúng nguyên tắc an toàn | Giữ |
| C6 | Ổn | `SessionOwner`/`ProgressSession` dọn `captured.Dispose()` khi dựng thao tác lỗi rồi ném lại (không nuốt) | Giữ |

Cần bạn quyết định thêm: C4 (tên kiểu ngoại lệ vào log Debug, mặc định không bật). Đề xuất: **không làm bây giờ**; trạng thái ổn định đủ cho template, và log gần đường nhạy cảm cần thiết kế riêng.

## 11. Kết quả đọc thân nhóm 3: `PlayerProgressLocalSession.Upload` (2026-12-03)

Đã đọc: toàn bộ `.Upload` (Prepare, CancelPrepared, BeginSubmission, TryCancelUnsubmitted, ReconcileConditional, Observe, đầu Acknowledge). Chưa đọc: `.Journal`, phần cuối `Acknowledge`, `PlayerProgressLocalSession.cs`.

| Mã | Nhãn | Phát hiện |
|---|---|---|
| D1 | Ổn | Máy trạng thái tải lên nhất quán với README: mọi thao tác giữ cổng, kiểm đúng đối tượng "live" bằng `ReferenceEquals` (khôi phục từ đĩa không đủ quyền hủy hoặc gửi), `MayHaveSubmitted` được ghi bền vững **trước** khi trả quyền gửi, đóng đang chờ thì thu hồi ngay, `Observe` không bao giờ xóa trạng thái chờ hay cấp quyền gửi mới, `Reconcile` chỉ xác nhận đúng revision đã đóng băng |
| D2 | Ổn | Chuẩn bị tải lên từ chối guest/QA, đường cơ sở cloud chưa xác định, đã có tải lên chờ, revision lỗi thời hoặc tham chiếu cloud sai |
| D3 | Chưa phát hiện lỗi | Không đề xuất sửa mã phần này |
