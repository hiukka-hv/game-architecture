#!/usr/bin/env python3
"""Check Unity files under Assets: every asset has its .meta, every .meta has its asset, GUIDs are unique, every game
sprite in an Art or Effects folder is packed by a Sprite Atlas, effects, images and sounds sit with their owner and
carry the prefix of their kind, kind folders sit at their level, prefabs keep the proportions of their art, and no game
asset points at a missing GUID."""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_links  # noqa: E402
import asset_names  # noqa: E402
import asset_places  # noqa: E402
import asset_proportions  # noqa: E402

BASELINE = Path('Tools/UnityArchitect.Validation/unity-files-baseline.json')
BASELINE_KINDS = ('unpackedSprite', 'effectOutsideEffects', 'misplacedAsset', 'misnamedAsset', 'misplacedFolder',
                  'stretchedArt', 'brokenReference')
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
GUID = re.compile(r'^guid:\s*([0-9a-fA-F]{32})\s*$', re.MULTILINE)
FOLDER_ASSET = re.compile(r'^folderAsset:\s*yes\s*$', re.MULTILINE)
SPRITE = re.compile(r'^\s*textureType:\s*8\s*$', re.MULTILINE)
PACKABLE = re.compile(r'^\s*-\s*\{[^}]*guid:\s*([0-9a-fA-F]{32})', re.MULTILINE)
ATLAS_SUFFIXES = ('.spriteatlas', '.spriteatlasv2')
GAME_ART = re.compile(r'^Assets/Game/(?:.+/)?(?:Art|Effects)/')


def hidden(name: str) -> bool:
    return name.startswith('.') or name.endswith('~') or name.lower().endswith('.tmp')


def read(path: Path) -> str:
    return path.read_text(encoding='utf-8', errors='replace')


def imported_as_one_asset(folder: Path) -> bool:
    meta = folder.with_name(folder.name + '.meta')
    return meta.is_file() and not FOLDER_ASSET.search(read(meta))


def packed_paths(repository: Path, atlases: list[str], guids: dict[str, list[str]]) -> list[str]:
    packed = []
    for atlas in atlases:
        section = read(repository / atlas).partition('packables:')[2]
        for guid in PACKABLE.findall(section):
            packed.extend(meta[:-len('.meta')] for meta in guids.get(guid.lower(), []))
    return packed


def unpacked_sprites(repository: Path, sprites: list[str], atlases: list[str], guids: dict[str, list[str]],
                     spine_folders: set[str]) -> list[str]:
    packed = packed_paths(repository, atlases, guids)
    unpacked = []
    for sprite in sprites:
        folder = sprite.rpartition('/')[0]
        if not GAME_ART.match(sprite) or '/Art/Background/' in sprite or folder in spine_folders:
            continue
        if not any(sprite == path or sprite.startswith(path + '/') for path in packed):
            unpacked.append(sprite)
    return unpacked


def check(repository: Path) -> dict[str, list]:
    """Findings by kind; a kind this machine cannot check is left out."""
    assets = repository / 'Assets'
    missing, orphaned, sprites, atlases = [], [], [], []
    spine_folders: set[str] = set()
    guids: dict[str, list[str]] = defaultdict(list)
    for folder, folders, files in os.walk(assets):
        current = Path(folder)
        folders[:] = sorted(name for name in folders if not hidden(name))
        names = set(files) | set(folders)
        for name in sorted(files):
            if hidden(name):
                continue
            path = current / name
            relative = path.relative_to(repository).as_posix()
            if name.endswith('.atlas.txt'):
                spine_folders.add(relative.rpartition('/')[0])
            elif name.endswith(ATLAS_SUFFIXES):
                atlases.append(relative)
            if name.endswith('.meta'):
                if name[:-len('.meta')] not in names:
                    orphaned.append(relative)
                text = read(path)
                match = GUID.search(text)
                if match:
                    guids[match.group(1).lower()].append(relative)
                if SPRITE.search(text):
                    sprites.append(relative[:-len('.meta')])
            elif name + '.meta' not in names:
                missing.append(path.relative_to(repository).as_posix())
        for name in folders:
            if name + '.meta' not in names:
                missing.append((current / name).relative_to(repository).as_posix())
        folders[:] = [name for name in folders if not imported_as_one_asset(current / name)]
    duplicates = [{'guid': guid, 'metas': metas} for guid, metas in sorted(guids.items()) if len(metas) > 1]
    unpacked = unpacked_sprites(repository, sorted(sprites), atlases, guids, spine_folders)
    files = asset_places.game_files(repository)
    broken = asset_links.check(repository, files)
    return {'missingMeta': missing, 'orphanedMeta': orphaned, 'duplicateGuid': duplicates, 'unpackedSprite': unpacked,
            **asset_places.check(repository), **asset_names.check(files),
            'stretchedArt': asset_proportions.check(repository, files),
            **({} if broken is None else {'brokenReference': broken})}


def new_findings(findings: dict[str, list], baseline: dict[str, list]) -> dict[str, list]:
    return {kind: [item for item in items if kind not in BASELINE_KINDS or item not in baseline.get(kind, [])]
            for kind, items in findings.items()}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--update-baseline', action='store_true',
                        help='write the current known defects; refused when it would add one, except for a first '
                             'baseline or a kind the baseline does not hold yet')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    path = repository / BASELINE
    baseline = json.loads(read(path)) if path.is_file() else {}
    findings = check(repository)
    new = new_findings(findings, baseline)
    if arguments.update_baseline:
        added = {kind: new[kind] for kind in BASELINE_KINDS if kind in baseline and new.get(kind)}
        if not added:
            known = {kind: findings.get(kind, baseline.get(kind)) for kind in BASELINE_KINDS}
            known = {kind: items for kind, items in known.items() if items is not None}
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(json.dumps(known, indent=2) + '\n', encoding='utf-8', newline='\n')
        print(json.dumps({'updated': not added, 'errors': added}, indent=2))
        return 1 if added else 0
    passed = not any(new.values())
    known = sum(len(findings[kind]) - len(new[kind]) for kind in BASELINE_KINDS if kind in findings)
    unchecked = [kind for kind in BASELINE_KINDS if kind not in findings]
    print(json.dumps({'passed': passed, 'rules': ['B6', 'C18', 'D2', 'D13', 'D14', 'D33', 'D35', 'D36', 'D38',
                                                 'K9'],
                      'knownDefects': known, 'notChecked': unchecked, **new}, indent=2))
    return 0 if passed else 1


if __name__ == '__main__':
    raise SystemExit(main())
