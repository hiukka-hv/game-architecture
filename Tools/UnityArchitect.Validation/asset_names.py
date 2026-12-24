#!/usr/bin/env python3
"""Find game assets whose name lacks the prefix of its kind (D2) and asset-kind folders at the wrong level (D13)."""

from __future__ import annotations

import re

from asset_places import GAME_ROOT, KINDS

AUDIO = ('.wav', '.ogg', '.mp3', '.aif', '.aiff')
IMAGES = ('.png', '.jpg', '.jpeg', '.psd', '.tga')
AUDIO_NAME = re.compile(r'(?:Sfx|Music|Ambience|Voice)[A-Z0-9]')
HUD_NAME = re.compile(r'(?:Icon|Ui)[A-Z0-9]')
PROJECT_KINDS = {'Editor', 'Tests', 'GameFeatures', 'Documentation'}
# Code and tools are laid out by function below these, so a folder named like a kind is a function there.
CODE_KINDS = {'Runtime', 'Editor', 'Tests', 'Documentation'}
# The systems already in this scene keep the kind before the function (the exception of D13).
EXEMPT_SCENE = 'Persistent'
# These group their files by purpose or by the function that reads or runs them (D18, D19, D28).
GROUPED_KINDS = {'Editor', 'Tests', 'Configs', 'Art'}


def misnamed(files: list[str]) -> list[str]:
    found = []
    for path in files:
        if '/Editor/' in path or '/Tests/' in path:
            continue
        name, extension = path.rpartition('/')[2], '.' + path.rpartition('.')[2].lower()
        if extension in AUDIO and not AUDIO_NAME.match(name):
            found.append(path)
        elif extension in IMAGES and '/Art/Hud/' in path and not HUD_NAME.match(name):
            found.append(path)
    return found


def folders_of(files: list[str]) -> list[tuple[str, ...]]:
    """Every folder that holds a file, at any depth, as its parts below Assets/Game."""
    root = len(GAME_ROOT.split('/'))
    found = set()
    for path in files:
        parts = tuple(path.split('/')[root:-1])
        found.update(parts[:count] for count in range(1, len(parts) + 1))
    return sorted(found)


def is_misplaced(folder: tuple[str, ...], functions: set[tuple[str, ...]]) -> bool:
    name, above = folder[-1], folder[1:-1]
    first = next((index for index, part in enumerate(above) if part in KINDS), None)
    if first is None:
        return name == 'Popups' or (not above and len(folder) > 1 and name in KINDS - PROJECT_KINDS)
    kind = above[first]
    if name == 'Popups':
        return kind not in CODE_KINDS
    if name in KINDS:
        return kind not in CODE_KINDS
    return (first == 1 and len(above) == 2 and above[0] != EXEMPT_SCENE and kind not in GROUPED_KINDS
            and folder[:2] + (name,) in functions)


def misplaced_folders(files: list[str]) -> list[str]:
    """Kind folders directly in the project or inside another kind, `Popups` folders, and a kind folder split by a
    function that has a folder of its own in the same scene."""
    folders = folders_of(files)
    functions = {folder[:3] for folder in folders if len(folder) > 3 and folder[2] not in KINDS}
    return ['/'.join((GAME_ROOT,) + folder) for folder in folders if is_misplaced(folder, functions)]


def check(files: list[str]) -> dict[str, list[str]]:
    return {'misnamedAsset': misnamed(files), 'misplacedFolder': misplaced_folders(files)}
