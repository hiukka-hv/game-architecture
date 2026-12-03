# Changelog

All notable changes to this template. Package versions are listed in the root README and in `Tools/UnityArchitect.Packaging/packages`.

## [Unreleased]

### Added
- Root README and this changelog.
- READMEs for Core, Automation and quick-start examples for Bootstrap, GameFlow and PackageManagement.
- Provider-failure reporting in Advertising (`AdvertisingFailureStage.Policy`) when a custom access policy throws.
- Optional `ILogService` logging in IAP (processor failures, rejections, identity conflicts, init failure).
- Tests for Network connectivity classification and Advertising policy failure.

### Changed
- LocalNotifications keeps its owned-notification count in sync on every restore/clear path.
- Network connectivity probe classification is a testable function.
- Diagnostics layout tests moved from the Game test assembly to the Diagnostics test assembly; Diagnostics no longer exposes internals to `UnityArchitect.Game.Tests`.
- The popup authoring window defaults to the neutral namespace `Popups`.
- `check_source.py` runs the package catalog check and the Python tool tests only.

### Pinned
- Unity is pinned to 6000.3.10f1, the patch installed and used for every test run.
- UniTask is pinned to tag 2.5.11, the same version as the starter.

### Fixed
- Package catalog: removed the mapping to the deleted `Core/Editor/AgentInstructions` folder, so the catalog validates again.
- Packaging tests no longer depend on text positions that moved during refactors.
- Removed the `AGENTS.md` shipped by the Core package, its template and the `managesAgentInstructions` option (the installer that used it no longer exists). Documentation no longer describes it.
- Package boundaries: declared the missing dependencies found by `audit_package_boundaries.py` (Transition and UGUI Presentation on Logging, Advertising on Threading, Firebase Integration on Core); those four packages move to the next beta (`transition` 0.1.0-beta.7, `presentation-ugui` 0.1.0-beta.5, `advertising` 0.1.0-beta.27, `firebase-integration` 0.1.0-beta.6). Creating a Foundation starter failed before this fix.

### Known issues
- PlayerProgress still exposes internals to `UnityArchitect.Game.Tests`.
- Several source and test files exceed 500 lines (listed in `Documentation/Audit/`).
