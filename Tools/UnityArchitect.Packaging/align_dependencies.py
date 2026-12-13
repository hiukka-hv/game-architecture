"""Pin every internal dependency to the current version of its package, bumping each package whose pins change.

The local registry holds only the versions it was given, so a pin to an older version that was never published
cannot resolve. Bumping a package changes the pins of the packages that depend on it, so the plan repeats until
nothing changes. Run without --apply to preview.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

PACKAGES_DIRECTORY = Path(__file__).resolve().parent / "packages"
BETA_VERSION_PATTERN = re.compile(r"0\.1\.0-beta\.(\d+)")


def next_beta(version: str) -> str:
    match = BETA_VERSION_PATTERN.fullmatch(version)
    if not match:
        raise ValueError(f"Version '{version}' is not a 0.1.0-beta.N version.")
    return f"0.1.0-beta.{int(match.group(1)) + 1}"


def plan(definitions: dict[str, dict]) -> dict[str, tuple[str, str]]:
    """Maps each package that must be bumped to (current, next) version."""
    current = {definition["name"]: definition["version"] for definition in definitions.values()}
    bumped: set[str] = set()

    def final(name: str) -> str:
        return next_beta(current[name]) if name in bumped else current[name]

    changed = True
    while changed:
        changed = False
        for definition in definitions.values():
            name = definition["name"]
            if name in bumped:
                continue
            if any(dependency in current and pin != final(dependency)
                   for dependency, pin in definition.get("dependencies", {}).items()):
                bumped.add(name)
                changed = True
    return {name: (current[name], next_beta(current[name])) for name in sorted(bumped)}


def apply(paths: dict[str, Path], definitions: dict[str, dict], changes: dict[str, tuple[str, str]]) -> None:
    final = {definition["name"]: definition["version"] for definition in definitions.values()}
    final.update({name: versions[1] for name, versions in changes.items()})
    for key, definition in definitions.items():
        if definition["name"] not in changes:
            continue
        definition["version"] = final[definition["name"]]
        definition["dependencies"] = {
            dependency: final.get(dependency, pin) for dependency, pin in definition.get("dependencies", {}).items()
        }
        paths[key].write_text(json.dumps(definition, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true", help="Write the new versions and pins.")
    arguments = parser.parse_args(argv)
    paths = {path.stem: path for path in sorted(PACKAGES_DIRECTORY.glob("*.json"))}
    definitions = {key: json.loads(path.read_text(encoding="utf-8")) for key, path in paths.items()}
    changes = plan(definitions)
    for name, (old, new) in changes.items():
        print(f"{name} {old} -> {new}")
    if arguments.apply:
        apply(paths, definitions, changes)
        print(f"Updated {len(changes)} definitions; export and publish them.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
