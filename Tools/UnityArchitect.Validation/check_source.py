#!/usr/bin/env python3
"""Run the repository's source-only checks; Unity compile and test runs are a separate gate."""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
PACKAGING = Path('Tools/UnityArchitect.Packaging')
SOURCE_RULES = Path('Tools/UnityArchitect.Validation/source_rules.py')
UNITY_FILES = Path('Tools/UnityArchitect.Validation/unity_files.py')
TEST_SUITES = (
    'Tools/UnityArchitect.Automation/tests',
    'Tools/UnityArchitect.Packaging/tests',
    'Tools/UnityArchitect.PublicApi/tests',
    'Tools/UnityArchitect.Templates/tests',
    'Tools/UnityArchitect.Validation/tests',
)


def child_commands(repository: Path) -> list[tuple[str, list[str]]]:
    python = [sys.executable, '-B']
    packaging = repository / PACKAGING
    commands = [
        ('package-catalog', python + [str(packaging / 'validate_package_catalog.py'),
         '--repository', str(repository), '--packages', str(packaging / 'packages'),
         '--policy', str(packaging / 'catalog-policy.json'), '--compact']),
        ('source-rules', python + [str(repository / SOURCE_RULES), '--repository', str(repository)]),
        ('unity-files', python + [str(repository / UNITY_FILES), '--repository', str(repository)]),
    ]
    for suite in TEST_SUITES:
        commands.append((suite, python + ['-m', 'unittest', 'discover',
                                         '-s', suite, '-p', 'test_*.py']))
    return commands


def run_children(repository: Path, commands: list[tuple[str, list[str]]]) -> list[str]:
    failures = []
    for name, command in commands:
        print(f'\nRunning {name}', flush=True)
        try:
            completed = subprocess.run(command, cwd=repository, check=False)
            if completed.returncode:
                failures.append(f'{name}: exited {completed.returncode}')
        except OSError as error:
            failures.append(f'{name}: {error}')
    return failures


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    failures = run_children(repository, child_commands(repository))
    print(json.dumps({'scope': 'source-only', 'passed': not failures, 'errors': failures,
                      'excluded': ['Unity compilation/tests', 'PublicApi snapshot drift (--check)',
                                   'provider/device workflows', 'semantic design review']}, indent=2))
    return 1 if failures else 0


if __name__ == '__main__':
    raise SystemExit(main())
