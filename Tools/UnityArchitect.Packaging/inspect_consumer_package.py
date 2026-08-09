#!/usr/bin/env python3
"""Inspect a Unity consumer's local Unity Architect package without writing it."""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import sys
from pathlib import Path
from typing import Any


class InspectionError(RuntimeError):
    """Raised when the consumer or package configuration cannot be inspected."""


def read_json(path: Path) -> dict[str, Any]:
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError as error:
        raise InspectionError(f"File does not exist: {path}") from error
    except json.JSONDecodeError as error:
        raise InspectionError(f"Invalid JSON in {path}: {error}") from error
    if not isinstance(value, dict):
        raise InspectionError(f"Expected a JSON object in {path}.")
    return value


def resolve_local_dependency(packages_directory: Path, reference: str) -> Path:
    if not reference.startswith("file:"):
        raise InspectionError(f"Expected a local file dependency, found '{reference}'.")
    raw_path = reference[len("file:") :]
    candidate = Path(raw_path)
    if not candidate.is_absolute():
        candidate = packages_directory / candidate
    return candidate.resolve()


def find_assembly_names(package_root: Path) -> list[str]:
    runtime_asmdefs = sorted((package_root / "Runtime").rglob("*.asmdef"))
    if not runtime_asmdefs:
        raise InspectionError(
            f"Expected at least one runtime asmdef in {package_root}."
        )
    asmdefs = runtime_asmdefs
    asmdefs.extend(sorted((package_root / "Editor").rglob("*.asmdef")))
    names: list[str] = []
    unique_names: set[str] = set()
    for asmdef in asmdefs:
        name = read_json(asmdef).get("name")
        if not isinstance(name, str) or not name.strip():
            raise InspectionError(f"Assembly name is missing in {asmdef}.")
        normalized_name = name.strip()
        if normalized_name in unique_names:
            raise InspectionError(
                f"Assembly name '{normalized_name}' is declared more than once "
                f"in {package_root}."
            )
        unique_names.add(normalized_name)
        names.append(normalized_name)
    return names


def latest_assembly_source_mtime_ns(
    package_root: Path,
    assembly_name: str,
) -> int:
    asmdefs = sorted(package_root.rglob("*.asmdef"))
    for asmdef in asmdefs:
        if read_json(asmdef).get("name") != assembly_name:
            continue
        sources = [asmdef, *asmdef.parent.rglob("*.cs")]
        return max(path.stat().st_mtime_ns for path in sources)
    raise InspectionError(
        f"Cannot locate source boundary for assembly '{assembly_name}' in "
        f"{package_root}."
    )


def sha256_file(path: Path) -> str | None:
    if not path.is_file():
        return None
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def agent_instructions_sync_state(
    package_hash: str | None,
    consumer_hash: str | None,
    editor_assemblies_compiled: bool,
) -> tuple[str, str]:
    if package_hash is None:
        return (
            "package-instructions-missing",
            "The resolved package does not contain AGENTS.md.",
        )
    if package_hash == consumer_hash:
        return (
            "synchronized",
            "The consumer AGENTS.md matches the package-owned instructions.",
        )
    if not editor_assemblies_compiled:
        return (
            "awaiting-editor-compile",
            "The package Editor assembly has not compiled, so synchronization "
            "has not run yet.",
        )
    if consumer_hash is None:
        return (
            "missing-after-editor-compile",
            "The package Editor assembly compiled, but the consumer AGENTS.md "
            "was not created.",
        )
    return (
        "mismatch-after-editor-compile",
        "The package Editor assembly compiled, but the consumer AGENTS.md still "
        "differs from the package instructions.",
    )


def are_editor_assemblies_compiled(
    assembly_names: list[str],
    compiled_assemblies: list[Path],
) -> bool:
    editor_assembly_paths = [
        path
        for name, path in zip(assembly_names, compiled_assemblies)
        if name.endswith(".Editor")
    ]
    return all(path.is_file() for path in editor_assembly_paths)


def inspect_consumer_dependency(
    name: str,
    expected: str,
    manifest_dependencies: dict[str, Any],
    lock_dependencies: dict[str, Any],
) -> dict[str, Any]:
    actual = manifest_dependencies.get(name)
    lock_entry = lock_dependencies.get(name)
    lock_hash = lock_entry.get("hash") if isinstance(lock_entry, dict) else None
    expected_reference, separator, expected_hash = expected.rpartition("#")
    pinned_git_requirement = (
        bool(separator)
        and re.fullmatch(r"[0-9a-fA-F]{40}", expected_hash) is not None
    )
    if (
        pinned_git_requirement
        and isinstance(lock_entry, dict)
        and lock_entry.get("source") == "git"
    ):
        matches = actual == expected_reference and lock_hash == expected_hash
    else:
        matches = actual == expected

    return {
        "expected": expected,
        "actual": actual,
        "actualHash": lock_hash,
        "matches": matches,
    }


