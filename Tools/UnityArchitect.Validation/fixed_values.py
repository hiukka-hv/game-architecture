#!/usr/bin/env python3
"""Count values a component writes in its code that belong in a config or a serialized field (H11, K16): times, sizes
and offsets as numbers, and text formats. It matches text, so it points at what to read, not at defects."""

from __future__ import annotations

import re

COMPONENT = re.compile(r'\bclass\s+\w+[^{;=]*:[^{;]*\b(?:MonoBehaviour|\w*View|\w*Presenter)\b')
FRACTION = re.compile(r'(?<![\w.])(\d*\.\d+)f?\b')
DECLARATION = re.compile(r'^\s*(?:\[|private\b|public\b|protected\b|internal\b|const\b|static\b)[^(){}]*[;=]|^\s*\[')
FIXED_TEXT = re.compile(r'(?:\.text\s*=\s*|\bSetText\(\s*)\$?"(?:[^"\\]|\\.)+"')
# Halves and guards against zero carry no choice of the designer.
PLAIN = {0.0, 0.5, 1.0}
GUARD = 0.01


def is_component(source: str) -> bool:
    return COMPONENT.search(source) is not None


def count(lines: list[str], code: list[str]) -> int:
    """Lines with a fixed value; `code` is `lines` without strings and comments."""
    found = 0
    for line, bare in zip(lines, code):
        if FIXED_TEXT.search(line) and not line.lstrip().startswith('//'):
            found += 1
        elif not DECLARATION.match(bare):
            found += any(float(value) > GUARD and float(value) not in PLAIN for value in FRACTION.findall(bare))
    return found
