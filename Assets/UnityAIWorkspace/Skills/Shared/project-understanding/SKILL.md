---
name: project-understanding
description: Discover and explain Unity project structure with grounded source and asset evidence.
tags: [project, source, architecture, discover, understand, system]
---

# Project Understanding

Purpose: help an Agent discover systems, ownership, dependencies and unknowns in an unfamiliar Unity project. This Skill can be selected by any compatible Module template.

Start from a relevant question, not a mandatory full project scan. Use available read-only source, asset, scene and dependency tools to find evidence. Prefer stable GUIDs, source locations and hashes over object names alone. Distinguish inspected facts, possible interpretations and unknowns.

Follow dependencies only as far as necessary for the current task. Request additional permitted observations when evidence is incomplete or stale. Never infer gameplay behavior solely from folder names. Do not modify the project or request broader permissions because this Skill was selected.
