#!/usr/bin/env python3
"""Export and release the bundled UPM packages (core, a template, providers) over git.

A bundle lists parts: the per-module definitions in packages/. Each part's content goes into its own folder of
the bundle, dependencies between parts of one bundle are dropped, and the other bundles it needs come from the
bundle's own "dependencies". A release copies the export into the `upm` branch worktree and tags it, so a game
adds one git URL per bundle and anyone with access to the repository can install it.
"""

from __future__ import annotations

import argparse
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path
from typing import Any

import export_local_packages as exporter

TOOLS = Path(__file__).resolve().parent
REPOSITORY = TOOLS.parents[1]
BUNDLES = TOOLS / "bundles"
PARTS = TOOLS / "packages"
GENERATED = REPOSITORY / "Build" / "UnityArchitectBundleDefinitions"
OUTPUT = "Build/UnityArchitectPackages/Bundles"
REPOSITORY_URL = "https://github.com/hiukka-hv/game-architecture.git"
BUNDLE_VERSION = re.compile(r"^(\d+\.\d+\.\d+)-beta\.([1-9]\d*)$")


class BundleError(RuntimeError):
    """Raised when a bundle definition or release step is invalid."""


def read(path: Path) -> dict[str, Any]:
    return json.loads(path.read_text(encoding="utf-8"))


def folder_name(key: str) -> str:
    return "".join(segment[:1].upper() + segment[1:] for segment in re.split(r"[-.]", key))


def version_key(value: str) -> tuple[int, ...]:
    return tuple(int(number) for number in re.findall(r"\d+", value))


def bundle_path(key: str) -> Path:
    path = BUNDLES / f"{key}.json"
    if not path.is_file():
        raise BundleError(f"No bundle definition: {path}")
    return path


def part_owners() -> dict[str, str]:
    """Maps every part package name to the bundle that ships it."""
    owners: dict[str, str] = {}
    for path in sorted(BUNDLES.glob("*.json")):
        bundle = read(path)
        for part in bundle["parts"]:
            name = read(PARTS / f"{part}.json")["name"]
            if name in owners:
                raise BundleError(f"Part '{part}' is in bundles '{owners[name]}' and '{bundle['name']}'.")
            owners[name] = bundle["name"]
    return owners


def compose(key: str) -> dict[str, Any]:
    """The schema-3 export definition of a bundle, built from its parts."""
    bundle = read(bundle_path(key))
    owners = part_owners()
    mappings: list[dict[str, Any]] = []
    external: dict[str, str] = {}
    consumer: dict[str, str] = {}
    assets: list[str] = []
    samples: list[dict[str, Any]] = []
    for part in bundle["parts"]:
        definition = read(PARTS / f"{part}.json")
        folder = folder_name(part)
        for mapping in definition["contentMappings"]:
            mapping = dict(mapping)
            target = mapping["targetDirectory"]
            if target.split("/")[0] != folder and not target.startswith("Samples~/"):
                mapping["targetDirectory"] = f"{folder}/{target}"
            mappings.append(mapping)
        for name, version in definition.get("dependencies", {}).items():
            if name.startswith("com.unityarchitect."):
                owner = owners.get(name)
                if owner is None:
                    raise BundleError(f"Part '{part}' needs '{name}', which no bundle ships.")
                if owner != bundle["name"] and owner not in bundle.get("dependencies", {}):
                    raise BundleError(f"Bundle '{bundle['name']}' must depend on '{owner}' for part '{part}'.")
                continue
            if name not in external or version_key(version) > version_key(external[name]):
                external[name] = version
        samples.extend(definition.get("samples", []))
        consumer.update(definition.get("consumerDependencies", {}))
        assets.extend(value for value in definition.get("consumerAssets", []) if value not in assets)

    dependencies = dict(external)
    dependencies.update(bundle.get("dependencies", {}))
    return {
        "schemaVersion": exporter.CONFIG_SCHEMA_VERSION,
        "name": bundle["name"],
        "version": bundle["version"],
        "displayName": bundle["displayName"],
        "description": bundle["description"],
        "unity": bundle["unity"],
        "contentMappings": mappings,
        "outputDirectory": f"{OUTPUT}/{bundle['name']}",
        "dependencies": dict(sorted(dependencies.items())),
        "consumerDependencies": dict(sorted(consumer.items())),
        "consumerAssets": assets,
        "documentation": bundle["documentation"],
        "samples": samples,
    }


