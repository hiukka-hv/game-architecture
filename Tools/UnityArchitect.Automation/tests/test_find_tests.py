import contextlib
import importlib.util
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT_PATH = Path(__file__).resolve().parents[1] / "find_tests.py"
SPEC = importlib.util.spec_from_file_location("find_tests", SCRIPT_PATH)
FIND = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
sys.modules["find_tests"] = FIND
SPEC.loader.exec_module(FIND)

RUNTIME_ASMDEF = '{ "name": "Game" }'
TEST_ASMDEF = '{ "name": "Game.Tests", "defineConstraints": ["UNITY_INCLUDE_TESTS"] }'


def fixture(namespace: str, name: str, uses: str) -> str:
    return (f"namespace {namespace}\n{{\n    public sealed class {name}\n    {{\n        [Test]\n"
            f"        public void Run() => new {uses}();\n    }}\n}}\n")


class FindTestsTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.core = Path(self.temporary.name) / "core"
        self.game = Path(self.temporary.name) / "game"
        self.write(self.core, "Assets/Game/Game.asmdef", RUNTIME_ASMDEF)
        self.write(self.core, "Assets/Game/Wallet.cs", "namespace Game\n{\n    public sealed class Wallet\n    {\n"
                   "        private sealed class Entry { }\n    }\n}\n")
        self.write(self.core, "Assets/Game/Shop.cs", "namespace Game\n{\n    public sealed class Shop\n    {\n"
                   "        private Wallet _wallet;\n    }\n}\n")
        self.write(self.core, "Assets/Game/Other.cs", "namespace Game\n{\n    public sealed class Other { }\n}\n")
        self.write(self.core, "Assets/Game/Tests/Game.Tests.asmdef", TEST_ASMDEF)
        self.write(self.core, "Assets/Game/Tests/WalletTests.cs", fixture("Game.Tests", "WalletTests", "Wallet"))
        self.write(self.core, "Assets/Game/Tests/ShopTests.cs", fixture("Game.Tests", "ShopTests", "Shop"))
        self.write(self.core, "Assets/Game/Tests/OtherTests.cs", fixture("Game.Tests", "OtherTests", "Other"))

    def write(self, root: Path, name: str, text: str) -> None:
        path = root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")

    def run_plan(self, *arguments: str) -> dict:
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            FIND.main(["--repository", str(self.core), *arguments])
        return json.loads(output.getvalue())

    def fixtures_of(self, result: dict, root: Path) -> dict:
        return result["repositories"][root.resolve().as_posix()]["fixtures"]

    def test_finds_direct_tests_and_tests_of_users_but_not_others(self):
        result = self.run_plan("--path", "Assets/Game/Wallet.cs")
        self.assertEqual(result["changedTypes"], ["Wallet"])
        fixtures = self.fixtures_of(result, self.core)
        self.assertEqual(fixtures, {
            "Game.Tests.ShopTests": {"assembly": "Game.Tests", "reason": "user"},
            "Game.Tests.WalletTests": {"assembly": "Game.Tests", "reason": "direct"},
        })
        users = result["repositories"][self.core.resolve().as_posix()]["users"]
        self.assertEqual(users, ["Assets/Game/Shop.cs"])

    def test_a_changed_test_file_runs_itself(self):
        fixtures = self.fixtures_of(self.run_plan("--path", "Assets/Game/Tests/OtherTests.cs"), self.core)
        self.assertEqual(fixtures["Game.Tests.OtherTests"]["reason"], "changed")

    def test_another_project_gets_its_own_tests_without_repeating_copied_core_files(self):
        self.write(self.game, "Assets/Game/Shop.cs", "namespace Game { public sealed class Shop { Wallet w; } }\n")
        self.write(self.game, "Assets/Game/Tests/Game.Tests.asmdef", TEST_ASMDEF)
        self.write(self.game, "Assets/Game/Tests/ShopTests.cs", fixture("Game.Tests", "ShopTests", "Shop"))
        self.write(self.game, "Assets/Mine/Mine.Tests.asmdef", TEST_ASMDEF.replace("Game.Tests", "Mine.Tests"))
        self.write(self.game, "Assets/Mine/ShopUseTests.cs", fixture("Mine", "ShopUseTests", "Shop"))
        result = self.run_plan("--path", "Assets/Game/Wallet.cs", "--also", str(self.game))
        self.assertEqual(self.fixtures_of(result, self.game),
                         {"Mine.ShopUseTests": {"assembly": "Mine.Tests", "reason": "user"}})

    def test_assets_without_code_are_reported_not_traced(self):
        self.write(self.core, "Assets/Game/Screen.prefab", "")
        result = self.run_plan("--path", "Assets/Game/Screen.prefab")
        self.assertEqual(result["notTraced"], ["Assets/Game/Screen.prefab"])
        self.assertEqual(result["repositories"], {})

    def test_nested_types_do_not_count_as_changed(self):
        self.assertEqual(FIND.TYPE.findall(Path(self.core / "Assets/Game/Wallet.cs").read_text()), ["Wallet"])


if __name__ == "__main__":
    unittest.main()
