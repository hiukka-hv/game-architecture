---
document_id: "UA-TOOLS-AUTOMATION"
title: "Automation and Packaging"
document_type: "tool-index"
status: "generated"
verification_level: "repository-evidence"
implementation_state: "mixed"
last_verified_at: "2026-11-30T15:15:38.1305310Z"
project_fingerprint: "a120ebdb10a23896f92b7d237fb67b19f8376f5b92f63f74a0709421502349f2"
source_scope:
  - "Tools/UnityArchitect.Automation/README.md"
  - "Tools/UnityArchitect.Packaging/README.md"
  - "Tools/UnityArchitect.PublicApi/README.md"
---
# Automation and Packaging

## Filesystem automation

The Unity automation bridge accepts bounded compile/test requests tied to source hashes and writes machine-readable results. Domain reload, timeout, stale active state and exact NUnit result freshness are explicit lifecycle boundaries. See [Automation README](../../../Tools/UnityArchitect.Automation/README.md).

## Package export

Package specifications map approved source directories into versioned UPM packages with explicit internal and consumer dependencies. 39 package specifications are present. See [Packaging README](../../../Tools/UnityArchitect.Packaging/README.md).

## Public API inventory

The inventory tool reads imported assemblies, uses declared source fallback only where configured, and generates identity plus evidence-navigation snapshots. See [Public API README](../../../Tools/UnityArchitect.PublicApi/README.md).
