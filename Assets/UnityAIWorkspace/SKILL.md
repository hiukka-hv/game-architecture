---
name: ai-playtester-autonomous-discovery
description: Discover this Unity project and verify gameplay hypotheses through supported test capabilities, preserving cases, history and evidence.
---

# Project contract
- Keep AI tooling under Assets/AIPlaytester; keep generated run data in the dedicated AIPlaytesterData directory beside Assets.
- Read project identity and Exchange/capabilities.json before testing. The current connection's confirmed project is Villians-Escape; never rely on the plugin display name alone.
- Reuse source discovery and existing memory before scanning again. Read Exchange/state.json for stable cases, knowledge and run history.
- Submit commands only through Exchange/request.json using source hash checks and expectedRevision. Read response.json with the matching ID before the next command.
- Use the installed unity-ai-playtester skill for the workflow and exchange protocol.
- Infer game knowledge from evidence and test it at runtime. Static source inference is not runtime validation or proof of intended behavior.
- Display planned cases first. Record purpose, expected and actual outcome for each action. Never mark gameplay Pass when only metadata was observed.
- Preserve existing gameplay code, comments, scenes, prefabs, save data and settings. Use test data for runtime interactions.
- Do not send source to another AI endpoint or start paid API calls without authorization for that provider.
- Protocol v2 supports rendered JPEG frames and guarded synthetic EventSystem ui_tap/ui_drag. Frame capture and opening Settings were verified on this project; drag and custom gameplay input are not verified. Video and an autonomous scheduler remain unsupported.
- The bridge forbids source writes during Play and protects its own files. Queue runtime requests in Edit Mode with deferUntilPlay, then enter Play; this is not continuous interaction. A dedicated runtime MCP gateway requires manual local bridge installation and must actually appear in the tool list before use.
- Runtime pointer requests require the expected handler targetName, normalized top-left coordinates, a Running case, purpose and expected outcome. A successful dispatch alone does not prove the case passed.
- C# baseline comparison is partial. Record asset/scene/configuration/dependency coverage gaps and review all cases for regression when impact is unknown.
