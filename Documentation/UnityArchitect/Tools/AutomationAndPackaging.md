---
document_id: "UA-TOOLS-AUTOMATION"
title: "Automation and Packaging"
document_type: "tool-index"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-28T20:16:01.6641190Z"
project_fingerprint: "e81cb0772f3a63090b46275f18b715853d72b90687853fef73940ebfdf50b0a2"
source_scope:
  - "Tools/UnityArchitect.Automation/README.md"
  - "Tools/UnityArchitect.Packaging/README.md"
  - "Tools/UnityArchitect.PublicApi/README.md"
---
# Automation and Packaging

## Filesystem automation

The Unity automation bridge accepts bounded compile/test requests tied to source hashes and writes machine-readable results. Domain reload, timeout, stale active state and exact NUnit result freshness are explicit lifecycle boundaries. See [Automation README](../../../Tools/UnityArchitect.Automation/README.md).

## Package export

Package specifications map approved source directories into versioned UPM packages with explicit internal and consumer dependencies. 38 package specifications are present. See [Packaging README](../../../Tools/UnityArchitect.Packaging/README.md).

## Public API inventory

The inventory tool reads imported assemblies, uses declared source fallback only where configured, and generates identity plus evidence-navigation snapshots. See [Public API README](../../../Tools/UnityArchitect.PublicApi/README.md).
