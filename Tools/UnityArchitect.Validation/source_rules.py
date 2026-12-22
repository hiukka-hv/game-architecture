#!/usr/bin/env python3
"""Check the code and documentation rules of AGENTS.md against a baseline of the defects that already exist."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
BASELINE = Path('Tools/UnityArchitect.Validation/source-rules-baseline.json')
CODE_ROOTS = ('Assets/UnityArchitect', 'Assets/Game')
DOC_ROOTS = ('Documentation', 'Assets/UnityArchitect', 'Assets/Game', 'Tools')
CAPABILITIES = Path('Documentation/Capabilities.md')
MODULE_README = Path('Documentation/ModuleReadme.md')
MODULES = Path('Assets/UnityArchitect/Modules')
SHELL = Path('Assets/Game/Shell')
SHELL_GROUPS = {'Shell', 'Shell/Persistent', 'Shell/Persistent/Runtime'}
LINE_DEFECT = 140
LINE_SOFT = 120
FILE_DEFECT = 800
FILE_SOFT = 500
METHOD_SOFT = 60
NESTING_SOFT = 4
STRING = re.compile(r'@?\$?"(?:\\.|[^"\\])*"')
METHOD = re.compile(r'^(public|private|protected|internal|static|async|override|virtual|sealed)\b[^;=]*\)\s*'
                    r'(where\s[^{]*)?$')
LINK = re.compile(r'\[[^\]]*\]\(([^)\s]+)\)')
HEADING = re.compile(r'^(#{1,6})\s+(.*?)\s*#*\s*$')


def relative(path: Path, repository: Path) -> str:
    return path.relative_to(repository).as_posix()


def code_files(repository: Path) -> list[Path]:
    files = []
    for root in CODE_ROOTS:
        if (repository / root).is_dir():
            files.extend(sorted((repository / root).rglob('*.cs')))
    return files


def read_lines(path: Path) -> list[str]:
    return path.read_text(encoding='utf-8-sig', errors='replace').splitlines()


def is_long(line: str) -> bool:
    text = line.rstrip()
    return len(text) > LINE_DEFECT and len(STRING.sub('""', text)) > LINE_DEFECT


def method_spans(lines: list[str]) -> list[tuple[int, int, int]]:
    spans, depth, start, start_depth, deepest = [], 0, None, 0, 0
    for index, line in enumerate(lines):
        text = line.strip()
        if start is None and METHOD.match(text) and index + 1 < len(lines) and lines[index + 1].strip() == '{':
            start, start_depth, deepest = index, depth, 0
        depth += line.count('{') - line.count('}')
        if start is not None:
            deepest = max(deepest, depth - start_depth - 1)
            if depth == start_depth and index > start + 1:
                spans.append((start + 1, index - start, deepest))
                start = None
    return spans


def code_rules(repository: Path) -> tuple[dict, dict]:
    defects = {'linesOver140': {}, 'filesOver800': {}}
    soft = {'lines121To140': 0, 'files501To800': 0, 'methodsOver60': 0, 'methodsNestedOver4': 0}
    for path in code_files(repository):
        lines, name = read_lines(path), relative(path, repository)
        long_lines = sum(1 for line in lines if is_long(line))
        if long_lines:
            defects['linesOver140'][name] = long_lines
        soft['lines121To140'] += sum(1 for line in lines if LINE_SOFT < len(line.rstrip()) and not is_long(line))
        if len(lines) > FILE_DEFECT:
            defects['filesOver800'][name] = len(lines)
        elif len(lines) > FILE_SOFT:
            soft['files501To800'] += 1
        for _, length, nesting in method_spans(lines):
            soft['methodsOver60'] += length > METHOD_SOFT
            soft['methodsNestedOver4'] += nesting > NESTING_SOFT
    return defects, soft


def markdown_files(repository: Path) -> list[Path]:
    files = [repository / 'AGENTS.md'] if (repository / 'AGENTS.md').is_file() else []
    for root in DOC_ROOTS:
        if (repository / root).is_dir():
            files.extend(path for path in sorted((repository / root).rglob('*.md'))
                         if 'node_modules' not in path.parts and '~' not in ''.join(path.parts))
    return files


def prose_lines(path: Path) -> list[str]:
    lines, fenced = [], False
    for line in read_lines(path):
        if line.lstrip().startswith('```'):
            fenced = not fenced
        elif not fenced:
            lines.append(re.sub(r'`[^`]*`', '', line))
    return lines


def anchors(path: Path) -> set[str]:
    found, seen = set(), {}
    for line in prose_lines(path):
        match = HEADING.match(line)
        if not match:
            continue
        slug = re.sub(r'[^\w\- ]', '', match.group(2).strip().lower()).replace(' ', '-')
        count = seen.get(slug, 0)
        seen[slug] = count + 1
        found.add(slug if count == 0 else f'{slug}-{count}')
    return found


def broken_links(repository: Path) -> list[str]:
    broken = []
    for path in markdown_files(repository):
        for line in prose_lines(path):
            for target in LINK.findall(line):
                if re.match(r'^[a-z]+:', target) or target.startswith('#'):
                    continue
                file_part, _, anchor = target.partition('#')
                destination = (path.parent / file_part).resolve()
                if not destination.exists():
                    broken.append(f'{relative(path, repository)} -> {target}')
                elif anchor and destination.suffix == '.md' and anchor.lower() not in anchors(destination):
                    broken.append(f'{relative(path, repository)} -> {target}')
    return sorted(set(broken))


def cited_paths(text: str) -> set[str]:
    paths = {path.rstrip('/') for path in re.findall(r'`([A-Za-z][\w./-]*)`', text)}
    return {re.sub(r'^Assets/(UnityArchitect|Game)/', '', path) for path in paths}


def missing_capabilities(repository: Path) -> list[str]:
    capabilities = repository / CAPABILITIES
    if not capabilities.is_file():
        return []
    cited = cited_paths(capabilities.read_text(encoding='utf-8'))
    missing = []
    if (repository / MODULES).is_dir():
        missing.extend(f'Modules/{module.name}' for module in sorted((repository / MODULES).iterdir())
                       if module.is_dir() and f'Modules/{module.name}' not in cited)
    if (repository / SHELL).is_dir():
        for readme in sorted((repository / SHELL).rglob('README.md')):
            part = 'Shell/' + readme.parent.relative_to(repository / SHELL).as_posix()
            if part.rstrip('/.') in SHELL_GROUPS or part == 'Shell/.':
                continue
            parents = {path for path in cited if path not in SHELL_GROUPS}
            if not any(part == path or part.startswith(path + '/') for path in parents):
                missing.append(part)
    return missing


def readme_shape(repository: Path) -> int:
    template = repository / MODULE_README
    if not template.is_file() or not (repository / MODULES).is_dir():
        return 0
    sections = {match.group(2) for line in read_lines(template)
                if (match := HEADING.match(line)) and len(match.group(1)) == 2}
    off = 0
    for readme in sorted((repository / MODULES).glob('*/README.md')):
        headings = {match.group(2) for line in prose_lines(readme) if (match := HEADING.match(line))}
        off += not sections <= headings
    return off


def measure(repository: Path) -> tuple[dict, dict, list[str]]:
    defects, soft = code_rules(repository)
    defects['brokenLinks'] = broken_links(repository)
    soft['moduleReadmesOffShape'] = readme_shape(repository)
    return defects, soft, missing_capabilities(repository)


def new_defects(current: dict, baseline: dict) -> list[str]:
    errors = []
    for kind in ('linesOver140', 'filesOver800'):
        known = baseline.get(kind, {})
        for path, value in current[kind].items():
            if value > known.get(path, 0):
                errors.append(f'{kind}: {path} has {value}, baseline {known.get(path, 0)}')
    known_links = set(baseline.get('brokenLinks', []))
    errors.extend(f'brokenLinks: {link}' for link in current['brokenLinks'] if link not in known_links)
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--update-baseline', action='store_true',
                        help='write the current defects; refused when it would add one, except for a first baseline')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    defects, soft, missing = measure(repository)
    baseline_path = repository / BASELINE
    baseline = json.loads(baseline_path.read_text(encoding='utf-8')) if baseline_path.is_file() else None
    if arguments.update_baseline:
        added = new_defects(defects, baseline) if baseline is not None else []
        if added:
            print(json.dumps({'updated': False, 'errors': added}, indent=2))
            return 1
        baseline_path.parent.mkdir(parents=True, exist_ok=True)
        baseline_path.write_text(json.dumps(defects, indent=2, sort_keys=True) + '\n', encoding='utf-8',
                                 newline='\n')
        print(json.dumps({'updated': True, 'baseline': BASELINE.as_posix()}, indent=2))
        return 0
    errors = new_defects(defects, baseline or {})
    errors.extend(f'missingCapability: {part} is not cited in {CAPABILITIES.as_posix()}' for part in missing)
    print(json.dumps({'passed': not errors, 'errors': errors, 'warnings': soft}, indent=2))
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
