"""Diagnose whether Unity architecture evidence is ready for use."""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path


SUPPORTED_MANIFEST_SCHEMA = 4
OWNED_ASSEMBLY_PREFIX = "UnityArchitect."
SOURCE_ROOTS = ("Assets", "Packages")


def _collect_source_assemblies(project_root: Path) -> tuple[list[dict], list[str]]:
    """Inspect declarations, including assemblies inactive on this Editor host."""
    declarations: dict[str, dict] = {}
    guid_names: dict[str, str] = {}
    guid_paths: dict[str, str] = {}
    errors: list[str] = []

    for root_name in SOURCE_ROOTS:
        root = project_root / root_name
        if not root.is_dir():
            continue
        for path in sorted(root.rglob("*.asmdef")):
            relative = path.relative_to(project_root).as_posix()
            try:
                definition = json.loads(path.read_text(encoding="utf-8-sig"))
                if not isinstance(definition, dict):
                    raise ValueError("declaration must be an object")
                name = definition.get("name")
                if not isinstance(name, str) or not name.strip() or name != name.strip():
                    raise ValueError("declaration requires a non-empty name without surrounding whitespace")
            except (OSError, UnicodeError, ValueError) as error:
                errors.append(f"{relative}: {error}")
                continue

            # External declarations are needed only to resolve GUID references.
            meta = path.with_suffix(".asmdef.meta")
            if meta.is_file():
                try:
                    match = re.search(
                        r"^guid: ([0-9a-fA-F]{32})\s*$",
                        meta.read_text(encoding="utf-8-sig"),
                        re.MULTILINE,
                    )
                    if match is None:
                        raise ValueError("assembly metadata has no valid GUID")
                    guid = match.group(1).lower()
                    if guid in guid_names:
                        errors.append(
                            f"Duplicate assembly GUID: {relative} and {guid_paths[guid]}"
                        )
                    else:
                        guid_names[guid] = name
                        guid_paths[guid] = relative
                except (OSError, UnicodeError, ValueError) as error:
                    errors.append(f"{relative}.meta: {error}")

            if not name.startswith(OWNED_ASSEMBLY_PREFIX):
                continue
            if name in declarations:
                errors.append(
                    f"Duplicate assembly '{name}': {relative} and "
                    f"{declarations[name]['path']}"
                )
                continue
            references = definition.get("references", [])
            if not isinstance(references, list) or any(
                not isinstance(reference, str)
                or not reference.strip()
                or reference != reference.strip()
                for reference in references
            ):
                errors.append(
                    f"{relative}: references must be non-empty names or GUIDs "
                    "in an array, without surrounding whitespace"
                )
                references = []
            declarations[name] = {
                "name": name,
                "path": relative,
                "references": references,
            }

    for declaration in declarations.values():
        resolved: list[str] = []
        for reference in declaration["references"]:
            if reference.startswith("GUID:"):
                name = guid_names.get(reference[5:].lower())
                if name is None:
                    errors.append(
                        f"{declaration['path']}: unresolved assembly reference {reference}"
                    )
                    continue
                reference = name
            resolved.append(reference)
        declaration["references"] = resolved

    return sorted(declarations.values(), key=lambda entry: entry["name"]), errors


