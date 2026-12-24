#!/usr/bin/env python3
"""Find the names of games in the core or a template, which stay generic (A2). The names are the project folders under
Assets/Game of the game repositories given with --game."""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
GAME_ROOT = Path('Assets/Game')
WORDS = re.compile(r'[A-Z]+(?![a-z])|[A-Z]?[a-z]+|\d+')


def project_names(repository: Path) -> set[str]:
    return {path.name for path in (repository / GAME_ROOT).glob('*') if path.is_dir()}


def pattern(name: str) -> str:
    """The name in any case, its words together or apart: FruitStand, fruit-stand, Fruit Stand."""
    return '[ _-]?'.join(WORDS.findall(name))


def git(repository: Path, *arguments: str) -> list[str]:
    completed = subprocess.run(['git', '-c', 'core.quotepath=off', *arguments], cwd=repository, capture_output=True,
                               text=True, encoding='utf-8', errors='replace', check=False)
    if completed.returncode > 1:
        raise RuntimeError(completed.stderr.strip())
    return completed.stdout.splitlines()


def check(repository: Path, names: set[str]) -> list[str]:
    """`path` for a file named after a game, `path:line` for a text line that names one."""
    if not names:
        return []
    expression = '|'.join(pattern(name) for name in sorted(names))
    paths = [path for path in git(repository, 'ls-files') if re.search(expression, path, re.IGNORECASE)]
    lines = git(repository, 'grep', '-I', '-n', '-i', '-E', '-e', expression)
    return paths + [':'.join(line.split(':', 2)[:2]) for line in lines]


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--game', type=Path, action='append', required=True, help='A game repository, repeatable.')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    names = set().union(*(project_names(game) for game in arguments.game)) - project_names(repository)
    try:
        found = check(repository, names)
    except RuntimeError as error:
        print(json.dumps({'passed': False, 'error': str(error)}, indent=2))
        return 1
    passed = bool(names) and not found
    print(json.dumps({'passed': passed, 'rule': 'A2', 'names': sorted(names), 'found': found}, indent=2,
                     ensure_ascii=False))
    return 0 if passed else 1


if __name__ == '__main__':
    sys.exit(main())
