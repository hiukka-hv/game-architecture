# Phiếu audit: Audio (M20)

Ngày: 2026-12-03. Phạm vi: `Modules/Audio` (Runtime/Domain, Runtime/Unity, Editor, Tests). Trạng thái: **đã duyệt (kèm đề xuất); đã sửa bước 1–4; còn tách test lớn và lượt Editor**.
Đã đọc kỹ: toàn bộ Runtime/Domain (10 file), `UnityAudioBackend` (3 partial), phần lớn `UnityMusicPlayer` (luồng Play/Stop/Fade), README, danh sách và kích thước file Unity/Editor/Test. Chỉ lướt cấu trúc: `UnitySfxPlayer*` (5 file), `UnityAudioHost`, `UnityAudioSourcePool`. Chưa đọc thân: toàn bộ Editor (khoảng 2000 dòng). Nhận xét về các phần chưa đọc là về cấu trúc và độ phủ test, không phải đánh giá hành vi.

## 1. Luồng xuyên lớp (C3)

Mục đích: phát nhạc nền và hiệu ứng theo địa chỉ Addressables, chỉnh âm lượng và tắt tiếng theo kênh, tạm dừng toàn bộ âm thanh khi có quảng cáo toàn màn hình.

```
Soạn      [AudioAddress] trên trường string -> AudioAddressPropertyDrawer/Picker -> chỉ chọn AudioClip có trong Addressables
          AudioManagerWindow: gom clip vào group Addressables theo chính sách (Keep / Move / Rebuild), Undo
Dựng      UnityAudioServiceCollectionExtensions.AddUnityAudio -> AudioService + UnityAudioHost (cảnh Persistent) + UnityAudioBackend
          UnityAudioBackend dựng lần đầu: host.Initialize -> UnityMusicPlayer + UnitySfxPlayer + đăng ký Lifecycle.Updated
Dùng      IAudioService (kiểm tham số đồng bộ) -> IAudioBackend
            PlayMusicAsync : tải clip (Resource) -> tắt bài cũ (fade) -> commit -> fade vào
            PlaySfxAsync   : mượn clip thường trú nếu có, ngược lại tải -> lấy source từ pool -> phát -> trả khi xong
            Volume/Mute    : trạng thái logic dưới khóa, áp lên AudioSource trên main thread
Đóng băng IAudioSuspension.AcquireSuspension (đếm tay cầm) -> AudioListener.pause; khôi phục khi tay cầm cuối được Dispose hoặc backend tắt
Tắt       Dispose backend -> hủy token tắt, giải phóng player, trả AudioListener.pause, hủy source
Game      Settings synchronizer áp âm lượng/mute đã lưu; UI preloader nạp sẵn âm UI qua IAudioSfxBank; quảng cáo gọi IAudioSuspension
```

Kiểm từng bước: mỗi bước có chủ, có đường lỗi và hủy; mọi tài nguyên có bên giải phóng (handle, source, pause). **Không bước nào thiếu chủ.** Luồng ổn.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `IAudioService`, `AudioService` | Cổng công khai; kiểm tham số rồi chuyển cho backend | Ổn, mỏng (82 dòng) |
| `IAudioBackend` | Hợp đồng nền tảng, cùng bảy phương thức với service | Ổn: có hai cài đặt thực tế (Unity và bản giả trong test) và là điểm thay nền |
| `IAudioSfxBank`, `IAudioSuspension` | Hợp đồng phụ do cùng một backend cài | Ổn, tách theo người dùng (preloader, quảng cáo) |
| `MusicPlayOptions`, `SfxPlayOptions`, `AudioChannel` | Giá trị bất biến, kiểm hợp lệ trong constructor | Ổn |
| `AudioModule`, `AudioServiceCollectionExtensions` | Đăng ký service domain | Ổn; thiếu bảo vệ đăng ký trùng như `AnalyticsModule` (nhẹ) |
| `UnityAudioBackend` (+Volume, +Suspension) | Điều phối player, âm lượng, đóng băng, tắt máy | Ổn nhưng nhiều trách nhiệm (390 + 233 + 103 dòng); tách partial hợp lý |
| `UnityMusicPlayer` | Một nguồn nhạc, fade, giữ handle | Ổn; **498 dòng, sát giới hạn 500** |
| `UnitySfxPlayer` (+4 partial), `UnityAudioSourcePool`, `UnityAudioHost` | Phát SFX, clip thường trú, pool source, sở hữu đối tượng Unity | Ổn theo cấu trúc |
| Editor: `AudioManagerWindow` (+4), `AudioAddressableEditorUtility` (+2), `AudioAddressPropertyDrawer`, `AudioAddressPicker`, `UnityAudioHostEditor` | Soạn địa chỉ, gom group, chọn clip | Phạm vi đủ; có test (mục 6) |

