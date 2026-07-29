"""Design a non-authorizing, validation-ready operation proposal."""

from __future__ import annotations

import hashlib
from pathlib import Path, PurePosixPath

from architecture_context import (
    build_feature_context,
    explicit_type_matches,
    feature_terms,
    normalize_text,
    score_entry,
)
from architecture_proposal import infer_assembly, validate_mutation_proposal
from architecture_review import build_source_review


def is_editor_type(entry: dict) -> bool:
    return (
        "/Editor/" in str(entry.get("sourcePath") or "")
        or str(entry.get("assembly") or "").endswith(".Editor")
    )


def select_primary_type(context: dict, request: str) -> dict | None:
    terms = feature_terms(request)
    candidates = [
        entry
        for entry in context.get("verifiedFacts", {}).get("types", [])
        if entry.get("sourcePath") and not is_editor_type(entry)
    ]
    ranked_candidates = sorted(
        candidates,
        key=lambda entry: (
            -score_entry(
                {
                    "fullName": entry.get("fullName"),
                    "sourcePath": entry.get("sourcePath"),
                },
                terms,
            )[0],
            str(entry.get("fullName") or ""),
        ),
    )
    return ranked_candidates[0] if ranked_candidates else None


def editor_path_for(primary: dict) -> str:
    source = PurePosixPath(str(primary.get("sourcePath") or ""))
    type_name = str(primary.get("fullName") or "").rsplit(".", 1)[-1]
    parts = source.parts
    if len(parts) < 3 or parts[0] != "Assets":
        return ""

    if parts[1] == "Game":
        root = PurePosixPath("Assets/Game/Editor")
    elif "Runtime" in parts:
        runtime_index = parts.index("Runtime")
        root = PurePosixPath(*parts[:runtime_index], "Editor")
    else:
        root = source.parent / "Editor"
    return (root / f"{type_name}Editor.cs").as_posix()


def editor_window_type_name(request: str) -> str:
    words = normalize_text(request).split()
    try:
        editor_index = next(
            index
            for index in range(len(words) - 1)
            if words[index:index + 2] == ["editor", "window"]
        )
    except StopIteration:
        return ""

    ignored = {
        "a",
        "add",
        "an",
        "create",
        "focused",
        "new",
        "the",
        "tool",
    }
    candidates = [
        word
        for word in words[:editor_index]
        if word not in ignored
    ][-3:]
    if not candidates:
        return ""
    return "".join(word.capitalize() for word in candidates) + "Window"


def editor_window_path(request: str, owners: list[dict]) -> str:
    type_name = editor_window_type_name(request)
    if not type_name or not owners:
        return ""
    if all(
        str(owner.get("sourcePath") or "").startswith("Assets/Game/")
        for owner in owners
    ):
        return f"Assets/Game/Editor/{type_name}.cs"
    primary_path = editor_path_for(owners[0])
    if not primary_path:
        return ""
    return (
        PurePosixPath(primary_path).parent / f"{type_name}.cs"
    ).as_posix()


def first_evidence(reviewed: list[dict], preferred_path: str) -> list[dict]:
    ordered = sorted(
        reviewed,
        key=lambda entry: (
            0
            if entry.get("path") == preferred_path
            else 1
            if "/Editor/" in str(entry.get("path") or "")
            else 2
        ),
    )
    result = []
    for entry in ordered:
        lines = entry.get("evidenceLines", [])
        if not lines:
            continue
        selected = next(
            (
                line
                for line in lines
                if "declaration" in line.get("tags", [])
            ),
            lines[0],
        )
        result.append(
            {
                "path": entry.get("path"),
                "line": selected.get("line"),
            }
        )
        if len(result) >= 3:
            break
    return result


def deterministic_guid(manifest: dict, path: str) -> str:
    seed = f"{manifest.get('projectFingerprint', '')}:{path}"
    return hashlib.sha256(seed.encode("utf-8")).hexdigest()[:32]


def editor_requirements(request: str) -> list[str]:
    return [
        f"Satisfy the requested authoring behavior: {request}",
        "Use SerializedObject and SerializedProperty for asset edits.",
        "Disable mutating controls during Play Mode.",
        "Validate complete input before applying observable changes.",
        "Show actionable validation messages identifying the affected key.",
        "Do not add a Runtime Debug page unless separately requested.",
    ]


def editor_window_requirements(
    request: str,
    owners: list[dict],
) -> list[str]:
    owner_names = [
        str(owner.get("fullName") or "")
        for owner in owners
        if owner.get("fullName")
    ]
    return [
        f"Satisfy the requested authoring behavior: {request}",
        "Implement a focused EditorWindow with an actionable MenuItem.",
        "Discover and edit these explicit asset owners: "
        + ", ".join(owner_names),
        "Use one SerializedObject per asset and SerializedProperty for edits.",
        "Use Undo, apply serialized changes, and mark changed assets dirty.",
        "Disable mutating controls during Play Mode.",
        "Validate every owner before reporting the combined configuration valid.",
        "Show cross-asset derived values requested by the workflow.",
        "Do not add a Runtime Debug page unless separately requested.",
    ]


