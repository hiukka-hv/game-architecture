#!/usr/bin/env python3
"""Check that every template branch only adds to the base branch and still merges with it."""

from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
# Adding an Addressables group edits the project's group list; no template can avoid it.
SHARED_FILES = frozenset({'Assets/AddressableAssetsData/AddressableAssetSettings.asset'})


class GitError(RuntimeError):
    pass


def git(repository: Path, *arguments: str, accepted: tuple[int, ...] = (0,)) -> subprocess.CompletedProcess:
    completed = subprocess.run(['git', '-c', 'core.quotepath=off', *arguments], cwd=repository,
                               capture_output=True, text=True, encoding='utf-8', errors='replace', check=False)
    if completed.returncode not in accepted:
        raise GitError(f"git {' '.join(arguments)}: {completed.stderr.strip() or completed.returncode}")
    return completed


def template_branches(repository: Path) -> list[str]:
    """Local template branches, plus remote ones that have no local branch of the same name."""
    listing = git(repository, 'for-each-ref', '--format=%(refname)', 'refs/heads/template',
                  'refs/remotes').stdout.split()
    local = [ref[len('refs/heads/'):] for ref in listing if ref.startswith('refs/heads/')]
    remote = [ref[len('refs/remotes/'):] for ref in listing
              if ref.startswith('refs/remotes/') and '/template/' in ref]
    return local + [ref for ref in remote if ref.split('/', 1)[1] not in local]


def edited_base_files(repository: Path, base: str, branch: str) -> list[str]:
    """Files of the base branch that the template changed or deleted since it last took the base."""
    fields = git(repository, 'diff', '--name-status', '--no-renames', '-z', f'{base}...{branch}').stdout.split('\0')
    changes = zip(fields[0::2], fields[1::2])
    return [f'{status} {path}' for status, path in changes if status != 'A' and path not in SHARED_FILES]


def merge_conflicts(repository: Path, base: str, branch: str) -> list[str]:
    """Paths that would conflict when the base is merged into the template; nothing is checked out."""
    completed = git(repository, 'merge-tree', '--write-tree', '--name-only', '--no-messages', branch, base,
                    accepted=(0, 1))
    return completed.stdout.split('\n')[1:-1] if completed.returncode else []


def check(repository: Path, base: str, branches: list[str]) -> list[dict]:
    results = []
    for branch in branches:
        edited = edited_base_files(repository, base, branch)
        conflicts = merge_conflicts(repository, base, branch)
        results.append({'branch': branch, 'passed': not edited and not conflicts,
                        'editedBaseFiles': edited, 'mergeConflicts': conflicts})
    return results


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--base', default='main')
    parser.add_argument('--branch', action='append', help='Template to check; default: every template/* branch.')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    try:
        branches = arguments.branch or template_branches(repository)
        results = check(repository, arguments.base, branches)
    except GitError as error:
        print(json.dumps({'passed': False, 'error': str(error)}, indent=2))
        return 1
    # Finding nothing to check usually means a shallow or single-branch checkout, so it is not a pass.
    passed = bool(results) and all(result['passed'] for result in results)
    print(json.dumps({'base': arguments.base, 'passed': passed, 'templates': results}, indent=2))
    return 0 if passed else 1


if __name__ == '__main__':
    raise SystemExit(main())
