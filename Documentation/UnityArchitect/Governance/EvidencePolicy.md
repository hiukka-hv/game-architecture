---
document_id: "UA-GOV-EVIDENCE"
title: "Evidence Policy"
document_type: "governance"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "policy"
last_verified_at: "2026-11-19T19:10:24.1227590Z"
project_fingerprint: "08fae4e4ce4eb21497c9154af602a1e115a09c73a6a05804a98fc61a085f7d47"
source_scope:
  - "AGENTS.md"
  - ".agents/knowledge/module-public-api-coverage-ledger.md"
  - ".agents/knowledge/foundation-public-api-inventory.json"
  - ".agents/knowledge/foundation-public-api-evidence-candidates.json"
---
# Evidence Policy

## Classification

- **Verified project fact**: read directly from source, assets/config, a fresh manifest or a current validation result.
- **Curated behavioral evidence**: the coverage ledger links the API/contract to a specific test, consumer, lifecycle, Editor or device evidence.
- **Reference candidate**: a compiled test/consumer references the API; read its behavior before treating it as proof.
- **Inferred structure**: a relationship inferred from names/types/paths; always label it as inference.
- **Pending**: no sufficiently authoritative evidence yet, or the evidence is stale or missing.

## Boundaries

The inventory proves public-surface identity and drift. The candidate map supports navigation. Neither replaces the coverage ledger, runtime evidence or device measurement. Generated documentation does not change semantic status and does not turn plans into implementation.

## Refresh

1. Import source in the correct Unity project and export the manifest.
2. Require Architecture Doctor to pass 9/9.
3. Regenerate the inventory and the evidence-candidate map.
4. Run the documentation exporter.
5. Run the exporter with `--check` and review the diff before publishing an Evidence Pack.
