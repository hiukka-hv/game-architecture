#!/usr/bin/env python3
"""Run source-only repository checks; Unity compiled evidence is a separate gate."""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
SKILL_SCRIPTS = Path('.agents/skills/unity-architecture/scripts')
sys.path.insert(0, str(REPOSITORY_ROOT / SKILL_SCRIPTS))

from architecture_doctor import validate_assembly_graph  # noqa: E402
from architecture_profile import load_architecture_profile  # noqa: E402
from validate_authoring import OWNED_ASSET_ROOTS, _validate_meta  # noqa: E402

TEST_SUITES = (
    '.agents/skills/unity-architecture/tests',
    'Tools/UnityArchitect.Automation/tests',
    'Tools/UnityArchitect.Packaging/tests',
    'Tools/UnityArchitect.Documentation/tests',
    'Tools/UnityArchitect.Validation/tests',
)


def inspect_source(repository: Path) -> dict:
    """Inspect declarations and metadata without reading a compiled manifest."""
    errors: list[str] = []
    inventory = None
    for directory in ('Assets', 'ProjectSettings', 'Packages'):
        if not (repository / directory).is_dir():
            errors.append(f'Missing Unity project directory: {directory}')
    try:
        profile = load_architecture_profile(repository, None)
        if profile['missing']:
            errors.append('Architecture profile is missing.')
        else:
            graph = validate_assembly_graph(repository, profile)
            inventory = graph['assemblyInventory']
            for field in ('coverageErrors', 'referenceErrors', 'dependencyOrderViolations'):
                errors.extend(graph[field])
    except (OSError, UnicodeError, ValueError) as error:
        errors.append(f'Architecture source/profile: {error}')

    # Share the authoring validator's ownership and metadata policy. Include all
    # asset metadata so collisions with vendor assets cannot evade the check.
    paths: dict[Path, Path] = {}
    assets = repository / 'Assets'
    if assets.is_dir():
        for path in sorted(assets.rglob('*')):
            relative = path.relative_to(repository)
            if any(part.startswith('.') for part in relative.parts):
                continue
            owner = tuple(part.casefold() for part in relative.parts[:2])
            if owner in OWNED_ASSET_ROOTS or path.suffix == '.meta':
                paths[path] = relative
    issues = []
    try:
        _validate_meta(paths, issues)
    except OSError as error:
        errors.append(f'Asset metadata: {error}')
    errors.extend(f'{issue.code}: {issue.path}: {issue.message}' for issue in issues)
    return {
        'scope': 'source-only',
        'assemblyInventory': inventory,
        'errors': sorted(set(errors)),
        'compiledEvidenceVerified': False,
    }


def child_commands(repository: Path) -> list[tuple[str, list[str]]]:
    python = [sys.executable, '-B']
    packaging = repository / 'Tools/UnityArchitect.Packaging'
    commands = [
        ('documentation-inputs', python + [str(repository / 'Tools/UnityArchitect.Documentation/export_documentation.py'),
         '--project-root', str(repository), '--check-inputs']),
        ('package-catalog', python + [str(packaging / 'validate_package_catalog.py'),
         '--repository', str(repository), '--packages', str(packaging / 'packages'),
         '--policy', str(packaging / 'catalog-policy.json'), '--compact']),
        ('governance', python + [str(repository / SKILL_SCRIPTS / 'validate_governance.py'),
         'check', '--project-root', str(repository), '--compact']),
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
    if sys.version_info < (3, 12):
        print('Source checks require Python 3.12 or newer.', file=sys.stderr)
        return 2
    repository = arguments.repository.resolve()
    report = inspect_source(repository)
    print(json.dumps(report, indent=2), flush=True)
    failures = run_children(repository, child_commands(repository))
    errors = report['errors'] + failures
    print(json.dumps({'scope': 'source-only', 'passed': not errors, 'errors': errors,
                      'excluded': ['Unity compilation/tests', '.NET 9 PublicApi scanner',
                                   'provider/device workflows', 'semantic design review']}, indent=2))
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