def build_design_proposal(
    project_root: Path,
    manifest: dict,
    request: str,
    maximum: int,
    assembly_layers: dict[str, int],
) -> dict:
    context = build_feature_context(manifest, request, maximum)
    review = build_source_review(
        project_root,
        manifest,
        request,
        maximum,
    )
    reviewed = [
        entry
        for entry in review.get("sourceEvidence", [])
        if entry.get("status") == "reviewed"
    ]
    intent = context.get("intent", {})
    primary = select_primary_type(context, request)
    owner_types = explicit_type_matches(
        (
            entry
            for entry in context.get(
                "verifiedFacts",
                {},
            ).get("types", [])
            if entry.get("sourcePath") and not is_editor_type(entry)
        ),
        request,
    )
    operations: list[dict] = []
    design_decisions: list[dict] = []

    if (
        intent.get("editorFocused")
        and intent.get("editorSurface") == "window"
        and owner_types
    ):
        editor_path = editor_window_path(request, owner_types)
        if editor_path:
            resolved = project_root.joinpath(*editor_path.split("/"))
            action = "edit" if resolved.is_file() else "create"
            evidence = first_evidence(
                reviewed,
                str(owner_types[0].get("sourcePath") or ""),
            )
            validation = [
                "Compile the owning Editor assembly.",
                "Run the architecture skill regression suite.",
                "Verify every explicit owner asset can be discovered.",
                "Exercise valid and invalid values for every owner.",
                "Verify Undo and Play Mode mutation guards.",
            ]
            operations.append(
                {
                    "operation": action,
                    "resourceType": "file",
                    "path": editor_path,
                    "rationale": (
                        "Provide one focused cross-asset Editor workflow "
                        "without creating separate low-value inspectors."
                    ),
                    "evidence": evidence,
                    "validation": validation,
                    "contentRequirements": editor_window_requirements(
                        request,
                        owner_types,
                    ),
                }
            )
            if action == "create":
                meta_path = editor_path + ".meta"
                operations.append(
                    {
                        "operation": "create",
                        "resourceType": "file",
                        "path": meta_path,
                        "metaGuid": deterministic_guid(
                            manifest,
                            meta_path,
                        ),
                        "rationale": (
                            "Pair the new Unity Editor window script with "
                            "a unique tracked meta asset."
                        ),
                        "evidence": evidence,
                        "validation": [
                            "Verify the GUID is unique in Assets and Packages.",
                            "Verify the script and meta operations remain paired.",
                        ],
                    }
                )
            design_decisions.append(
                {
                    "decision": "Cross-asset Editor window ownership",
                    "owner": editor_path,
                    "basis": [
                        owner.get("sourcePath")
                        for owner in owner_types
                    ],
                }
            )
    elif intent.get("editorFocused") and primary:
        editor_path = editor_path_for(primary)
        if editor_path:
            resolved = project_root.joinpath(*editor_path.split("/"))
            action = "edit" if resolved.is_file() else "create"
            evidence = first_evidence(
                reviewed,
                str(primary.get("sourcePath") or ""),
            )
            validation = [
                "Compile the owning Editor assembly.",
                "Run the architecture skill regression suite.",
                "Exercise validation with valid, empty, and duplicate keys.",
                "Verify mutating controls are disabled during Play Mode.",
            ]
            operations.append(
                {
                    "operation": action,
                    "resourceType": "file",
                    "path": editor_path,
                    "rationale": (
                        "Provide the requested focused Editor authoring "
                        "workflow beside existing project Editor tools."
                    ),
                    "evidence": evidence,
                    "validation": validation,
                    "contentRequirements": editor_requirements(request),
                }
            )
            if action == "create":
                meta_path = editor_path + ".meta"
                operations.append(
                    {
                        "operation": "create",
                        "resourceType": "file",
                        "path": meta_path,
                        "metaGuid": deterministic_guid(
                            manifest,
                            meta_path,
                        ),
                        "rationale": (
                            "Pair the new Unity Editor script with a unique "
                            "tracked meta asset."
                        ),
                        "evidence": evidence,
                        "validation": [
                            "Verify the GUID is unique in Assets and Packages.",
                            "Verify the script and meta operations remain paired.",
                        ],
                    }
                )
            design_decisions.append(
                {
                    "decision": "Editor surface ownership",
                    "owner": editor_path,
                    "basis": primary.get("sourcePath"),
                }
            )

    based_on = [
        {
            "path": entry.get("path"),
            "sha256": entry.get("sha256"),
        }
        for entry in reviewed
    ]
    affected_assemblies = sorted(
        {
            infer_assembly(
                project_root,
                manifest,
                operation["path"],
                project_root.joinpath(*operation["path"].split("/")),
            )
            for operation in operations
            if operation.get("path")
        }
        - {""}
    )
    proposal = {
        "request": request,
        "basedOn": based_on,
        "operations": operations,
        "affectedAssemblies": affected_assemblies,
        "assemblyReferencesAdded": [],
    }
    validation = (
        validate_mutation_proposal(
            project_root,
            manifest,
            proposal,
            assembly_layers,
        )
        if operations
        else None
    )
    resolved_gates = {"source-review"}
    if validation and validation.get("valid"):
        resolved_gates.add("dependency-direction")
    unresolved = [
        decision
        for decision in review.get("unresolvedDecisions", [])
        if decision.get("id") not in resolved_gates
    ]

    return {
        "request": request,
        "intent": intent,
        "reviewStatus": review.get("reviewStatus"),
        "designReady": bool(operations),
        "mutationAuthorized": False,
        "proposal": proposal,
        "proposalValidation": validation,
        "designDecisions": design_decisions,
        "unresolvedDecisions": unresolved,
        "boundaries": [
            "The design proposes paths and requirements, not source code.",
            "Validation does not authorize or apply the proposal.",
            "An implementation agent must satisfy every content requirement.",
            "The user must approve the exact proposal before mutation.",
        ],
    }
