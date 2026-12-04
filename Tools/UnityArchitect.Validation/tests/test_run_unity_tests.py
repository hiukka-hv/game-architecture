from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

TOOL = Path(__file__).resolve().parents[1] / 'run_unity_tests.py'
spec = importlib.util.spec_from_file_location('run_unity_tests', TOOL)
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)

RESULT = '''<test-run total="3" passed="1" failed="1" inconclusive="0" skipped="1">
  <test-case fullname="A.Passes" result="Passed"/>
  <test-case fullname="A.Fails" result="Failed"/>
  <test-case fullname="A.Skipped" result="Skipped"/>
</test-run>'''


class RunUnityTestsTests(unittest.TestCase):
    def test_quick_profile_skips_integration_and_live_tests_but_full_runs_integration(self) -> None:
        self.assertEqual(runner.category_filter('quick'), '!LiveSandbox;!Integration')
        self.assertEqual(runner.category_filter('full'), '!LiveSandbox')

    def test_command_limits_the_assemblies_only_when_given(self) -> None:
        unity, repo, out = Path('Unity.exe'), Path('repo'), Path('out')
        every = runner.build_command(unity, repo, 'quick', [], out / 'r.xml', out / 'l.log')
        some = runner.build_command(unity, repo, 'full', ['A', 'B'], out / 'r.xml', out / 'l.log')

        self.assertNotIn('-assemblyNames', every)
        self.assertNotIn('-testFilter', every)
        filtered = runner.build_command(unity, repo, 'quick', [], out / 'r.xml', out / 'l.log', 'MyTests')
        self.assertEqual(filtered[filtered.index('-testFilter') + 1], 'MyTests')
        self.assertEqual(some[some.index('-assemblyNames') + 1], 'A;B')
        self.assertEqual(some[some.index('-testCategory') + 1], '!LiveSandbox')

    def test_summary_lists_the_failed_tests(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            results = Path(folder) / 'results.xml'
            results.write_text(RESULT, encoding='utf-8')

            summary = runner.summarize(results)

        self.assertEqual((summary['total'], summary['passed'], summary['failed'], summary['skipped']), (3, 1, 1, 1))
        self.assertEqual(summary['failedTests'], ['A.Fails'])

    def test_missing_results_are_explained_by_compile_errors_before_anything_else(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            log = Path(folder) / 'unity.log'
            log.write_text('Assets/A.cs(3,1): error CS1002: ; expected\nScripts have compiler errors.\n', encoding='utf-8')
            message = runner.explain_missing_results(log, 1)

            self.assertIn('do not compile', message)
            self.assertIn('error CS1002', message)
            log.write_text('Aborting: another Unity instance is running with this project open.\n', encoding='utf-8')
            self.assertIn('open in another Editor', runner.explain_missing_results(log, 1))
            self.assertIn('exited 1', runner.explain_missing_results(Path(folder) / 'none.log', 1))

    def test_project_version_is_read_from_the_project_settings(self) -> None:
        with tempfile.TemporaryDirectory() as folder:
            settings = Path(folder) / 'ProjectSettings'
            settings.mkdir()
            (settings / 'ProjectVersion.txt').write_text('m_EditorVersion: 6000.3.10f1\nother: 1\n', encoding='utf-8')

            self.assertEqual(runner.project_version(Path(folder)), '6000.3.10f1')


if __name__ == '__main__':
    unittest.main()
