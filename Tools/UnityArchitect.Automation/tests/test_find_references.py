import contextlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT_PATH = Path(__file__).resolve().parents[1] / "find_references.py"
SPEC = importlib.util.spec_from_file_location("find_references", SCRIPT_PATH)
FIND = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
sys.modules["find_references"] = FIND
SPEC.loader.exec_module(FIND)

SCRIPT_GUID = "a" * 32
PREFAB_GUID = "b" * 32


def meta(guid: str) -> str:
    return f"fileFormatVersion: 2\nguid: {guid}\n"


def script_use(guid: str) -> str:
    return f"MonoBehaviour:\n  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}\n"


class FindReferencesTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.core = Path(self.temporary.name) / "core"
        self.game = Path(self.temporary.name) / "game"
        self.write(self.core, "Assets/Shell/Wallet.cs", "class Wallet { }\n")
        self.write(self.core, "Assets/Shell/Wallet.cs.meta", meta(SCRIPT_GUID))
        self.write(self.core, "Assets/Shell/Counter.prefab", "--- !u!1 &1\n" + script_use(SCRIPT_GUID))
        self.write(self.core, "Assets/Shell/Counter.prefab.meta", meta(PREFAB_GUID))
        self.write(self.core, "Assets/Shell/Menu.unity", f"prefab: {{guid: {PREFAB_GUID}}}\n")
        self.write(self.core, "Assets/Shell/Notes.txt", script_use(SCRIPT_GUID))

    def write(self, root: Path, name: str, text: str) -> None:
        path = root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def run_main(self, *arguments: str) -> dict:
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            self.assertEqual(FIND.main(["--repository", str(self.core), *arguments]), 0)
        return json.loads(output.getvalue())

    def test_lists_unity_files_that_reference_a_script_with_line_numbers(self):
        result = self.run_main("--path", "Assets/Shell/Wallet.cs")
        self.assertEqual(result["targets"], {"Assets/Shell/Wallet.cs": SCRIPT_GUID})
        self.assertEqual(result["repositories"][self.core.resolve().as_posix()],
                         {"Assets/Shell/Wallet.cs": ["Assets/Shell/Counter.prefab:3"]})

    def test_lists_scenes_that_use_a_prefab(self):
        result = self.run_main("--path", "Assets/Shell/Counter.prefab")
        self.assertEqual(result["repositories"][self.core.resolve().as_posix()],
                         {"Assets/Shell/Counter.prefab": ["Assets/Shell/Menu.unity:1"]})

    def test_other_projects_count_only_their_own_files(self):
        self.write(self.game, "Assets/Shell/Counter.prefab", script_use(SCRIPT_GUID))
        self.write(self.game, "Assets/Game/Hud.prefab", "\n" + script_use(SCRIPT_GUID))
        result = self.run_main("--path", "Assets/Shell/Wallet.cs", "--also", str(self.game))
        self.assertEqual(result["repositories"][self.game.resolve().as_posix()],
                         {"Assets/Shell/Wallet.cs": ["Assets/Game/Hud.prefab:3"]})

    def test_a_path_without_meta_is_reported(self):
        result = self.run_main("--path", "Assets/Shell/Missing.prefab")
        self.assertEqual(result["noMeta"], ["Assets/Shell/Missing.prefab"])
        self.assertEqual(result["repositories"], {})


if __name__ == "__main__":
    unittest.main()
