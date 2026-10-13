# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Exports engine-independent local network status, retry, connectivity probe,
  monitor contracts, and immutable snapshots/options.
- Adds an opt-in UnityWebRequest probe with an injected HTTP/HTTPS endpoint,
  bounded timeout, expected response code, and main-thread-safe ownership.
- Adds lifecycle-aware monitoring with immediate local-interface updates,
  focus/resume checks, separate online/offline intervals, shared in-flight
  checks, caller-only cancellation, and deterministic disposal.
- Keeps Loading, popup, global notification, backend URL, and online-feature
  policy in the consuming game.
- Declares Core, Lifecycle, Threading, and UnityWebRequest package dependencies;
  Network adds no new external consumer requirement.
- Adds `UnityNetworkConfig` with Disabled, Local Interface, and Backend
  Connectivity modes so projects can change adoption policy without changing
  module composition.
- Adds a focused config Inspector that hides irrelevant fields, validates the
  selected mode, and prevents asset mutation during Play Mode.
- Keeps the parameterless `UnityNetworkModule` and code-driven
  `UnityConnectivityModule` paths backward compatible.
