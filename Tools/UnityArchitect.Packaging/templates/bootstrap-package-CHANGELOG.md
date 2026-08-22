# Changelog

## [{{VERSION}}]

- Requires exactly one application startup owner instead of relying on
  hierarchy or Inspector order.
- Adds awaitable startup readiness and shared explicit shutdown through
  `IUnityApplicationLifetime`.
- Cancels and joins active startup before application shutdown and disposal.
- Treats host destruction as a best-effort fallback rather than a guaranteed
  asynchronous shutdown boundary.
