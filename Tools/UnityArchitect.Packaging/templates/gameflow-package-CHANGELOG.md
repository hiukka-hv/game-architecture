# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Updates the Bootstrap dependency to `0.1.0-beta.7`.
- Makes `GameFlowRunner` an awaitable startup owner so readiness, cancellation,
  and failure propagate to Bootstrap.
- Shares one GameFlow run across repeated startup calls instead of launching
  fire-and-forget work.