def validate_assembly_graph(
    project_root: Path,
    profile: dict,
    manifest: dict | None = None,
) -> dict:
    """Validate declarations with optional compiled edges; never imply compilation.

    ``profile`` is normalized by load_architecture_profile. Passing no manifest
    validates source only and leaves compiled inventory explicitly unknown.
    """
    def reference_name(reference: object) -> str:
        if isinstance(reference, dict):
            return str(
                reference.get("name")
                or reference.get("assembly")
                or ""
            )
        return str(reference or "")

    layers = profile.get("assemblyLayers", {})
    source_assemblies, source_errors = _collect_source_assemblies(project_root)
    declared_names = {entry["name"] for entry in source_assemblies}
    compiled_assemblies = manifest.get("assemblies", []) if manifest is not None else []
    compiled_names = {
        str(entry.get("name") or "")
        for entry in compiled_assemblies
        if str(entry.get("name") or "").startswith(OWNED_ASSEMBLY_PREFIX)
    }
    inventory = {
        "declaredCount": len(declared_names),
        "compiledCount": len(compiled_names) if manifest is not None else None,
        "declaredNotCompiled": sorted(declared_names - compiled_names) if manifest is not None else None,
        "compiledWithoutDeclaration": sorted(compiled_names - declared_names) if manifest is not None else None,
    }
    assemblies = source_assemblies + compiled_assemblies

    missing_layers = sorted((declared_names | compiled_names) - layers.keys())
    unknown_layers = sorted(layers.keys() - declared_names)
    coverage_errors = list(source_errors)
    if missing_layers:
        coverage_errors.append("missing layers for: " + ", ".join(missing_layers))
    if unknown_layers:
        coverage_errors.append("contains unknown assemblies: " + ", ".join(unknown_layers))
    if inventory["compiledWithoutDeclaration"]:
        coverage_errors.append(
            "compiled assemblies without source declarations: "
            + ", ".join(inventory["compiledWithoutDeclaration"])
        )
    dangling_references: set[str] = set()
    for assembly in assemblies:
        assembly_name = str(assembly.get("name") or "")
        for reference in assembly.get("references", []):
            referenced_assembly = reference_name(reference)
            if (
                referenced_assembly.startswith(OWNED_ASSEMBLY_PREFIX)
                and referenced_assembly not in declared_names
            ):
                dangling_references.add(f"{assembly_name} -> {referenced_assembly}")
    reference_errors = source_errors + sorted(dangling_references)
    dependency_order_violations: set[str] = set()
    for assembly in assemblies:
        assembly_name = str(assembly.get("name") or "")
        if assembly_name not in layers:
            continue
        for reference in assembly.get("references", []):
            referenced_assembly = reference_name(reference)
            if referenced_assembly not in layers:
                continue
            if layers[referenced_assembly] >= layers[assembly_name]:
                dependency_order_violations.add(f"{assembly_name} -> {referenced_assembly}")
    return {
        "assemblyInventory": inventory,
        "coverageErrors": coverage_errors,
        "referenceErrors": reference_errors,
        "dependencyOrderViolations": sorted(dependency_order_violations),
    }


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

    graph = validate_assembly_graph(project_root, profile, manifest)
    inventory = graph["assemblyInventory"]
    coverage_errors = graph["coverageErrors"]
    reference_errors = graph["referenceErrors"]
    dependency_order_violations = graph["dependencyOrderViolations"]

    if manifest is None:
        add(
            "assembly-layer-coverage",
            "error",
            "Assembly layer coverage cannot be checked without a manifest.",
            "Export the architecture manifest from the Unity Editor.",
        )
    else:
        add(
            "assembly-layer-coverage",
            "error" if coverage_errors else "success",
            (
                "Architecture source/profile inventory: " + "; ".join(coverage_errors) + "."
                if coverage_errors
                else (
                    f"Architecture profile covers {inventory['declaredCount']} declared assemblies; "
                    f"{inventory['compiledCount']} are present in the compiled manifest. "
                    "Source declarations do not establish compilation of inactive assemblies."
                )
            ),
            (
                "Reconcile assemblyLayers with all owned source declarations, restore missing "
                "or invalid asmdefs/references, and refresh changed compiled evidence."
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
        add(
            "assembly-reference-integrity",
            "error" if reference_errors else "success",
            (
                "Architecture source/manifest references are invalid: "
                + "; ".join(reference_errors) + "."
                if reference_errors
                else "Architecture source and compiled assembly references are valid."
            ),
            (
                "Restore the referenced declaration or its GUID metadata, or remove the "
                "invalid reference; refresh the manifest if compiled inputs changed."
            )
            if reference_errors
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
        add(
            "assembly-dependency-order",
            "error" if dependency_order_violations else "success",
            (
                "Architecture profile orders dependencies after their consumers: "
                + ", ".join(sorted(dependency_order_violations)) + "."
                if dependency_order_violations
                else "Architecture profile dependency order is valid for known source and compiled edges."
            ),
            "Move every dependency before the assemblies that reference it in assemblyLayers."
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
        "assemblyInventory": inventory,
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
