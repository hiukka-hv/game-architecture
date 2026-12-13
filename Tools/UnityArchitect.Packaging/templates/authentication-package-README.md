# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Requirements

- Unity {{UNITY_VERSION}} or a compatible release.
- `com.unityarchitect.core`, `com.unityarchitect.threading` and `com.unity.services.authentication`.

## Adoption

The package answers "who is the player": sign in, sign out, restore a session and report busy or recovery state. It
never loads, saves or uploads progress. Compose `IPlayerAuthenticationService` from the project's own installer and
link the project to Unity Services before signing in. Tokens are never persisted; only identity metadata is stored so
a session can be restored after a restart.
