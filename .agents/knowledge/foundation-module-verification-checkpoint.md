---
knowledgeType: checkpoint
topics: foundation verification, campaign 5d, local notifications, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-03
evidence: current position reconciled through current-source Campaign 5C3 Shop and IAP integration evidence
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
- **Last complete local gate:** Campaign 5C3, real IAP composition, bounded
  startup, and Shop/Restore presentation.
- **First incomplete slice:** Campaign 5D, LocalNotifications permission,
  scheduling, cancellation, and Game composition.
- **Current recorded evidence:** `nunit-contract` request
  `23c829bf322a4047a2d8f16bb0169d97` passed 15/15 selected contract and
  composition tests; Unity Test Runner request
  `c67d6f15a13848bd995c262019038210` passed 7/7 startup and scene-lifecycle
  tests. Both used source hash
  `0444c702dcd9388fc57a2986d631ec03d54df5ad1764e285b7fcb94a7d35a9dd`
  with zero compiler errors or warnings. The exact Shop PlayMode fixture passed
  1/1 through Bootstrap startup, popup reuse, and shutdown in a fresh NUnit XML;
  its bridge terminal timed out after the Enter/Exit Play Mode callback reload.
- **Next campaign boundary:** Campaign 5D owns LocalNotifications while IAP
  store sandbox, backend receipt, native interruption, provider Restore, and
  target-device checkpoints remain deferred.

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

These completion statements preserve the local gates recorded in the full
plan. Their provider, physical-input, visual, allocation, performance, and
target-device exclusions remain deferred where recorded; local completion does
not silently promote those boundaries.

## Next safe action

1. Preserve the validated asynchronous import/reload repair and explicit
   contract runner. For Enter/Exit Play Mode, accept only a fresh exact NUnit
   result correlated to the current source when the callback terminal is lost.
2. Define Campaign 5D around LocalNotifications permission ownership,
   immediate and scheduled delivery, cancellation, restart behavior, and the
   smallest real Game consumer.
3. Keep notification platform/provider and target-device behavior explicitly
   deferred until separately authorized checkpoints.
4. Keep IAP fulfillment exclusively in the processor; Shop callbacks remain
   presentation-only.

The detailed request identities, package A/B test, prebuild probe, correlated
Editor message, and failure classification remain in the full plan and the
[Automation incident history](unity-filesystem-automation-incident-history.md).

## Remaining sequence

1. Complete remaining Campaign 5 LocalNotifications work through separately
   approved slices.
2. Complete Campaign 6 Diagnostics and full application integration.
3. Run Phase 1C final reference-application and device gates.
4. Close retained provider, store, notification, physical-input, visual,
   allocation, performance, and target-device checkpoints where required.

## Maintenance

- Advance only to the first incomplete slice.
- Record validated progress; implementation or compilation alone does not
  complete a behavioral gate.
- Preserve deferred provider and device work explicitly.
- Do not duplicate detailed evidence from the full plan or API ledger here.
- Do not archive or clear this checkpoint until every campaign finishes and the
  user confirms the complete plan is done.
