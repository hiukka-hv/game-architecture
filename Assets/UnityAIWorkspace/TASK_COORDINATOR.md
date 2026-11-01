# Task Coordinator — Batch D (2026-10-28)

**Trạng thái:** đã triển khai và kiểm thử ở mức Core/Editor adapters độc lập. Unity 6000.3.10f1, Villians-Escape: **41/41 mock checks PASS**, không có compile error mới. **Chưa** dispatch Codex turn đa module thật, chưa liên kết module Test gameplay hay sử dụng production permission authority. Do not present this as an end-to-end AI Task Engine.

## Mục tiêu và source of truth

- `Core/Tasking/WorkspaceTaskCoordinator.cs`: `WorkspaceTaskCoordinator`, `IWorkspaceAgentAvailability`, `WorkspaceTaskOutcome`, module-aware queue and cancellation; pure C#.
- `Editor/WorkspaceTaskEditorAdapters.cs`: `WorkspaceEditorProjectContextProvider`, `WorkspaceEditorAgentAvailability`, `WorkspaceEditorDenyPermissions`; Editor-only integration boundaries.
- `Editor/WorkspaceCoordinatorDiagnostics.cs`: manual mock test via **Tools > Unity AI Workspace > Diagnostics > Run Coordinator Tests**.

Module ID của Test vẫn là `playtest`. Các task tạo bởi Coordinator sử dụng `WorkspaceTaskStore` riêng, không sửa `AIPlaytesterData/ledger.json` hoặc lịch sử conversation.

## 1. Vòng đời của task

```text
EnqueueAsync -> resolve registered IWorkspaceTaskModule
             -> 1 active task / pending queue
             -> Create journal (existing task refuses replay)
             -> Planning: check Agent availability + verified project revision
             -> module.PlanAsync
             -> Ready -> Running
             -> for each step: context recheck -> scoped Gateway -> module.ExecuteStepAsync
             -> Verifying -> module.VerifyAsync
             -> record verification verdict + evidence
             -> Completed | Failed | Blocked | Interrupted
```

Tất cả task dùng chung **một instance** Coordinator, không có hai Agent turns được thực thi chồng trong instance này. `Cancel` chỉ gửi cancellation token hoặc đánh dấu task chờ; không có rollback tự động, không đảm bảo hủy một Unity action đã bắt đầu.

Dữ liệu task được lưu theo project/module/task ID; queue nằm trong bộ nhớ và **không** được hồi phục/chạy lại tự động khi domain reload. `MarkInterrupted(projectId, moduleId, taskId)` là lệnh rõ ràng để đánh dấu task Running/Verifying là Interrupted; Planning/Ready/WaitingApproval thành Blocked. Phần phục hồi danh sách task và UI lựa chọn resume vẫn chưa triển khai.

Khi baseline revision thay đổi hoặc ContextProvider không xác nhận tính hợp lệ, task bị chặn/ngắt để kiểm tra, không tiếp tục dựa vào plan cũ. `WorkspaceTaskStore` giữ approval/revalidation/terminal guards từ Batch B và idempotency receipts từ Batch C.

## 2. Module và Agent chung

`IWorkspaceTaskModule` cung cấp PlanAsync, ExecuteStepAsync, VerifyAsync và ToolIds. `ScopedGateway` giới hạn lời gọi theo ModuleId, TaskId, StepId, ToolId và KnowledgeRevision; module chỉ được dispatch qua gateway chung. Không coi tool output/Agent text là quyền thực thi.

`WorkspaceEditorAgentAvailability` hiện **chỉ đọc** `EmbeddedCodexSession.Ready/SignedIn/Busy` và status. Nó **không** gửi turn, chưa có module-aware conversation, model/effort dispatcher, agent-turn attribution hoặc quản lý đồng bộ nhiều instance Coordinator. Mọi feature bật AI thật phải triển khai adapter và thử nghiệm riêng. Vòng đời Test hiện vẫn dùng phiên Codex cũ.

