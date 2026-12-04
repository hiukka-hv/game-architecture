#!/usr/bin/env python3
"""Run the Unity Edit Mode tests in batch mode with a quick or a full profile and summarize the result."""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
HUB_EDITORS = Path('C:/Program Files/Unity/Hub/Editor')
# Whole-application Play Mode tests: each boots the Bootstrap scene and takes 10 to 30 seconds.
SLOW_CATEGORY = 'Integration'
# Tests that need real providers, accounts or devices; never part of an automated run.
EXCLUDED_ALWAYS = ('LiveSandbox',)


def project_version(repository: Path) -> str:
    text = (repository / 'ProjectSettings/ProjectVersion.txt').read_text(encoding='utf-8')
    for line in text.splitlines():
        if line.startswith('m_EditorVersion:'):
            return line.split(':', 1)[1].strip()
    raise ValueError('ProjectVersion.txt has no m_EditorVersion.')


def category_filter(profile: str) -> str:
    excluded = list(EXCLUDED_ALWAYS) + ([SLOW_CATEGORY] if profile == 'quick' else [])
    return ';'.join('!' + name for name in excluded)


def build_command(unity: Path, repository: Path, profile: str, assemblies: list[str], results: Path,
                  log: Path, test_filter: str = '') -> list[str]:
    command = [str(unity), '-batchmode', '-projectPath', str(repository), '-runTests', '-testPlatform', 'EditMode',
               '-testCategory', category_filter(profile), '-testResults', str(results), '-logFile', str(log)]
    if assemblies:
        command += ['-assemblyNames', ';'.join(assemblies)]
    if test_filter:
        command += ['-testFilter', test_filter]
    return command


def explain_missing_results(log: Path, exit_code: int) -> str:
    """Names the real cause when Unity produced no results: compile errors first, then a project already open."""
    text = log.read_text(encoding='utf-8', errors='replace') if log.is_file() else ''
    errors = sorted({line.strip() for line in text.splitlines() if 'error CS' in line})
    if errors:
        return f'Scripts do not compile ({len(errors)} errors). First: {errors[0]}. Log: {log}'
    if 'another Unity instance' in text:
        return f'The project is open in another Editor: close it and run again. Log: {log}'
    return f'Unity exited {exit_code} without results. Log: {log}'


def summarize(results: Path) -> dict:
    root = ET.parse(results).getroot()
    failed = [case.get('fullname') for case in root.iter('test-case') if case.get('result') == 'Failed']
    return {'total': int(root.get('total', 0)), 'passed': int(root.get('passed', 0)),
            'failed': int(root.get('failed', 0)), 'inconclusive': int(root.get('inconclusive', 0)),
            'skipped': int(root.get('skipped', 0)), 'failedTests': failed}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--profile', choices=('quick', 'full'), default='quick',
                        help='quick skips the Integration category; run full before merging into main.')
    parser.add_argument('--assembly', action='append', default=[], help='Test assembly name; default: all.')
    parser.add_argument('--filter', default='', help='Unity test filter, for example a class name such as MyTests.')
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--output', type=Path, default=None, help='Folder for results.xml and the Unity log.')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    unity = HUB_EDITORS / project_version(repository) / 'Editor/Unity.exe'
    if not unity.is_file():
        print(json.dumps({'passed': False, 'error': f'Unity not found: {unity}'}, indent=2))
        return 1
    output = (arguments.output or repository / 'Build/UnityArchitect/TestRuns').resolve()
    output.mkdir(parents=True, exist_ok=True)
    results, log = output / 'results.xml', output / 'unity.log'
    results.unlink(missing_ok=True)
    command = build_command(unity, repository, arguments.profile, arguments.assembly, results, log, arguments.filter)
    exit_code = subprocess.run(command, cwd=repository, check=False).returncode
    if not results.is_file():
        print(json.dumps({'passed': False, 'error': explain_missing_results(log, exit_code)}, indent=2))
        return 1
    summary = summarize(results)
    summary.update({'profile': arguments.profile, 'passed': summary['failed'] == 0 and summary['total'] > 0,
                    'results': str(results)})
    print(json.dumps(summary, indent=2))
    return 0 if summary['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
