"""Preview or create a minimal capability boundary; never invent business behavior."""

from __future__ import annotations

import argparse
import json
import re
import uuid
from pathlib import Path


def json_text(value: object) -> str:
    return json.dumps(value, indent=2) + "\n"


def build_plan(name: str, unity=False, editor=False, tests=False, provider=None) -> dict[str, str]:
    if not re.fullmatch(r"[A-Z][A-Za-z0-9]*", name):
        raise ValueError("Module name must be a PascalCase identifier.")
    if provider is not None and not re.fullmatch(r"[A-Z][A-Za-z0-9]*", provider):
        raise ValueError("Provider name must be a PascalCase identifier.")
    if provider and not unity:
        raise ValueError("A Unity provider requires --unity.")
    slug = re.sub(r"(?<!^)(?=[A-Z][a-z])|(?<=[a-z0-9])(?=[A-Z])", "-", name).lower()
    base = f"Assets/UnityArchitect/Modules/{name}"
    package_name = f"com.unityarchitect.{slug}"
    domain = f"UnityArchitect.Systems.{name}"
    unity_name = f"UnityArchitect.Platforms.Unity.{name}"
    boundaries = [("Runtime/Domain", domain, [], False, False)]
    if unity:
        boundaries.append(("Runtime/Unity", unity_name, [domain], False, False))
    if editor:
        boundaries.append(("Editor", unity_name + ".Editor", [unity_name if unity else domain], True, False))
    if tests:
        boundaries.append(("Tests/Editor", domain + ".Tests", [domain], True, True))
    if provider:
        boundaries.append((f"Providers/{provider}/Runtime", unity_name + "." + provider,
                           [domain, unity_name], False, False))
    files = {}
    mappings = []
    for folder, assembly, references, editor_only, test in boundaries:
        asmdef = {"name": assembly, "rootNamespace": assembly,
                  "references": references, "includePlatforms": ["Editor"] if editor_only else [],
                  "autoReferenced": not test, "noEngineReferences": folder == "Runtime/Domain"}
        if test:
            asmdef["optionalUnityReferences"] = ["TestAssemblies"]
            asmdef["defineConstraints"] = ["UNITY_INCLUDE_TESTS"]
        files[f"{base}/{folder}/{assembly}.asmdef"] = json_text(asmdef)
        files[f"{base}/{folder}/README.md"] = (
            f"# {name}: {folder}\n\n"
            "Add only the implementation owned by this boundary. No placeholder service is generated.\n"
            "Keep public API narrow, validate input before mutation, and document state/resource ownership.\n"
            "Declare real dependencies in both asmdefs and the package definition.\n"
        )
        mappings.append({"sourceDirectory": f"{base}/{folder}",
                         "sourceDirectoryMeta": f"{base}/{folder}.meta", "targetDirectory": folder})
    # A provider boundary is structural only: no SDK is selected or installed.
    config = {"schemaVersion": 3, "name": package_name, "version": "0.1.0-beta.1",
              "displayName": f"Unity Architect {name}",
              "description": f"{name} capability; document concrete adoption before release.",
              "unity": "6000.3", "contentMappings": mappings, "rootFiles": [],
              "outputDirectory": f"Build/UnityArchitectPackages/{package_name}",
              "dependencies": {}, "consumerDependencies": {}, "managesAgentInstructions": False,
              "documentation": {"readmeSource": f"Tools/UnityArchitect.Packaging/templates/{slug}-package-README.md",
                                "changelogSource":
                                f"Tools/UnityArchitect.Packaging/templates/{slug}-package-CHANGELOG.md"}}
    files[f"Tools/UnityArchitect.Packaging/packages/{slug}.json"] = json_text(config)
    files[config["documentation"]["readmeSource"]] = (
        "# {{DISPLAY_NAME}}\n\n{{DESCRIPTION}}\n\n"
        "## Adoption checklist\n\n"
        "- Define purpose, public API, ownership and supported failure paths.\n"
        "- Implement behavior and focused tests before claiming the module ready.\n"
        "- Declare dependencies and prove use in a clean consumer.\n"
        "- No runtime registration, SDK, configuration or Diagnostics page is implied.\n"
    )
    files[config["documentation"]["changelogSource"]] = (
        "# Changelog\n\n## {{VERSION}}\n\n- Initial boundary scaffold; behavior not implemented.\n"
    )
    asset_paths = [path for path in files if path.startswith("Assets/")]
    folders = set()
    for path in asset_paths:
        parent = Path(path).parent
        while parent.as_posix().startswith(base):
            folders.add(parent.as_posix())
            parent = parent.parent
    for path in asset_paths + sorted(folders):
        guid = uuid.uuid5(uuid.NAMESPACE_URL, package_name + "/" + path).hex
        files[path + ".meta"] = f"fileFormatVersion: 2\nguid: {guid}\n"
        if path in folders:
            files[path + ".meta"] += "folderAsset: yes\n"
    return dict(sorted(files.items()))


def create(repository: Path, files: dict[str, str]) -> None:
    repository = repository.resolve()
    targets = []
    for relative, content in files.items():
        target = (repository / relative).resolve()
        target.relative_to(repository)
        if target.exists():
            raise ValueError(f"Refusing to overwrite {relative}")
        targets.append((target, content))
    created = []
    folders = []
    try:
        for target, content in targets:
            missing = []
            parent = target.parent
            while not parent.exists():
                missing.append(parent)
                parent = parent.parent
            for folder in reversed(missing):
                folder.mkdir()
                folders.append(folder)
            with target.open("x", encoding="utf-8", newline="\n") as stream:
                created.append(target)
                stream.write(content)
    except Exception:
        for target in reversed(created):
            target.unlink()
        for folder in reversed(folders):
            folder.rmdir()
        raise


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("name")
    parser.add_argument("--repository", type=Path, default=Path(__file__).resolve().parents[2])
    for part in ("unity", "editor", "tests"):
        parser.add_argument("--" + part, action="store_true")
    parser.add_argument("--provider")
    parser.add_argument("--apply", action="store_true", help="Default is preview only.")
    args = parser.parse_args()
    try:
        files = build_plan(args.name, args.unity, args.editor, args.tests, args.provider)
        if args.apply:
            create(args.repository, files)
        print(json_text({"status": "created" if args.apply else "preview", "paths": list(files)}))
        return 0
    except (ValueError, OSError) as error:
        print(json_text({"status": "failed", "error": str(error)}))
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
