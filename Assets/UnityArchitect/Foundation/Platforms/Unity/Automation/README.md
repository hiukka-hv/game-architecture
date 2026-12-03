# Unity Automation (Editor)

Editor side of the bridge that lets an external tool compile and run Edit Mode tests in the Unity Editor that already owns
the project. The command-line side and its usage are in `Tools/UnityArchitect.Automation/README.md`; this package only
processes the requests it writes.

## How a request runs

The bridge talks through JSON files under the automation root directory (`Library/UnityArchitect/Automation`):
`request.json` (written by the tool), `active.json` (the request being processed) and `result.json` (the outcome).
`UnityAutomationRequestProcessor` polls every 0.25 s and moves one request through these stages:

| Stage | What happens |
|---|---|
| `importing` | Imports the requested source files and refreshes the AssetDatabase |
| `awaitingCompilation` | Waits until the AssetDatabase has been quiet for 2 s |
| `compiling` / `awaitingReload` | Unity compiles and reloads; the stage resumes afterwards |
| `testing` | Runs the Test Runner (or the reviewed NUnit contract runner) and collects results |

The terminal status is `passed`, `failed` or `rejected`. A request is accepted only when its token and source hash match,
only one request is active at a time, and compiler errors, missing assemblies, stale source, zero discovered tests and
timeouts all fail the request instead of passing it.

## Behavior to know

- The processor does nothing while the Editor is compiling, updating or entering Play Mode. If Unity stays in one of those
  states, the active request is not marked expired until it leaves them.
- After a domain reload the processor restores the Test Runner callback from `active.json`, so a test run survives the
  reload that compilation triggers.
- The protocol is a plain local file exchange without authentication. Use it on a development machine only.
