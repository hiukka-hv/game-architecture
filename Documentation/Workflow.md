# Workflow

The depth of the six steps in [AGENTS.md](../AGENTS.md#every-request), the same numbers. `AGENTS.md` is loaded at
the start of a session; read `Assets/Game/AGENTS.md` too when the work is in `Assets/Game`.

## 1. Classify, do nothing yet

- Read the message against the conversation:
  - A reply is read as the answer to the last question still waiting for the user. When no question is waiting, or
    it is not clear which one it answers, ask.
  - A message with several requests is split into tasks, done in the order written; each task gets its own kind.
- Kind: question, bug, change, new feature, ads/purchases/revenue, review or audit, docs, release (the rows of the
  table in step 2). A task that fits two kinds takes the one with the deeper row.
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
5. Open a similar part that exists, to reuse rather than write anew.
6. For a bug: reproduce it, or trace it to the exact line. A symptom is not a cause.
7. Compare the docs with the code. Where they differ, the code is the fact; note the doc to fix.

Output, in the user's language and this shape. Every line carries its source (file and line, or the command and
its result); a line without one goes under `Unchecked`:

```text
Flow:       the steps of the current flow → file:line
Users:      Shell / template / game → file:line, or the command run and its result
Keep:       public API, saved data, fields, GUIDs, config paths that must not change → where they are used
Cause:      (bug) the line that fails, or the log or test that reproduces it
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
| Ads, purchases, revenue | All of the above; trace serialized field, overriding property and consumer before calling anything a bug. |
| Audit | Read every file of the part in full: list its classes (keep, redundant, wrong, missing), the capabilities it lacks and its main flow. |
| New feature | Items 3, 4 and 5 required; answer "would another game need it?" |
| Docs | The part's README and the code it describes; the code is the fact. |
| Release | Changes since the last release and the file list. |

## 3. Plan

Write, short: the cause or current state with evidence; the approach and why; the files to change; what stays the
same; who is affected; how it will be checked, chosen before the change; whether another game would need it (if
yes, propose the core or the template). Give the evidence (file and line, output) and, for a choice, the options
considered and the trade-off accepted.

Wait for approval for a large change, a core or template change, a shared flow, deleting what you did not create,
a release or a push. Small work (one part, no change to shared behavior) goes ahead without waiting for the plan;
its commit still waits for the user's approval.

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
- Report results as they ran: a timeout or an abort is not a pass. Name what could not be checked (Play Mode,
  device, store, ads).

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
- Report what was done, what was checked and what was not.
- A rule the user settles goes into `AGENTS.md` or the docs at once. When a result was wrong, note what was
  misread.
