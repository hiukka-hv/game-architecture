# Phiếu audit: Save

Ngày: 2026-12-03. Phạm vi: `Modules/Save` (Runtime/Domain 16 file, Runtime/Unity 5 file, Editor 8 file, Tests 9 file; 3310 dòng mã, 2110 dòng test). Trạng thái: **chờ duyệt, chưa sửa**.
Đã đọc kỹ: README, `ISaveService`, `ISaveStorage`, `IVersionedSaveService`, `SaveService`, `VersionedSaveService`, `SaveMigrationRegistry`, `SaveModule`, `UnitySaveModule`, `SaveConfig`, `UnityJsonSaveSerializer`, `UnityFileSaveStorage`. Chỉ lướt cấu trúc/kích thước: Editor (Save Manager 4 file, key drawer, generator, toolbar), test.

## 1. Luồng xuyên lớp (C3)

```
Cấu hình   SaveConfig (tên thư mục dưới persistentDataPath) -> Validate
Dựng       SaveModule (ISaveService, IVersionedSaveService, registry) + UnitySaveModule (serializer JSON, UnityFileSaveStorage)
Ghi        ISaveService.SaveAsync: kiểm khóa -> serialize -> storage.WriteAsync (tmp -> flush -> Replace + backup, một cổng)
           IVersionedSaveService.SaveAsync: payload -> Base64 + SHA-256 trong envelope v2 -> cùng storage
Đọc        TryLoadAsync: storage.TryRead (tự khôi phục ghi dở) -> mở envelope -> kiểm checksum -> chặn schema mới hơn
           -> migrate từng bước -> kết quả có trạng thái (Succeeded/NotFound/Corrupted/NewerSchema/MigrationMissing/MigrationFailed)
Xóa        DeleteAsync/DeleteAllAsync: chỉ tệp .save/.tmp/.backup/.bak của thư mục cấu hình
Tác giả    Save Manager (kiểm, nhập, xuất, dọn), [SaveKey] drawer, menu Data
```

Kiểm từng bước: ghi nguyên tử, phục hồi remnants trước mỗi đọc/ghi, hủy chỉ trước khi mutation bắt đầu, lỗi hạ tầng không bị gộp thành "NotFound/Corrupted". **Không bước nào thiếu chủ.** Đây là module có tài liệu tốt nhất về an toàn dữ liệu.

## 2. Kiểm kê lớp (C1)

| Lớp | Trách nhiệm | Kết luận |
|---|---|---|
| `ISaveService`, `IVersionedSaveService`, `ISaveStorage`, `ISaveSerializer`, `ISaveInspection`, `ISaveMigrationRegistry` + kết quả/enum | Hợp đồng, XML doc có | Ổn |
| `SaveService` (139), `VersionedSaveService` (234) | Hai chế độ lưu: thô và có envelope | Ổn |
| `SaveMigrationRegistry` (121) | Migration từng bước theo (kiểu, phiên bản) | Ổn |
| `SaveEnvelopeFormat`, `SaveKeyValidator` | Định dạng/checksum, quy tắc khóa | Ổn |
| `UnityFileSaveStorage` (428) | Tệp nguyên tử, khôi phục, cổng, dispose | Ổn, gần giới hạn 500; `ListKeysAsync` đặt trước constructor (nhẹ về thứ tự) |
| `UnityJsonSaveSerializer`, `SaveConfig`, `SaveKeyAttribute` | `JsonUtility`, cấu hình, thuộc tính | Ổn (S3) |
| Editor: Save Manager (178/275/467/52), `SaveKeyPropertyDrawer` 459, `SaveEditorDataUtility`, toolbar, generator | Công cụ tác giả | `.Files.cs` 467 và drawer 459 gần giới hạn |

Không có lớp thừa.

## 3. Chức năng thiếu hoặc thừa (C2)

Mục đích một câu: lưu và đọc dữ liệu người chơi cục bộ sao cho không mất dữ liệu khi ghi dở, và nâng cấp được định dạng.

