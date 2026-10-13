"""Preview/install selected packages while preserving every consumer-owned Game asset."""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import tempfile
import uuid
from pathlib import Path

import audit_package_boundaries as boundaries
import create_foundation_starter as starter
import export_local_packages as exporter
from verify_package_exports import stage_sources


def file_hashes(root: Path, relative_root: str) -> dict[str, str]:
    folder = root / relative_root
    return {path.relative_to(root).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
            for path in sorted(folder.rglob("*")) if path.is_file()}


def update(repository: Path, consumer: Path, selections: list[str], apply=False) -> dict:
    repository = repository.resolve()
    consumer = consumer.resolve()
    if consumer == repository or repository in consumer.parents or consumer in repository.parents:
        raise ValueError("Consumer and source repository must be separate directory trees.")
    if (consumer / "Temp/UnityLockfile").exists():
        raise ValueError("Close the consumer Editor before replacing its packages.")
    release_path = consumer / "FoundationRelease.json"
    release = exporter.read_json(release_path)
    manifest_path = consumer / "Packages/manifest.json"
    manifest = exporter.read_json(manifest_path)
    configs = starter.select_packages(repository, selections)
    selected_names = [exporter.read_json(path)["name"] for path in configs]
    if not configs:
        raise ValueError("Select at least one package.")
    for name in selected_names:
        prefix = "Packages/" + name + "/"
        expected = {path: digest for path, digest in release["sha256"].items() if path.startswith(prefix)}
        actual = file_hashes(consumer, prefix)
        if actual != expected:
            raise ValueError(f"Consumer package modified or unmanaged: {name}; preserve it before updating.")
    definitions = [exporter.read_json(path) for path in configs]
    for definition in definitions:
        for name, version in definition["dependencies"].items():
            if name in selected_names:
                continue
            current = manifest["dependencies"].get(name)
            if current is None:
                manifest["dependencies"][name] = version
            elif starter.version_key(current) < starter.version_key(version):
                raise ValueError(f"External SDK upgrade needs explicit review: {name} {current} -> {version}")
        for name, identifier in definition["consumerDependencies"].items():
            current = manifest["dependencies"].get(name)
            if current is not None and current != identifier:
                raise ValueError(f"Consumer dependency differs: {name}; review before replacement.")
            if not identifier.startswith("https://") or "#" not in identifier:
                raise ValueError(f"External dependency needs explicit pinned setup: {name}")
            manifest["dependencies"][name] = identifier
    plan = {"status": "preview", "packages": [{"name": item["name"], "version": item["version"]}
                                                for item in definitions],
            "externalDependencies": manifest["dependencies"]}
    if not apply:
        return plan
    if boundaries.audit(repository)["status"] != "source-edges-valid":
        raise ValueError("Source boundary audit failed.")
    with tempfile.TemporaryDirectory(prefix="ua-package-source-") as source_directory:
        isolated = Path(source_directory).resolve()
        stage_sources(repository, isolated, configs)
        with tempfile.TemporaryDirectory(prefix=".ua-package-stage-", dir=consumer) as stage_directory:
            staged = Path(stage_directory)
            for config in configs:
                result = exporter.export_package(isolated, isolated / config.relative_to(repository))
                shutil.copytree(result["output"], staged / result["package"])
            backup = consumer / "FoundationPackageBackups" / uuid.uuid4().hex
            backup.mkdir(parents=True)
            shutil.copy2(release_path, backup / release_path.name)
            shutil.copy2(manifest_path, backup / manifest_path.name)
            moved = []
            installed = []
            try:
                for name in selected_names:
                    target = consumer / "Packages" / name
                    if target.exists():
                        target.rename(backup / name)
                        moved.append(name)
                    (staged / name).rename(target)
                    installed.append(name)
                for item in definitions:
                    name = item["name"]
                    prefix = "Packages/" + name + "/"
                    release["sha256"] = {path: digest for path, digest in release["sha256"].items()
                                         if not path.startswith(prefix)}
                    release["sha256"].update(file_hashes(consumer, prefix))
                release["packages"] = [item for item in release["packages"] if item["name"] not in selected_names]
                release["packages"].extend(plan["packages"])
                exporter.atomic_write(manifest_path, (json.dumps(manifest, indent=2) + "\n").encode())
                release["sha256"]["Packages/manifest.json"] = hashlib.sha256(manifest_path.read_bytes()).hexdigest()
                exporter.atomic_write(release_path, (json.dumps(release, indent=2) + "\n").encode())
            except Exception:
                for name in reversed(installed):
                    (consumer / "Packages" / name).rename(staged / name)
                for name in reversed(moved):
                    (backup / name).rename(consumer / "Packages" / name)
                shutil.copy2(backup / release_path.name, release_path)
                shutil.copy2(backup / manifest_path.name, manifest_path)
                raise
    plan["status"] = "installed"
    plan["backup"] = str(backup)
    plan["next"] = "Open Unity to resolve/import. Provider console setup is never implied."
    return plan


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("consumer", type=Path)
    parser.add_argument("--package", action="append", required=True)
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    try:
        result = update(Path(__file__).resolve().parents[2], args.consumer, args.package, args.apply)
        print(json.dumps(result, indent=2))
    except (ValueError, OSError, exporter.ExportError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
