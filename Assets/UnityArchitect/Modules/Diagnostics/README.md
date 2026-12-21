# Diagnostics

Diagnostics supplies the Unity runtime host for the engine-independent debug
page contracts in `UnityArchitect.Core.Diagnostics`. Projects own their page
providers and register only recurring workflows that are useful during
development or on-device QA.

## Quick start

```csharp
// 1. A page provider (project code): one focused page per recurring QA workflow.
public sealed class HealthPageProvider : IDebugPageProvider
{
    public string Id => "health";
    public string DisplayName => "Health";
    public int Order => 0;
    public DebugPage CreatePage() =>
        new DebugPageBuilder(Id, DisplayName).Header("Services").Build();
}

// 2. Composition: register providers as a collection, then configure the host.
services.AddSingleton<IDebugPageProvider>(_ => new HealthPageProvider());
host.Configure(diagnosticsUiConfig, isAllowed: runtimeConfig.EnableDiagnostics);
host.ConfigureLogShortcut(logBuffer, "logs", () => { /* select the Logs page */ });
```

Call order: `Configure` (once), optional `ConfigureLogShortcut`, then `Initialize(serviceProvider)`.
Register the host as an `IApplicationShutdownHandler`. If an `ILogService` is registered,
host failures go to it; otherwise they go to the Unity console.

Requirements: the Unity Input System package (the host reads the Escape key through
`Keyboard.current`, and does nothing for it when no keyboard exists) and UniTask.

## On-screen logs

`UnityRuntimeLogToasts` shows Unity log messages as small toasts in the top-left of the safe area, on its own UI
Toolkit panel above the game; touches pass through. It never uses the game's in-app notifications, so game toasts
keep their slots. `RuntimeLogToastQueue` keeps 3 visible for 4 seconds and 5 waiting (the oldest waiting drops),
shows the first line up to 160 characters, redacts sensitive lines like the Logs page, and drops a repeat of a
message already showing. Logs raised while the toasts render are ignored.

```csharp
host.AddComponent<UnityRuntimeLogToasts>().Configure(DebugSeverity.Warning);
```

The shell turns it on from `GameRuntimeConfig` > Sandbox Options > **Show Logs On Screen** and **Minimum On Screen
Log Level** (Warning by default). Production ignores both.

## Hiding overlays

`DebugOverlaySettings` says which debug overlays show: `Shortcuts` (the shell's floating debug buttons), `Fps` (the
launcher), `Logs` (the toasts) and `GameUi` (the parts of its own UI a game hides). Every overlay shows until a tester hides it; the choice is kept in PlayerPrefs,
so it stays hidden across launches for videos and screenshots. A hidden launcher leaves the panel reachable through
`UnityRuntimeDebugHost.Open()`; hidden toasts drop new messages, which the Logs page still records.

```csharp
var overlays = new DebugOverlaySettings();
host.ConfigureOverlays(overlays);
toasts.Configure(DebugSeverity.Warning, overlays);
overlays.SetShown(DebugOverlay.Fps, false);
```

Pass `isDebugEnabled: false` in a player's build: `GameUi` then always shows, whatever a test build stored.

The shell makes one per application and registers it; the Debug popup's **Overlays** section switches them.

## Composition

Create pages with `DebugPageBuilder`, register each provider as an
`IDebugPageProvider` collection service, then configure
`UnityRuntimeDebugHost` using `Configure(DiagnosticsUiConfig, bool isAllowed)`.
The config owns presentation; the explicit permission belongs to composition. In this project,
`DebugFeatureInstaller` owns that composition and attaches the host to the
application object only when runtime diagnostics are enabled.

Register the host as an `IApplicationShutdownHandler` after the modules used by
its pages. The Game installer uses declared module dependencies so reverse
shutdown stops Diagnostics before GameFlow, routes and their dependencies.
`ShutdownAsync(CancellationToken)` is a Unity-main-thread owner operation: it
rejects new work, cancels the lifetime, disables rendering and drains the active
action before returning. Caller cancellation cannot abandon that drain. A
provider that ignores cancellation can delay shutdown; it is not forcefully
terminated. Repeated shutdown is safe; restarting the same stopped host is not
supported. `OnDestroy` retains cancellation as a fallback, not as a substitute
for awaited application shutdown.

`UnityRuntimeLogBuffer.StopCapture()` stops subscription/callback capture
idempotently on the Unity main thread, retaining the bounded snapshot for
inspection. Host shutdown stops capture even when the application GameObject
survives. After the active operation settles, the host releases cached pages
and callbacks to avoid retaining disposed service graphs.

Provider identities are validated and sorted during host initialization, but
pages are created only when selected or copied. A page is then cached for the
host lifetime. Provider creation failures are contained in a cached error page
so a faulty module cannot repeatedly throw from the render loop. Provider IDs
must be unique without regard to case, and the created page ID must match its
provider ID.

