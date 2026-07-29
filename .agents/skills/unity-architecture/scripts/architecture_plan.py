"""Build an evidence-bounded draft feature plan."""

from __future__ import annotations

from pathlib import PurePosixPath
from typing import Any, Iterable

from architecture_context import build_feature_context


AREA_OBJECTIVES = {
    "GameFlow": (
        "Confirm the insertion phase, step contract, ordering, progress, "
        "failure policy, cancellation, cleanup, and visual ownership."
    ),
    "Scene composition": (
        "Confirm scene lifetime, service scope, Addressable ownership, and "
        "the screen that remains visible until transition commit."
    ),
    "Module composition": (
        "Confirm the owning installer/module, declared dependencies, "
        "initialization order, repeated initialization, and shutdown."
    ),
    "Runtime Debug": (
        "Confirm the recurring device workflow, actionable state, minimal "
        "controls, recovery boundaries, and phone-sized interaction."
    ),
    "Assembly boundaries": (
        "Confirm affected assemblies and preserve Core -> Systems -> "
        "Platforms.Unity -> GameFlow -> Game dependency direction."
    ),
    "Editor authoring": (
        "Confirm the repeated authoring workflow, atomic asset changes, Undo, "
        "Play Mode guards, Addressable updates, and actionable validation."
    ),
    "UI interaction": (
        "Confirm the owning View and Presenter, event subscription lifetime, "
        "input locking, repeated clicks, and cancellation behavior."
    ),
    "Scene navigation": (
        "Confirm the runtime navigation owner, target Scene Catalog entry, "
        "transition commit, failure recovery, and visual ownership."
    ),
}


def candidate_directories(read_first: Iterable[dict]) -> list[str]:
    directories = []
    for entry in read_first:
        path = str(entry.get("path") or "")
        if not path:
            continue
        parent = PurePosixPath(path).parent.as_posix()
        if parent and parent not in directories:
            directories.append(parent)
        if len(directories) >= 6:
            break
    return directories


def unique_strings(values: Iterable[Any]) -> list[str]:
    result: list[str] = []
    for value in values:
        normalized = str(value or "")
        if normalized and normalized not in result:
            result.append(normalized)
    return result


def ownership_candidates(facts: dict) -> list[dict]:
    candidates: list[dict] = []
    module_types = {
        module.get("typeName")
        for module in facts.get("modules", [])
        if module.get("typeName")
    }
    for entry in facts.get("types", []):
        if entry.get("fullName") in module_types:
            continue
        candidates.append(
            {
                "kind": "type",
                "owner": entry.get("fullName"),
                "assembly": entry.get("assembly"),
                "sourcePath": entry.get("sourcePath"),
                "basis": "manifest type index",
            }
        )
    for module in facts.get("modules", []):
        candidates.append(
            {
                "kind": "module",
                "owner": module.get("typeName"),
                "layer": module.get("layer"),
                "assembly": module.get("assembly"),
                "basis": module.get("dependencyStatus"),
            }
        )
    for scene in facts.get("scenes", []):
        candidates.append(
            {
                "kind": "scene",
                "owner": scene.get("id"),
                "scope": scene.get("serviceScope"),
                "installers": scene.get("installerTypes", []),
                "basis": scene.get("compositionEvidence"),
            }
        )
    for phase in facts.get("gameFlowPhases", []):
        candidates.append(
            {
                "kind": "GameFlow phase",
                "owner": phase.get("name"),
                "pipeline": phase.get("pipeline"),
                "scope": phase.get("executionScope"),
                "basis": phase.get("pipelinePath"),
            }
        )
    return candidates


def build_workstreams(context: dict) -> list[dict]:
    workstreams = []
    for area in context.get("candidateContext", {}).get("areas", []):
        name = area.get("area")
        workstreams.append(
            {
                "area": name,
                "objective": AREA_OBJECTIVES.get(
                    name,
                    "Inspect the evidence and confirm ownership before edits.",
                ),
                "evidence": area.get("evidence", []),
                "status": "source review required",
            }
        )
    return workstreams


def build_decision_gates(context: dict, facts: dict) -> list[dict]:
    gates: list[dict] = []
    unmatched = context.get("unmatchedTerms", [])
    if unmatched:
        gates.append(
            {
                "id": "unmatched-concepts",
                "required": True,
                "question": (
                    "Define the contract and intended owner for concepts with "
                    "no current manifest evidence."
                ),
                "evidence": unmatched,
            }
        )
    gates.append(
        {
            "id": "source-review",
            "required": True,
            "question": (
                "Read the recommended source/assets and replace candidates "
                "with exact ownership and lifecycle decisions."
            ),
        }
    )
    assemblies = [
        assembly.get("name")
        for assembly in facts.get("assemblies", [])
        if assembly.get("name")
    ]
    if len(assemblies) > 1:
        gates.append(
            {
                "id": "dependency-direction",
                "required": True,
                "question": (
                    "Verify that every proposed reference preserves the "
                    "repository dependency direction."
                ),
                "evidence": assemblies,
            }
        )
    gates.append(
        {
            "id": "mutation-approval",
            "required": True,
            "question": (
                "Present the exact edit/create/delete list and receive user "
                "approval before mutating the repository."
            ),
        }
    )
    return gates