| Khả năng | Cần ngay / sau | Hiện có | Kết luận |
|---|---|---|---|
| Ghi nguyên tử, phục hồi, checksum, migration, schema mới hơn bị từ chối | Ngay | Có | Đủ |
| Lệnh Editor kiểm/nhập/xuất/dọn có xác nhận, chặn khi Play | Ngay | Có | Đủ |
| Mã hóa, nén | Sau | Không; README nói rõ không giả mã hóa bằng khóa nhúng, cần provider bảo vệ dữ liệu riêng | **Chưa cần**; điểm gắn có sẵn qua `ISaveSerializer`/`ISaveStorage` (decorator). Ghi một câu vào README cách gắn |
| Serializer khác (Newtonsoft, MessagePack) | Sau | Thay `ISaveSerializer` | Đủ |
| Lưu nhiều slot/hồ sơ | Sau | Khóa tự do, chưa có khái niệm slot | Chưa cần; quy ước tiền tố khóa đủ |
| Đồng bộ đám mây | Sau | Module khác (PlayerProgress/Cloud) | Ngoài phạm vi |
| Xóa/Exists cho dữ liệu versioned | Ngay | Chỉ có trên `ISaveService` (cùng khóa, cùng storage) | Đủ; README nên nói rõ (S2) |
| Ghi log | Ngay | Không; kết quả đã mang trạng thái và lỗi | Đủ |

C4/C5/C6: **Đạt** (storage, serializer, registry thay được; test có `InMemory`-kiểu giả ở các test contract).

## 4. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| S1 | **Cần sửa** | README không có khối mã nào dù mô tả rõ nghiệp vụ; người dùng template phải suy ra cách dùng `IVersionedSaveService` và `ISaveMigrationRegistry` | Thêm ví dụ: dựng module, lưu/đọc có version, đăng ký migration, xử lý từng `VersionedSaveLoadStatus` |
| S2 | Nhẹ | README nói chọn versioned cho dữ liệu thật nhưng không nói: xóa/kiểm tồn tại dùng `ISaveService` với cùng khóa; trộn hai API trên một khóa là hợp lệ (đọc thô cũ = schema 0) | Ghi rõ trong README |
| S3 | Nhẹ | `UnityJsonSaveSerializer` dùng `JsonUtility`: gốc phải là kiểu `[Serializable]` lớp/struct; kiểu nguyên thủy, `List` gốc, `Dictionary` không dùng được. README nói "compatible with JsonUtility rules" nhưng không nêu hệ quả | Thêm hai dòng ví dụ đúng/sai |
| S4 | Nhẹ | `UnityFileSaveStorage.ListKeysAsync` nằm trước constructor; thứ tự thành viên lệch so với file khác | Dời xuống sau Dispose khi chạm file (kiểm gọn) |
| S5 | **Cần sửa** | `SaveKeyPropertyDrawer.cs` 459, `SaveManagerWindow.Files.cs` 467, `UnityFileSaveStorage.cs` 428: gần 500 | Không vượt; chỉ tách khi sửa tiếp. Ghi nhận |
| S6 | Nhẹ | `SaveService.SaveAsync` và `VersionedSaveService.SaveAsync` không kiểm hủy sau serialize trước khi vào storage; storage kiểm trước khi commit | Giữ; hành vi đã đúng (hủy trước commit) |
| S7 | Ổn | Cổng một-khóa trên cả thư mục: ghi tuần tự, đơn giản; phục hồi dưới cùng cổng; dispose không chặn luồng chính | Giữ |
| S8 | Chưa kiểm | `File.Replace`/fsync trên thiết bị thật (Android/iOS) | Ghi "chưa kiểm trên thiết bị" |

## 5. Editor

Save Manager (kiểm, nhập, xuất, dọn), menu Data, `[SaveKey]` drawer, chọn config theo GUID chung. README mô tả chi tiết quy tắc xác nhận và chặn Play/compile. Test Editor khá nhiều (xóa, nhập, drawer). **Chưa kiểm giao diện thật**; kích thước xem S5.

## 6. Giao hàng

| Mã | Kết luận | Phát hiện |
|---|---|---|
| Q1 | Đạt | 2110 dòng test cho hợp đồng, envelope, migration, khôi phục, xóa/nhập, drawer, generator |
| Q2 | Đạt | Không file nào vượt 500 (lớn nhất 467) |
| Q3 | Đạt một phần | README sâu nhưng không có ví dụ mã (S1), thiếu ghi chú S2/S3 |

## 7. Đề xuất sửa

1. S1, S2, S3: viết lại phần đầu README thêm ví dụ (không đổi mã).
2. S4: đưa `ListKeysAsync` xuống đúng thứ tự (không đổi hành vi); build + chạy `UnityArchitect.Save.Tests`.
3. Không tách thêm khi chưa vượt 500.

## 8. Cần bạn quyết định

Không có quyết định kiến trúc. Module này chỉ cần tài liệu và sắp xếp thứ tự thành viên; mọi thứ khác giữ nguyên.
