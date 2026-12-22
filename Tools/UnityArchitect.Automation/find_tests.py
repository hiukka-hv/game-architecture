#!/usr/bin/env python3
"""List the test fixtures to run for a change: those that use a changed type, and those that use its users."""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from dataclasses import dataclass, field
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
TYPE = re.compile(r'^(?: {4})?(?:\[[^\]]*\]\s*)*(?:(?:public|internal|private|protected|static|sealed|abstract|'
                  r'partial|readonly|ref|unsafe|new)\s+)*(?:class|struct|interface|enum|record)\s+([A-Z]\w*)',
                  re.MULTILINE)
NAMESPACE = re.compile(r'^\s*namespace\s+([\w.]+)', re.MULTILINE)
FIXTURE_MARK = re.compile(r'\[(?:Test|UnityTest|TestCase|TestCaseSource|TestFixture)\b')
TEST_ASSEMBLY_MARKS = ('UNITY_INCLUDE_TESTS', 'nunit.framework.dll', 'TestAssemblies')


@dataclass
class Source:
    path: Path
    text: str
    types: list[str]
    assembly: str
    is_test: bool
    namespace: str = ''
    words: set[str] = field(default_factory=set)


def assembly_of(path: Path, root: Path, cache: dict[Path, tuple[str, bool]]) -> tuple[str, bool]:
    folder = path.parent
    while folder != root.parent and folder not in cache:
        found = sorted(folder.glob('*.asmdef'))
        if found:
            text = found[0].read_text(encoding='utf-8-sig', errors='replace')
            name = json.loads(text).get('name', found[0].stem)
            cache[folder] = (name, any(mark in text for mark in TEST_ASSEMBLY_MARKS))
            break
        if folder == root:
            cache[folder] = ('Assembly-CSharp', False)
            break
        folder = folder.parent
    return cache.get(folder, ('Assembly-CSharp', False))


def load_sources(root: Path) -> list[Source]:
    cache: dict[Path, tuple[str, bool]] = {}
    sources = []
    for path in sorted((root / 'Assets').rglob('*.cs')):
        text = path.read_text(encoding='utf-8-sig', errors='replace')
        assembly, is_test = assembly_of(path, root, cache)
        namespace = NAMESPACE.search(text)
        sources.append(Source(path, text, sorted(set(TYPE.findall(text))), assembly, is_test,
                              namespace.group(1) if namespace else '', set(re.findall(r'[A-Z]\w+', text))))
    return sources


def fixtures(source: Source) -> list[str]:
    if not source.is_test or not FIXTURE_MARK.search(source.text):
        return []
    prefix = source.namespace + '.' if source.namespace else ''
    return [prefix + name for name in source.types if name.endswith('Tests') or name.endswith('Test')]


def changed_paths(repository: Path, since: str | None, paths: list[str]) -> list[Path]:
    names = list(paths)
    if since:
        output = subprocess.run(['git', 'diff', '--name-only', since], cwd=repository, check=True,
                                capture_output=True, text=True).stdout
        untracked = subprocess.run(['git', 'ls-files', '--others', '--exclude-standard'], cwd=repository,
                                   check=True, capture_output=True, text=True).stdout
        names.extend(output.splitlines() + untracked.splitlines())
    return sorted({(repository / name).resolve() for name in names if name.strip()})


def using(sources: list[Source], names: set[str], exclude: set[Path]) -> list[Source]:
    return [source for source in sources if source.path not in exclude and source.words & names]


def plan(repository: Path, others: list[Path], since: str | None, paths: list[str]) -> dict:
    changed = changed_paths(repository, since, paths)
    roots = [repository, *others]
    sources = {root: load_sources(root) for root in roots}
    own = {source.path: source for source in sources[repository]}
    own_names = {path.relative_to(repository).as_posix() for path in own}
    for root in others:
        sources[root] = [source for source in sources[root]
                         if source.path.relative_to(root).as_posix() not in own_names]
    changed_sources = [own[path] for path in changed if path in own]
    changed_types = {name for source in changed_sources for name in source.types}
    not_traced = [path.relative_to(repository).as_posix() for path in changed
                  if path not in own and path.suffix in ('.prefab', '.asset', '.unity', '.cs')]
    result = {'changedTypes': sorted(changed_types), 'notTraced': not_traced, 'repositories': {}}
    exclude = {source.path for source in changed_sources}
    direct_by_root = {root: using(sources[root], changed_types, exclude) for root in roots}
    user_types = {name for direct in direct_by_root.values() for source in direct for name in source.types
                  if not fixtures(source)} - changed_types
    for root in roots:
        direct = direct_by_root[root]
        second = using(sources[root], user_types, exclude | {source.path for source in direct})
        selected: dict[str, dict[str, str]] = {}
        for reason, group in (('changed', [s for s in changed_sources if root == repository]),
                              ('direct', direct), ('user', second)):
            for source in group:
                for name in fixtures(source):
                    selected.setdefault(name, {'assembly': source.assembly, 'reason': reason})
        if selected:
            result['repositories'][root.as_posix()] = {
                'assemblies': sorted({entry['assembly'] for entry in selected.values()}),
                'fixtures': {name: selected[name] for name in sorted(selected)},
                'users': sorted(source.path.relative_to(root).as_posix() for source in direct if not source.is_test),
            }
    return result


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--path', action='append', default=[], dest='paths', help='Changed path, repeatable.')
    parser.add_argument('--since', help='Take the changed paths from git diff against this ref, plus untracked.')
    parser.add_argument('--also', action='append', default=[], type=Path,
                        help='Another project that uses this code (a template or a game), repeatable.')
    arguments = parser.parse_args(argv)
    if not arguments.paths and not arguments.since:
        parser.error('give --path or --since')
    result = plan(arguments.repository.resolve(), [path.resolve() for path in arguments.also],
                  arguments.since, arguments.paths)
    print(json.dumps(result, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