def build_risks(context: dict, facts: dict) -> list[dict]:
    risks: list[dict] = []
    unmatched = context.get("unmatchedTerms", [])
    if unmatched:
        risks.append(
            {
                "risk": "Unverified new concept",
                "why": unmatched,
                "mitigation": (
                    "Define its contract, owner, defaults, failure behavior, "
                    "and evidence needed before implementation."
                ),
            }
        )
    area_names = {
        area.get("area")
        for area in context.get("candidateContext", {}).get("areas", [])
    }
    if "Assembly boundaries" in area_names:
        risks.append(
            {
                "risk": "Invalid dependency direction",
                "why": [
                    assembly.get("name")
                    for assembly in facts.get("assemblies", [])
                ],
                "mitigation": "Review asmdef references before adding imports.",
            }
        )
    if "Module composition" in area_names:
        risks.append(
            {
                "risk": "Implicit service ordering or partial lifetime state",
                "why": [
                    module.get("typeName")
                    for module in facts.get("modules", [])
                ],
                "mitigation": (
                    "Use declared dependencies and verify initialize, cancel, "
                    "shutdown, and repeated lifecycle paths."
                ),
            }
        )
    if "GameFlow" in area_names:
        risks.append(
            {
                "risk": "Startup stall, visible gap, or leaked step ownership",
                "why": [
                    phase.get("name")
                    for phase in facts.get("gameFlowPhases", [])
                ],
                "mitigation": (
                    "Define progress, timeout, failure policy, cancellation "
                    "cleanup, and transition commit before adding the step."
                ),
            }
        )
    if "Scene composition" in area_names:
        risks.append(
            {
                "risk": "Incorrect scene/service lifetime",
                "why": [
                    scene.get("id") for scene in facts.get("scenes", [])
                ],
                "mitigation": (
                    "Confirm Persistent versus Presentation ownership and "
                    "release Addressable handles exactly once."
                ),
            }
        )
    if "Editor authoring" in area_names:
        risks.append(
            {
                "risk": "Partial or non-undoable Editor asset mutation",
                "why": ["Editor authoring workflow"],
                "mitigation": (
                    "Use SerializedObject, Undo, complete input validation, "
                    "and atomic rollback across related assets."
                ),
            }
        )
    if "Runtime Debug" in area_names:
        risks.append(
            {
                "risk": "Runtime Debug surface bloat or unsafe recovery",
                "why": ["Runtime Debug workflow"],
                "mitigation": (
                    "Keep controls recurring and actionable, validate complete "
                    "input before mutation, and preserve phone usability."
                ),
            }
        )
    if "UI interaction" in area_names:
        risks.append(
            {
                "risk": "Repeated input or leaked UI subscription",
                "why": ["Requested UI interaction"],
                "mitigation": (
                    "Bind and unbind with the presenter lifecycle and disable "
                    "or debounce input while navigation is in flight."
                ),
            }
        )
    if "Scene navigation" in area_names:
        risks.append(
            {
                "risk": "Visible gap or partially committed navigation",
                "why": ["Requested scene navigation"],
                "mitigation": (
                    "Keep the current screen visible until the target is ready, "
                    "then commit the transition and release ownership once."
                ),
            }
        )
    for issue in facts.get("validationIssues", []):
        risks.append(
            {
                "risk": "Existing architecture validation issue",
                "why": issue,
                "mitigation": "Resolve or explicitly scope the issue first.",
            }
        )
    return risks


