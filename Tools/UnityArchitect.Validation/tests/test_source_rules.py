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

    def test_game_runtime_code_must_not_build_hierarchy_or_load_resources(self) -> None:
        self.write('Assets/Game/Shell/Editor/Tool.cs', 'var go = new GameObject("Tool");\n')
        self.write('Assets/UnityArchitect/Modules/Save/Pool.cs', 'var go = new GameObject("Pool");\n')
        self.write('Assets/Game/Shell/Runtime/Menu.cs', '[AddComponentMenu("Menu")]\nclass Menu\n{\n    void Open()\n    {\n'
                   '        // new GameObject\n    }\n}\n')
        self.assertEqual(self.run_main()[0], 0)
        self.write('Assets/Game/Shell/Runtime/Hud.cs', 'var go = new GameObject("Edge");\n'
                   'go.AddComponent<Image>();\nvar set = Resources.LoadAll<Config>("Sets");\n')
        code, result = self.run_main()
        self.assertEqual(code, 1)
        self.assertIn('hierarchyInCode: Assets/Game/Shell/Runtime/Hud.cs has 2, baseline 0', result['errors'])
        self.assertIn('resourcesLoad: Assets/Game/Shell/Runtime/Hud.cs has 1, baseline 0', result['errors'])

    def comments(self, source: str) -> int:
        path = self.write('Assets/Game/Shop.cs', source)
        defects, _ = rules.code_rules(self.root)
        path.unlink()
        return defects['comments'].get('Assets/Game/Shop.cs', 0)

    def test_comments_in_an_ordinary_class_are_counted_outside_methods(self) -> None:
        self.assertEqual(self.comments('// What it is.\n// Two lines.\nclass Shop\n{\n    int _a; // why\n}\n'), 3)
        self.assertEqual(self.comments('class Shop\n{\n    // Adds.\n    void Add()\n    {\n    }\n}\n'), 1)
        self.assertEqual(self.comments('class Shop\n{\n    string _a = "// no";\n    char _b = \'"\';\n}\n'), 0)

    def test_a_comment_inside_a_method_is_one_line(self) -> None:
        body = 'class Shop\n{{\n    void Add()\n    {{\n        if (_a)\n        {{\n{0}        }}\n    }}\n}}\n'
        self.assertEqual(self.comments(body.format('            // A frame passes first.\n')), 0)
        self.assertEqual(self.comments(body.format('            // A frame\n            // passes first.\n')), 2)

    def test_an_interface_beside_an_ordinary_class_keeps_only_its_own_comments(self) -> None:
        source = 'namespace A\n{\n    // Sells.\n    interface IShop\n    {\n        // Buys.\n        void Buy();\n    }\n' \
                 '    // Shop.\n    sealed class Shop : IShop\n    {\n        // Buys.\n        void Buy() { }\n    }\n}\n'
        self.assertEqual(self.comments(source), 2)
        self.assertEqual(self.comments('// Base.\nclass Shop\n{\n    // Hook.\n    protected virtual void Buy() { }\n}\n'), 0)

    def test_a_partial_file_named_after_a_job_fails(self) -> None:
        self.write('Assets/Game/Mode.Payment.cs', 'public sealed partial class Mode\n{\n}\n')
        self.write('Assets/Game/Input.Designer.cs', 'public partial class Input\n{\n}\n')
        self.assertIn('partialByJob: Assets/Game/Mode.Payment.cs has 1, baseline 0', self.run_main()[1]['errors'])
        self.assertEqual(len(self.run_main()[1]['errors']), 1)

    def test_warns_about_code_named_for_a_neighbor_function(self) -> None:
        for name in ('Board/Runtime/BoardView', 'Board/Runtime/BoardPots', 'Pots/Runtime/PotView', 'Demos/Runtime/DemoView',
                     'Board/Runtime/DemoBoard', 'Board/Runtime/DemoFrame'):
            self.write(f'Assets/Game/Demo/Gameplay/{name}.cs', 'class A\n{\n}\n')
        self.assertEqual(self.run_main('--details')[1]['details']['codeNamedForAnotherFunction'],
                         ['Assets/Game/Demo/Gameplay/Board/Runtime/BoardPots.cs -> Pots'])

    def test_doc_comments_only_on_interfaces_and_base_classes(self) -> None:
        self.write('Assets/Game/IShop.cs', '/// <summary>Contract.</summary>\npublic interface IShop\n{\n}\n')
        self.write('Assets/Game/Base.cs', '/// <summary>Base.</summary>\npublic abstract class Base\n{\n}\n')
        self.assertEqual(self.run_main()[0], 0)
        self.write('Assets/Game/Shop.cs', '/// <summary>Shop.</summary>\npublic sealed class Shop\n{\n'
                   '    // A frame passes first.\n}\n')
        code, result = self.run_main()
        self.assertEqual(code, 1)
        self.assertIn('comments: Assets/Game/Shop.cs has 2, baseline 0', result['errors'])

    def test_design_warnings_measure_classes_across_partial_files(self) -> None:
        fields = ''.join(f'    [NonSerialized] private IService{n} _service{n};\n' for n in range(8))
        self.write('Assets/Game/Mode.cs', 'namespace Game\n{\npublic struct Result { }\n'
                   'public sealed partial class Mode\n{\n' + fields + '}\n}\n' + '\n' * 300)
        self.write('Assets/Game/Mode.Pause.cs', 'namespace Game\n{\npublic sealed partial class Mode\n{\n'
                   '    private readonly List<int> _items = new List<int>();\n}\n}\n' + '\n' * 300)
        self.write('Assets/Game/IOnly.cs', 'namespace Game\n{\npublic interface IOnly { }\n'
                   'public sealed class Only : IOnly { }\n}\n')
        self.write('Assets/Game/Record.cs', '[SerializeField] private string offerRoute;\n'
                   '[SerializeField, PopupRoute] private string shopRoute;\npublic string Name;\n')
        code, result = self.run_main('--details')
        self.assertEqual((code, result['errors']), (1, ['partialByJob: Assets/Game/Mode.Pause.cs has 1, baseline 0']))
        details = result['details']
        self.assertEqual(list(details['classesOver500']), ['Game.Mode'])
        self.assertEqual(details['classesOver7Dependencies'], {'Game.Mode': 8})
        self.assertEqual(details['gameInterfacesWithOneImplementation'], ['IOnly'])
        self.assertEqual(result['warnings']['idFieldsWithoutPicker'], 1)

    def test_counts_fixed_values_in_components_and_leaves_fields_and_plain_classes(self) -> None:
        body = ("{\n    [SerializeField] private float speed = 0.35f;\n    private const float Limit = 0.2f;\n"
                "    private void Show()\n    {\n        Fade(0.35f);\n        Fade(0.5f + Mathf.Max(0.01f, speed));\n"
                "        label.SetText(\"x{0}\", 3);\n        label.SetText(format, 3);\n    }\n}\n")
        self.write('Assets/Game/Demo/Runtime/Notice.cs', 'public sealed class Notice : MonoBehaviour\n' + body)
        self.write('Assets/Game/Demo/Runtime/Solver.cs', 'public sealed class Solver\n' + body)
        details = self.run_main('--details')[1]['details']
        self.assertEqual(details['componentsWithFixedValues'], {'Assets/Game/Demo/Runtime/Notice.cs': 2})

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
