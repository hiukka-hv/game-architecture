# Foundation Starter

This project owns its `Assets/Game` content. Reusable implementation is embedded
under `Packages/com.unityarchitect.*` with versions and hashes in
`FoundationRelease.json`. No path to the source checkout is required.

## First use

1. Open with the Unity version in `ProjectSettings/ProjectVersion.txt`.
2. If scenes have not been authored, choose **Tools > Foundation > Create Starter
   Scenes** once. Existing scenes/configs are never overwritten.
3. Open `Assets/Game/Scenes/Bootstrap.unity` and press Play.

Startup uses GameFlow to load and prepare Persistent, Presentation and Entry,
then reveal Entry and release the initial scene. The initial product-name/loading
presentation remains covered until preparation succeeds. Scene and application
shutdown stay owned by Foundation. No gameplay, account login or cloud operation
runs by default.

## Customize the game

- Configure `GameRuntimeConfig` for Production/Sandbox and logging. Debug and
  Diagnostics flags do not install a Diagnostics module or create UI automatically.
- Edit `StartupPipeline` to add ordered steps; keep entry preparation before reveal.
- Edit the entry scene and project-owned presentation for your game.
- Add module registration in the single `GameApplicationCompositionRoot`, with
  explicit config and dependencies. Keep behavior out of the composition root.
- Keep SDK credentials, account linkage and provider setup outside the template.
- Do not modify package source. Bring reusable fixes back to its source repository.

## Add or update packages

Close this project's Editor. In the source repository, preview:

```powershell
python -B Tools/UnityArchitect.Packaging/update_foundation_packages.py <project-path> --package save
```

Repeat with `--apply` after reviewing the preview. The command checks package
hashes, preserves all Game files, retains a recoverable package/manifest backup,
and refuses modified packages or conflicting SDK versions. Reopen Unity to resolve
and compile. SDK-backed providers still need Package Setup and provider-console
configuration; installing an adapter is not proof that its external service works.

Backups are in `FoundationPackageBackups/<transaction-id>`. With Unity closed,
the recorded old package directories and `manifest.json`/`FoundationRelease.json`
can be restored together. Do not mix files from different transactions.
New updater transactions also preserve the UPM lockfile under `Documents/Packages`.
For an interrupted (not completed) update, keep Unity closed and run the updater
with `--recover` instead of `--package`/`--apply`. It refuses later user edits
rather than overwriting them. Do not delete the transaction journal.

Keep the supplied `.gitattributes`: managed package hashes refer to exact bytes,
so Git must not rewrite package line endings when moving between machines.
Starter generation pins its tested Unity patch independently of the source game.
Scene creation is for fresh projects only; it refuses pre-existing Addressables,
config or scene roots. Ordinary creation failures roll back only roots acquired
by that attempt. A killed Editor or hardware failure still requires inspecting
partial assets; scene authoring does not claim crash-transaction recovery.

## Evidence limits

Editor startup/shutdown can be tested without a device. A mobile build, touch/UI
inspection, AOT and 60 FPS measurements are separate release gates. Do not infer
those results from a successful package import. `--proof` projects contain an
explicitly test-only DistributionProbe package; normal starters do not.
