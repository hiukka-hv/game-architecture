from __future__ import annotations

import contextlib
import importlib.util
import io
import subprocess
import tempfile
import unittest
from pathlib import Path

TOOL = Path(__file__).resolve().parents[1] / 'game_names.py'
spec = importlib.util.spec_from_file_location('game_names', TOOL)
game_names = importlib.util.module_from_spec(spec)
spec.loader.exec_module(game_names)


class GameNamesTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.core, self.game = Path(temporary.name) / 'core', Path(temporary.name) / 'game'
        for folder in (self.core / 'Assets/Game/Shell', self.game / 'Assets/Game/FruitStand',
                       self.game / 'Assets/Game/Shell'):
            folder.mkdir(parents=True)

    def run_tool(self, files: dict[str, str]) -> tuple[int, str]:
        for name, text in files.items():
            path = self.core / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding='utf-8')
        for arguments in (['init', '-q'], ['add', '-A']):
            subprocess.run(['git', *arguments], cwd=self.core, check=True, capture_output=True)
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            code = game_names.main(['--repository', str(self.core), '--game', str(self.game)])
        return code, output.getvalue()

    def test_a_generic_repository_passes(self) -> None:
        code, output = self.run_tool({'Assets/Game/Shell/A.cs': 'class Shell { }\n'})
        self.assertEqual(code, 0, output)

    def test_reports_the_name_in_text_and_paths_in_any_spelling(self) -> None:
        code, output = self.run_tool({'A.cs': 'ok\n"FruitStand"\n', 'B.md': 'see ../fruit-stand\n',
                                      'FruitStandConfig.json': '{}\n'})
        self.assertEqual(code, 1)
        for found in ('"A.cs:2"', '"B.md:1"', '"FruitStandConfig.json"'):
            self.assertIn(found, output)
        self.assertNotIn('"Shell"', output)


if __name__ == '__main__':
    unittest.main()
