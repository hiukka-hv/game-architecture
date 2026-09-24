---
knowledgeType: checkpoint
topics: foundation verification, campaign 6a4, diagnostics, startup routing, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-24
evidence: current position reconciled through Campaign 6A4 stable Runtime Debug group evidence
freshness: source-bound
invalidatedBy: changed source, newer Unity evidence, campaign advancement, or an approved scope change
---

# Foundation Module Verification Checkpoint

## When to use

Read this checkpoint when selecting or resuming Foundation module verification
work. Read the
[full campaign plan](foundation-module-verification-campaign-plan.md) only when
changing campaign scope, order, obligations, or completion gates, or when its
detailed evidence history is required.

## Authority and freshness

This record identifies the last validated planning position; it is not
current-source, Editor, provider, or device evidence. Before mutation, inspect
the relevant current source, working-tree diff, configuration, and evidence
identity. Query the machine API snapshots through their owning tool rather than
copying historical counts or fingerprints from the full plan.

The full campaign plan remains canonical for campaign design. The
[coverage ledger](module-public-api-coverage-ledger.md) remains canonical for
verified module and API evidence. The
[readiness matrix](foundation-module-readiness-matrix.md) remains an adoption
and execution-readiness record, not behavioral proof.

## Current position

- **Phase:** Foundation Phase 1A module verification.
- **Last complete local gate:** Campaign 6A4, stable Runtime Debug workflow
  groups with backward-compatible providers and responsive group navigation.
- **First incomplete slice:** reconcile the remaining Diagnostics public API,
  control/async semantics, release gating, and real-application integration.
  The approved Data/Logs and simplified Dev/QA source slice now passes its
  automated gate: after user-owned Editor recovery, Unity request
  `5e62e018f1c54d3a8309ec8e1dd51c0f` passed 27/27 focused cases with zero
  compiler errors/warnings at source hash
  `56943e86163dcf4359affb8d4bcb0ebb1b6e282d846e31ab931132187cfc8ac2`.
  Fresh architecture Doctor passed 9/9 and evaluation 6/6. See
  [Diagnostics boundaries](runtime-diagnostics-boundaries.md) for the narrower
  evidence and outstanding user/device workflows; do not equate this source
  gate with complete runtime Diagnostics verification.
- **Current recorded evidence:** NUnit contract request
  `4b378ed0c3cf4abeb62fa3716e3e708e` passed 13/13 focused Diagnostics
  grouping, compatibility, invalid-input, navigation-state,
  responsive-layout, lifecycle, and provider-failure cases at source hash
  `17ebdb22e2fceab92b4530f8144ce01cbbde5e43f202abe0421e2aa209e6253a`.
  Unity reported zero compiler errors or warnings. The refreshed architecture
  manifest hash is
  `54bc7d54316dbfc8172fca81674492f133b541c78de55f37f771f57894547765`;
  Architecture Doctor passed 9/9 checks and evaluation passed 6/6 scenarios.
- **Next campaign boundary:** Campaign 6 owns Diagnostics and complete
  application integration while store/provider, notification, physical-input,
  visual, performance, and target-device checkpoints remain deferred.
- **Temporary priority:** continue Diagnostics without reopening gameplay,
  which remains excluded because its implementation will be replaced. Keep
  mobile interaction, visual, allocation, performance, and target-device
  claims pending until their own evidence exists.

Application UI remains the visual host for Analytics consent. Analytics owns
its optional decision requirement and presentation. Advertising CMP, tracking
authorization, age or parental policy, account-data rights, IAP policy, and
notification permission remain independently optional capabilities owned by
their respective modules or Game composition.

## Completed local gates

- Campaign 0A inventory, 0B1 evidence-candidate mapping, 0B2A readiness matrix,
  and 0B2B first-blocker design.
- Campaign 1 Settings and UI foundation, all four slices.
- Campaign 2 gameplay entry and scene handoff, both slices.
- Campaign 3 gameplay runtime loop.
- Campaign 4 Network, RemoteConfig, Analytics, and Game-owned integration.
- Campaign 5A1 Privacy-to-Analytics composition.
- Campaign 5A2 Analytics-owned consent presentation.
- Campaign 5B1 Advertising contract fixture batch.
- Campaign 5B2 rewarded-game Advertising consumer.
- Campaign 5C1 IAP contract and DI-aware composition.
- Campaign 5C2 Game-owned IAP fulfillment and restart recovery through Save.
- Campaign 5C3 real IAP composition, startup, and Shop/Restore presentation.
- Campaign 5D1 LocalNotifications immediate scheduling, restart-safe group
  cancellation, and ownership save-failure cleanup.
- Campaign 5D2 Game-owned notification permission action, daily engagement
  reminder, Settings presentation, and exact registry-backed ownership.
- Campaign 6A1 Diagnostics provider validation, deterministic registry order,
  lazy page creation, cached failure containment, and host lifetime cleanup.
- Campaign 6A2 explicit application/shared service ownership, no cross-scope
  fallback, and scope-specific missing-service failures.
- Campaign 6A3 phone-first Runtime Debug navigation, lazy vertical page picker,
  compact tools layout, picker-first dismissal, and deterministic geometry.
- Campaign 6A4 stable Overview/Modules/Data/Logs grouping,
  backward-compatible provider extension, group-local navigation, disabled
  empty destinations, and responsive group geometry.

These completion statements preserve the local gates recorded in the full
plan. Their provider, physical-input, visual, allocation, performance, and
target-device exclusions remain deferred where recorded; local completion does
not silently promote those boundaries.

## Next safe action

1. Reconcile the remaining Diagnostics public surface and verify control,
   async/cancellation, release-gating, logging, and real-service behavior
   through its owning application integration.
2. Preserve the validated asynchronous import/reload repair and explicit
   contract runner. For Enter/Exit Play Mode, accept only a fresh exact NUnit
   result correlated to the current source when the callback terminal is lost.
3. Continue Campaign 6 full-application integration, reusing the closed
   Diagnostics service-scope and local mobile-shell slices without reopening
   their ownership.
4. Keep store/provider, notification platform, physical-input, visual,
   performance, and target-device behavior explicitly deferred until their
   separately authorized checkpoints.
5. Keep IAP fulfillment exclusively in the processor; Shop callbacks remain
   presentation-only.

The detailed request identities, package A/B test, prebuild probe, correlated
Editor message, and failure classification remain in the full plan and the
[Automation incident history](unity-filesystem-automation-incident-history.md).

## Remaining sequence

1. Complete Campaign 6 Diagnostics and full application integration.
2. Run Phase 1C final reference-application and device gates.
3. Close retained provider, store, notification, physical-input, visual,
   allocation, performance, and target-device checkpoints where required.

## Maintenance

- Advance only to the first incomplete slice.
- Record validated progress; implementation or compilation alone does not
  complete a behavioral gate.
- Preserve deferred provider and device work explicitly.
- Do not duplicate detailed evidence from the full plan or API ledger here.
- Do not archive or clear this checkpoint until every campaign finishes and the
  user confirms the complete plan is done.
