#!/usr/bin/env python3
"""Validate the Unity Architect package catalog as one dependency graph."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any

TOOL_ROOT = Path(__file__).resolve().parent
if str(TOOL_ROOT) not in sys.path:
    sys.path.insert(0, str(TOOL_ROOT))

import export_local_packages as exporter


POLICY_SCHEMA_VERSION = 1
DEPENDENCY_POLICY = "minimum-compatible"


class CatalogError(RuntimeError):
    """Raised when the catalog policy or package directory cannot be read."""


def read_policy(path: Path) -> dict[str, Any]:
    try:
        policy = json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError as error:
        raise CatalogError(f"Catalog policy does not exist: {path}") from error
    except json.JSONDecodeError as error:
        raise CatalogError(f"Invalid JSON in {path}: {error}") from error

    if not isinstance(policy, dict):
        raise CatalogError(f"Expected a JSON object in {path}.")
    if policy.get("schemaVersion") != POLICY_SCHEMA_VERSION:
        raise CatalogError(
            f"Unsupported schemaVersion in {path}; expected {POLICY_SCHEMA_VERSION}."
        )
    if policy.get("configSchemaVersion") != exporter.CONFIG_SCHEMA_VERSION:
        raise CatalogError(
            "Catalog policy configSchemaVersion must match the exporter schema."
        )
    if policy.get("internalDependencyVersionPolicy") != DEPENDENCY_POLICY:
        raise CatalogError(
            "internalDependencyVersionPolicy must be 'minimum-compatible'."
        )

    for field in ("packageNamePrefix", "unity"):
        value = policy.get(field)
        if not isinstance(value, str) or not value.strip():
            raise CatalogError(f"'{field}' must be non-empty in {path}.")

    pending_packages = policy.get("pendingPackages", [])
    if not isinstance(pending_packages, list):
        raise CatalogError(f"'pendingPackages' must be a list in {path}.")
    pending_names: set[str] = set()
    for index, item in enumerate(pending_packages):
        if not isinstance(item, dict):
            raise CatalogError(f"pendingPackages[{index}] must be an object.")
        name = item.get("name")
        roadmap_position = item.get("roadmapPosition")
        required_before_stable = item.get("requiredBeforeStable")
        if (
            not isinstance(name, str)
            or not exporter.PACKAGE_NAME_PATTERN.fullmatch(name)
        ):
            raise CatalogError(f"pendingPackages[{index}].name is invalid.")
        if name in pending_names:
            raise CatalogError(f"Pending package '{name}' is listed more than once.")
        if not isinstance(roadmap_position, int) or roadmap_position < 1:
            raise CatalogError(
                f"pendingPackages[{index}].roadmapPosition must be a positive integer."
            )
        if not isinstance(required_before_stable, bool):
            raise CatalogError(
                f"pendingPackages[{index}].requiredBeforeStable must be boolean."
            )
        pending_names.add(name)

    return policy


def parse_version(value: str) -> tuple[int, int, int, int, int]:
    if not exporter.VERSION_PATTERN.fullmatch(value):
        raise ValueError(f"Unsupported package version '{value}'.")
    beta_match = exporter.BETA_VERSION_PATTERN.fullmatch(value)
    if beta_match:
        return (0, 1, 0, 0, int(beta_match.group(1)))
    major, minor, patch = (int(part) for part in value.split("."))
    return (major, minor, patch, 1, 0)


def find_cycles(dependencies: dict[str, set[str]]) -> list[list[str]]:
    state: dict[str, int] = {}
    stack: list[str] = []
    cycles: set[tuple[str, ...]] = set()

    def canonical_cycle(nodes: list[str]) -> tuple[str, ...]:
        cycle = nodes[:-1]
        start = min(range(len(cycle)), key=cycle.__getitem__)
        rotated = cycle[start:] + cycle[:start]
        return tuple(rotated + [rotated[0]])

    def visit(name: str) -> None:
        state[name] = 1
        stack.append(name)
        for dependency in sorted(dependencies.get(name, set())):
            if state.get(dependency, 0) == 0:
                visit(dependency)
            elif state.get(dependency) == 1:
                index = stack.index(dependency)
                cycles.add(canonical_cycle(stack[index:] + [dependency]))
        stack.pop()
        state[name] = 2

    for package_name in sorted(dependencies):
        if state.get(package_name, 0) == 0:
            visit(package_name)
    return [list(cycle) for cycle in sorted(cycles)]


def validate_catalog_relationships(
    packages: list[dict[str, Any]],
    policy: dict[str, Any],
) -> dict[str, Any]:
    errors: list[str] = []
    package_prefix = policy["packageNamePrefix"]
    expected_unity = policy["unity"]
    packages_by_name: dict[str, dict[str, Any]] = {}
    outputs: dict[str, str] = {}

    for package in packages:
        name = package["name"]
        config_path = str(package["configPath"])
        if name in packages_by_name:
            errors.append(
                f"Duplicate package name '{name}' in "
                f"{packages_by_name[name]['configPath']} and {config_path}."
            )
        else:
            packages_by_name[name] = package

        output = Path(package["outputDirectory"]).as_posix().casefold()
        if output in outputs:
            errors.append(
                f"Duplicate output directory '{package['outputDirectory']}' in "
                f"{outputs[output]} and {config_path}."
            )
        else:
            outputs[output] = config_path

        if package["unity"] != expected_unity:
            errors.append(
                f"{name} targets Unity {package['unity']}; expected {expected_unity}."
            )
        if Path(package["outputDirectory"]).name != name:
            errors.append(f"{name} output directory must end with the package name.")

    exact_dependencies = 0
    minimum_dependencies = 0
    dependency_graph: dict[str, set[str]] = {
        name: set() for name in packages_by_name
    }
    for name, package in sorted(packages_by_name.items()):
        for dependency_name, dependency_version in sorted(
            package["dependencies"].items()
        ):
            if not dependency_name.startswith(package_prefix):
                continue
            dependency = packages_by_name.get(dependency_name)
            if dependency is None:
                errors.append(
                    f"{name} references unknown internal package {dependency_name}."
                )
                continue
            dependency_graph[name].add(dependency_name)
            try:
                requested = parse_version(dependency_version)
                current = parse_version(dependency["version"])
            except ValueError as error:
                errors.append(f"{name}: {error}")
                continue
            if requested > current:
                errors.append(
                    f"{name} requires {dependency_name}@{dependency_version}, "
                    f"newer than catalog version {dependency['version']}."
                )
            elif requested == current:
                exact_dependencies += 1
            else:
                minimum_dependencies += 1

    cycles = find_cycles(dependency_graph)
    for cycle in cycles:
        errors.append(f"Internal package dependency cycle: {' -> '.join(cycle)}.")

    pending_packages = sorted(
        policy.get("pendingPackages", []),
        key=lambda item: item["roadmapPosition"],
    )
    existing_names = set(packages_by_name)
    for item in pending_packages:
        if item["name"] in existing_names:
            errors.append(
                f"Pending package '{item['name']}' already has a definition; "
                "remove it from catalog-policy.json."
            )

    return {
        "schemaVersion": 1,
        "status": "valid" if not errors else "invalid",
        "policy": {
            "unity": expected_unity,
            "internalDependencyVersionPolicy": DEPENDENCY_POLICY,
        },
        "summary": {
            "packageDefinitions": len(packages),
            "exactInternalDependencies": exact_dependencies,
            "minimumCompatibleInternalDependencies": minimum_dependencies,
            "dependencyCycles": len(cycles),
            "pendingPackages": len(pending_packages),
            "errors": len(errors),
        },
        "pendingPackages": pending_packages,
        "errors": sorted(errors),
    }


def validate_catalog(
    repository_root: Path,
    package_directory: Path,
    policy_path: Path,
) -> dict[str, Any]:
    policy = read_policy(policy_path)
    if not package_directory.is_dir():
        raise CatalogError(
            f"Package configuration directory does not exist: {package_directory}"
        )

    packages: list[dict[str, Any]] = []
    definition_errors: list[str] = []
    for config_path in sorted(package_directory.glob("*.json")):
        try:
            package = exporter.validate_definition(
                repository_root,
                config_path,
                exporter.read_json(config_path),
            )
            package["configPath"] = config_path
            packages.append(package)
        except exporter.ExportError as error:
            definition_errors.append(str(error))

    report = validate_catalog_relationships(packages, policy)
    if definition_errors:
        report["errors"] = sorted(report["errors"] + definition_errors)
        report["summary"]["errors"] = len(report["errors"])
        report["status"] = "invalid"
    return report


def main() -> int:
    tool_root = Path(__file__).resolve().parent
    repository_root = tool_root.parent.parent
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--repository",
        type=Path,
        default=repository_root,
        help="Unity Architect repository root.",
    )
    parser.add_argument(
        "--packages",
        type=Path,
        default=tool_root / "packages",
        help="Package definition directory.",
    )
    parser.add_argument(
        "--policy",
        type=Path,
        default=tool_root / "catalog-policy.json",
        help="Catalog policy JSON path.",
    )
    parser.add_argument("--compact", action="store_true", help="Emit compact JSON.")
    args = parser.parse_args()

    try:
        report = validate_catalog(
            args.repository.resolve(),
            args.packages.resolve(),
            args.policy.resolve(),
        )
    except CatalogError as error:
        report = {
            "schemaVersion": 1,
            "status": "invalid",
            "summary": {"errors": 1},
            "errors": [str(error)],
        }

    indent = None if args.compact else 2
    print(json.dumps(report, indent=indent, sort_keys=True, default=str))
    return 0 if report["status"] == "valid" else 2


if __name__ == "__main__":
    sys.exit(main())
