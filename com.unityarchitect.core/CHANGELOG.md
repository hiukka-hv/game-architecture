# Changelog

## [1.0.0-beta.3]

- Font coverage build check: an empty Dynamic font passes when its source font has the glyphs (packaged fonts
  no longer fail every locale).
- Runtime mode build check: Sandbox builds need no Development Build; an Android App Bundle with a non-Production
  config logs a red error and still builds. Only an invalid runtime config stops the build.

## [1.0.0-beta.2]

- Ships the Editor automation bridge so games can be compiled and tested by tools.

## [1.0.0-beta.1]

- First bundled release: one git package instead of one registry package per module.
