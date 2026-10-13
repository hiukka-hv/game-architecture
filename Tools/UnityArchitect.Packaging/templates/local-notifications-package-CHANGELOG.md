# Changelog

## Foundation distribution correction

- Declare the shared Editor UI dependency required by exported authoring assemblies.

## 0.1.0-beta.6

- Fixed schedule type changes so Daily, Delayed, Scheduled and Runtime fields
  refresh immediately without reopening the Manager or template.
- Refreshed schedule summaries and validation after serialized schedule edits.

## 0.1.0-beta.5

- Replaced range sliders with direct numeric entry for all schedule segments.
- Added automatic min/max clamping for date/time fields and Delay hour/minute
  upper bounds.
- Preserved negative Delay values as an explicit inline validation error rather
  than silently coercing them to zero.

## 0.1.0-beta.4

- Fixed Delayed and Scheduled preset authoring so compact date/time captions no
  longer consume or overlap their numeric input fields.
- Kept serialized range and minimum constraints active for each segmented
  value field.

## 0.1.0-beta.3

- Added template-owned Daily, Delayed and Scheduled presets while preserving
  explicit Runtime schedules for dynamic Game-owned occurrences.
- Added a four-type Create menu and compact independent foldout rows with
  Content, Schedule, Delivery and inline validation.
- Added cached Group selection with stable cross-platform key validation.
- Added a dedicated Template Inspector and focused preset/default-scheduling
  tests.

## 0.1.0-beta.2

- Added reusable `LocalNotificationTemplate` assets and serialized
  `LocalNotificationReference` scheduling/cancellation APIs without string IDs.
- Added per-occurrence `LocalNotificationContent` overrides for resolved
  localized or dynamic text without a Localization dependency.
- Added cached Template authoring, search, creation and duplicate-ID validation
  to the Local Notifications Manager.
- Added an Inspector Create workflow for empty notification references and
  focused Template/reference tests.

## 0.1.0-beta.1

- Added provider-neutral local notification scheduling and durable owned-ID
  registry.
- Added Android/iOS Unity Mobile Notifications adapter with explicit permission
  lifecycle and foreground tap refresh.
- Added Local Notifications Manager for configuration, Unity platform settings,
  Android icon workflow and actionable permission repair.
- Added focused EditMode tests and fresh-project package requirements.
