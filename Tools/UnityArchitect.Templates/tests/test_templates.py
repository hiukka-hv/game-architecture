from __future__ import annotations

import contextlib
import importlib.util
import io
import re
import subprocess
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]


def load(name: str):
    spec = importlib.util.spec_from_file_location(name, TOOLS / f'{name}.py')
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


checks = load('check_templates')
scaffold = load('new_template_feature')


class CheckTemplatesTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.git('init', '-q', '-b', 'main')
        for key, value in (('user.name', 'Test'), ('user.email', 'test@example.invalid'),
                           ('core.autocrlf', 'false'), ('commit.gpgsign', 'false')):
            self.git('config', key, value)
        self.commit({'shell.txt': 'shell\n', next(iter(checks.SHARED_FILES)): 'groups\n'})

    def git(self, *arguments: str) -> None:
        subprocess.run(['git', *arguments], cwd=self.root, check=True, capture_output=True)

    def commit(self, files: dict[str, str]) -> None:
        for relative, content in files.items():
            path = self.root / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(content, encoding='utf-8')
        self.git('add', '-A')
        self.git('commit', '-q', '-m', 'change')

    def template(self, files: dict[str, str]) -> None:
        self.git('switch', '-q', '-c', 'template/sample')
        self.commit(files)
        self.git('switch', '-q', 'main')

    def run_check(self) -> tuple[int, str]:
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            result = checks.main(['--repository', str(self.root)])
        return result, output.getvalue()

    def test_template_that_only_adds_and_registers_a_group_passes(self) -> None:
        self.template({'Assets/Game/Own/feature.txt': 'feature\n', next(iter(checks.SHARED_FILES)): 'groups\nmore\n'})
        self.commit({'other.txt': 'main moves on\n'})

        result, output = self.run_check()

        self.assertEqual(result, 0, output)

    def test_core_file_added_on_a_template_fails_but_its_own_folder_passes(self) -> None:
        self.template({'Assets/Game/Own/a.cs': 'a\n', 'Assets/Game/Own/a.cs.meta': 'm\n',
                       'Assets/UnityArchitect/Modules/New/b.cs': 'b\n', 'Assets/Game/Shell/New/c.cs': 'c\n'})

        result, output = self.run_check()

        self.assertEqual(result, 1)
        self.assertIn('Assets/UnityArchitect/Modules/New/b.cs', output)
        self.assertIn('Assets/Game/Shell/New/c.cs', output)
        self.assertNotIn('Own/a.cs"', output)

    def test_template_landing_page_is_its_own_file(self) -> None:
        self.template({'Assets/Game/Own/a.cs': 'a\n', '.github/README.md': '# Template\n'})

        result, output = self.run_check()

        self.assertEqual(result, 0, output)

    def test_package_definition_named_after_the_template_is_its_own_and_another_name_is_not(self) -> None:
        packaging = 'Tools/UnityArchitect.Packaging'
        self.template({'Assets/Game/OwnBase/a.cs': 'a\n', f'{packaging}/bundles/ownbase.json': '{}\n',
                       f'{packaging}/packages/ownbase.json': '{}\n',
                       f'{packaging}/templates/ownbase-bundle-README.md': '# Own\n',
                       f'{packaging}/bundles/other.json': '{}\n', f'{packaging}/ownbase.py': 'pass\n'})

        outside = checks.added_outside_templates(self.root, 'main', 'template/sample')

        self.assertEqual(sorted(outside), [f'{packaging}/bundles/other.json', f'{packaging}/ownbase.py'])

    def test_each_branch_keeps_its_own_baseline(self) -> None:
        baseline = 'Tools/UnityArchitect.Validation/source-rules-baseline.json'
        self.commit({baseline: 'first\n'})
        self.template({'Assets/Game/Own/a.cs': 'a\n', baseline: 'template\n'})
        self.commit({baseline: 'main\n'})

        result, output = self.run_check()

        self.assertEqual(result, 0, output)

    def test_uncommitted_files_outside_the_template_are_reported_and_fail_when_strict(self) -> None:
        self.template({'Assets/Game/Own/a.cs': 'a\n'})
        self.git('switch', '-q', 'template/sample')
        (self.root / 'Assets/UnityArchitect').mkdir(parents=True)
        (self.root / 'Assets/UnityArchitect/wip.cs').write_text('wip\n', encoding='utf-8')

        result, output = self.run_check()
        self.assertEqual(result, 0, output)
        self.assertIn('Assets/UnityArchitect/wip.cs', output)
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(checks.main(['--repository', str(self.root), '--strict']), 1)

    def test_template_that_edits_a_base_file_fails(self) -> None:
        self.template({'shell.txt': 'edited by template\n'})

        result, output = self.run_check()

        self.assertEqual(result, 1)
        self.assertIn('M shell.txt', output)

    def test_conflicting_change_is_reported_without_checkout(self) -> None:
        self.template({'shell.txt': 'template\n'})
        self.commit({'shell.txt': 'main\n'})

        self.assertEqual(checks.merge_conflicts(self.root, 'main', 'template/sample'), ['shell.txt'])
        self.assertEqual((self.root / 'shell.txt').read_text(encoding='utf-8'), 'main\n')

    def test_no_template_branch_is_not_a_pass(self) -> None:
        self.assertEqual(self.run_check()[0], 1)


class NewTemplateFeatureTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        script = self.root / scaffold.FEATURE_SET_SCRIPT
        script.parent.mkdir(parents=True)
        script.write_text('fileFormatVersion: 2\nguid: ' + 'a' * 32 + '\n', encoding='utf-8')
        (self.root / scaffold.FEATURES).mkdir(parents=True, exist_ok=True)

    def run_tool(self, *arguments: str) -> int:
        with contextlib.redirect_stdout(io.StringIO()):
            return scaffold.main([*arguments, '--repository', str(self.root)])

    def test_without_apply_nothing_is_written(self) -> None:
        self.assertEqual(self.run_tool('Puzzle'), 0)
        self.assertFalse((self.root / scaffold.FEATURES / 'Puzzle').exists())

    def test_apply_writes_linked_assets_with_unique_guids(self) -> None:
        self.assertEqual(self.run_tool('Puzzle', '--apply'), 0)

        feature = self.root / scaffold.FEATURES / 'Puzzle'
        entries = [feature, *feature.rglob('*')]
        assets = [path for path in entries if path.suffix != '.meta']
        for path in assets:
            self.assertTrue(path.with_name(path.name + '.meta').is_file(), path)
        guids = [re.search(r'^guid: (\w+)', path.read_text(encoding='utf-8'), re.MULTILINE).group(1)
                 for path in feature.rglob('*.meta')]
        self.assertEqual(len(guids), len(set(guids)))
        prefab_meta = (feature / 'Gameplay/Prefabs/PuzzleFeatures.prefab.meta').read_text(encoding='utf-8')
        feature_set = (feature / 'Gameplay/GameFeatures/PuzzleFeatureSet.asset').read_text(encoding='utf-8')
        self.assertIn(re.search(r'guid: (\w+)', prefab_meta).group(1), feature_set)
        self.assertIn('a' * 32, feature_set)
        self.assertNotRegex(''.join(path.read_text(encoding='utf-8') for path in assets if path.is_file()),
                            r'@[A-Z_]+@')

    def test_second_template_on_a_branch_is_refused(self) -> None:
        self.assertEqual(self.run_tool('Puzzle', '--apply'), 0)
        self.assertEqual(self.run_tool('Runner', '--apply'), 1)

    def test_invalid_name_is_refused(self) -> None:
        for name in ('puzzle', 'Two Words', '../Escape', 'A', 'Shell'):
            with self.subTest(name=name):
                self.assertEqual(self.run_tool(name, '--apply'), 1)


if __name__ == '__main__':
    unittest.main()
