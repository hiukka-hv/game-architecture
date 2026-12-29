# Workflow

The depth of the six steps in [AGENTS.md](../AGENTS.md#every-request), the same numbers. `AGENTS.md` is loaded at
the start of a session; read `Assets/Game/AGENTS.md` too when the work is in `Assets/Game`.

## 1. Classify, do nothing yet

- Read the message against the conversation:
  - A reply is read as the answer to the last question still waiting for the user. When no question is waiting, or
    it is not clear which one it answers, ask.
  - A message with several requests is split into tasks, done in the order written; each task gets its own kind.
- Kind: question, bug, change, new feature, performance, ads/purchases/revenue, review or audit, docs, release (the
  rows of the table in step 2). A task that fits two kinds takes the one with the deeper row.
- Parts touched, and the docs to read for them (the table in `AGENTS.md`). When it is unclear whether the work belongs
  to the Shell, the template or the game, ask.
- Look in [Capabilities](Capabilities.md): exists (use it), exists but short (extend it in its owner), missing (build).
- The correct behavior comes from the user or the docs, never from the current code, which may be the defect.
- A question gets an answer with evidence, the cause and a proposed fix, and nothing changes, also when it points at
  a defect. It skips the block below and stops there.
- Work that changes something starts with this block, in the user's language. Ask when the request can be read
  more than one way:

  ```text
  Understood: what is wanted, in one or two lines
  Kind:       the kind, and the depth row it follows
  Parts:      the parts touched, and the docs to read
  Exists:     what Capabilities already gives, or "missing"
  Keep:       what must not change
  Done when:  what the user will see or can check when the work is done, taken from the request; a point added
              beyond the request goes under Questions
  Questions:  the questions, or "none, going on to step 2"
  ```

- When the block asks something, stop and wait for the answer. When it does not, go on to step 2 in the same turn.

## 2. Read the rules and trace the flow, change nothing yet

1. Read the README of each part (see [Module README template](ModuleReadme.md)) and the shared rules for the kind of
   work (the table in `AGENTS.md`).
2. Read the real code: entry point, callers, data and configs, async steps.
3. Find every other user of what you will touch: Shell, template, games. A change to a public API, saved data,
   a serialized field, a GUID or a config path breaks games. Run the tools rather than search by memory:
   `find_tests.py --path <file>` for code and `find_references.py --path <asset or script>` for prefabs, scenes
   and assets, each with `--also ../<template or game>` for every project checked out next to this one
   ([Automation](../Tools/UnityArchitect.Automation/README.md)). A project that is not checked out is named as
   not searched.
4. Check the layer: does the change belong to the core, the template or the game? Game names, genre examples and
   game values never go into the core or the template.
5. Open a similar part that exists, to reuse rather than write anew. When nothing can be reused, name the part whose
   shape the new code follows, one that keeps the [Features](Features.md) rules (A5). List the other places with the
   same need: the answer should serve them too.
6. For a bug: reproduce it, or trace it to the exact line. A symptom is not a cause.
7. Compare the docs with the code. Where they differ, the code is the fact; note the doc to fix.

Output, in the user's language and this shape. Every line carries its source (file and line, or the command and
its result); a line without one goes under `Unchecked`:

```text
Flow:       the steps of the current flow → file:line
Users:      Shell / template / game → file:line, or the command run and its result
Keep:       public API, saved data, fields, GUIDs, config paths that must not change → where they are used
Cause:      (bug) the line that fails, or the log or test that reproduces it
Reuse:      what the core or template already gives for this (its Capabilities block, the README read);
            building something new instead says why
Model:      the existing part whose split, folders and names the new code follows → its folder
Similar:    the other places with the same need → file:line; changed only when the plan is approved with them
Read:       the docs and files read
Unchecked:  what is still a guess, and how to check it
```

Stop and ask when a conclusion rests on a guess, docs and code disagree on what is intended, or the scope is larger
than the request.

| Kind | Depth |
| --- | --- |
| Question | Enough to answer with evidence; answer and stop here. |
| Bug | All of the above, reproduction or exact cause required. |
| Change | All of the above except the reproduction; name the behavior that changes and the users that see it. |
| Performance | All of the above; measure the scene or flow first with a `play.run` script and its `measure` step, and give the same script for the check after the change ([Running, debugging and measuring](Tasks/RunAndDebug.md)). A target in milliseconds or megabytes is confirmed on a device. |
| Ads, purchases, revenue | All of the above; trace serialized field, overriding property and consumer before calling anything a bug. |
| Audit | Read every file of the part in full: list its classes (keep, redundant, wrong, missing), the capabilities it lacks and its main flow. |
| New feature | Items 3, 4 and 5 required; answer "would another game need it?" |
| Docs | The part's README and the code it describes; the code is the fact. |
| Release | Changes since the last release and the file list. |

## 3. Plan

Built from the output of step 2, in the user's language and this shape:

