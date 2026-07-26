#!/usr/bin/env python3
"""Query a Unity Architect manifest without loading the whole file into context."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any, Iterable, Optional, Tuple


ARCHITECTURE_EXTENSIONS = {
    ".asmdef",
    ".asset",
    ".cs",
    ".meta",
    ".unity",
}


def find_project_root(start: Path) -> Path:
    for candidate in (start, *start.parents):
        if (candidate / "Assets").is_dir() and (
            candidate / "ProjectSettings"
        ).is_dir():
            return candidate
    raise RuntimeError(
        "Unity project root was not found. Run inside the project or pass "
        "--project-root."
    )


def load_manifest(
    project_root: Path,
    manifest_arg: Optional[str],
) -> Tuple[Path, dict]:
    manifest_path = (
        Path(manifest_arg).resolve()
        if manifest_arg
        else project_root
        / "Library"
        / "UnityArchitect"
        / "Architecture"
        / "manifest.json"
    )
    if not manifest_path.is_file():
        raise RuntimeError(
            f"Architecture manifest is missing: {manifest_path}. "
            "Export it from Unity before querying."
        )

    with manifest_path.open("r", encoding="utf-8") as stream:
        return manifest_path, json.load(stream)


def find_stale_inputs(
    project_root: Path,
    manifest_path: Path,
    limit: int = 5,
) -> list[str]:
    manifest_time = manifest_path.stat().st_mtime
    roots = (
        project_root / "Assets" / "Game",
        project_root / "Assets" / "Scenes",
        project_root / "Assets" / "UnityArchitect",
    )
    result: list[str] = []

    for root in roots:
        if not root.is_dir():
            continue
        for path in root.rglob("*"):
            if (
                path.is_file()
                and path.suffix.lower() in ARCHITECTURE_EXTENSIONS
                and path.stat().st_mtime > manifest_time
            ):
                result.append(path.relative_to(project_root).as_posix())
                if len(result) >= limit:
                    return result

    return result


def contains(value: Any, query: str) -> bool:
    return query.casefold() in str(value or "").casefold()


def limited(values: Iterable[Any], maximum: int) -> list[Any]:
    result = []
    for value in values:
        if len(result) >= maximum:
            break
        result.append(value)
    return result


def scene_entries(manifest: dict) -> Iterable[dict]:
    for catalog in manifest.get("sceneCatalogs", []):
        for scene in catalog.get("scenes", []):
            yield scene


def phase_entries(manifest: dict) -> Iterable[dict]:
    for pipeline in manifest.get("gameFlowPipelines", []):
        for phase in pipeline.get("phases", []):
            yield phase


def asset_label(asset: Optional[dict]) -> str:
    if not asset:
        return ""
    return asset.get("type") or asset.get("name") or ""


def command_summary(manifest: dict, maximum: int) -> dict:
    validation = manifest.get("validation", [])
    issues = [entry for entry in validation if not entry.get("success", False)]

    scenes = [
        {
            "id": scene.get("id"),
            "address": scene.get("address"),
            "persistent": scene.get("persistent"),
            "scope": scene.get("detectedServiceScope"),
        }
        for scene in scene_entries(manifest)
    ]
    phases = [
        {
            "name": phase.get("name"),
            "mode": phase.get("executionMode"),
            "weight": phase.get("totalProgressWeight"),
            "steps": len(phase.get("steps", [])),
            "scope": asset_label(phase.get("executionScope")),
        }
        for phase in phase_entries(manifest)
    ]

    return {
        "schemaVersion": manifest.get("schemaVersion"),
        "generatedAtUtc": manifest.get("generatedAtUtc"),
        "projectFingerprint": manifest.get("projectFingerprint"),
        "counts": {
            "assemblies": len(manifest.get("assemblies", [])),
            "modules": len(manifest.get("modules", [])),
            "types": len(manifest.get("typeIndex", [])),
            "sceneCatalogs": len(manifest.get("sceneCatalogs", [])),
            "scenes": len(list(scene_entries(manifest))),
            "gameFlowPipelines": len(
                manifest.get("gameFlowPipelines", [])
            ),
            "validationChecks": len(validation),
            "validationIssues": len(issues),
        },
        "scenes": limited(scenes, maximum),
        "gameFlowPhases": limited(phases, maximum),
        "issues": limited(issues, maximum),
    }


def command_flow(manifest: dict, query: str | None, maximum: int) -> list[dict]:
    phases = list(phase_entries(manifest))
    if query:
        phases = [
            phase
            for phase in phases
            if contains(phase.get("name"), query)
        ]
    return limited(phases, maximum)


def command_scene(manifest: dict, query: str, maximum: int) -> list[dict]:
    matches = (
        scene
        for scene in scene_entries(manifest)
        if contains(scene.get("id"), query)
        or contains(scene.get("address"), query)
        or contains(scene.get("sceneAsset", {}).get("assetPath"), query)
    )
    return limited(matches, maximum)


def command_module(manifest: dict, query: str, maximum: int) -> list[dict]:
    matches = (
        module
        for module in manifest.get("modules", [])
        if contains(module.get("typeName"), query)
        or contains(module.get("displayName"), query)
        or contains(module.get("assembly"), query)
    )
    return limited(matches, maximum)


def command_type(manifest: dict, query: str, maximum: int) -> list[dict]:
    matches = (
        entry
        for entry in manifest.get("typeIndex", [])
        if contains(entry.get("fullName"), query)
        or contains(entry.get("sourcePath"), query)
        or any(contains(category, query) for category in entry.get("categories", []))
    )
    return limited(matches, maximum)


def command_validation(
    manifest: dict,
    include_success: bool,
    maximum: int,
) -> list[dict]:
    matches = (
        entry
        for entry in manifest.get("validation", [])
        if include_success or not entry.get("success", False)
    )
    return limited(matches, maximum)


def command_search(manifest: dict, query: str, maximum: int) -> list[dict]:
    hits: list[dict] = []

    def add(kind: str, name: Any, path: Any = "") -> None:
        if len(hits) < maximum:
            hits.append({"kind": kind, "name": name, "path": path})

    for module in manifest.get("modules", []):
        if contains(module, query):
            add("module", module.get("typeName"), module.get("assembly"))

    for entry in manifest.get("typeIndex", []):
        if contains(entry, query):
            add("type", entry.get("fullName"), entry.get("sourcePath"))

    for scene in scene_entries(manifest):
        if contains(scene, query):
            add(
                "scene",
                scene.get("id"),
                scene.get("sceneAsset", {}).get("assetPath"),
            )

    for phase in phase_entries(manifest):
        if contains(phase, query):
            add("gameFlowPhase", phase.get("name"))

    for validation in manifest.get("validation", []):
        if contains(validation, query):
            add(
                "validation",
                validation.get("title"),
                validation.get("assetPath"),
            )

    return hits


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Query a generated Unity Architect manifest."
    )
    parser.add_argument("--project-root")
    parser.add_argument("--manifest")
    parser.add_argument("--max-results", type=int, default=20)

    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("summary")

    flow = commands.add_parser("flow")
    flow.add_argument("query", nargs="?")

    scene = commands.add_parser("scene")
    scene.add_argument("query")

    module = commands.add_parser("module")
    module.add_argument("query")

    type_query = commands.add_parser("type")
    type_query.add_argument("query")

    validation = commands.add_parser("validation")
    validation.add_argument(
        "--all",
        action="store_true",
        help="Include successful validation checks.",
    )

    search = commands.add_parser("search")
    search.add_argument("query")

    return parser


def main() -> int:
    parser = build_parser()
    args = parser.parse_args()

    if args.max_results <= 0 or args.max_results > 100:
        parser.error("--max-results must be between 1 and 100.")

    try:
        project_root = (
            Path(args.project_root).resolve()
            if args.project_root
            else find_project_root(Path.cwd().resolve())
        )
        manifest_path, manifest = load_manifest(project_root, args.manifest)
        stale_inputs = find_stale_inputs(project_root, manifest_path)

        if args.command == "summary":
            result = command_summary(manifest, args.max_results)
        elif args.command == "flow":
            result = command_flow(manifest, args.query, args.max_results)
        elif args.command == "scene":
            result = command_scene(manifest, args.query, args.max_results)
        elif args.command == "module":
            result = command_module(manifest, args.query, args.max_results)
        elif args.command == "type":
            result = command_type(manifest, args.query, args.max_results)
        elif args.command == "validation":
            result = command_validation(
                manifest,
                args.all,
                args.max_results,
            )
        else:
            result = command_search(manifest, args.query, args.max_results)

        envelope = {
            "manifest": manifest_path.as_posix(),
            "schemaVersion": manifest.get("schemaVersion"),
            "stale": bool(stale_inputs),
            "newerInputs": stale_inputs,
            "result": result,
        }
        json.dump(envelope, sys.stdout, ensure_ascii=False, indent=2)
        sys.stdout.write("\n")
        return 3 if stale_inputs else 0
    except (OSError, RuntimeError, ValueError, json.JSONDecodeError) as error:
        print(f"architecture-query: {error}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