Không có lớp thừa hoàn toàn, không có lớp sai chỗ.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: phát đúng âm thanh theo địa chỉ, kiểm soát âm lượng và tạm dừng, không rò tài nguyên.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Phát/dừng nhạc có fade, SFX một lần, âm lượng và mute theo kênh | Ngay | Có | Đủ |
| Nạp sẵn SFX thường trú | Ngay | `IAudioSfxBank` | Đủ |
| Tạm dừng toàn bộ khi quảng cáo | Ngay | `IAudioSuspension` | Đủ |
| Hủy và tắt máy an toàn | Ngay | Token hủy, rollback, tổng hợp lỗi | Đủ |
| **Biết nhạc đang phát gì / có đang phát không** | Ngay | Không có | **Thiếu nhẹ.** Game muốn tránh phát lại cùng bài hoặc hiện "đang phát" phải tự nhớ. Thêm `CurrentMusicKey` (null khi không phát) vào `IAudioService`/`IAudioBackend`; không đổi luồng |
| Phát nhạc cùng bài đang phát | Ngay | Tắt bài cũ rồi nạp lại cùng clip | **Cần quyết** (mục 8): bỏ qua nếu cùng khóa, hay luôn phát lại |
| Pause/resume nhạc riêng | Sau | Chỉ có suspension toàn cục | Chưa cần. Thêm `PauseMusic/ResumeMusic` sau này là bổ sung API, không đổi luồng |
| Crossfade (bài mới vào khi bài cũ đang ra) | Sau | Tuần tự: ra hết rồi vào, dùng chung `FadeDuration` | Chưa cần; thêm tùy chọn trong `MusicPlayOptions` sau này được |
| Pitch, ưu tiên, giới hạn số bản phát đồng thời cho một khóa | Sau | `SfxPlayOptions` chỉ có `Volume` | Chưa cần; thêm trường tùy chọn có giá trị mặc định là tương thích |
| Định tuyến AudioMixerGroup, âm thanh không gian 3D | Sau | Source cấu hình 2D, không mixer | Chưa cần; điểm gắn là cấu hình `UnityAudioHost`, không phải API domain |
| Lưu âm lượng/mute | Ngay | Không thuộc module (Settings của Game làm) | Đúng chỗ; ghi trong README để người dùng template biết |
| Nghe thay đổi âm lượng (sự kiện) | Sau | Không có | Chưa cần; UI đọc từ Settings |

Điểm mở rộng, test, thêm không đổi luồng:

| Mã | Kết luận | Căn cứ |
|---|---|---|
| C4 Điểm mở rộng | Đạt | `IAudioBackend` thay được nền; hợp đồng phụ tách theo người dùng |
| C5 Thay thế khi test | Đạt | Domain test bằng backend giả; Unity test dùng host/pool thật, 4650 dòng test |
| C6 Thêm không đổi luồng | Đạt | Các khả năng "Sau" đều thêm được bằng trường tùy chọn hoặc phương thức mới |

## 4. Phát hiện kiến trúc

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| A1 | Ổn | Domain không phụ thuộc Unity; mọi đối tượng Unity do host sở hữu | Giữ |
| A2 | Ổn | Backend: tắt máy có token, cleanup từng bước độc lập, tổng hợp lỗi, trả `AudioListener.pause` | Giữ |
| A3 | **Cần sửa** | README ghi nhiều chỗ "đã thêm cho R09 và chưa chạy". Các test đó nay đã chạy (Audio.Tests chỉ còn một ca cần Editor có giao diện, `Folder_MutationFailure_RevertsRecordedGroups`). Tài liệu sai thực tế | Xóa các câu "chưa chạy", ghi trạng thái hiện tại |
| A4 | Nhẹ | `UnityMusicPlayer` 498 dòng, một thay đổi nhỏ là vượt 500 | Tách phần fade (`FadeOperation`, `FadeAsync`, `Tick`) thành partial trước khi thêm tính năng |
| A5 | Nhẹ | `AudioModule`/`AddAudioServices` chưa có bảo vệ đăng ký trùng | Thêm cho nhất quán (cùng việc còn lại của Localization) |
| A6 | **Cần xem xét** | `OnUpdated` bắn ngoại lệ của player nhạc/SFX lên `Lifecycle.Updated`; cách lỗi đó được báo phụ thuộc người gọi lifecycle | Kiểm khi đọc `Lifecycle`; chưa kết luận |
| A7 | Ổn | Hai nhóm hợp đồng (service và backend) cùng chữ ký nhưng service thêm kiểm tham số đồng bộ | Giữ |

