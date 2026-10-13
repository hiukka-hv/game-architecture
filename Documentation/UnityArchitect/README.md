---
document_id: "UA-DOCS-INDEX"
title: "Unity Architect Documentation"
document_type: "index"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "generated-from-current-evidence"
last_verified_at: "2026-10-13T13:53:56.4441101Z"
project_fingerprint: "a82da5b2fd868f366fcea743e15afbf093f78bbd1f3311f626b5659fc731ba29"
source_scope:
  - "Library/UnityArchitect/Architecture/manifest.json"
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
---
# Unity Architect Documentation

Đây là workspace tài liệu được sinh xác định từ evidence trong repository. Nó bao phủ kiến trúc project, 34 owner module, 4951 public API, GameFlow, scene/UI/gameplay flows, công cụ và adoption.

## Bắt đầu

- [Tổng quan project](Project/Overview.md)
- [Kiến trúc và dependency](Project/ArchitectureAndDependencies.md)
- [Composition và ownership](Project/CompositionAndOwnership.md)
- [Danh mục module](Modules/README.md)
- [Public API index](Reference/PublicApiIndex.md)
- [Startup và shutdown](Flows/StartupAndShutdown.md)
- [Application routing và scene](Flows/ApplicationRoutingAndScenes.md)
- [Presentation và UI](Flows/PresentationAndUI.md)
- [Editor tools](Tools/EditorTools.md)
- [Setup project mới](Adoption/NewProjectSetup.md)
- [Evidence status](Validation/EvidenceStatus.md)

## Quy tắc đọc

`repository-evidence` nghĩa là nội dung được truy ra từ source, asset/config snapshot hoặc tài liệu canonical. Nó không có nghĩa mọi hành vi đã được test. Trạng thái semantic chỉ lấy từ coverage ledger; inventory và candidate map không tự nâng cấp verification.