def read_project_version(project_root: Path) -> str:
    version_file = project_root / "ProjectSettings" / "ProjectVersion.txt"
    try:
        content = version_file.read_text(encoding="utf-8")
    except FileNotFoundError as error:
        raise InspectionError(f"Unity project version is missing: {version_file}") from error
    match = re.search(r"^m_EditorVersion:\s*(.+)$", content, re.MULTILINE)
    if not match:
        raise InspectionError(f"Cannot parse Unity version from {version_file}.")
    return match.group(1).strip()


def relevant_log_errors(
    project_root: Path,
    package_name: str,
    assembly_names: list[str],
) -> list[str]:
    logs_directory = project_root / "Logs"
    if not logs_directory.is_dir():
        return []
    log_files = sorted(
        (path for path in logs_directory.rglob("*") if path.is_file()),
        key=lambda path: path.stat().st_mtime,
        reverse=True,
    )[:3]
    matches: list[str] = []
    terms = [package_name.lower(), *(name.lower() for name in assembly_names)]
    for log_path in log_files:
        try:
            with log_path.open("rb") as stream:
                stream.seek(max(0, log_path.stat().st_size - 2 * 1024 * 1024))
                content = stream.read().decode("utf-8", errors="replace")
        except OSError:
            continue
        for line in content.splitlines():
            lowered = line.lower()
            if (
                any(term in lowered for term in terms)
                and any(token in lowered for token in ("error", "exception", "failed"))
            ):
                matches.append(f"{log_path.name}: {line.strip()}")
                if len(matches) >= 20:
                    return matches
    return matches


