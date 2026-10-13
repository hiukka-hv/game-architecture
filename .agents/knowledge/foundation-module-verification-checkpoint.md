---
knowledgeType: checkpoint
topics: foundation verification, campaign 6a4, diagnostics, startup routing, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-29
evidence: consolidated Diagnostics host/composition/destruction gates plus startup recovery e1ea41b5e7154fa9807da2cbbc629f87; remaining interaction and player gates below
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

This is the last recorded position of the Foundation verification campaign,
not the current priority of every repository task. The 2026-10-14 documentation
split adds no runtime evidence and does not advance or complete the campaign.
Keep PlayerProgress and Foundation distribution work under their own plans.

- **Phase:** Foundation Phase 1A, Campaign 6 Diagnostics and full-application
  integration. Campaign 6A4 is the last named local campaign gate below.
- **Latest recorded consolidated gate:** Diagnostics host/composition passed
  57/57 in request `1bae18b534fd42879cedfe64c7ea3016`; actual destruction
  passed 1/1 with three scenarios in `ac9281e49ff842cf99ed1ba65e64e00e`.
  Startup recovery passed 1/1 in `e1ea41b5e7154fa9807da2cbbc629f87`,
  including isolated Save setup, Menu, shutdown and teardown. The recorded
  compiler state was clean and markers cleared. These are dated, source-bound
  results, not a fresh assertion about today's working tree.
- **Closed within that evidence:** the earlier composition registration,
  Edit Mode pool cleanup, destruction fixture and startup restoration blockers.
  Do not repeat unchanged closed gates or treat historical pending requests
  as active. Exact attempts and scope identities remain in the
  [verification history](foundation-module-verification-history.md).
- **Data acceptance boundary:** the recorded September 28 slice has 54 passing
  source-matched assertions and user-reported manual acceptance. Host/device
  details were not supplied. The clean outer automation gate and slow reload
  remained separate open engineering issues in that record.
- **First incomplete work:** reconcile remaining Diagnostics public API,
  control/async/logging semantics and real-service integration against current
  source and the owning ledger before selecting a new implementation slice.
- **Unverified/deferred gates:** production picker failure/GUI restoration,
  touch and visual workflows, Release-player exclusion, AOT, broad persistence,
  measured allocation/performance and target-device behavior. Store/provider
  and notification-platform evidence stays separate. The earlier cold Splash
  Thread Wait cause is unverified.
- **Campaign exclusion:** gameplay remains excluded from this campaign's
  temporary Diagnostics priority because its implementation was to be replaced.
  This does not override the user's current task or authorize resuming old work.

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
