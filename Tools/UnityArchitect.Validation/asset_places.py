#!/usr/bin/env python3
"""Find game assets outside the place Naming gives them: an effect among the art or the prefabs (D19, D38), and an
image, sound or material that only one other function uses (D13, D14)."""

from __future__ import annotations

import os
import re
from collections import defaultdict
from pathlib import Path

GAME_ROOT = 'Assets/Game'
KINDS = {'Runtime', 'Editor', 'Tests', 'Design', 'Configs', 'Prefabs', 'Art', 'Effects', 'Audio', 'Events', 'Scenes',
         'GameFeatures', 'Documentation', 'Fonts'}
USERS = ('.prefab', '.unity', '.asset', '.mat', '.controller', '.overrideController', '.anim', '.playable')
MOVABLE = ('.png', '.jpg', '.psd', '.tga', '.mat', '.wav', '.ogg', '.mp3', '.anim', '.controller', '.shader')
COMPOSED = 'Levels'
GUID = re.compile(r'^guid:\s*([0-9a-f]{32})', re.MULTILINE)
REFERENCE = re.compile(r'guid:\s*([0-9a-f]{32})')
DOCUMENT = re.compile(r'^--- !u!(\d+) &(-?\d+)', re.MULTILINE)
PARENT = re.compile(r'^\s*m_Father:\s*\{fileID:\s*(-?\d+)', re.MULTILINE)
OWNER_OBJECT = re.compile(r'^\s*m_GameObject:\s*\{fileID:\s*(-?\d+)', re.MULTILINE)
PARTICLE_SYSTEM, TRANSFORMS = '198', ('4', '224')


def read(path: Path) -> str:
    return path.read_text(encoding='utf-8', errors='replace')


def owner_of(path: str) -> tuple[str, ...]:
    """The project, scene and function folders above the first kind folder."""
    parts = path.split('/')[2:-1]
    owner = []
    for part in parts:
        if part in KINDS:
            break
        owner.append(part)
    return tuple(owner)


def user_owner(path: str) -> tuple[str, ...]:
    """A level is put together from every function of its scene, so what it uses counts as used by the scene."""
    owner = owner_of(path)
    return owner[:-1] if owner and owner[-1] == COMPOSED else owner


def is_effect_prefab(text: str) -> bool:
    """A prefab whose root object plays particles; an object that only holds an effect among its children is not one."""
    root, emitters = None, set()
    matches = list(DOCUMENT.finditer(text))
    for index, match in enumerate(matches):
        body = text[match.end():matches[index + 1].start() if index + 1 < len(matches) else len(text)]
        game_object = OWNER_OBJECT.search(body)
        if game_object is None:
            continue
        if match.group(1) in TRANSFORMS and (parent := PARENT.search(body)) and parent.group(1) == '0':
            root = game_object.group(1)
        elif match.group(1) == PARTICLE_SYSTEM:
            emitters.add(game_object.group(1))
    return root is not None and root in emitters


def game_files(repository: Path) -> list[str]:
    files = []
    for folder, folders, names in os.walk(repository / GAME_ROOT):
        folders[:] = sorted(name for name in folders if not name.startswith('.') and not name.endswith('~'))
        base = Path(folder).relative_to(repository).as_posix()
        files.extend(f'{base}/{name}' for name in sorted(names) if not name.endswith('.meta'))
    return files


def check(repository: Path) -> dict[str, list[str]]:
    files = game_files(repository)
    guids = {}
    for name in files:
        meta = repository / f'{name}.meta'
        if name.endswith(MOVABLE + USERS) and meta.is_file() and (match := GUID.search(read(meta))):
            guids[match.group(1)] = name
    users: dict[str, set[str]] = defaultdict(set)
    effects_outside = []
    for name in files:
        if not name.endswith(USERS):
            continue
        text = read(repository / name)
        if name.endswith('.prefab') and '/Prefabs/' in name and is_effect_prefab(text):
            effects_outside.append(name)
        if name.endswith('.asset') and ('/Editor/' in name or 'm_SpriteAtlas' in text[:2000]):
            continue
        for guid in set(REFERENCE.findall(text)):
            if guid in guids and guids[guid] != name:
                users[guids[guid]].add(name)
    misplaced = []
    for name in files:
        if '/Art/' in name and ('/Art/Effects/' in name or re.search(r'/Fx[A-Z0-9][^/]*$', name)):
            effects_outside.append(name)
        if not name.endswith(MOVABLE) or name not in users or '/Art/Background/' in name:
            continue
        owners = {user_owner(user) for user in users[name]}
        only, own = next(iter(owners)), owner_of(name)
        if len(owners) == 1 and own[:len(only)] != only:
            misplaced.append(f'{name} -> {"/".join(only)}')
        elif '/Art/' in name and all('/Effects/' in user for user in users[name]):
            effects_outside.append(name)
    return {'effectOutsideEffects': sorted(set(effects_outside)), 'misplacedAsset': misplaced}
