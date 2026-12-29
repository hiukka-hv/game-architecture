#!/usr/bin/env python3
"""Check the code and documentation rules of AGENTS.md against a baseline of the defects that already exist."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import comment_rules  # noqa: E402
import fixed_values  # noqa: E402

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
GAME_ROOT = 'Assets/Game/'
CLASS_SOFT = 500
DEPENDENCIES_SOFT = 7
COUNTED_KINDS = ('linesOver140', 'filesOver800', 'hierarchyInCode', 'resourcesLoad', 'comments', 'partialByJob')
HIERARCHY = re.compile(r'\bnew\s+GameObject\s*\(|\bAddComponent\s*(<|\(\s*typeof)')
RESOURCES_LOAD = re.compile(r'\bResources\.Load(All|Async)?\b')
PARTIAL = re.compile(r'\bpartial\s+(?:class|struct|record|interface)\b')
FUNCTION_CODE = re.compile(r'(?P<scene>Assets/Game/[^/]+/[^/]+)/(?P<function>[A-Z]\w*)/Runtime/')
GENERATED = ('.g', '.Designer', '.generated')
TYPE_DECL = re.compile(r'^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|internal|private|protected|static|sealed|abstract|partial|'
                       r'readonly|unsafe|new)\s+)*(?:class|struct|record|interface)\s+([A-Z]\w*)', re.MULTILINE)
NAMESPACE = re.compile(r'^\s*namespace\s+([\w.]+)', re.MULTILINE)
INTERFACE = re.compile(r'\binterface\s+(I[A-Z]\w*)')
DEPENDENCY = re.compile(r'^\s*(?:\[[^\]]*\]\s*)*private\s+(?:readonly\s+)?([A-Z][\w.]*(?:<[^>]*>)?)\s+_\w+\s*[=;]', re.MULTILINE)
NOT_DEPENDENCIES = {'CancellationTokenSource', 'Vector2', 'Vector3', 'Vector2Int', 'Vector3Int', 'Color', 'Rect',
                    'Quaternion', 'Coroutine', 'TimeSpan', 'DateTime', 'Action', 'Func', 'Random', 'StringBuilder',
                    'Dictionary', 'HashSet', 'List', 'Queue', 'Stack', 'SemaphoreSlim', 'Task', 'TaskCompletionSource'}
ID_FIELD = re.compile(r'^\s*(?P<attributes>(?:\[[^\]]*\]\s*)*)(?P<access>public|private|protected|internal)?\s*'
                      r'string\s+(?P<name>[a-z]\w*(?:Id|Key|Route|Address))\s*[=;]')
PICKERS = ('LocalizationKey', 'PopupRoute', 'ScreenRoute', 'ResourceAddress', 'AudioAddress', 'AdvertisingPlacementId',
           'IAPProductId', 'RemoteConfigKey', 'SaveKey', 'CurrencyId', 'TrackingPlacement', 'RewardPresentationStyleId',
           'RewardKind', 'RewardSourceId', 'PrivacyPurposeId', 'InputMapId', 'InputActionId', 'TexturePlatformName',
           'SceneName', 'TagSelector', 'LayerSelector')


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


def code_only(line: str) -> str:
    return STRING.sub('""', line).split('//', 1)[0]


def is_game_runtime(name: str) -> bool:
    return name.startswith(GAME_ROOT) and '/Editor/' not in name and '/Tests/' not in name


def id_fields_without_picker(lines: list[str]) -> int:
    count = 0
    for index, line in enumerate(lines):
        match = ID_FIELD.match(line)
        if not match or 'const ' in line or 'static ' in line:
            continue
        above = []
        for previous in reversed(lines[:index]):
            if not previous.strip().startswith('['):
                break
            above.append(previous)
        attributes = match.group('attributes') + ' '.join(above)
        serialized = 'SerializeField' in attributes or match.group('access') == 'public'
        if serialized and not any(re.search(rf'\b{picker}\b', attributes) for picker in PICKERS):
            count += 1
    return count


def count_into(target: dict, name: str, value: int) -> None:
    if value:
        target[name] = value


def code_rules(repository: Path) -> tuple[dict, dict]:
    defects = {kind: {} for kind in COUNTED_KINDS}
    soft = {'lines121To140': 0, 'files501To800': 0, 'methodsOver60': 0, 'methodsNestedOver4': 0,
            'idFieldsWithoutPicker': 0}
    sources = {path: path.read_text(encoding='utf-8-sig', errors='replace') for path in code_files(repository)}
    contracts: dict[Path, set[str]] = {}
    for path, source in sources.items():
        contracts.setdefault(path.parent, set()).update(comment_rules.contract_names(source))
    for path in sources:
        lines, name = sources[path].splitlines(), relative(path, repository)
        code = [code_only(line) for line in lines]
        soft['idFieldsWithoutPicker'] += id_fields_without_picker(lines)
        if is_game_runtime(name):
            count_into(defects['hierarchyInCode'], name, sum(bool(HIERARCHY.search(line)) for line in code))
            count_into(defects['resourcesLoad'], name, sum(bool(RESOURCES_LOAD.search(line)) for line in code))
        source = sources[path]
        wrong = comment_rules.wrong_comments(source, frozenset(contracts[path.parent]))
        count_into(defects['comments'], name, sum(comment.last_line - comment.first_line + 1 for comment in wrong))
        if '.' in path.stem and not path.stem.endswith(GENERATED) and any(PARTIAL.search(line) for line in code):
            defects['partialByJob'][name] = 1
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


def type_key(text: str, path: Path) -> str | None:
    names = TYPE_DECL.findall(text)
    if not names:
        return None
    stem = path.name.split('.')[0]
    namespace = NAMESPACE.search(text)
    return (namespace.group(1) + '.' if namespace else '') + (stem if stem in names else names[0])


def design_rules(repository: Path) -> dict:
    sizes: dict[str, int] = {}
    dependencies: dict[str, set[str]] = {}
    declared: set[str] = set()
    texts = []
    fixed: dict[str, int] = {}
    for path in code_files(repository):
        text = path.read_text(encoding='utf-8-sig', errors='replace')
        texts.append(text)
        name = relative(path, repository)
        if is_game_runtime(name) and fixed_values.is_component(text):
            lines = text.splitlines()
            count_into(fixed, name, fixed_values.count(lines, [code_only(line) for line in lines]))
        if '/Tests/' in path.as_posix():
            continue
        key = type_key(text, path)
        if key is None:
            continue
        sizes[key] = sizes.get(key, 0) + len(text.splitlines())
        found = {match.group(1).split('<')[0] for match in DEPENDENCY.finditer(text)} - NOT_DEPENDENCIES
        dependencies.setdefault(key, set()).update(found)
        if name.startswith(GAME_ROOT):
            declared.update(INTERFACE.findall(text))
    implementations = {name: 0 for name in declared}
    for text in texts:
        for name in declared:
            if name not in text:
                continue
            implementations[name] += len(re.findall(rf'(?:class|struct|record)\s+\w+[^{{;=]*:[^{{;]*\b{name}\b',
                                                    text))
    return {
        'classesOver500': {key: size for key, size in sorted(sizes.items()) if size > CLASS_SOFT},
        'classesOver7Dependencies': {key: len(found) for key, found in sorted(dependencies.items())
                                     if len(found) > DEPENDENCIES_SOFT},
        'codeNamedForAnotherFunction': code_named_for_another_function(repository),
        'componentsWithFixedValues': fixed,
        'gameInterfacesWithOneImplementation': sorted(name for name, count in implementations.items() if count == 1),
    }


def function_words(name: str) -> list[str]:
    return [word[:-1] if word.endswith('s') and not word.endswith('ss') else word
            for word in re.findall(r'[A-Z][a-z0-9]*', name)]


def code_named_for_another_function(repository: Path) -> list[str]:
    """Game classes whose name ends in the name of a neighbor function: FoodBoardPots in Board while Pots exists."""
    functions: dict[str, set[str]] = {}
    files = []
    for path in code_files(repository):
        name = relative(path, repository)
        match = FUNCTION_CODE.match(name)
        if match:
            functions.setdefault(match.group('scene'), set()).add(match.group('function'))
            files.append((name, match))
    found = []
    for name, match in files:
        function = match.group('function')
        known = {function_words(other)[-1]: other for other in functions[match.group('scene')]
                 if len(function_words(other)) == 1}
        for word in function_words(name.split('/')[2]):
            known.pop(word, None)
        words = [word for word in function_words(name.rsplit('/', 1)[1].split('.')[0]) if word in known]
        if words and known[words[-1]] != function:
            found.append(f'{name} -> {known[words[-1]]}')
    return found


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


def measure(repository: Path) -> tuple[dict, dict, list[str], dict]:
    defects, soft = code_rules(repository)
    defects['brokenLinks'] = broken_links(repository)
    soft['moduleReadmesOffShape'] = readme_shape(repository)
    design = design_rules(repository)
    soft.update({kind: len(found) for kind, found in design.items()})
    return defects, soft, missing_capabilities(repository), design


def new_defects(current: dict, baseline: dict, kinds: tuple[str, ...] = COUNTED_KINDS) -> list[str]:
    errors = []
    for kind in kinds:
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
                        help='write the current defects; refused when it would add one, except for a first baseline '
                             'or a kind the baseline does not hold yet')
    parser.add_argument('--details', action='store_true', help='list the classes and interfaces behind the warnings')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    defects, soft, missing, design = measure(repository)
    baseline_path = repository / BASELINE
    baseline = json.loads(baseline_path.read_text(encoding='utf-8')) if baseline_path.is_file() else None
    if arguments.update_baseline:
        known_kinds = tuple(kind for kind in COUNTED_KINDS if baseline is not None and kind in baseline)
        added = new_defects(defects, baseline, known_kinds) if baseline is not None else []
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
    result = {'passed': not errors, 'errors': errors, 'warnings': soft}
    if arguments.details:
        result['details'] = design
    print(json.dumps(result, indent=2))
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
