#!/usr/bin/env python3
"""Find references of game assets to a GUID neither the project nor its packages hold."""

from __future__ import annotations

import os
import re
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from asset_places import USERS, read

PACKAGE_CACHE = Path('Library/PackageCache')
USER_FILES = USERS + ('.spriteatlas', '.spriteatlasv2', '.shadergraph', '.preset')
GUID = re.compile(rb'^guid:\s*([0-9a-f]{32})', re.MULTILINE)
REFERENCE = re.compile(r'(?:guid|m_AssetGUID):\s*([0-9a-f]{32})')
BUILT_IN = '0000000000000000'
READERS = 16


def meta_guid(path: str) -> str | None:
    with open(path, 'rb') as meta:
        match = GUID.search(meta.read(400))
    return match.group(1).decode() if match else None


def meta_guids(folder: Path) -> set[str]:
    """The GUIDs Unity imports below a folder; it skips names that start with `.` or end with `~`."""
    metas = []
    for base, folders, names in os.walk(folder):
        folders[:] = [name for name in folders if not name.startswith('.') and not name.endswith('~')]
        metas.extend(os.path.join(base, name) for name in names if name.endswith('.meta'))
    with ThreadPoolExecutor(READERS) as readers:
        return {guid for guid in readers.map(meta_guid, metas, chunksize=100) if guid}


def check(repository: Path, files: list[str]) -> list[str] | None:
    """`file -> guid` for each broken reference; None when Unity never resolved the packages here."""
    if not (repository / PACKAGE_CACHE).is_dir():
        return None
    references = {name: set(REFERENCE.findall(read(repository / name))) for name in files if name.endswith(USER_FILES)}
    unknown = {guid for guids in references.values() for guid in guids if not guid.startswith(BUILT_IN)}
    for folder in (Path('Assets'), Path('Packages'), PACKAGE_CACHE):
        if unknown:
            unknown -= meta_guids(repository / folder)
    return [f'{name} -> {guid}' for name in sorted(references) for guid in sorted(references[name] & unknown)]