## 5. Editor

| Mã | Kết luận | Phát hiện | Đề xuất |
|---|---|---|---|
| E1 | **Chưa kiểm** | Quy trình: gắn `[AudioAddress]`, chọn bằng picker có tìm kiếm, Manager gom group. Chưa xem giao diện | Mở Editor đi qua Manager và picker |
| E2 | Đạt theo README | Chọn chỉ trong Addressables, giữ giá trị thiếu để sửa, có `None`, hỗ trợ nhiều đối tượng và Undo, cache theo sự kiện | Giữ |
| E3 | Đạt theo README | Hỗ trợ người dùng: xem trước thư mục, kiểm quyền ghi, Undo cả nhóm, báo lỗi rollback | Giữ |
| E4 | **Cần xử lý** | Test `Folder_MutationFailure_RevertsRecordedGroups` phụ thuộc `Undo.RevertAllDownToGroup`, không đáng tin trong batch | Chạy trong lượt Editor có giao diện đã lên lịch |

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | Test: domain, backend lifecycle, music player, SFX playback, bank, pool, host, suspension, picker, tiện ích Addressable. Một ca cần Editor có giao diện |
| Q2 | Đạt với mã chạy thật, **chưa đạt với test** | Mã chạy thật không file nào >500 (`UnityMusicPlayer` 498, đã tách ở bước sửa). Test: `AudioBackendLifecycleTests` 1044, `AudioMusicPlayerTests` 696 (đã tách), `AudioSfxBankTests` 619, `AudioSfxPlaybackTests` 523 vượt 500 (phiếu ghi nhầm ban đầu) |
| Q3 | Đạt một phần | README rất chi tiết về an toàn và vòng đời, nhưng **không có ví dụ khởi đầu ngắn** (đăng ký, phát nhạc, phát SFX, chỉnh âm lượng) và có các câu "chưa chạy" lỗi thời (A3) |

## 7. Đề xuất sửa (theo thứ tự, mỗi bước build và test riêng)

1. README: xóa các câu "đã thêm, chưa chạy", thêm mục "Quick start" ngắn (đăng ký, phát, âm lượng, suspension), ghi rõ lưu âm lượng thuộc Settings.
2. Tách partial `UnityMusicPlayer` (phần fade) để có chỗ thở.
3. `CurrentMusicKey` trên `IAudioService` và `IAudioBackend`, cập nhật bản giả trong test, test hợp đồng (null khi chưa phát và sau khi dừng; đổi theo bài).
4. Hành vi "phát cùng bài đang phát" theo quyết định ở mục 8, kèm test.
5. Bảo vệ đăng ký trùng cho `AudioModule`.
6. Giao diện: lượt Editor có giao diện (E1, E4).

## 8. Cần bạn quyết định

- Phát nhạc cùng khóa với bài đang phát: hiện tắt rồi nạp lại. Đề xuất: **bỏ qua nếu cùng khóa và đang phát** (không fade lại, không nạp lại), trừ khi tùy chọn khác thay đổi âm lượng (khi đó cập nhật âm lượng). Cần ghi vào README; đây là thay đổi hành vi nhỏ.
- Thêm `CurrentMusicKey` vào `IAudioService` và `IAudioBackend`? Đề xuất: **thêm**; chỉ thêm, nhưng mọi bản cài `IAudioBackend` ngoài repo phải thêm thành viên mới.
- Các khả năng "Sau" (pause/resume nhạc, crossfade, pitch, mixer, 3D): **không làm bây giờ**, đã chốt điểm mở rộng ở mục 3.
