# Changelog

## [{{VERSION}}]

- `DebugOverlaySettings` keeps which debug overlays show (shortcuts, FPS launcher, on-screen logs) in PlayerPrefs;
  the FPS launcher and `UnityRuntimeLogToasts` follow it, and `UnityRuntimeDebugHost.Open()` opens the panel.

- First package release: the Unity diagnostics host, page menu and log shortcut.
