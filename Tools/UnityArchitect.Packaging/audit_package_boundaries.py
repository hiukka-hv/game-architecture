"""Read-only source-to-package assembly boundary audit; never claims Unity readiness."""

from __future__ import annotations

import argparse
import json
import re
from pathlib import Path

import export_local_packages as exporter


def dependency_closure(name: str, packages: dict) -> set[str]:
    visited = set()
    pending = [name]
    while pending:
        current = pending.pop()
        if current in visited:
            continue
        visited.add(current)
        pending.extend(packages.get(current, {}).get("dependencies", {}))
    return visited


def audit(repository: Path) -> dict:
    repository = repository.resolve()
    packages = {}
    owners = {}
    file_owners = {}
    errors = []
    for config in sorted((repository / "Tools/UnityArchitect.Packaging/packages").glob("*.json")):
        definition = exporter.validate_definition(repository, config, exporter.read_json(config))
        name = definition["name"]
        if name in packages:
            raise ValueError(f"Duplicate package identity: {name}")
        packages[name] = definition
        for mapping in definition["contentMappings"]:
            for path in exporter.collect_source_files(
                mapping["sourceDirectory"], set(mapping.get("excludedFiles", []))
            ):
                file_owners.setdefault(path.resolve(), set()).add(name)
                if path.suffix == ".asmdef":
                    owners.setdefault(path.resolve(), set()).add(name)

    assemblies = {}
    guids = {}
    for path in sorted((repository / "Assets").rglob("*.asmdef")):
        definition = exporter.read_json(path)
        name = definition["name"]
        if name in assemblies:
            errors.append({"kind": "duplicate-assembly", "assembly": name})
        assemblies[name] = (path.resolve(), definition)
        meta = Path(str(path) + ".meta")
        if meta.exists():
            match = re.search(r"^guid:\s*([a-fA-F0-9]{32})\s*$", meta.read_text(), re.MULTILINE)
            if match:
                guid = match.group(1).lower()
                if guid in guids:
                    errors.append({"kind": "duplicate-assembly-guid", "assembly": name})
                guids[guid] = name

    rows = []
    asset_gaps = []
    asset_guids = {}
    for meta in sorted((repository / "Assets").rglob("*.meta")):
        match = re.search(r"^guid:\s*([a-fA-F0-9]{32})\s*$", meta.read_text(encoding="utf-8"), re.MULTILINE)
        if match:
            asset_guids[match.group(1).lower()] = Path(str(meta)[:-5]).resolve()
    serialized_extensions = {".asset", ".prefab", ".unity", ".mat", ".controller", ".overrideController"}
    for path, package_names in sorted(file_owners.items()):
        if path.suffix not in serialized_extensions:
            continue
        content = path.read_bytes()
        if not content.startswith(b"%YAML"):
            continue
        for guid in sorted(set(re.findall(rb"guid:\s*([a-fA-F0-9]{32})", content))):
            target = asset_guids.get(guid.decode().lower())
            if target is None:
                continue  # Built-ins and SDK assets require a resolved consumer.
            for package in sorted(package_names):
                if any(target.is_relative_to(folder) for folder in packages[package].get("consumerAssets", [])):
                    continue  # The consumer project imports these, as the package README says.
                if not file_owners.get(target, set()).intersection(dependency_closure(package, packages)):
                    asset_gaps.append({"package": package, "asset": path.relative_to(repository).as_posix(),
                                       "target": target.relative_to(repository).as_posix()})
    external = set()
    for name, (path, definition) in sorted(assemblies.items()):
        package_names = owners.get(path, set())
        if len(package_names) > 1:
            errors.append({"kind": "multiple-package-owners", "assembly": name})
        relative = path.relative_to(repository).as_posix()
        if relative.startswith("Assets/UnityArchitect/"):
            rows.append({"assembly": name, "path": relative, "packages": sorted(package_names),
                         "test": "TestAssemblies" in definition.get("optionalUnityReferences", [])
                         or "/Tests/" in relative})
        for package in sorted(package_names):
            available = dependency_closure(package, packages)
            for reference in definition.get("references", []):
                resolved = guids.get(reference[5:].lower()) if reference.startswith("GUID:") else reference
                if resolved not in assemblies:
                    external.add((package, name, reference))
                    continue
                target_path, _ = assemblies[resolved]
                target_owners = owners.get(target_path, set())
                if not target_owners.intersection(available):
                    errors.append({"kind": "missing-package-edge" if target_owners else "unmapped-assembly",
                                   "package": package, "assembly": name, "reference": resolved,
                                   "targetPackages": sorted(target_owners)})
    return {"schemaVersion": 1, "status": "blocked" if errors or asset_gaps else "source-edges-valid",
            "packageCount": len(packages), "assemblies": rows, "errors": errors,
            "assetReferenceGaps": asset_gaps,
            "externalReferences": [{"package": p, "assembly": a, "reference": r}
                                   for p, a, r in sorted(external)],
            "limits": ["External SDK assemblies require consumer resolution.",
                       "Only text YAML project asset GUIDs are checked; external/binary assets need Unity.",
                       "Compilation and runtime are separate gates.",
                       "Unmapped tests are inventory, not automatic packaging defects."]}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository", type=Path, default=Path(__file__).resolve().parents[2])
    args = parser.parse_args()
    try:
        report = audit(args.repository.resolve())
    except (OSError, ValueError, KeyError, exporter.ExportError) as error:
        print(json.dumps({"status": "invalid", "error": str(error)}))
        return 2
    print(json.dumps(report, indent=2))
    return 1 if report["errors"] or report["assetReferenceGaps"] else 0


if __name__ == "__main__":
    raise SystemExit(main())
