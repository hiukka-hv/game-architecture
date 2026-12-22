# Running, debugging and measuring

## When

Compiling, running tests, looking at the running game, reading logs, or measuring time and memory, as part of any
task or to find a bug's cause.

## What already exists

- Compile, tests and Editor commands through the open Editor: [Automation](../../Tools/UnityArchitect.Automation/README.md)
  (`unity_automation.py`; `unity_slots.py` with a session name of its own for batch runs); `find_tests.py`.
- Architecture Dashboard: validation of configs and build scenes
  ([Shell](../../Assets/Game/Shell/README.md#debugging-and-validation)).
- The Debug popup in Play Mode and on a device ([GameDebug](../../Assets/Game/Shell/Persistent/Debug/Runtime/GameDebug/README.md)).
- Logs: [Logging](../../Assets/UnityArchitect/Modules/Logging/README.md) (levels, Logcat and Xcode output).
- Testing a game on an unreleased core: Packaging, "Testing a game on an unreleased change".

## Steps

Before any request to the open Editor, check that the project is open in it; when it is not, ask the user to open
it ([Automation](../../Tools/UnityArchitect.Automation/README.md#editor-commands)).

1. A bug: follow Workflow step 2 for its kind; reproduce it or name its exact cause before changing anything (A1).
2. Compile and test through the bridge: the fixtures `find_tests.py` lists for the change and its users.
3. Look at screens with `prefab.render`; at the running game with `play.run` (wait for an object, click it, take a
   screenshot, measure frames, collect the logged errors); say which checks were by hand (sound, motion, device).
4. Logs: read the Editor or device log of the run; quote the lines that prove a cause.
5. Performance: run the same `play.run` script with a `measure` step before and after the change and report both
   numbers; Editor numbers only compare, so confirm a frame-time or memory target on a device with the Profiler.
6. A game on an unreleased core: export the bundle, point the game at it, compile first, run, then restore the
   game's manifest and lock file.

## Rules

A1, A3; Workflow steps 2 and 5.

An Edit Mode test that enters Play Mode (`yield return new EnterPlayMode()`) loses every object made before that
line in the domain reload, including the hidden object of a lambda that captures a local: keep such state in a
static field or create it after the line.

## Check before handing over

- Every claim of a cause or a fix names the test, log line or measurement it comes from.
- What ran, what failed and what was not checked are reported.
