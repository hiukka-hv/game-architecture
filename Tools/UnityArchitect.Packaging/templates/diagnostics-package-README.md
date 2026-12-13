# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core`, `com.unityarchitect.logging`, `com.unityarchitect.platforms.unity.bootstrap` and `com.unity.inputsystem`.
- UniTask, added by the consumer project.

## Adoption

Projects own their page providers. Register each `IDebugPageProvider` as a service, then configure the host with a
`DiagnosticsUiConfig` and the project's own decision whether diagnostics are allowed in this build. Register only
recurring workflows useful during development or on-device QA.