def inspect_consumer(project_root: Path, package_config: Path) -> dict[str, Any]:
    project_root = project_root.resolve()
    if not (project_root / "Assets").is_dir():
        raise InspectionError(f"Not a Unity project: {project_root}")

    config = read_json(package_config.resolve())
    package_name = config.get("name")
    expected_version = config.get("version")
    if not isinstance(package_name, str) or not isinstance(expected_version, str):
        raise InspectionError(f"Package name/version is missing in {package_config}.")
    expected_package_dependencies = config.get("dependencies", {})
    consumer_dependency_requirements = config.get("consumerDependencies", {})
    manages_agent_instructions = config.get("managesAgentInstructions", False)
    if not isinstance(expected_package_dependencies, dict):
        raise InspectionError(f"Package dependencies are invalid in {package_config}.")
    if not isinstance(consumer_dependency_requirements, dict):
        raise InspectionError(f"Consumer dependencies are invalid in {package_config}.")
    if not isinstance(manages_agent_instructions, bool):
        raise InspectionError(
            f"managesAgentInstructions is invalid in {package_config}."
        )

    packages_directory = project_root / "Packages"
    manifest = read_json(packages_directory / "manifest.json")
    lock = read_json(packages_directory / "packages-lock.json")
    manifest_dependencies = manifest.get("dependencies", {})
    lock_dependencies = lock.get("dependencies", {})
    reference = manifest_dependencies.get(package_name)
    lock_entry = lock_dependencies.get(package_name)
    if not isinstance(reference, str):
        raise InspectionError(f"{package_name} is missing from the consumer manifest.")
    if not isinstance(lock_entry, dict):
        raise InspectionError(f"{package_name} is missing from the consumer lockfile.")

    package_root = resolve_local_dependency(packages_directory, reference)
    package_manifest = read_json(package_root / "package.json")
    actual_version = package_manifest.get("version")
    assembly_names = find_assembly_names(package_root)
    compiled_assemblies = [
        project_root / "Library" / "ScriptAssemblies" / f"{name}.dll"
        for name in assembly_names
    ]
    assembly_freshness = {}
    for name, compiled_path in zip(assembly_names, compiled_assemblies):
        latest_source_mtime_ns = latest_assembly_source_mtime_ns(
            package_root,
            name,
        )
        compiled_mtime_ns = (
            compiled_path.stat().st_mtime_ns if compiled_path.is_file() else None
        )
        assembly_freshness[name] = {
            "compiledMtimeNs": compiled_mtime_ns,
            "latestSourceMtimeNs": latest_source_mtime_ns,
            "fresh": (
                compiled_mtime_ns is not None
                and compiled_mtime_ns >= latest_source_mtime_ns
            ),
        }
    compiled_assemblies_fresh = all(
        item["fresh"] for item in assembly_freshness.values()
    )
    consumer_dependency_status = {
        name: inspect_consumer_dependency(
            name,
            expected,
            manifest_dependencies,
            lock_dependencies,
        )
        for name, expected in sorted(consumer_dependency_requirements.items())
    }
    editor_assemblies_compiled = are_editor_assemblies_compiled(
        assembly_names,
        compiled_assemblies,
    )
    package_instructions = package_root / "AGENTS.md"
    consumer_instructions = project_root / "AGENTS.md"
    instructions_backup = project_root / "AGENTS.md.pre-unityarchitect"
    package_instructions_hash = (
        sha256_file(package_instructions) if manages_agent_instructions else None
    )
    consumer_instructions_hash = (
        sha256_file(consumer_instructions) if manages_agent_instructions else None
    )
    if manages_agent_instructions:
        sync_state, sync_detail = agent_instructions_sync_state(
            package_instructions_hash,
            consumer_instructions_hash,
            editor_assemblies_compiled,
        )
    else:
        sync_state = "not-managed"
        sync_detail = "This package does not own consumer agent instructions."

    checks = {
        "manifestReferenceIsLocal": reference.startswith("file:"),
        "lockSourceIsLocal": lock_entry.get("source") == "local",
        "lockDepthIsDirect": lock_entry.get("depth") == 0,
        "packageNameMatches": package_manifest.get("name") == package_name,
        "packageVersionMatchesConfig": actual_version == expected_version,
        "packageDependenciesMatchConfig": (
            package_manifest.get("dependencies", {}) == expected_package_dependencies
        ),
        "lockDependenciesMatchPackage": (
            lock_entry.get("dependencies", {})
            == package_manifest.get("dependencies", {})
        ),
        "consumerDependenciesMatch": all(
            item["matches"] for item in consumer_dependency_status.values()
        ),
        "compiledAssembliesExist": all(path.is_file() for path in compiled_assemblies),
        "compiledAssembliesFresh": compiled_assemblies_fresh,
        "editorAssembliesCompiled": editor_assemblies_compiled,
    }
    if manages_agent_instructions:
        checks.update(
            {
                "packageAgentInstructionsExist": package_instructions_hash is not None,
                "consumerAgentInstructionsMatchPackage": (
                    package_instructions_hash is not None
                    and package_instructions_hash == consumer_instructions_hash
                ),
            }
        )
    errors = relevant_log_errors(project_root, package_name, assembly_names)
    return {
        "consumer": str(project_root),
        "unityVersion": read_project_version(project_root),
        "package": package_name,
        "expectedVersion": expected_version,
        "actualVersion": actual_version,
        "manifestReference": reference,
        "resolvedPackagePath": str(package_root),
        "lockSource": lock_entry.get("source"),
        "lockDepth": lock_entry.get("depth"),
        "packageDependencies": package_manifest.get("dependencies", {}),
        "consumerDependencies": consumer_dependency_status,
        "managesAgentInstructions": manages_agent_instructions,
        "assemblies": assembly_names,
        "compiledAssemblies": [str(path) for path in compiled_assemblies],
        "compiledAssemblyFreshness": assembly_freshness,
        "packageAgentInstructions": str(package_instructions),
        "consumerAgentInstructions": str(consumer_instructions),
        "agentInstructionsBackup": str(instructions_backup),
        "agentInstructionsBackupExists": instructions_backup.is_file(),
        "agentInstructionsSyncState": sync_state,
        "agentInstructionsSyncDetail": sync_detail,
        "packageAgentInstructionsSha256": package_instructions_hash,
        "consumerAgentInstructionsSha256": consumer_instructions_hash,
        "checks": checks,
        "healthy": all(checks.values()) and not errors,
        "relevantLogErrors": errors,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", required=True, help="Unity consumer project root.")
    parser.add_argument(
        "--package-config",
        required=True,
        help="Unity Architect package config path.",
    )
    args = parser.parse_args()
    try:
        result = inspect_consumer(Path(args.project), Path(args.package_config))
    except (InspectionError, OSError, ValueError) as error:
        print(f"Inspection failed: {error}", file=sys.stderr)
        return 2
    print(json.dumps(result, indent=2))
    return 0 if result["healthy"] else 3


if __name__ == "__main__":
    raise SystemExit(main())
