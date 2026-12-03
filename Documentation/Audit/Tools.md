# Phiếu audit: Tools (T1–T4)

Ngày: 2026-12-03. Phạm vi: `Tools/UnityArchitect.Packaging` (149 file, gồm Starter, 39 gói JSON, templates, Proof), `PublicApi` (.NET 9, 11 file), `Validation` (1 script), `Automation` (1 script). Trạng thái: **chờ duyệt, chưa sửa**.
Mức đọc: **thấp**. Đã đọc kỹ: `check_source.py` (toàn bộ), README Validation/PublicApi/Automation, đầu `unity_automation.py` (hằng số, danh sách hàm). Đã chạy: test Python của Automation (12/12 đạt), PublicApi (11/11 đạt), Packaging (79/83, 4 hỏng: T-1, T-3), `validate_package_catalog.py`, `check_source.py`. Chưa đọc thân: `export_local_packages.py` (783), `inspect_consumer_package.py`, `verify_*`, `create_foundation_starter.py`, mọi file C# của PublicApi, Starter, Proof, templates. Kết luận về các phần này chỉ là sơ bộ.

## 1. Luồng xuyên công cụ (C3)

```
Nguồn      Assets/UnityArchitect = nguồn duy nhất của gói; packages/*.json mô tả mỗi gói (nguồn, phụ thuộc, xuất)
Xuất       export_local_packages -> gói nhúng; export_starter_archive; create_foundation_starter (dự án mới)
Kiểm       validate_package_catalog, audit_package_boundaries, verify_package_exports, verify_starter_release, verify_consumer_upgrade
Cập nhật   update_foundation_packages + package_update_transaction (giao dịch, hoàn tác)
API        PublicApi (Roslyn): kiểm kê public + bản đồ bằng chứng test, cần manifest kiến trúc của Editor Game
Nguồn      Validation/check_source.py: gom catalog + governance + test của các công cụ
Editor     Automation: cầu nối tệp, Editor mở sẵn
```

## 2. Phát hiện

| Mã | Nhãn | Phát hiện | Đề xuất |
|---|---|---|---|
| T-1 | **Lỗi thật** | `Packages/core.json` trỏ thư mục nguồn `Assets/UnityArchitect/Foundation/Core/Editor/AgentInstructions` **không còn tồn tại** (bị xóa cùng bộ agent cũ). `validate_package_catalog.py` báo 31 lỗi: 1 lỗi gốc, 30 lỗi dây chuyền "unknown internal package com.unityarchitect.core" cho mọi gói. Test `test_current_repository_catalog_is_valid` hỏng. Export gói Core cũng sẽ hỏng. Code còn khái niệm `managesAgentInstructions` (export_local_packages, inspect_consumer_package) | Gỡ khỏi `core.json` khai báo thư mục đó và (nếu không dùng nữa) cờ `managesAgentInstructions` cùng hash hướng dẫn agent trong hai script; chạy lại catalog + export |
| T-2 | **Lỗi thật** | `Validation/check_source.py` **không chạy được**: `import architecture_doctor` từ `.agents/skills/unity-architecture/scripts` (đã xóa ở commit `b725fd1`); gọi `Tools/UnityArchitect.Documentation` (đã xóa ở `a6cbe76`) và 3 test suite tương ứng. README Validation vẫn mô tả `.github/workflows/source-checks.yml` (không có thư mục `.github`). Chạy thử: `ModuleNotFoundError` | Quyết định (xem mục 3): sửa lại phần còn dùng được (catalog + test Python của Tools + kiểm metadata) hoặc bỏ công cụ |
| T-3 | **Cần sửa** | 3 test Packaging kiểm "chuỗi có trong file nguồn" hỏng sau các đợt tách partial/format: `'FirebaseAnalytics.SetAnalyticsCollectionEnabled(true)'` không còn trong mã, `'this IIAPService service'` (nay xuống dòng), `'TypeCache.GetTypesDerivedFrom<'` (đã chuyển sang `RemoteConfigManagerWindow.Providers.cs`). Test này giữ cứng văn bản, giòn trước refactor | Với từng test: kiểm xem hành vi/ranh giới còn đúng không (chuỗi còn nhưng chuyển chỗ, hay Firebase đã đổi cách gọi thật) rồi đọc đúng partial hoặc dùng kiểm tra theo cấu trúc. `SetAnalyticsCollectionEnabled(true)` cần xem riêng: có thể là thay đổi hành vi của Firebase Analytics provider chứ không chỉ chuyển chỗ |
| T-4 | **Cần quyết** | `PublicApiInventoryScope.json` ghi cứng `expectedPrimaryModuleCount: 30`, `expectedAssemblyCount: 100`; đếm asmdef không phải test hiện là 101 (cách đếm của tôi chưa chắc trùng cách đếm của công cụ). `includeRoots` có `Assets/UnityArchitect/Providers` (thư mục còn tồn tại). Công cụ cần `Library/UnityArchitect/Architecture/manifest.json` do `ArchitectureManifestExporter` (Editor Game) tạo, và .NET 9 | Chưa chạy được (đang có Unity batch dùng Library): chạy `--check` sau khi Unity đóng; số kỳ vọng chỉ đổi khi đúng |
| T-5 | **Cần sửa** | Kích thước: `test_packaging_tools.py` **5395** dòng, `export_local_packages.py` 783, PublicApi: `CompiledApiScanner` 848, `PublicApiInventory` 789, `CompiledApiReferenceScanner` 708, `ApiEvidenceCandidateMap` 699, `SourceApiScanner` 524; `test_public_api_inventory.py` 578 | Tách (cuối cùng cùng các mục tách file khác) |
| T-6 | **Cần sửa** | README Packaging 529 dòng chỉ có 2 tiêu đề `##` (nội dung dài không có mục), mở đầu bằng "Foundation starter" nhưng phần lớn là quy tắc catalog/Git/provider | Chia mục (Starter, Gói, Provider, Cập nhật, Kiểm), mục lục ở đầu; ví dụ đã có |
| T-7 | Ổn | Automation: 12/12 test đạt; thiết kế yêu cầu-kết quả theo token + hash nguồn, một yêu cầu một lúc, giới hạn thời gian 5–600 giây; README có ví dụ | Giữ |
| T-8 | Chưa kiểm | Starter (`Assets/Game` rút gọn, 5 file `.cs`) có lệch so với `Assets/Game` gốc không; `Proof/`; 39 gói JSON so với module hiện có; `verify_*` | Đọc thân, và chạy `verify_starter_release`/`verify_package_exports` sau khi sửa T-1 |

