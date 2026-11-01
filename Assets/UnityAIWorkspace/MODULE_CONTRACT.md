# Module contract — cách thêm Test / Design / Dev

**Hiện trạng:** chỉ module hiển thị **Test** hoạt động; internal ID vẫn `playtest`. Design / Dev / Optimization chưa được đăng ký. Hai lớp contract bên dưới phục vụ hai trách nhiệm khác nhau.

## 1. Domain-facing contract (Core)

File: `Core/Tasking/WorkspaceTaskContracts.cs`, namespace `UnityAIWorkspace.Core.Tasking`.

- `WorkspaceTaskRequest`: taskId, moduleId, projectId, prompt và knowledgeRevision.
- `IWorkspaceTaskModule`: ModuleId/ToolIds, PlanAsync, ExecuteStepAsync và VerifyAsync. Async dùng System.Threading.Tasks.Task và CancellationToken.
- `WorkspaceTaskStep`: step ID ổn định, tiêu đề và ToolId dự kiến.
- `IWorkspaceAuthorizedToolGateway`: ranh giới duy nhất được phép gọi side-effecting tools.
- `WorkspaceToolCall`: tool target/scope, idempotency key, arguments JSON, expected project revision.
- `WorkspaceToolResult` và `WorkspaceVerificationResult`: execution không phải verification. Passed verification bắt buộc có evidence reference.
- `WorkspaceTaskTransitionPolicy`: chỉ xác định transition hợp lệ; không chạy task.

Đã có `WorkspaceTaskStore`, `WorkspaceToolRegistry` và `WorkspaceAuthorizedToolGateway` ở Core. **Đã có** isolated Task Coordinator + Editor availability/context/deny adapters (41 mock checks). **Chưa** có verified baseline production callback, actual user approval receipts, module-aware Codex turn binding, write-capable tool executors hoặc production cross-module Codex scheduler. E2 has a task-scoped Codex thread/turn adapter, 26 synthetic tests, and manual read-only planning; live Codex execution is not yet verified. Batch E1 đã có Test adapter **chỉ đọc ledger/scene** đi qua Coordinator/Gateway (9 integration checks), không tự gameplay. Không được hiểu rằng task runner đã sẵn sàng.

## 2. UI-facing contract (Editor)

File: `Editor/WorkspaceModule.cs`, namespace `AIPlaytester.Editor` (giữ compatibility).

- `WorkspaceModule.Id/Title/Description/Status/Pages/DrawPage` chỉ vẽ module.
- `WorkspaceChatPanel` + `IWorkspaceChatBinding` chỉ hiển thị chat và chuyển action đến adapter module.
- `WorkspacePlaytestModule`, `WorkspacePlaytestChatBinding` vẫn dùng Test conversation và Codex session cũ.
- UI window chỉ điều hướng Workspace / Modules. Không sở hữu permission, file writes hay task lifecycle.

Một module tương lai có thể có UI-only page mà không có Task Engine handler; nhưng **không được hiển thị khả năng thực thi AI task** nếu domain adapter chưa hoạt động và chưa verified.

## 3. Module identity & descriptor (thiết kế, chưa code)

Mỗi module khai báo stable ModuleId, display name, version, supported capabilities/tools, required knowledge scopes, context dependencies, page IDs, optional skills, default Agent profile và override policy. Capabilities là metadata để scheduler/gateway kiểm tra, không phải permission tự động.

Ví dụ:

| UI name | Stable module ID đề xuất | Domain adapter | Module pages (chỉ hiện khi có) |
| --- | --- | --- | --- |
| Test | `playtest` (legacy; không đổi) | Test adapter | Chat / Runs / Connections |
| Design | `design` | Level/Prefab editor adapters | Chat / Browser / Validate / History |
| Dev | `dev` | Source/code change adapter | Chat / Changes / Verify / History |
| Optimization | `optimization` | Profiler/build analysis adapters | Chat / Analyze / Reports / Jobs |

