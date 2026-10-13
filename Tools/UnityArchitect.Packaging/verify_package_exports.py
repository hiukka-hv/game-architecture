"""Verify all package exports in an isolated workspace without updating live consumers."""

from __future__ import annotations

import json
import re
import shutil
import tempfile
from pathlib import Path

import audit_package_boundaries as boundaries
import export_local_packages as exporter


def stage_sources(repository: Path, isolated: Path, configs: list[Path]) -> None:
    def copy_file(source: Path) -> None:
        relative = source.resolve().relative_to(repository)
        target = isolated / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, target)

    for config in configs:
        definition = exporter.validate_definition(repository, config, exporter.read_json(config))
        copy_file(config)
        for mapping in definition["contentMappings"]:
            copy_file(mapping["sourceDirectoryMeta"])
            for path in mapping["sourceDirectory"].rglob("*"):
                if path.is_file():
                    copy_file(path)
        for item in definition["rootFiles"]:
            copy_file(item["source"])
        raw = exporter.read_json(config)
        for path in raw["documentation"].values():
            copy_file(repository / path)


def verify(repository: Path) -> dict:
    repository = repository.resolve()
    source_report = boundaries.audit(repository)
    if source_report["status"] != "source-edges-valid":
        raise ValueError("Source boundary audit failed; fix dependencies before exporting.")
    results = []
    identities = {}
    with tempfile.TemporaryDirectory(prefix="unityarchitect-package-check-") as directory:
        isolated = Path(directory).resolve()
        configs = sorted((repository / "Tools/UnityArchitect.Packaging/packages").glob("*.json"))

        stage_sources(repository, isolated, configs)

        for config in configs:
            result = exporter.export_package(isolated, isolated / config.relative_to(repository))
            output = Path(result["output"])
            for path in sorted(output.rglob("*")):
                if path.suffix == ".meta":
                    match = re.search(r"^guid:\s*([a-fA-F0-9]{32})\s*$",
                                      path.read_text(encoding="utf-8"), re.MULTILINE)
                    if not match:
                        raise ValueError(f"Invalid metadata: {result['package']}/{path.name}")
                    guid = match.group(1).lower()
                    identity = result["package"] + "/" + path.relative_to(output).as_posix()
                    if guid in identities:
                        raise ValueError(f"Duplicate exported GUID: {identities[guid]} and {identity}")
                    identities[guid] = identity
                elif not Path(str(path) + ".meta").is_file():
                    raise ValueError(f"Missing metadata: {result['package']}/{path.relative_to(output)}")
            results.append({key: value for key, value in result.items() if key != "output"})
    return {"status": "verified", "packages": results, "uniqueGuids": len(identities),
            "limits": "Isolated export integrity only; no Unity compilation or runtime proof."}


if __name__ == "__main__":
    try:
        print(json.dumps(verify(Path(__file__).resolve().parents[2]), indent=2))
    except (OSError, ValueError, exporter.ExportError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