def export(key: str) -> dict[str, Any]:
    GENERATED.mkdir(parents=True, exist_ok=True)
    (REPOSITORY / OUTPUT).mkdir(parents=True, exist_ok=True)
    config = GENERATED / f"{key}.json"
    config.write_text(json.dumps(compose(key), indent=2) + "\n", encoding="utf-8")
    return exporter.export_package(REPOSITORY, config)


def bump(key: str, expected: str) -> str:
    path = bundle_path(key)
    bundle = read(path)
    if bundle["version"] != expected:
        raise BundleError(f"Bundle '{key}' is {bundle['version']}, not {expected}.")
    match = BUNDLE_VERSION.fullmatch(expected)
    if match is None:
        raise BundleError(f"Bundle version '{expected}' must be X.Y.Z-beta.N.")
    bundle["version"] = f"{match.group(1)}-beta.{int(match.group(2)) + 1}"
    path.write_text(json.dumps(bundle, indent=2) + "\n", encoding="utf-8")
    return bundle["version"]


def tag_of(bundle: dict[str, Any]) -> str:
    return f"upm/{bundle['name'].removeprefix('com.unityarchitect.')}/{bundle['version']}"


def git(worktree: Path, *arguments: str) -> str:
    result = subprocess.run(["git", "-C", str(worktree), *arguments], capture_output=True, text=True)
    if result.returncode != 0:
        raise BundleError(f"git {' '.join(arguments)} failed: {result.stderr.strip()}")
    return result.stdout.strip()


def release(key: str, worktree: Path) -> str:
    """Exports the bundle into the `upm` worktree, commits it and tags the release. Never pushes."""
    if git(worktree, "symbolic-ref", "--short", "HEAD") != "upm":
        raise BundleError(f"{worktree} is not on the upm branch.")
    bundle = read(bundle_path(key))
    tag = tag_of(bundle)
    if git(worktree, "tag", "--list", tag):
        raise BundleError(f"Tag {tag} exists; bump the bundle first.")
    result = export(key)
    target = worktree / bundle["name"]
    if target.exists():
        shutil.rmtree(target)
    shutil.copytree(result["output"], target)
    git(worktree, "add", "--all", bundle["name"])
    git(worktree, "commit", "-q", "-m", f"-release: {bundle['name']} {bundle['version']}")
    git(worktree, "tag", tag)
    return tag


def manifest_line(key: str) -> str:
    bundle = read(bundle_path(key))
    return f'"{bundle["name"]}": "{REPOSITORY_URL}?path=/{bundle["name"]}#{tag_of(bundle)}"'


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    for name in ("compose", "export", "manifest"):
        command = commands.add_parser(name)
        command.add_argument("bundles", nargs="+")
    bump_command = commands.add_parser("bump")
    bump_command.add_argument("bundle")
    bump_command.add_argument("--expected-version", required=True)
    release_command = commands.add_parser("release")
    release_command.add_argument("bundles", nargs="+")
    release_command.add_argument("--worktree", required=True, type=Path)
    arguments = parser.parse_args()
    try:
        if arguments.command == "compose":
            for key in arguments.bundles:
                print(json.dumps(compose(key), indent=2))
        elif arguments.command == "export":
            for key in arguments.bundles:
                print(json.dumps(export(key), indent=2))
        elif arguments.command == "manifest":
            print(",\n".join(manifest_line(key) for key in arguments.bundles))
        elif arguments.command == "bump":
            print(bump(arguments.bundle, arguments.expected_version))
        else:
            for key in arguments.bundles:
                print(release(key, arguments.worktree.resolve()))
    except (BundleError, exporter.ExportError, OSError, KeyError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