Keep each provider focused and keep the page count small. Asset authoring
belongs in Editor tools; focused tests and logging are better homes for
one-off probes and internal counters.

Project composition must resolve provider dependencies from an explicit owner.
Application services and shared scene services are separate scopes; a debug
provider must not fall back from one to the other when a registration is
missing. A missing service should remain visible as unavailable or as a
scope-specific action error so configuration defects are not masked.

## Runtime policy

The host defaults to denied until composition explicitly permits it. Unity build
type does not grant access. This game's `GameRuntimeConfig` allows Diagnostics
only in Sandbox with EnableDiagnostics selected; Production registers neither
the host nor page providers/QA editors. Other consumers must supply their own
permission and gate registrations consistently. Destructive buttons require a second tap, but that confirmation and the local
configuration are not authentication boundaries.

Changing draft controls, changing pages, closing the Hub or a control failure
invalidates pending destructive confirmation. Long operation errors use a
bounded summary region with a pointer to Logs; the region must not grow with
the full exception text. Physical readability remains a device checkpoint.

The Hub is drawn with UI Toolkit from `Runtime/Unity/Views`: `DiagnosticsPanel.uxml`
lays out the launcher, navigation, page body and choice picker, `DiagnosticsRow.uxml`
is one row per control (a `diag-row--<kind>` class shows the parts it needs) and
`DiagnosticsItem.uxml` is the list button. `DiagnosticsUiConfig` references the
three templates. UI Toolkit receives Input System touches; the earlier IMGUI panel
did not, so it could not be tapped on phones. The overlay covers the whole screen
and turns the safe area into padding.

The host respects the device safe area, scales for phone displays, cancels
in-flight operations when destroyed, and serializes interactive operations.
Value callbacks are cached for the configured refresh interval while the Hub
is open. They should still be fast, side-effect free, and return prepared
snapshots instead of scanning large runtime collections.

Page navigation uses previous/next touch targets plus one current-page button.
Tapping the current page opens a vertically scrollable picker whose entries do
not create their pages. Search, Copy and Reload share a compact toolbar;
the scale preserves at least 360 logical pixels across the short edge.
Primary touch targets are at least 56 logical pixels high.
Back or Escape dismisses the picker before it
closes the Hub; normal text-field caret and keyboard behavior is not replaced
by page-navigation shortcuts.

The closed Hub does not refresh page values. Its FPS launcher samples unscaled
frame time and updates its text at most four times per second. A separate red
badge counts Error, Exception and Assert records since Clear; opening it selects
Logs with the Error filter. Counts above 999 display as 999+ on the badge.
UI Toolkit layout and device profiling calls still have a cost while visible;
measure the Hub separately from normal gameplay performance.

The launcher is text without a button background. Its corner, font size in
screen pixels and safe-area offset are independent of the dialog UI scale.
The corner anchors measured text dimensions rather than a fixed empty frame;
no error-badge space is reserved when the count is zero. Touch height expands
inward without moving the text. Tap the text to open Diagnostics or the red
count to inspect errors. Close retains its existing position in the title bar.
Scene presents loaded scenes as separate name/state groups. A Technical details
toggle reveals activation, initialization, entry and source/address rows.

## Writing a page

Pages are built with `DebugPageBuilder`; project pages live in the game (the reference
game's are described in `Assets/Game/Shell/Persistent/Debug/Runtime/Debugging/README.md`).


`DebugActionRow`, `DebugChoice`, and `DebugTextArea` provide reusable controls
without giving the host access to module APIs. Action rows wrap into
equal-width buttons. Multiline values are cached at the configured refresh
interval and use a scrollable text area; an expanded area shows the whole text,
cut at 12,000 characters to stay inside UI Toolkit's mesh budget. Device keyboard, touch
selection, and visible layout still require phone validation.

`DebugPageBuilder.OnOpen` supplies an optional asynchronous page-open operation;
the host serializes it with other actions using its lifetime cancellation token.
`DebugChoice.SelectAsync` lets selection finish its read before another action.
`When` hides controls without an applicable owner or schema; it does not bypass
validation inside the action. Pages stay cached rather than being recreated
while a user types. New providers should use these callbacks for I/O, not value
getters or render-time polling.


## Configuration

`DiagnosticsUiConfig` controls initial visibility, UI scale,
reference short-edge resolution, FPS corner/font/offset, refresh interval, the
footer performance summary, and destructive confirmation duration. Confirmation
uses `DestructiveConfirmationSeconds` for both the second-tap deadline and its
message. The default remains 3 seconds; custom values must be finite and positive.
The launcher refresh cadence remains independent from the value refresh interval.
The existing Inspector
is sufficient because the asset has only direct configuration fields; this
module intentionally adds no custom Editor window.
