"""Build a non-authorizing mutation proposal scaffold from source review."""

from __future__ import annotations

from pathlib import Path

from architecture_proposal import infer_assembly
from architecture_review import build_source_review


def build_proposal_scaffold(
    project_root: Path,
    manifest: dict,
    request: str,
    maximum: int,
) -> dict:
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
    affected_assemblies: set[str] = set()
    operation_hints = []

    for entry in reviewed:
        relative_path = str(entry.get("path") or "")
        resolved = project_root.joinpath(
            *relative_path.split("/")
        )
        assembly = infer_assembly(
            project_root,
            manifest,
            relative_path,
            resolved,
        )
        if assembly:
            affected_assemblies.add(assembly)
        operation_hints.append(
            {
                "path": relative_path,
                "assembly": assembly,
                "evidenceLines": [
                    line.get("line")
                    for line in entry.get("evidenceLines", [])
                    if isinstance(line.get("line"), int)
                ],
                "selectionReason": entry.get("selectionReason"),
            }
        )

    validation_suggestions = []
    for stage in review.get("planReference", {}).get(
        "validationPlan",
        [],
    ):
        validation_suggestions.append(
            {
                "stage": stage.get("stage"),
                "checks": stage.get("checks", []),
            }
        )

    return {
        "request": request,
        "reviewStatus": review.get("reviewStatus"),
        "readyForOperationDesign": bool(reviewed),
        "mutationAuthorized": False,
        "unresolvedDecisions": review.get(
            "unresolvedDecisions",
            [],
        ),
        "proposal": {
            "request": request,
            "basedOn": [
                {
                    "path": entry.get("path"),
                    "sha256": entry.get("sha256"),
                }
                for entry in reviewed
            ],
            "operations": [],
            "affectedAssemblies": sorted(affected_assemblies),
            "assemblyReferencesAdded": [],
        },
        "operationHints": operation_hints,
        "validationSuggestions": validation_suggestions,
        "boundaries": [
            "The scaffold never invents edit/create/delete operations.",
            "An agent must interpret evidence and present exact operations.",
            "The user must approve the exact proposal before mutation.",
            "Run validate-proposal after completing the operation list.",
        ],
    }
