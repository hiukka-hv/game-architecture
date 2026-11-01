# Task Engine — thiết kế nền tảng (v0, 2026-10-28)

**Trạng thái:** Đã có Core contracts, transition policy và **Task Store v1 độc lập** (journal + CAS + idempotency + backup). Bộ Diagnostics chạy trong Unity: **33/33 kiểm tra PASS** ngày 2026-10-28. **Đã có** Batch C Core Tool Registry/Gateway, với 36/36 mock checks PASS. **Đã có** Batch D Task Coordinator (41/41 mock checks PASS) và các Editor adapter fail-closed; **chưa có** production verified baseline provider, user approval authority, write-capable tool executors hoặc production Agent dispatcher đa module. Batch E2 đã có task-scoped Codex Planning Host và một lượt Codex live PASS ngày 2026-10-28; 34 kiểm tra turn correlation, 8 MCP inventory và 42 passive-item checks cũng PASS. Chưa có AI gameplay. Batch E1 hiện có **read-only Test ledger/scene task** (9/9 integration checks PASS), không gameplay. Xem [TASK_STORE.md](TASK_STORE.md), [TOOL_GATEWAY.md](TOOL_GATEWAY.md) và [TASK_COORDINATOR.md](TASK_COORDINATOR.md) để biết phạm vi kiểm chứng và giới hạn.

## 1. Mục tiêu

Unity AI Workspace là nền tảng thực hiện tác vụ AI trong Unity, không phải công cụ Test riêng.
Workspace giữ Agent sign-in, chọn model/effort mặc định, Knowledge, Skills, quyền và orchestration. Module cung cấp chuyên môn (Test, Design, Dev, Optimization) cùng bộ tools/verification riêng. Module mới không tạo EditorWindow tổng, Codex session hoặc ledger chung mới.

Luồng dùng chung:

```text
User -> Module task request
     -> capture project context/baseline
     -> plan steps / required capabilities
     -> review and permission gate
     -> execute step through authorized tool gateway
     -> observe, collect evidence
     -> verify against acceptance criteria
     -> commit result + history
```

Điểm quan trọng: đọc source không phải verify gameplay; apply file không phải compile success; compile success không phải GUI/runtime success. Chỉ chứng cứ phù hợp mới cho phép hoàn tất.

## 2. Ranh giới thành phần

| Layer | Trách nhiệm | Không làm |
| --- | --- | --- |
| Core.Tasking | Task ID/Module ID, request/step/result, trạng thái, guard chuyển trạng thái, hợp đồng module và tool gateway | Unity API, EditorPrefs, disk, network, Codex, game input |
| Agent Adapter (Editor) | Một phiên đăng nhập, model/effort resolved, dispatch lượt AI | Không quản lý trực tiếp ledger Test, không tự bypass approvals |
| Task Coordinator (Core isolated v1) | Queue tuần tự trong một instance, lifecycle, cancellation, explicit recovery, scope từng task | Chưa dispatch Codex task thật hoặc phục hồi queue từ disk |
| Task Store (Core v1 đã tạo, chưa tích hợp) | Lưu journal task theo ID, atomic replace/backup, revision/CAS, receipt và idempotency | Không ghi đè TestLedger đang hoạt động |
| Permission + Tool Gateway (Core v1 mock-verified) | Registry, scoped permission/mode/revision guard, idempotent execution boundary, persisted receipts | Host chưa có trusted permission/context providers hoặc real executors |
| Project Knowledge | Snapshot source hash, dependency, revision, needs_revalidation | Không tuyên bố runtime valid từ static scan |
| Module adapter | Plan, execute domain steps thông qua gateway, verify chuyên biệt | Không tự mở phiên Agent, không trực tiếp sửa dữ liệu module khác |
| Editor UI | Workspace/Modules nav, Chat, Tasks, Runs, settings, cards | Không chứa execution logic hoặc persistence |

**Hiện trạng:** `Editor/WorkspaceModule.cs` chỉ là contract **UI** (Id, Title, Pages, DrawPage). `Core/Tasking/IWorkspaceTaskModule` là contract **thực thi nhiệm vụ** (PlanAsync, ExecuteStepAsync, VerifyAsync). Chúng không được trộn vào nhau. UI adapter có thể được tái sử dụng độc lập.

## 3. State machine

Trạng thái `WorkspaceTaskState`:

- Created -> Planning / Cancelled.
- Planning -> Ready / WaitingApproval / Blocked / Failed / Cancelled.
- Ready -> Running / WaitingApproval / Blocked / Cancelled.
- WaitingApproval -> Ready **chỉ khi approval được giải quyết** / Blocked / Cancelled.
- Running -> WaitingApproval / Verifying / Paused / Blocked / Interrupted / Failed / Cancelled.
- Verifying -> Completed **chỉ khi verificationPassed=true** / Blocked / Interrupted / Failed.
- Paused, Blocked, Interrupted -> Ready **chỉ sau revalidation** / Cancelled.
- Completed, Failed, Cancelled: terminal. Retry tạo task hoặc attempt mới có ID riêng; không tái sử dụng tool-call key cũ.

`WorkspaceTaskTransitionPolicy` đã mã hóa các cạnh hợp lệ; nó không thay thế persistence, approval hoặc verification thực tế. `approvalResolved`, `revalidated`, `verificationPassed` phải được Task Coordinator cấp dựa trên chứng cứ; AI và UI không tự gán cờ.

### Bất biến bắt buộc

1. Task ID, Module ID, Step ID và tool idempotency key ổn định; hiển thị module "Test" nhưng module ID hiện tại vẫn là `playtest`.
2. Tool có side effect chỉ được gọi qua `IWorkspaceAuthorizedToolGateway`, sau khi host xác thực quyền, precondition và scope. Pure contract không tự ngăn code gọi API ngoài gateway: kiểm thử và review adapter phải bảo đảm điều này.
3. `Completed` cần verification evidence; `Blocked` cần lý do; `Failed` không được ghi "Pass".
4. Khi domain reload, mất kết nối, timeout hoặc kết quả chưa rõ: đánh dấu Interrupted/Blocked; đọc lại trạng thái và evidence trước khi tiếp tục. Không phát lại gameplay input mù hoặc assume tool chưa chạy.
5. Project baseline/hash thay đổi: đặt needs_revalidation; không dùng kế hoạch cũ để ghi code/assets khi context không còn hợp lệ.
6. Cancelled không đồng nghĩa rollback thành công. Kết quả ghi dở phải được quan sát, ghi nhận, và xử lý riêng.
7. Tool output và evidence là dữ liệu không tin cậy; không biến chúng thành instruction hay approval mới.

## 4. Agent, concurrency và tool execution

Giai đoạn đầu: **một active Agent turn** tại một thời điểm, vì EmbeddedCodexSession hiện là singleton. Task Coordinator dự kiến queue theo module/task. Các thao tác read-only có thể phân tích song song trong tương lai nếu agent/tool adapter chứng minh thread-safe; mọi thay đổi Unity Editor/gameplay phải chạy tại main thread theo quy định Editor và theo khóa phù hợp. Không giả định các MCP/gameplay actions idempotent.

`WorkspaceToolCall` gồm TaskId, ModuleId, StepId, ToolId, IdempotencyKey, ArgumentsJson và ExpectedProjectRevision. Trước tác vụ có side effect, gateway dự kiến:

1. Kiểm tra module đăng ký và tool ID allowlist, quyền của Agent và project/session.
2. Kiểm tra expected revision, Unity Edit/Play mode, target và safety preconditions.
3. Persist intent + idempotency key trước khi gửi lệnh.
4. Thực hiện một lần; lưu response / receipt / evidence; nếu timeout, xác minh hậu quả trước retry.
5. Chuyển kết quả sang StepResult rồi Verification; không suy đoán Pass từ status "Applied".

Scope permission: theo task, tool, target, mức độ rủi ro và thời hạn; cấp quyền một lần khác quyền cả session. Luồng từ chối phải không tạo side effect.

## 5. Lưu trữ Task Store v1 (đã có class độc lập, chưa nối runtime)

Đã tạo `WorkspaceTaskStore` với schema v1, revision/CAS, event history chỉ nối thêm theo logic, file JSON nguyên bản được ghi lại bằng atomic replace/backup mỗi commit (không phải physical append log). Host phải chỉ định thư mục **ngoài Assets**; hiện chưa có default path hay tự migration. Source of truth của Test vẫn là `AIPlaytesterData/ledger.json`. `TASK_STORE.md` mô tả chi tiết API và recovery.

Một task record cần: TaskId, ModuleId, ProjectId, Task status, Request, Agent profile effective, baseline/source stamps, step plan + step states, active approval, tool idempotency keys/receipts, verification record, evidence references, revision, created/updated UTC, failure or block reason. Không lưu token/secret trong task record.

Write protocol: serialize -> temp -> fsync khi hỗ trợ -> atomic replace/backup -> increment revision; lock per task và single writer cho store. Fail read phải giữ bản gốc, không ghi đè snapshot hỏng.