## 3. Cần bạn quyết định

- **T-2:** `check_source.py` phụ thuộc bộ agent đã xóa. Chọn: (a) **làm lại gọn**: chỉ giữ kiểm catalog gói + test Python của Tools/Packaging + test của chính nó, bỏ phần architecture doctor/metadata/documentation/governance, sửa README; hoặc (b) bỏ hẳn công cụ Validation. Tôi đề xuất (a), vì catalog và export là phần cốt lõi của gói template.
- **T-1:** gỡ `AgentInstructions` khỏi `core.json` và cờ `managesAgentInstructions` trong hai script? Đề xuất: **có** (nguồn đã bị xóa nên không còn ý nghĩa).
- **T-3:** sửa ba test sau khi tôi đọc từng trường hợp; riêng Firebase Analytics có thể là thay đổi mã thật.

## 4. Đề xuất sửa (rủi ro tăng dần)

1. T-1 (một dòng JSON + gỡ cờ), chạy lại catalog và test Packaging.
2. T-3: sửa ba test, đọc kỹ Firebase Analytics.
3. T-2: làm lại hoặc bỏ Validation (theo quyết định).
4. T-6: README Packaging.
5. T-4, T-8: chạy PublicApi `--check`, đọc Starter/Proof, bổ sung phiếu.
6. T-5: tách file (cuối).

## 5. Kết quả sửa (2026-12-03)
- **T-1 xong:** gỡ ánh xạ `Core/Editor/AgentInstructions` khỏi `packages/core.json`; catalog hợp lệ (0 lỗi, 39 gói; còn 2 gói pending `privacy.app-owned`, `diagnostics` cho Đợt 7). Cờ `managesAgentInstructions` giữ nguyên vì `rootFiles` vẫn đưa `AGENTS.md`; README gói Core đã bỏ mô tả installer đồng bộ (installer bị xóa ở `cc04793`).
- **T-3 xong:** ba test Packaging sửa theo hiện trạng (Firebase `SetAnalyticsCollectionEnabled(enabled)`, IAP đọc `IAPServiceProductReferenceExtensions.cs`, RemoteConfig đọc mọi partial cửa sổ). Packaging 83/83.
- **T-2 xong:** `check_source.py` viết lại gọn (catalog + test Python của Automation/Packaging/PublicApi/Validation), README và test viết lại (5/5). Chạy thật: `passed: true`.
- **Mở:** gói Core còn đưa `AGENTS.md` nhưng không còn mã đồng bộ (quyết ở Đợt 7); T-4 (`PublicApi --check`), T-6, T-8, T-5.

## 6. T-8: đọc Starter và Proof (2026-12-03)
Đã đọc toàn bộ: 5 file `.cs` của Starter, README, `.gitignore`, asmdef test, 4 file Proof, và phần dựng dự án trong `create_foundation_starter.py`.
- Không thấy lỗi. Thư mục `Tests` của Starter chỉ được chép khi dùng `--proof`, nên dự án thường không tham chiếu gói `DistributionProbe`. Tạo scene từ chối dự án đã có sẵn Addressables/scene/config và hoàn tác phần do chính lần chạy tạo ra.
- **T-9 (nhẹ):** `Proof/ConsumerCustomizationProof.cs` và `Proof/StarterAuthoringRecoveryProof.cs` không được script hay README nào nhắc tới (chỉ `CheckpointCounter` và `ReleaseStartupTests` được dùng). Đề xuất: ghi cách chạy tay trong README Packaging, hoặc xóa nếu không còn dùng.
