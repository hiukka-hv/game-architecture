#!/usr/bin/env python3
"""Check Unity identity files under Assets: every asset has its .meta, every .meta has its asset, GUIDs are unique."""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
GUID = re.compile(r'^guid:\s*([0-9a-fA-F]{32})\s*$', re.MULTILINE)
FOLDER_ASSET = re.compile(r'^folderAsset:\s*yes\s*$', re.MULTILINE)


def hidden(name: str) -> bool:
    return name.startswith('.') or name.endswith('~') or name.lower().endswith('.tmp')


def read(path: Path) -> str:
    return path.read_text(encoding='utf-8', errors='replace')


def imported_as_one_asset(folder: Path) -> bool:
    meta = folder.with_name(folder.name + '.meta')
    return meta.is_file() and not FOLDER_ASSET.search(read(meta))


def check(repository: Path) -> dict[str, list]:
    assets = repository / 'Assets'
    missing, orphaned = [], []
    guids: dict[str, list[str]] = defaultdict(list)
    for folder, folders, files in os.walk(assets):
        current = Path(folder)
        folders[:] = sorted(name for name in folders if not hidden(name))
        names = set(files) | set(folders)
        for name in sorted(files):
            if hidden(name):
                continue
            path = current / name
            if name.endswith('.meta'):
                if name[:-len('.meta')] not in names:
                    orphaned.append(path.relative_to(repository).as_posix())
                match = GUID.search(read(path))
                if match:
                    guids[match.group(1).lower()].append(path.relative_to(repository).as_posix())
            elif name + '.meta' not in names:
                missing.append(path.relative_to(repository).as_posix())
        for name in folders:
            if name + '.meta' not in names:
                missing.append((current / name).relative_to(repository).as_posix())
        folders[:] = [name for name in folders if not imported_as_one_asset(current / name)]
    duplicates = [{'guid': guid, 'metas': metas} for guid, metas in sorted(guids.items()) if len(metas) > 1]
    return {'missingMeta': missing, 'orphanedMeta': orphaned, 'duplicateGuid': duplicates}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    arguments = parser.parse_args(argv)
    findings = check(arguments.repository.resolve())
    passed = not any(findings.values())
    print(json.dumps({'passed': passed, 'rules': ['B6', 'C18', 'D33', 'D35'], **findings}, indent=2))
    return 0 if passed else 1


if __name__ == '__main__':
    raise SystemExit(main())