Phân tách dữ liệu:
- Test: hiện giữ `AIPlaytesterData/ledger.json`, `conversation.json`, Exchange và evidence như cũ.
- Modules tương lai: có scope dữ liệu/IDs riêng; không tái sử dụng Test ledger hay message IDs.
- Workspace: chỉ có summary/index để điều hướng; không sở hữu mọi ledger nghiệp vụ.

## 6. Knowledge và scope thực thi

`WorkspaceTaskRequest.KnowledgeRevision` là dấu mốc context được host đưa vào; hiện chưa có cơ chế hash tổng dự án được đảm bảo. Project Knowledge cần lưu source hash, scene/prefab/settings/dependency và phạm vi coverage; khi thiếu, UI báo **unverified**. Module báo những dependency cần cho task. Plan chỉ hợp lệ trong context còn được xác minh.

## 7. Thứ tự tích hợp thực tế

| Batch | Công việc | Exit criterion |
| --- | --- | --- |
| A — hiện tại | Core contracts + state transition policy + thiết kế tài liệu | Compile clean; không thay Test runtime |
| B — completed as isolated component | Task Store + schema, validation, CAS, idempotency, tests | 33/33 checks PASS trong Unity (bao gồm hai store instance và file lock); chưa kiểm thử race đa tiến trình thật hoặc tích hợp Agent |
| C — isolated Core complete | Tool Registry + fail-closed Gateway + cancellation/context guard | 36/36 mock diagnostics PASS in Unity; no real Unity executors or approval authority yet |
| D — Core isolated verified | Coordinator, queue tuần tự, Editor availability/context/deny adapters, recovery | 41/41 mock checks PASS; project Knowledge stamp + production Codex binding còn thiếu |
| E | Test adapter nối Task Engine từng bước, giữ ledger và exchange cũ | Existing test runs/evidence không thay đổi; regression verified |
| F | UI Tasks/Progress chung, module-level history + evidence | Chat/Tasks/Runs consistent, narrow/wide UI verified |
| G | Module Design pilot rồi Dev | Module mới không cần fork Agent, Chat hay Scheduler |

Batch nào chưa được xác minh thì không gắn "Ready" hay hiển thị như chức năng đã hoàn thiện.

## 8. Verification matrix

- Valid/invalid status transitions; terminal task không thể đi tiếp.
- WaitingApproval không thể chạy thiếu approval.
- Verifying -> Completed cần verificationPassed và refs của chứng cứ.
- Paused/Blocked/Interrupted -> Ready cần revalidated=true.
- Tool call duplicate, timeout trước/sau side effect, restart Unity và source stamp mismatch.
- Tool deny không phát input và không chỉnh Asset; raycast guard Test không bị tắt.
- Concurrent task scheduling / Edit/Play reload / approval bị bỏ dở.
- Task Store corrupt snapshot và read-only errors không xóa dữ liệu gốc.
- Module scopes: Test không lẫn history Design/Dev; model/effort overrides độc lập.
- Copy/export tool không mang theo token, project ledger, Exchange evidence cá nhân.
- UI/Console compile chỉ là điều kiện cần, phải kiểm chứng Editor runtime riêng.

## 9. Ngoài phạm vi Batch A/B

Không đổi Test module ID `playtest`, `AIPlaytester` namespace, persisted preferences hay đường dẫn cũ. Không can thiệp Unity Live Bridge. Không thực hiện gameplay để chứng minh hợp đồng mới. Chưa chuyển Project Discovery sang shared Agent (hiện dùng API key/endpoint riêng). Không đưa Tabs Tasks/Settings giả lên UI trước khi có workflow thật.

## Batch B verification note

Unity 6000.3.10f1, project Villians-Escape. 2026-10-28: compile successful; the temporary-directory Batch B diagnostic completed 33 checks. This does **not** establish crash-safety on every filesystem, multi-process stress behavior, security of approvals, gameplay verification, or end-to-end Test integration. The diagnostic command is manual only and does not run on Editor startup.

## Batch C verification note (2026-10-28)

`WorkspaceToolRegistry` and `WorkspaceAuthorizedToolGateway` now exist as isolated Core components. Unity 6000.3.10f1, project Villians-Escape: compiler clean and 36/36 mock checks PASS. Scope binds project/module/task/tool/target/revision and UTC expiry; mutation risks require explicit trusted approval, while read-only still requires policy authorization. The gateway reserves a task intent before execution, rejects duplicates, records permission receipt references, and treats an exception/cancellation after dispatch as OutcomeUnknown requiring external observation. It does **not** provide real approval cryptography, validated project baseline, Unity main-thread scheduling or live Test/Dev tools. See `TOOL_GATEWAY.md`.

