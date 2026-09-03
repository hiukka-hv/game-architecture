---
knowledgeType: checkpoint
topics: foundation verification, campaign 5b2, advertising, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-03
evidence: current position reconciled with the campaign plan and current-source 28/28 Advertising contract evidence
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
- **Last complete local gate:** Campaign 5B1, Advertising contract fixture
  batch.
- **First incomplete slice:** Campaign 5B2, rewarded-game Advertising consumer.
- **Current recorded evidence:** request
  `701ec81908474609a5e1d09d5514e1ba` at source hash
  `883a6b1fddf4c27a226b30da752093bba67483a564614664ac78673c13e1a964`
  discovered and passed all 28 selected Advertising tests with zero compiler
  diagnostics, skipped, or inconclusive results and emitted exact NUnit XML.
  The test body completed in 0.165 seconds. No Advertising runtime source
  changed in the correction.
- **Next campaign boundary:** Campaign 5B2 must prove a Game-owned rewarded-ad
  flow and exactly-once reward commit without moving provider or product policy
  into the reusable Advertising module.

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

These completion statements preserve the local gates recorded in the full
plan. Their provider, physical-input, visual, allocation, performance, and
target-device exclusions remain deferred where recorded; local completion does
not silently promote those boundaries.

## Next safe action

1. Preserve the validated asynchronous import/reload repair and explicit
   contract runner. Do not restore the synchronous bridge callback or repeat
   the blocked Unity Test Runner routes unchanged.
2. Inspect the current Game-owned Advertising composition, gameplay reward
   ownership, and existing consumer tests before proposing Campaign 5B2.
3. Define one exact Work Order for the smallest real rewarded-ad consumer that
   commits a reward exactly once across success, close, failure, cancellation,
   and repeated provider callbacks.
4. Keep real MAX/provider behavior and device interruption explicitly deferred
   until their separately authorized sandbox or target-device checkpoints.

The detailed request identities, package A/B test, prebuild probe, correlated
Editor message, and failure classification remain in the full plan and the
[Automation incident history](unity-filesystem-automation-incident-history.md).

## Remaining sequence

1. Implement Campaign 5B2 rewarded-game consumer and remaining Campaign 5 IAP
   and LocalNotifications work through separately approved slices.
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