Một số page dùng chung style nhưng lưu trạng thái khác nhau. Không hard-code danh sách module trong core engine; UI module registry chỉ thêm module khi operational.

## 4. Module lifecycle và kiểm soát thay đổi

```text
Module registered -> capability discovery -> task planning
-> approval where required -> Task Coordinator schedules
-> module step executes through gateway -> evidence -> verify
-> task state/result persisted -> chat/history projection
```

Định hướng:
- Resolve model/effort: module override -> Workspace default -> provider default. Phải validate capability thực tế.
- Module không được tự dùng token, đọc transcript module khác hoặc tự sửa Project Knowledge canonical.
- Changes liên quan source/asset qua staged writes, SHA/precondition check, diff, approval, compile/Console và rollback/repair nếu cần. `WorkspaceToolRegistration` phải khai báo risk, Edit/Play mode, trusted target resolver và executor; đừng lấy target trực tiếp từ prompt mà không validate.
- Test gameplay input phải đi qua observer/raycast-ready guard; không gọi trực tiếp popup methods để tạo Pass.
- Unity Editor/domain reload có thể làm gián đoạn task: host phải đánh dấu Interrupted, không replay.
- Các module không tự tạo AI process riêng; khi có nhiều module, Coordinator phải serialize shared Codex turn cho đến khi hỗ trợ concurrency được chứng minh.
- Cross-module requests (Design đề nghị Test validate level) là *task dependency* giữa hai module, không ghi trực tiếp vào Test ledger hoặc chạy ngầm mà không quyền.

## 5. Checklist tạo module mới

1. Confirm correct project; đọc `README.md`, `ARCHITECTURE.md`, `TASK_ENGINE_DESIGN.md` và các script liên quan.
2. Định nghĩa contract module (stable ID, tools, knowledge, permissions, input/output, evidence format, cancellation semantics).
3. Viết domain adapter và verification độc lập; sử dụng `IWorkspaceAuthorizedToolGateway` khi có side effect.
4. Tách persistence và conversation theo ModuleId; tuyệt đối không dùng `AIPlaytesterData/ledger.json` của Test làm store chung.
5. Khai báo model/effort override keys riêng, không rename persisted keys cũ.
6. Viết UI adapter (WorkspaceModule + WorkspaceChatPanel nếu cần); chỉ đăng ký trong Modules khi đang hoạt động.
7. Kiểm tra unit/contract, multi-instance, session reload, approval deny, timeout, idempotency, evidence, GUI resize và Console.
8. Cập nhật tài liệu và manifest export; smoke-test package trong project khác.

## 6. Việc làm ngay sau batch A

Task Store, Core Tool Gateway và Coordinator độc lập có 33 + 36 + 41 mock checks PASS. Tiếp theo hoàn thiện production baseline/permission/Agent turn binding, rồi tích hợp Test theo từng capability, giữ nguyên ledger cũ. Không tái cấu trúc toàn bộ Test ledger hay thay vòng đời gameplay trong batch làm hợp đồng.

## E2 Module Agent binding

Module Test can submit an explicit read-only Codex planning turn through `WorkspaceTestCodexPlanModule` and a separate per-task thread/turn. The task planner does **not** reuse `AgentConversation` or the legacy Test thread. Do not use the Codex response as gameplay verification or user approval. This adapter is currently limited to Test and requires manual invocation; see `CODEX_TASK_TURNS.md`.

## Provider selection contract

Domain Test/Design/Dev modules should depend on `IWorkspaceAgentProvider`, not on `EmbeddedCodexSession`. Workspace selects an installed provider by stable ID; providers must implement their own login, model/effort capabilities, conversation/turn status and cancellation. `WorkspaceAgentProviderHost` currently registers only Codex, so no unsupported agents appear in the UI. 14 mock checks PASS; details and acceptance in `AGENT_PROVIDERS.md`.
