"""Create a self-contained Foundation consumer without modifying live package exports."""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import shutil
import tempfile
import uuid
from pathlib import Path

import audit_package_boundaries as boundaries
import export_local_packages as exporter
import scaffold_module
from verify_package_exports import stage_sources

DEFAULT_PACKAGES = ("gameflow", "transition", "logging")
GAME_CONFIG_FILES = ("GameRuntimeConfig.cs", "GameRuntimeMode.cs", "GameRuntimeOptions.cs")


def select_packages(repository: Path, selections: list[str]) -> list[Path]:
    catalog = repository / "Tools/UnityArchitect.Packaging/packages"
    configs = {path.stem: path for path in sorted(catalog.glob("*.json"))}
    definitions = {exporter.read_json(path)["name"]: exporter.read_json(path) for path in configs.values()}
    paths = {exporter.read_json(path)["name"]: path for path in configs.values()}
    selected = set()
    for selection in selections:
        if selection not in configs:
            raise ValueError(f"Unknown package selection: {selection}")
        name = exporter.read_json(configs[selection])["name"]
        selected.update(item for item in boundaries.dependency_closure(name, definitions) if item in paths)
    return [paths[name] for name in sorted(selected)]


def write_file(root: Path, relative: str, content: str) -> None:
    target = root / relative
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(content, encoding="utf-8", newline="\n")


def version_key(version: str) -> tuple:
    if not re.fullmatch(r"\d+\.\d+\.\d+", version):
        raise ValueError(f"External dependency requires an explicit release version: {version}")
    return tuple(map(int, version.split(".")))


def create(repository: Path, destination: Path, extras=(), proof=False) -> dict:
    repository = repository.resolve()
    destination = destination.resolve()
    if destination.exists():
        raise ValueError("Destination must not exist; no existing project is overwritten.")
    if repository == destination or repository in destination.parents:
        raise ValueError("Create the consumer outside the source repository.")
    report = boundaries.audit(repository)
    if report["status"] != "source-edges-valid":
        raise ValueError("Package source audit failed.")
    configs = select_packages(repository, list(DEFAULT_PACKAGES) + list(extras))
    definitions = [exporter.read_json(path) for path in configs]
    dependencies = {}
    internal_names = {item["name"] for item in definitions}
    for item in definitions:
        for name, version in item["dependencies"].items():
            if name in internal_names:
                continue
            if name not in dependencies or version_key(version) > version_key(dependencies[name]):
                dependencies[name] = version
        for name, identifier in item["consumerDependencies"].items():
            if not identifier.startswith("https://") or "#" not in identifier:
                raise ValueError(f"Starter needs explicit pinned setup for {name}: {identifier}")
            if name in dependencies and dependencies[name] != identifier:
                raise ValueError(f"Conflicting dependency {name}")
            dependencies[name] = identifier
    # Unity built-in engine modules used by the selected adapters and UGUI.
    for name in ("ui", "imgui", "jsonserialize", "unitywebrequest", "unitywebrequestassetbundle",
                 "assetbundle", "audio", "animation", "physics", "physics2d"):
        dependencies["com.unity.modules." + name] = "1.0.0"
    if proof:
        dependencies["com.unity.test-framework"] = "1.6.0"
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="ua-starter-source-") as source_directory:
        isolated = Path(source_directory).resolve()
        stage_sources(repository, isolated, configs)
        with tempfile.TemporaryDirectory(prefix=".ua-starter-", dir=destination.parent) as staging_directory:
            staging = Path(staging_directory) / "Project"
            staging.mkdir()
            releases = []
            for config in configs:
                result = exporter.export_package(isolated, isolated / config.relative_to(repository))
                target = staging / "Packages" / result["package"]
                shutil.copytree(result["output"], target)
                releases.append({"name": result["package"], "version": result["version"]})
            if proof:
                scaffold_module.create(isolated, scaffold_module.build_plan("DistributionProbe"))
                probe_path = "Assets/UnityArchitect/Modules/DistributionProbe/Runtime/Domain/CheckpointCounter.cs"
                probe_source = Path(__file__).resolve().parent / "Proof/CheckpointCounter.cs"
                write_file(isolated, probe_path, probe_source.read_text(encoding="utf-8"))
                write_file(isolated, probe_path + ".meta", "fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\n")
                probe_config = isolated / "Tools/UnityArchitect.Packaging/packages/distribution-probe.json"
                probe = exporter.export_package(isolated, probe_config)
                shutil.copytree(probe["output"], staging / "Packages" / probe["package"])
                releases.append({"name": probe["package"], "version": probe["version"]})
            write_file(staging, "Packages/manifest.json", json.dumps({"dependencies": dependencies}, indent=2) + "\n")
            templates = Path(__file__).resolve().parent / "Starter"
            for source in sorted(templates.rglob("*")):
                if source.is_file() and (proof or "Tests" not in source.relative_to(templates).parts):
                    relative = source.relative_to(templates).as_posix()
                    write_file(staging, relative, source.read_text(encoding="utf-8"))
            for filename in GAME_CONFIG_FILES:
                source = repository / "Assets/Game/Shell/Shared/Configuration" / filename
                write_file(staging, "Assets/Game/Runtime/Configuration/" + source.name,
                           source.read_text(encoding="utf-8"))
            for path in sorted((staging / "Assets").rglob("*")):
                if path.suffix != ".meta":
                    relative = path.relative_to(staging).as_posix()
                    guid = uuid.uuid5(uuid.NAMESPACE_URL, "foundation-starter/" + relative).hex
                    metadata = f"fileFormatVersion: 2\nguid: {guid}\n"
                    if path.is_dir():
                        metadata += "folderAsset: yes\n"
                    write_file(staging, relative + ".meta", metadata)
            hashes = {path.relative_to(staging).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
                      for path in sorted(staging.rglob("*")) if path.is_file()}
            write_file(staging, "FoundationRelease.json",
                       json.dumps({"schemaVersion": 2, "starterVersion": "0.1.0-beta.2",
                                   "unityVersion": (staging / "ProjectSettings/ProjectVersion.txt")
                                   .read_text().splitlines()[0].split(": ", 1)[1],
                                   "packages": releases, "sha256": hashes}, indent=2) + "\n")
            staging.rename(destination)
    return {"status": "created", "project": str(destination), "packages": releases,
            "next": "Open with the pinned Unity version, then run Game.Foundation.Editor.StarterAuthoring.Create."}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--package", action="append", default=[])
    parser.add_argument("--proof", action="store_true")
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[2]
    try:
        if args.apply:
            result = create(root, args.destination, args.package, args.proof)
        else:
            configs = select_packages(root, list(DEFAULT_PACKAGES) + args.package)
            result = {"status": "preview", "packages": [path.stem for path in configs]}
        print(json.dumps(result, indent=2))
    except (ValueError, OSError, exporter.ExportError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
