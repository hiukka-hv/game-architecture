from __future__ import annotations

import contextlib
import importlib.util
import io
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

TOOL = Path(__file__).resolve().parents[1] / 'check_source.py'
spec = importlib.util.spec_from_file_location('source_checks', TOOL)
checks = importlib.util.module_from_spec(spec)
spec.loader.exec_module(checks)


class SourceChecksTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)

    def test_every_listed_suite_and_the_catalog_script_exist(self) -> None:
        repository = checks.REPOSITORY_ROOT
        for suite in checks.TEST_SUITES:
            with self.subTest(suite=suite):
                self.assertTrue((repository / suite).is_dir())
        self.assertTrue((repository / checks.PACKAGING / 'validate_package_catalog.py').is_file())

    def test_commands_start_with_catalog_then_each_suite(self) -> None:
        names = [name for name, _ in checks.child_commands(self.root)]
        self.assertEqual(names, ['package-catalog', 'source-rules', 'unity-files', *checks.TEST_SUITES])

    def test_child_failure_does_not_skip_following_command(self) -> None:
        marker = self.root / 'ran.txt'
        commands = [('failure', [sys.executable, '-c', 'raise SystemExit(7)']),
                    ('following', [sys.executable, '-c',
                     'from pathlib import Path; Path("ran.txt").write_text("ran")'])]
        with contextlib.redirect_stdout(io.StringIO()):
            result = checks.run_children(self.root, commands)
        self.assertEqual(result, ['failure: exited 7'])
        self.assertEqual(marker.read_text(), 'ran')

    def test_missing_child_executable_fails(self) -> None:
        with contextlib.redirect_stdout(io.StringIO()):
            result = checks.run_children(self.root, [('missing', [str(self.root / 'missing')])])
        self.assertEqual(len(result), 1)
        self.assertTrue(result[0].startswith('missing:'))

    def test_entrypoint_reflects_child_results(self) -> None:
        with contextlib.redirect_stdout(io.StringIO()):
            with patch.object(checks, 'run_children', return_value=[]):
                self.assertEqual(checks.main(['--repository', str(self.root)]), 0)
            with patch.object(checks, 'run_children', return_value=['child: exited 1']):
                self.assertEqual(checks.main(['--repository', str(self.root)]), 1)


if __name__ == '__main__':
    unittest.main()
