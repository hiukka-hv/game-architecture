---
document_id: "UA-GOV-EVIDENCE"
title: "Evidence Policy"
document_type: "governance"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "policy"
last_verified_at: "2026-10-11T15:45:17.6959450Z"
project_fingerprint: "17ac3d329d3e999454f75dbbb83d89eb94ea2d6bcad97fa5fe5840c48bea06ba"
source_scope:
  - "AGENTS.md"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
---
# Evidence Policy

## Phân loại

- **Verified project fact**: đọc trực tiếp từ source, asset/config, manifest fresh hoặc kết quả validation hiện hành.
- **Curated behavioral evidence**: coverage ledger đã gắn API/contract với test, consumer, lifecycle, Editor hoặc device evidence cụ thể.
- **Reference candidate**: compiled test/consumer có tham chiếu API; cần đọc hành vi trước khi coi là proof.
- **Inferred structure**: quan hệ được suy từ tên/type/path; luôn phải ghi rõ là inference.
- **Pending**: chưa có evidence đủ thẩm quyền hoặc evidence stale/missing.

## Ranh giới

Inventory chứng minh identity và drift của public surface. Candidate map hỗ trợ điều hướng. Cả hai không thay thế coverage ledger, runtime evidence hoặc device measurement. Tài liệu generated không sửa trạng thái semantic và không biến kế hoạch thành implementation.

## Làm mới

1. Import source trong đúng Unity project và export manifest.
2. Yêu cầu Architecture Doctor đạt 9/9.
3. Regenerate inventory và evidence-candidate map.
4. Chạy documentation exporter.
5. Chạy exporter với `--check` và review diff trước khi publish Evidence Pack.
