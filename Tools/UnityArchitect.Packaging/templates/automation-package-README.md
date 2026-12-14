# {{DISPLAY_NAME}}

{{DESCRIPTION}}

## Adoption

Requires Unity {{UNITY_VERSION}} and the Unity Test Framework. Installing the package is enough: the Editor assembly
polls `Library/UnityArchitect/Automation/request.json` while the editor runs. Drive it with
`python Tools/UnityArchitect.Automation/unity_automation.py compile|test --path <file> --assembly <name>` from the
project root. No runtime code, scene object or configuration is added; nothing ships in a player build.

## Verification boundary

The editor handles a request only while it updates, which an unfocused editor may not do. A pending request is
not a result.