def build_validation_plan(context: dict, facts: dict) -> list[dict]:
    steps = [
        {
            "stage": "static hygiene",
            "checks": [
                "Inspect the final diff and preserve unrelated changes.",
                "Check new Unity C# files for unique .meta GUIDs.",
                "Rerun the architecture manifest validation.",
            ],
        },
        {
            "stage": "compilation",
            "checks": [
                "Compile every assembly confirmed as affected after source "
                "review."
            ],
            "candidateAssemblies": [
                assembly.get("name")
                for assembly in facts.get("assemblies", [])
            ],
        },
    ]
    area_names = {
        area.get("area")
        for area in context.get("candidateContext", {}).get("areas", [])
    }
    if "Module composition" in area_names:
        steps.append(
            {
                "stage": "module lifecycle",
                "checks": [
                    "Validate dependencies and deterministic initialization.",
                    "Validate shutdown, cancellation, repeated initialization, "
                    "and repeated disposal.",
                ],
            }
        )
    if "GameFlow" in area_names:
        steps.append(
            {
                "stage": "GameFlow behavior",
                "checks": [
                    "Validate step order, progress, timeout, retry/failure "
                    "policy, cancellation cleanup, and transition ownership.",
                    "Use Play Mode or device validation when timing, rendering, "
                    "or lifecycle behavior cannot be proven by compilation.",
                ],
            }
        )
    if "Scene composition" in area_names:
        steps.append(
            {
                "stage": "scene composition",
                "checks": [
                    "Validate Scene Catalog and Addressable resolution.",
                    "Validate service scope and exactly-once handle release.",
                ],
            }
        )
    if "Editor authoring" in area_names:
        steps.append(
            {
                "stage": "Editor authoring",
                "checks": [
                    "Validate Undo and atomic rollback for asset mutations.",
                    "Validate cross-asset relationships and actionable errors.",
                    "Disable unsafe mutations during Play Mode.",
                ],
            }
        )
    if "Runtime Debug" in area_names:
        steps.append(
            {
                "stage": "Runtime Debug",
                "checks": [
                    "Validate the workflow on a phone-sized viewport.",
                    "Keep page and control count small and actionable.",
                    "Validate recovery input before mutating runtime state.",
                ],
            }
        )
    if "UI interaction" in area_names:
        steps.append(
            {
                "stage": "UI interaction",
                "checks": [
                    "Validate presenter bind/unbind and repeated clicks.",
                    "Validate disabled input while navigation is in flight.",
                ],
            }
        )
    if "Scene navigation" in area_names:
        steps.append(
            {
                "stage": "scene navigation",
                "checks": [
                    "Validate missing target and load failure recovery.",
                    "Validate transition ownership without a visible gap.",
                    "Use Play Mode for the complete Menu-to-target journey.",
                ],
            }
        )
    return steps


def build_feature_plan(
    manifest: dict,
    request: str,
    maximum: int,
) -> dict:
    context = build_feature_context(manifest, request, maximum)
    facts = context.get("verifiedFacts", {})
    read_first = context.get("candidateContext", {}).get(
        "readFirst",
        [],
    )
    unmatched = context.get("unmatchedTerms", [])

    return {
        "request": request,
        "intent": context.get("intent", {}),
        "readiness": (
            "requires-contract-and-source-review"
            if unmatched
            else "requires-source-review"
        ),
        "mutationAuthorized": False,
        "guidance": ["AGENTS.md"],
        "evidenceDigest": {
            "searchTerms": context.get("searchTerms", []),
            "requestedCapabilities": context.get(
                "requestedCapabilities",
                [],
            ),
            "unmatchedTerms": unmatched,
            "assemblies": [
                assembly.get("name")
                for assembly in facts.get("assemblies", [])
            ],
            "types": [
                {
                    "name": entry.get("fullName"),
                    "assembly": entry.get("assembly"),
                    "sourcePath": entry.get("sourcePath"),
                }
                for entry in facts.get("types", [])
            ],
            "modules": [
                {
                    "typeName": module.get("typeName"),
                    "layer": module.get("layer"),
                    "assembly": module.get("assembly"),
                }
                for module in facts.get("modules", [])
            ],
            "scenes": [
                {
                    "id": scene.get("id"),
                    "serviceScope": scene.get("serviceScope"),
                    "configPath": scene.get("configPath"),
                    "scenePath": scene.get("scenePath"),
                }
                for scene in facts.get("scenes", [])
            ],
            "gameFlowPhases": [
                {
                    "name": phase.get("name"),
                    "pipelinePath": phase.get("pipelinePath"),
                    "executionScope": phase.get("executionScope"),
                    "stepTypes": unique_strings(
                        step.get("type")
                        for step in phase.get("steps", [])
                    ),
                }
                for phase in facts.get("gameFlowPhases", [])
            ],
            "validationIssues": [
                {
                    "title": issue.get("title"),
                    "assetPath": issue.get("assetPath"),
                    "message": issue.get("message"),
                }
                for issue in facts.get("validationIssues", [])
            ],
        },
        "ownershipCandidates": ownership_candidates(facts),
        "workstreams": build_workstreams(context),
        "filePlan": {
            "inspectFirst": read_first,
            "candidateDirectories": candidate_directories(read_first),
            "proposedMutations": [],
            "status": (
                "Deferred until source review and explicit plan approval."
            ),
        },
        "decisionGates": build_decision_gates(context, facts),
        "risks": build_risks(context, facts),
        "validationPlan": build_validation_plan(context, facts),
        "boundaries": [
            "This is an evidence-bounded draft, not an implementation plan.",
            "Ownership candidates and workstreams require source confirmation.",
            "Do not infer missing contracts from nearby names or assets.",
            "Do not mutate code or assets from this output alone.",
        ],
    }
