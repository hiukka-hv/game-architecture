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
                str(entry.get("name") or "").removesuffix(".Editor")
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
        add(
            "assembly-layer-coverage",
            "error" if missing_layers else "success",
            (
                "Architecture profile is missing layers for: "
                + ", ".join(missing_layers)
                if missing_layers
                else "Architecture profile covers project assemblies."
            ),
            "Add every project assembly layer in dependency order."
            if missing_layers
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
