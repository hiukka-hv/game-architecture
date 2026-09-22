---
knowledgeType: checkpoint
topics: foundation verification, campaign 5d, local notifications, startup routing, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-23
evidence: current position reconciled through Campaign 5D2 evidence and the user-approved temporary Bootstrap-to-scene-init review boundary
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
- **Last complete local gate:** Campaign 5D2, explicit Game-owned notification
  permission and engagement composition.
- **First incomplete slice:** Campaign 6, Diagnostics and full application
  integration.
- **Current recorded evidence:** `nunit-contract` request
  `06bdb05828c54877ab7420324f5aac84` passed 35/35 focused
  LocalNotifications and Game presenter tests at source hash
  `3a26afd90bedf2b01fcc34860d6109af67ab0105637553e62d62e953ed050b55`.
  Unity Test Runner request `26dec96a23c14499a2a60ab6a43d5cc4`
  passed 3/3 Settings popup composition and lifecycle tests at the same hash.
  All required assemblies were verified with zero compiler errors or warnings.
- **Next campaign boundary:** Campaign 6 owns Diagnostics and complete
  application integration while store/provider, notification, physical-input,
  visual, performance, and target-device checkpoints remain deferred.
- **Temporary priority:** before Campaign 6 continues, harden only the
  Bootstrap -> startup -> route -> scene-initialization path. Gameplay is
  intentionally excluded because its implementation will be replaced. This
  priority does not advance the campaign or reopen completed gameplay evidence.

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

These completion statements preserve the local gates recorded in the full
plan. Their provider, physical-input, visual, allocation, performance, and
target-device exclusions remain deferred where recorded; local completion does
not silently promote those boundaries.

## Next safe action

1. Continue the bounded Bootstrap-to-scene-init review from the locally verified
   failure-containment changes recorded in `startup-loading-boundary.md`; keep
   gameplay excluded and retain visual, Play Mode, provider, and device gates.
2. Include the generated architecture manifest in a separately approved
   Campaign 6 planning slice and refresh it before relying on architecture
   queries; the current Doctor result is stale only on manifest freshness.
3. Preserve the validated asynchronous import/reload repair and explicit
   contract runner. For Enter/Exit Play Mode, accept only a fresh exact NUnit
   result correlated to the current source when the callback terminal is lost.
4. Define Campaign 6 around bounded Diagnostics and full-application
   integration, reusing the verified consumers without reopening their module
   ownership.
5. Keep store/provider, notification platform, physical-input, visual,
   performance, and target-device behavior explicitly deferred until their
   separately authorized checkpoints.
6. Keep IAP fulfillment exclusively in the processor; Shop callbacks remain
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
