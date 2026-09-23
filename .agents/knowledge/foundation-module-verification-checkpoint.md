---
knowledgeType: checkpoint
topics: foundation verification, campaign 5d, local notifications, startup routing, resume
scope: foundation phase 1a module verification
claimState: verified
confidence: high
verifiedAt: 2026-09-23
evidence: current position reconciled through Campaign 6A1 Diagnostics registry and host lifecycle evidence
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
- **Last complete local gate:** Campaign 6A1, Diagnostics provider registry and
  host lifecycle foundation.
- **First incomplete slice:** Campaign 6A2, explicit Diagnostics service-scope
  ownership before the scalable mobile shell.
- **Current recorded evidence:** Unity Test Runner request
  `6be2f74a166b47289ea9bd807abb6ead` passed 7/7 focused Diagnostics
  registry and host lifecycle tests at source hash
  `7876c1744834fee1dc31c2c633ed97078e80d6ae3c252d355e856cfab0382f3f`.
  Unity and both affected generated projects reported zero compiler errors or
  warnings. The refreshed architecture manifest hash is
  `c0f187d486b1f7868f0981e1d4f6e162c662f52a3e3c207cbca398c267e59bc5`;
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

These completion statements preserve the local gates recorded in the full
plan. Their provider, physical-input, visual, allocation, performance, and
target-device exclusions remain deferred where recorded; local completion does
not silently promote those boundaries.

## Next safe action

1. Define one explicit Game-owned Diagnostics service scope and remove the
   shared-to-application fallback without changing provider behavior.
2. After that boundary is verified, replace the fixed horizontal tab strip
   with a scalable phone-first navigation shell while keeping providers lazy
   and independent. Validate touch targets, scrolling, keyboard behavior, safe
   area, and small-screen readability on Android and iPhone.
3. Preserve the validated asynchronous import/reload repair and explicit
   contract runner. For Enter/Exit Play Mode, accept only a fresh exact NUnit
   result correlated to the current source when the callback terminal is lost.
4. Continue Campaign 6 full-application integration only after the Diagnostics
   service and mobile-shell slices close, reusing verified consumers without
   reopening their module ownership.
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
