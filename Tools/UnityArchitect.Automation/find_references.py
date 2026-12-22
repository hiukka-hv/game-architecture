#!/usr/bin/env python3
"""List the prefabs, scenes and assets that reference an asset or a script, by the GUID in its .meta file."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
SEARCHED_FOLDERS = ('Assets', 'ProjectSettings')
SEARCHED_SUFFIXES = {
    '.prefab', '.unity', '.asset', '.mat', '.controller', '.overrideController', '.anim', '.playable', '.mask',
    '.preset', '.spriteatlas', '.spriteatlasv2', '.shadergraph', '.shadersubgraph', '.renderTexture', '.mixer',
    '.lighting', '.signal', '.terrainlayer', '.physicMaterial', '.physicsMaterial2D', '.fontsettings', '.asmref',
}
META_GUID = re.compile(r'^guid:\s*([0-9a-f]{32})\s*$', re.MULTILINE)


def guid_of(path: Path) -> str | None:
    meta = path.with_name(path.name + '.meta')
    if not meta.is_file():
        return None
    found = META_GUID.search(meta.read_text(encoding='utf-8', errors='replace'))
    return found.group(1) if found else None


def searched_files(root: Path) -> list[Path]:
    files = []
    for folder in SEARCHED_FOLDERS:
        if (root / folder).is_dir():
            files.extend(path for path in (root / folder).rglob('*') if path.suffix in SEARCHED_SUFFIXES)
    return sorted(files)


def references(root: Path, guids: dict[str, str], skip: set[str]) -> dict[str, list[str]]:
    found: dict[str, list[str]] = {}
    encoded = {guid: guid.encode('ascii') for guid in guids}
    for path in searched_files(root):
        name = path.relative_to(root).as_posix()
        if name in skip:
            continue
        data = path.read_bytes()
        hits = [guid for guid, raw in encoded.items() if raw in data]
        if not hits:
            continue
        lines = data.decode('utf-8', errors='replace').splitlines()
        for guid in hits:
            numbers = [index for index, line in enumerate(lines, 1) if guid in line]
            found.setdefault(guids[guid], []).extend(f'{name}:{number}' for number in numbers)
    return found


def plan(repository: Path, others: list[Path], paths: list[str]) -> dict:
    guids: dict[str, str] = {}
    missing = []
    for name in paths:
        guid = guid_of(repository / name)
        if guid:
            guids[guid] = Path(name).as_posix()
        else:
            missing.append(Path(name).as_posix())
    result: dict = {'targets': {path: guid for guid, path in guids.items()}, 'noMeta': missing, 'repositories': {}}
    own = {path.relative_to(repository).as_posix() for path in searched_files(repository)}
    for root in [repository, *others]:
        found = references(root, guids, set() if root == repository else own)
        if found:
            result['repositories'][root.as_posix()] = {target: found[target] for target in sorted(found)}
    return result


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--path', action='append', required=True, dest='paths',
                        help='An asset or script of this repository, repeatable.')
    parser.add_argument('--also', action='append', default=[], type=Path,
                        help='Another project that uses this one (a template or a game), repeatable.')
    arguments = parser.parse_args(argv)
    result = plan(arguments.repository.resolve(), [path.resolve() for path in arguments.also], arguments.paths)
    print(json.dumps(result, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
