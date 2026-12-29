#!/usr/bin/env python3
"""Find art a game prefab draws out of its proportions (K9): a picture whose saved size, scale included, does not have
the width-to-height ratio of its file. A size set at run time or by a layout is not seen."""

from __future__ import annotations

import re
import struct
from pathlib import Path

TOLERANCE = 0.03
DOCUMENT = re.compile(r'^--- !u!(\d+) &(-?\d+)', re.MULTILINE)
GUID = re.compile(r'^guid:\s*([0-9a-f]{32})', re.MULTILINE)
SPRITE = re.compile(r'm_Sprite: \{fileID: -?\d+, guid: ([0-9a-f]{32})')
OWNER = re.compile(r'm_GameObject: \{fileID: (-?\d+)')
FATHER = re.compile(r'm_Father: \{fileID: (-?\d+)')
NAME = re.compile(r'^  m_Name: (.*)$', re.MULTILINE)
SINGLE_SPRITE = re.compile(r'^\s*spriteMode: 1\s*$', re.MULTILINE)
NO_BORDER = re.compile(r'spriteBorder: \{x: 0, y: 0, z: 0, w: 0\}')
TRANSFORMS, SPRITE_RENDERER, SCRIPT = ('4', '224'), '212', '114'
SLICED, TILED = 1, 2


def read(path: Path) -> str:
    return path.read_text(encoding='utf-8', errors='replace')


def number(body: str, field: str) -> int:
    match = re.search(rf'^  {field}: (-?\d+)', body, re.MULTILINE)
    return int(match.group(1)) if match else 0


def pair(body: str, field: str) -> tuple[float, float]:
    match = re.search(rf'{field}: \{{x: ([-+.\de]+), y: ([-+.\de]+)', body)
    return (float(match.group(1)), float(match.group(2))) if match else (0.0, 0.0)


def png_size(path: Path) -> tuple[int, int] | None:
    with path.open('rb') as file:
        header = file.read(24)
    return struct.unpack('>II', header[16:24]) if len(header) == 24 and header[:4] == b'\x89PNG' else None


def pictures(repository: Path, files: list[str]) -> dict[str, tuple[tuple[int, int], bool]]:
    """Pixel size and whether it has 9-slice borders, by GUID; a sheet of several sprites is left out."""
    found = {}
    for name in files:
        meta = repository / f'{name}.meta'
        if not name.lower().endswith('.png') or not meta.is_file():
            continue
        text = read(meta)
        guid, size = GUID.search(text), png_size(repository / name)
        if guid and size and SINGLE_SPRITE.search(text):
            found[guid.group(1)] = (size, NO_BORDER.search(text) is None)
    return found


def drawn_size(kind: str, body: str, transform: str, bordered: bool) -> tuple[float, float] | None:
    """The size before scale, or None when the picture may stretch or its size is not saved in the prefab."""
    if kind == SPRITE_RENDERER:
        mode = number(body, 'm_DrawMode')
        if mode == TILED or (mode == SLICED and bordered):
            return None
        return pair(body, 'm_Size') if mode == SLICED else (0.0, 0.0)
    image_type = number(body, 'm_Type')
    if 'm_PreserveAspect: 1' in body or image_type == TILED or (image_type == SLICED and bordered):
        return None
    if pair(transform, 'm_AnchorMin') != pair(transform, 'm_AnchorMax'):
        return None
    size = pair(transform, 'm_SizeDelta')
    return size if size[0] > 0 and size[1] > 0 else None


def scale_of(owner: str, transforms: dict[str, tuple[str, str]], by_id: dict[str, str]) -> tuple[float, float]:
    x, y, current = 1.0, 1.0, by_id.get(owner)
    while current in transforms:
        body = transforms[current][1]
        scale = pair(body, 'm_LocalScale')
        x, y = x * abs(scale[0]), y * abs(scale[1])
        father = FATHER.search(body)
        current = father.group(1) if father else None
    return x, y


def stretched_in(text: str, art: dict[str, tuple[tuple[int, int], bool]]) -> list[tuple[str, int]]:
    matches = list(DOCUMENT.finditer(text))
    documents = [(match.group(1), match.group(2),
                  text[match.end():matches[index + 1].start() if index + 1 < len(matches) else len(text)])
                 for index, match in enumerate(matches)]
    names = {key: found.group(1) for kind, key, body in documents if kind == '1' and (found := NAME.search(body))}
    transforms, by_owner = {}, {}
    for kind, key, body in documents:
        if kind in TRANSFORMS and (owner := OWNER.search(body)) and 'm_LocalScale' in body:
            transforms[key] = (owner.group(1), body)
            by_owner[owner.group(1)] = key
    found = []
    for kind, _, body in documents:
        sprite, owner = SPRITE.search(body), OWNER.search(body)
        if kind not in (SPRITE_RENDERER, SCRIPT) or not sprite or not owner or sprite.group(1) not in art:
            continue
        if owner.group(1) not in by_owner:
            continue
        (width, height), bordered = art[sprite.group(1)]
        size = drawn_size(kind, body, transforms[by_owner[owner.group(1)]][1], bordered)
        if size is None:
            continue
        size = size if size != (0.0, 0.0) else (width, height)
        x, y = scale_of(owner.group(1), transforms, by_owner)
        if min(size[0] * x, size[1] * y) <= 0:
            continue
        off = (size[0] * x / width) / (size[1] * y / height) - 1
        if abs(off) > TOLERANCE:
            found.append((names.get(owner.group(1), '?'), round(off * 100)))
    return found


def check(repository: Path, files: list[str]) -> list[str]:
    art = pictures(repository, files)
    return sorted({f'{name}: {part} {off:+d}%' for name in files if name.endswith('.prefab')
                   for part, off in stretched_in(read(repository / name), art)})