## Batch D verification note (2026-10-28)

Unity 6000.3.10f1, Villians-Escape: 41/41 mocked coordinator checks PASS. This verifies single-instance task queue and lifecycle with fake Test/Design modules, not actual Codex task orchestration or Unity gameplay. Failed and unknown verification verdicts are persisted before a task becomes Failed or Blocked. Diagnostics run manually only. See `TASK_COORDINATOR.md`.

## Batch E1 verification (2026-10-28)

The first real project integration is a restricted **local read-only** Test inspection, not autonomous gameplay. A verified fingerprint covers the saved active scene file and Test ledger bytes only, not the entire Unity project. A user-initiated task passes through the shared Coordinator, Registry, scoped one-call consent, Gateway and separate Task Store. It does not submit a Codex turn or edit AIPlaytesterData. Unity integration smoke test: 9/9 PASS with real ledger/scene reads and a temporary journal. See `TEST_INTEGRATION.md`.

## Batch E2 tracking (2026-10-28)

Read-only Codex QA planning can now be initiated explicitly through a separate task-scoped app-server thread and turn. The existing Test Chat thread and conversation history remain separate. A single shared Codex Busy gate serializes task turn and legacy Test chat. 34 synthetic tracker checks passed; **one read-only live Codex Planning turn verified on 2026-10-28**, not gameplay. A real user approval authority for gameplay/write tools is NOT implemented. Read `CODEX_TASK_TURNS.md`.

## Provider-neutral Agent foundation

`Core/Agents` defines task-scoped Agent request/result and `IWorkspaceAgentProvider`. `Editor/WorkspaceAgentProviderHost` registers only Codex, which wraps `EmbeddedCodexSession`; Test E2 planning uses the provider interface, not the Codex protocol directly. 14 mock checks PASS; Codex has one verified read-only live planning turn, no other agent has been connected or validated. Task Engine remains transport-agnostic; see `AGENT_PROVIDERS.md`.

## E2 security hardening

A task turn now fails closed if `mcpServerStatus/list` for the task thread is not provably empty. The existing shared Codex app-server launches `ai_playtester` MCP, so planning is intentionally blocked before model execution in this environment. 8 inventory checks + 34 tracker checks PASS; there is no verified live task turn yet. Next: independently isolated planning transport and trusted approval workflow before gameplay. See `CODEX_TASK_TURNS.md`.

## E2 Codex isolated Planning Host

A separate Codex app-server process now hosts read-only task planning, without inheriting the legacy Test MCP configuration. It uses OS-user-local CODEX_HOME and scratch cwd, reviewed tool-disabled config, separate browser sign-in, per-thread MCP check and no access to gameplay dispatch. The Provider interface routes Codex planning here and stops overlap with legacy Test Chat. 15/15 static/mock checks PASS; live auth/turn/sandbox verification and scoped production approval still pending. See `PLANNING_HOST.md`.

## Trusted Editor approval and live E2 acceptance pending (2026-10-28)

One-time Editor approval dialog and preview are now implemented for later Gateway integrations. 18 synthetic permission checks PASS, no real mutation executors enabled. Manual `Verify Live Codex Planning` checks a real signed-in isolated Codex turn against the Test ledger/scene before and after; it has not run because the bridge menu allowlist is empty and the Planning Host must be authenticated locally. Documented in `EDITOR_PERMISSION_AUTHORITY.md` and `PLANNING_HOST.md`.

## E2 signed-in Codex Planning acceptance

Unity Console confirmed `LIVE CODEX PLANNING PASS` for task `127325a2f85747fc98f2ca7cc51dd887` at 2026-10-28T13:42:32Z, with real Conversation ID/Turn ID and unchanged bounded E1 Test ledger/scene fingerprint. The earlier task was Blocked and never replayed. E2 read-only planning acceptance is complete; production mutation approval flow and E3 gameplay remain separate, unverified features. See `PLANNING_HOST.md`.

## Batch E3 phase 1 — Gameplay Observation

Implemented a bounded runtime hierarchy/UI snapshot with Play Mode-only context, distinct play-session revision, read-only capability/consent, journal receipts and persisted hash-checked observation files outside Assets. No AI-driven input or gameplay automation is registered. Real scene hierarchy has been inspected through the Unity connector, but the E3 task has **not yet been validated through its manual Play Mode diagnostic**. `GAMEPLAY_OBSERVATION.md` documents acceptance and limits; action adapters remain gated behind approval and a separately reviewed test plan.
