from __future__ import annotations

import contextlib
import importlib.util
import io
import json
import tempfile
import unittest
from pathlib import Path

TOOL = Path(__file__).resolve().parents[1] / 'source_rules.py'
spec = importlib.util.spec_from_file_location('source_rules', TOOL)
rules = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rules)

TEMPLATE = '# Module README template\n\n```markdown\n# <Name>\n\n## Purpose\n\n## Tests\n```\n'


class SourceRulesTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.write('Documentation/ModuleReadme.md', TEMPLATE)
        self.write('Documentation/Capabilities.md', '| x | y | `Modules/Save` | Core | z |\n')
        self.write('Assets/UnityArchitect/Modules/Save/README.md', '# Save\n\n## Purpose\n\n## Tests\n')
        self.write('Assets/UnityArchitect/Modules/Save/Save.cs', 'class Save\n{\n}\n')

    def write(self, name: str, text: str) -> Path:
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding='utf-8')
        return path

    def run_main(self, *arguments: str) -> tuple[int, dict]:
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            code = rules.main(['--repository', str(self.root), *arguments])
        return code, json.loads(output.getvalue())

    def test_clean_repository_passes(self) -> None:
        code, result = self.run_main()
        self.assertEqual(code, 0, result)
        self.assertEqual(result['warnings']['moduleReadmesOffShape'], 0)

    def test_line_over_140_fails_and_a_long_string_does_not(self) -> None:
        self.write('Assets/Game/Long.cs', 'var text = "' + 'a' * 150 + '";\n')
        self.assertEqual(self.run_main()[0], 0)
        self.write('Assets/Game/Long.cs', 'var value = ' + 'Call(a) + ' * 15 + 'b;\n')
        code, result = self.run_main()
        self.assertEqual(code, 1)
        self.assertIn('linesOver140: Assets/Game/Long.cs has 1, baseline 0', result['errors'])

    def test_file_over_800_lines_fails(self) -> None:
        self.write('Assets/Game/Big.cs', '//\n' * 801)
        code, result = self.run_main()
        self.assertEqual(code, 1)
        self.assertIn('filesOver800: Assets/Game/Big.cs has 801, baseline 0', result['errors'])

    def test_soft_limits_only_warn(self) -> None:
        body = '        Call();\n' * 61
        self.write('Assets/Game/Soft.cs', 'x' * 130 + '\npublic void Run()\n{\n' + body + '}\n')
        code, result = self.run_main()
        self.assertEqual(code, 0, result)
        self.assertEqual(result['warnings']['lines121To140'], 1)
        self.assertEqual(result['warnings']['methodsOver60'], 1)

    def test_deep_nesting_warns(self) -> None:
        nested = 'if (a)\n{\n' * 5 + 'Call();\n' + '}\n' * 5
        self.write('Assets/Game/Deep.cs', 'public void Run()\n{\n' + nested + '}\n')
        self.assertEqual(self.run_main()[1]['warnings']['methodsNestedOver4'], 1)

    def test_broken_link_and_anchor_fail(self) -> None:
        self.write('Documentation/Guide.md', '# Guide\n\n## Set up\n\n[ok](Guide.md#set-up)\n')
        self.assertEqual(self.run_main()[0], 0)
        self.write('Documentation/Guide.md', '# Guide\n\n[gone](Missing.md) [bad](Guide.md#nope) `[code](No.md)`\n')
        code, result = self.run_main()
        self.assertEqual(code, 1)
        self.assertIn('brokenLinks: Documentation/Guide.md -> Missing.md', result['errors'])
        self.assertIn('brokenLinks: Documentation/Guide.md -> Guide.md#nope', result['errors'])
        self.assertEqual(len(result['errors']), 2)

    def test_module_without_capability_row_fails(self) -> None:
        self.write('Assets/UnityArchitect/Modules/Audio/README.md', '# Audio\n')
        code, result = self.run_main()
        self.assertEqual(code, 1)
        self.assertIn('missingCapability: Modules/Audio is not cited in Documentation/Capabilities.md',
                      result['errors'])
        self.assertEqual(result['warnings']['moduleReadmesOffShape'], 1)

    def test_shell_part_with_readme_needs_its_folder_or_a_parent_cited(self) -> None:
        self.write('Assets/Game/Shell/README.md', '# Shell\n')
        self.write('Assets/Game/Shell/Persistent/Runtime/README.md', '# Persistent\n')
        self.write('Assets/Game/Shell/Persistent/Runtime/Rewards/README.md', '# Rewards\n')
        code, result = self.run_main()
        self.assertEqual(result['errors'], ['missingCapability: Shell/Persistent/Runtime/Rewards is not cited in '
                                            'Documentation/Capabilities.md'])
        self.write('Documentation/Capabilities.md', '`Modules/Save` `Shell/Persistent/Runtime/Rewards`\n')
        self.assertEqual(self.run_main()[0], 0)

    def test_full_asset_paths_count_as_cited(self) -> None:
        self.write('Assets/Game/Shell/Persistent/Runtime/Rewards/README.md', '# Rewards\n')
        self.write('Documentation/Capabilities.md', '- Where: `Assets/UnityArchitect/Modules/Save` · '
                   '`Assets/Game/Shell/Persistent/Runtime/Rewards`\n')
        code, result = self.run_main()
        self.assertEqual((code, result['errors']), (0, []))

    def test_baseline_accepts_known_defects_and_only_shrinks(self) -> None:
        long_line = 'var value = ' + 'Call(a) + ' * 15 + 'b;\n'
        self.write('Assets/Game/Long.cs', long_line)
        self.assertEqual(self.run_main('--update-baseline')[0], 0)
        self.assertEqual(self.run_main()[0], 0)
        self.write('Assets/Game/Long.cs', long_line * 2)
        self.assertEqual(self.run_main()[0], 1)
        code, result = self.run_main('--update-baseline')
        self.assertEqual(code, 1)
        self.assertFalse(result['updated'])
        self.write('Assets/Game/Long.cs', 'ok\n')
        self.assertEqual(self.run_main('--update-baseline')[0], 0)
        baseline = json.loads((self.root / rules.BASELINE).read_text(encoding='utf-8'))
        self.assertEqual(baseline['linesOver140'], {})


if __name__ == '__main__':
    unittest.main()
