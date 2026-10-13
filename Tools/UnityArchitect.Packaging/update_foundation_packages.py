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
import package_update_transaction as transaction
from validate_package_catalog import find_cycles, parse_version
from verify_package_exports import stage_sources


def file_hashes(root: Path, relative_root: str) -> dict[str, str]:
    folder = root / relative_root
    return {path.relative_to(root).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
            for path in sorted(folder.rglob("*")) if path.is_file()}


def validate_consumer_graph(consumer: Path, definitions: list[dict], manifest: dict) -> None:
    """Validate the final embedded graph, including consumers outside this update."""
    installed = {}
    for path in sorted((consumer / "Packages").glob("*/package.json")):
        item = exporter.read_json(path)
        name = item["name"]
        if name in installed:
            raise ValueError(f"Duplicate installed package: {name}")
        installed[name] = item
    final = dict(installed)
    for item in definitions:
        name = item["name"]
        if name in installed and parse_version(item["version"]) < parse_version(installed[name]["version"]):
            raise ValueError(f"Package downgrade blocked: {name} {installed[name]['version']} -> {item['version']}")
        final[name] = item
    edges = {}
    for name, item in final.items():
        edges[name] = set()
        for dependency, required in item.get("dependencies", {}).items():
            if dependency in final:
                actual = final[dependency]["version"]
                edges[name].add(dependency)
            elif dependency.startswith("com.unityarchitect."):
                raise ValueError(f"Unresolved embedded dependency: {name} requires {dependency}")
            else:
                # Third-party transitive resolution remains UPM-owned. A direct pin must
                # not contradict a requirement; this does not claim SDK compatibility.
                actual = manifest["dependencies"].get(dependency)
                if actual is None:
                    continue
            try:
                if parse_version(actual) < parse_version(required):
                    raise ValueError(f"Dependency conflict: {name} requires {dependency} >= {required}; got {actual}")
            except (TypeError, AttributeError):
                raise ValueError(f"Unsupported dependency version: {name} -> {dependency}") from None
    cycles = find_cycles(edges)
    if cycles:
        raise ValueError(f"Consumer dependency cycle: {cycles[0]}")


def update(repository: Path, consumer: Path, selections: list[str], apply=False) -> dict:
    consumer = consumer.resolve()
    if not apply:
        return _update(repository, consumer, selections, False)
    _update(repository, consumer, selections, False)
    with transaction.operation_lock(consumer):
        return _update(repository, consumer, selections, True)


def _update(repository: Path, consumer: Path, selections: list[str], apply=False) -> dict:
    repository = repository.resolve()
    consumer = consumer.resolve()
    if consumer == repository or repository in consumer.parents or consumer in repository.parents:
        raise ValueError("Consumer and source repository must be separate directory trees.")
    if (consumer / "Temp/UnityLockfile").exists():
        raise ValueError("Close the consumer Editor before replacing its packages.")
    if transaction.pending(consumer):
        raise ValueError("Incomplete package update found; run --recover before another update.")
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
    validate_consumer_graph(consumer, definitions, manifest)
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
            for item in definitions:
                name = item["name"]
                prefix = "Packages/" + name + "/"
                release["sha256"] = {path: digest for path, digest in release["sha256"].items()
                                     if not path.startswith(prefix)}
                release["sha256"].update({prefix + path: digest
                                         for path, digest in transaction.hashes(staged / name).items()})
            release["packages"] = [item for item in release["packages"] if item["name"] not in selected_names]
            release["packages"].extend(plan["packages"])
            manifest_bytes = (json.dumps(manifest, indent=2) + "\n").encode()
            release["sha256"]["Packages/manifest.json"] = hashlib.sha256(manifest_bytes).hexdigest()
            release_bytes = (json.dumps(release, indent=2) + "\n").encode()
            lock_path = consumer / "Packages/packages-lock.json"
            journal = transaction.prepare(consumer, backup, staged, selected_names, {
                "Packages/manifest.json": manifest_bytes, "FoundationRelease.json": release_bytes,
                "Packages/packages-lock.json": lock_path.read_bytes() if lock_path.exists() else None,
            })
            try:
                for name in selected_names:
                    target = consumer / "Packages" / name
                    if target.exists():
                        target.rename(backup / name)
                    (staged / name).rename(target)
                exporter.atomic_write(manifest_path, manifest_bytes)
                exporter.atomic_write(release_path, release_bytes)
                journal["state"] = "committed"
                transaction.write_json(backup / "transaction.json", journal)
            except Exception:
                transaction.restore(consumer, backup / "transaction.json")
                raise
    plan["status"] = "installed"
    plan["backup"] = str(backup)
    plan["next"] = "Open Unity to resolve/import. Provider console setup is never implied."
    return plan


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("consumer", type=Path)
    parser.add_argument("--package", action="append", default=[])
    parser.add_argument("--apply", action="store_true")
    parser.add_argument("--recover", action="store_true", help="Restore an interrupted update with Unity closed.")
    args = parser.parse_args()
    try:
        if args.recover and (args.package or args.apply):
            raise ValueError("Recovery cannot be combined with install options.")
        result = (transaction.recover(args.consumer) if args.recover else
                  update(Path(__file__).resolve().parents[2], args.consumer, args.package, args.apply))
        print(json.dumps(result, indent=2))
    except (ValueError, OSError, exporter.ExportError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
