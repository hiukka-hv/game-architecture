"""Diagnose whether Unity architecture evidence is ready for use."""

from __future__ import annotations

import sys
from pathlib import Path


SUPPORTED_MANIFEST_SCHEMA = 4


def architecture_doctor(
    project_root: Path,
    manifest_path: Path,
    manifest: dict | None,
    profile: dict,
    stale_inputs: list[str],
) -> dict:
    checks: list[dict] = []

    def add(
        identifier: str,
        status: str,
        message: str,
        action: str = "",
    ) -> None:
        entry = {
            "id": identifier,
            "status": status,
            "message": message,
        }
        if action:
            entry["action"] = action
        checks.append(entry)

    def reference_name(reference: object) -> str:
        if isinstance(reference, dict):
            return str(
                reference.get("name")
                or reference.get("assembly")
                or ""
            )
        return str(reference or "")

    project_ready = (
        (project_root / "Assets").is_dir()
        and (project_root / "ProjectSettings").is_dir()
    )
    add(
        "project-layout",
        "success" if project_ready else "error",
        (
            "Unity project layout is available."
            if project_ready
            else "Assets or ProjectSettings is missing."
        ),
        "Run the tool from a Unity project root."
        if not project_ready
        else "",
    )

    if manifest is None:
        add(
            "manifest",
            "error",
            f"Architecture manifest is missing: {manifest_path.as_posix()}",
            "Export the architecture manifest from the Unity Editor.",
        )
    else:
        schema = manifest.get("schemaVersion")
        add(
            "manifest",
            (
                "success"
                if schema == SUPPORTED_MANIFEST_SCHEMA
                else "error"
            ),
            (
                f"Architecture manifest schema {schema} is supported."
                if schema == SUPPORTED_MANIFEST_SCHEMA
                else (
                    f"Architecture manifest schema {schema} is unsupported; "
                    f"expected {SUPPORTED_MANIFEST_SCHEMA}."
                )
            ),
            "Update the exporter or query tool to the same schema."
            if schema != SUPPORTED_MANIFEST_SCHEMA
            else "",
        )

    if manifest is None:
        add(
            "manifest-freshness",
            "error",
            "Manifest freshness cannot be checked without a manifest.",
            "Export the architecture manifest from the Unity Editor.",
        )
    else:
        add(
            "manifest-freshness",
            "error" if stale_inputs else "success",
            (
                "Architecture manifest is stale."
                if stale_inputs
                else "Architecture manifest is fresh."
            ),
            "Export the architecture manifest again before planning."
            if stale_inputs
            else "",
        )

    profile_missing = profile.get("missing", True)
    add(
        "architecture-profile",
        "error" if profile_missing else "success",
        (
            "Architecture profile is missing."
            if profile_missing
            else "Architecture profile is loaded."
        ),
        "Create .agents/unity-architecture.json."
        if profile_missing
        else "",
    )

    layers = profile.get("assemblyLayers", {})
    project_assemblies = []
    if manifest is not None:
        project_assemblies = sorted(
            {
                str(entry.get("name") or "")
                for entry in manifest.get("assemblies", [])
                if str(entry.get("name") or "").startswith(
                    "UnityArchitect."
                )
            }
        )
    if manifest is None:
        add(
            "assembly-layer-coverage",
            "error",
            "Assembly layer coverage cannot be checked without a manifest.",
            "Export the architecture manifest from the Unity Editor.",
        )
    else:
        missing_layers = [
            name for name in project_assemblies if name not in layers
        ]
        unknown_layers = [
            name for name in layers if name not in project_assemblies
        ]
        coverage_errors = []
        if missing_layers:
            coverage_errors.append(
                "missing layers for: " + ", ".join(missing_layers)
            )
        if unknown_layers:
            coverage_errors.append(
                "contains unknown assemblies: " + ", ".join(unknown_layers)
            )
        add(
            "assembly-layer-coverage",
            "error" if coverage_errors else "success",
            (
                "Architecture profile " + "; ".join(coverage_errors) + "."
                if coverage_errors
                else "Architecture profile covers project assemblies."
            ),
            (
                "Make assemblyLayers match the manifest exactly and keep "
                "entries in dependency order."
            )
            if coverage_errors
            else "",
        )

    if manifest is None:
        add(
            "assembly-reference-integrity",
            "error",
            "Assembly references cannot be checked without a manifest.",
            "Export the architecture manifest from the Unity Editor.",
        )
    else:
        project_assembly_names = set(project_assemblies)
        dangling_references = []
        for assembly in manifest.get("assemblies", []):
            assembly_name = str(assembly.get("name") or "")
            for reference in assembly.get("references", []):
                referenced_assembly = reference_name(reference)
                if (
                    referenced_assembly.startswith("UnityArchitect.")
                    and referenced_assembly not in project_assembly_names
                ):
                    dangling_references.append(
                        f"{assembly_name} -> {referenced_assembly}"
                    )
        add(
            "assembly-reference-integrity",
            "error" if dangling_references else "success",
            (
                "Architecture manifest contains missing internal assembly "
                "references: " + ", ".join(dangling_references) + "."
                if dangling_references
                else "Architecture manifest assembly references are valid."
            ),
            (
                "Restore the referenced assembly or remove the stale asmdef "
                "reference, then refresh the manifest."
            )
            if dangling_references
            else "",
        )

    if manifest is None:
        add(
            "assembly-dependency-order",
            "error",
            "Assembly dependency order cannot be checked without a manifest.",
            "Export the architecture manifest from the Unity Editor.",
        )
    else:
        dependency_order_violations = []
        for assembly in manifest.get("assemblies", []):
            assembly_name = str(assembly.get("name") or "")
            if assembly_name not in layers:
                continue
            for reference in assembly.get("references", []):
                referenced_assembly = reference_name(reference)
                if referenced_assembly not in layers:
                    continue
                if layers[referenced_assembly] >= layers[assembly_name]:
                    dependency_order_violations.append(
                        f"{assembly_name} -> {referenced_assembly}"
                    )
        add(
            "assembly-dependency-order",
            "error" if dependency_order_violations else "success",
            (
                "Architecture profile orders dependencies after their "
                "consumers: " + ", ".join(dependency_order_violations) + "."
                if dependency_order_violations
                else "Architecture profile dependency order is valid."
            ),
            (
                "Move every dependency before the assemblies that reference "
                "it in assemblyLayers."
            )
            if dependency_order_violations
            else "",
        )

    exporter_source = str(
        profile.get("manifestExporterSource") or ""
    )
    exporter_method = str(
        profile.get("manifestExporterMethod") or ""
    )
    exporter_path = (
        project_root.joinpath(*exporter_source.split("/"))
        if exporter_source
        else None
    )
    exporter_method_name = (
        exporter_method.rsplit(".", 1)[-1]
        if exporter_method
        else ""
    )
    exporter_contains_method = False
    if exporter_path and exporter_path.is_file():
        exporter_contains_method = (
            exporter_method_name
            in exporter_path.read_text(
                encoding="utf-8-sig",
                errors="replace",
            )
        )
    exporter_ready = bool(
        exporter_path
        and exporter_path.is_file()
        and exporter_method
        and exporter_contains_method
    )
    add(
        "manifest-exporter",
        "success" if exporter_ready else "error",
        (
            (
                "Manifest exporter source and automation method are "
                f"available at {exporter_source}."
            )
            if exporter_ready
            else "Manifest exporter source or automation method is missing."
        ),
        (
            "Configure manifestExporterSource and manifestExporterMethod "
            "in the architecture profile."
        )
        if not exporter_ready
        else "",
    )

    add(
        "python-runtime",
        "success",
        (
            f"Python {sys.version_info.major}.{sys.version_info.minor} "
            "is running the tool."
        ),
    )

    errors = [
        entry for entry in checks if entry["status"] == "error"
    ]
    warnings = [
        entry for entry in checks if entry["status"] == "warning"
    ]
    return {
        "ready": not errors,
        "summary": {
            "checks": len(checks),
            "errors": len(errors),
            "warnings": len(warnings),
        },
        "checks": checks,
        "suggestedActions": [
            entry["action"]
            for entry in checks
            if entry.get("action")
        ],
    }