`WorkspaceEditorProjectContextProvider` đọc Unity state trên Editor main thread và đòi một callback cung cấp **verified project revision** từ host. Nó không tự tạo/tự chứng thực baseline; callback chưa được triển khai production. Khi không có revision, adapter không cho chạy task.

`WorkspaceEditorDenyPermissions` luôn trả lời từ chối. Điều này có chủ đích: **không cấp quyền chỉ vì Codex yêu cầu**. Production approval/receipts và trusted tool executors là giai đoạn tích hợp riêng.

## 3. Kiểm thử đã thực hiện

Bộ mock diagnostic thực hiện trong một OS temp directory, không đọc/ghi source gameplay, không gửi turn Codex và không chạy Playtest.

Kết quả trong Unity Console 2026-10-28:

`[Unity AI Workspace] Coordinator Batch D PASS (41 checks). Fake modules and temp journals only; no gameplay/Agent execution.`

Bao phủ: Created -> Planning -> Ready -> Running -> Verifying -> Completed; yêu cầu evidence; không replay task cũ; queue theo thứ tự; **queue Test + Design chung**; từ chối task/module trùng; cancel trước/trong chạy; Agent offline; project revision mismatch/connection failure; planning failure; tool scope; verification Failed/Unknown được ghi vào journal; khôi phục explicit không replay.

Lệnh Diagnostics chỉ chạy thủ công sau khi Batch D đã chốt; không có hook InitializeOnLoad, không tự chạy sau compile/reload.

## 4. Giới hạn còn tồn tại

- Scheduler tuần tự theo **một instance**, chưa phải mutex xuyên process/instance Editor; host phải bảo đảm có đúng một Coordinator. 
- Chưa persist step plan, queue priority, agent-turn IDs, task listing/index, or UI Tasks tab. Không tự động resume sau reload.
- Chưa có source baseline/revision resolver production hoặc scene/prefab dependency snapshot. `KnowledgeRevision` bắt buộc phải đến từ host đã được kiểm chứng.
- `IWorkspaceTaskModule` là hợp đồng, không phải sandbox chống code adapter gọi API trực tiếp; cần audit module adapter.
- Gateway thật vẫn đòi trusted permission receipts, main-thread-safe Unity executors và independent observation evidence.
- Chưa test thật Unity Play Mode, timeouts ngẫu nhiên xuyên quá trình, compiler failure recovery, crash injection hoặc multi-agent concurrency.

## 5. Bước tiếp theo cần duyệt

**Batch E — Test integration theo lớp**, không rewrite gameplay hoặc ledger. Trước tiên triển khai verified baseline + production permission UX/receipt, single Coordinator lifetime và agent-turn attribution. Sau đó tạo Test adapter theo từng capability, tích hợp tests và evidence, giữ ID `playtest` và các preference keys cũ. Bật từng phần sau khi có regression proof; nếu không đủ điều kiện thì giữ Test workflow cũ.

Không thêm Design/Dev buttons vào UI trước khi chúng hoạt động và được kiểm chứng. Tham khảo `MODULE_CONTRACT.md` và `TOOL_GATEWAY.md`.

## Batch E1 downstream integration

`WorkspaceTestReadOnlyIntegration.cs` now exercises the Coordinator with a real, deterministic local Test read-only task. It is explicitly **not** a Codex turn or gameplay test; limited coverage includes the saved active scene file + ledger, with 9 integration checks PASS. Review `TEST_INTEGRATION.md` before broadening execution scopes.

## Batch E2 downstream integration

`WorkspaceTestCodexTaskRunner` uses the existing single-instance Task Coordinator, reads a restricted E1 project revision, awaits an isolated Codex planning turn, then verifies an E1 Test read-only snapshot. It is menu-triggered and requires an existing signed-in Codex service. 26 synthetic ID/event tracker checks PASS; no automatic live Agent test was performed. Task thread/turn identity is distinct from the legacy Test Chat. See `CODEX_TASK_TURNS.md`.
