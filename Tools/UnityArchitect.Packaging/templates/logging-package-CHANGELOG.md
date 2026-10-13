# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## [{{VERSION}}]

- Exports the engine-independent logging contracts, Unity adapter, and focused
  `LogConfig` Editor tooling as one adoption unit.
- Declares Core as the only package dependency and requires no external
  consumer package.
- Preserves the parameterless, zero-configuration module path while supporting
  optional data-driven filtering and non-blocking release-build validation.