```text
State:     the cause or current state → its source from step 2
Approach:  what and why; with several ways, the recommended one first, the others and the trade-off
Parts:     the table below, for work that adds or splits a part or adds something seen or tuned
Files:     each file and its change
Affects:   each line of Users from step 2 → whether it must change too
Keep:      from Keep in step 2
Guide:     the task guide followed (Documentation/Tasks/<kind>.md), or "none yet"
Rules:     the codes that apply (for example C8, D2, E1, H2)
Check:     the tests (from find_tests, find_references), the checks by hand, what only the user can check (device)
Docs:      the README, Capabilities and changelog entries to write
Commit:    the commits, split by part, with their messages
Approval:  wait or go ahead, and why
```

`Parts` comes before any code, one row per part, by the rules H1–H11 of [Features](Features.md#rules) and
K1–K16 of [Prefabs](Prefabs.md):

| Part and its folder | Does | Script and prefab | Config fields | Connects by | Kinds |
| --- | --- | --- | --- | --- | --- |
| `<Scene>/<Function>` | one job | its own, or "none" and why | every value someone may tune | event, step or call (H9) | base class, assets, or "one" |

Under it, two lines: what adding one more kind touches, and what removing the part deletes. A change inside one
existing part writes "Parts: unchanged" and still names the config field of each new value.

A new game would need it too? Propose the core or the template in `Approach`.

Go ahead without waiting only when all hold: the work stays in the part asked for; no line of `Affects` must
change; it is not ads, purchases or revenue; nothing is deleted. In the core and template repositories every code
change is a core or template change and waits. A release or a push always waits. Commits always wait.

Anything the approved plan does not hold, found while changing: stop, say what and why, and wait for approval.

## 4. Change

Only the approved scope, by the code rules in `AGENTS.md`. Never hide an error. Need something beyond the plan:
ask, do not add it. Three failed tries at the same problem: stop, recheck the assumptions and ask.

## 5. Verify

- Run the tests of what changed.
- Run the tests of every part that uses it: the users found in step 2, their test classes.
  `Tools/UnityArchitect.Automation/find_tests.py` lists them per project. A user without tests is
  reported as "no test", never skipped silently.
- A core or template change also runs the tests of the games, on the change before it is released
  ([Testing a game on an unreleased change](../Tools/UnityArchitect.Packaging/README.md#testing-a-game-on-an-unreleased-change)).
- A bug fix adds a test that fails before and passes after; a new rule gets a test.
- Run `python -B Tools/UnityArchitect.Validation/check_source.py` (code and doc rules, tool tests). It fails on
  a new defect only; when a part is fixed, shrink the baseline (see the Validation README).
- Before a release, run every test of the repository.
- A tool checks only the rules its README lists; its pass says nothing about the others. For every new or changed
  file, answer by reading it: does each class sit in the function its work belongs to (D13, H5), does a config hold
  only the values of the part that reads it (D23, H1), is each comment allowed (B4), does each asset sit with its
  only user (D14, D38). The style of the old code around it is not an answer (A5).
- Compare the diff with `Parts`, row by row: its own folder, script and prefab, each value in the config named there,
  each connection of the kind named there. A difference is fixed or reported, never left for the user to find.
- Check each code in `Rules`: pass or fail, with its source (the line, the tool output, a render). A failed rule
  is fixed, or reported with the reason; never left unsaid.
- Check the result against `Done when` from step 1: each point → its evidence (a test, a render, a log, a measured
  value). A point without evidence is not done: say so, and how the user can check it (device, store, ads).
- Report results as they ran: a timeout or an abort is not a pass. Play Mode is checked with `play.run`; name what
  could not be checked (sound, motion, device, store, ads).

## 6. Finish

- Docs: the README of each part (by the [Module README template](ModuleReadme.md)) and [Capabilities](Capabilities.md).
  The report says which capability rows changed, or "no capability changed".
- Usage: a new feature, tool or setting gets its how-to in the README of its part.
- Changelog entry: what changed, which tests ran, what is not checked. A bug fix is one line; a refactor with no
  change in behavior needs none. A package change goes in its bundle changelog under `{{VERSION}}`.
- Notes made for the task (audit sheets, plans) are deleted when it ends; open work goes to `Documentation/Backlog.md`.
- Read the file list; leave out work in progress and Unity noise (fonts, Addressables settings, ProjectSettings).
  Commit only after the user approves, per part, with explicit paths, never `commit -a`. Message: one line
  `-type: summary` (`fix`, `feat`, `update`, `refactor`, `docs`, `chore`), no body; the configured git user is the
  only author, no co-author lines.
  Push only when asked. A release follows [Packaging](../Tools/UnityArchitect.Packaging/README.md#releasing).
- Report what was done, each `Done when` point with its evidence, each rule code with its result, which rules a
  tool checked and which were read by hand, and what was not checked.
- A rule the user settles goes into `AGENTS.md` or the docs at once.
- When the user corrects the way something was built, fixing that place is half the work. Find the rule that should
  have prevented it: missing, write it as a general rule; there but not followed, add the step or the tool check that
  would have caught it. Then list the other places with the same defect and ask whether to fix them.
