import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import scaffold_module as scaffold
import export_local_packages as exporter


class ScaffoldModuleTests(unittest.TestCase):
    def test_minimal_has_only_domain_and_no_runtime_stubs(self):
        files = scaffold.build_plan("Inventory")
        self.assertFalse(any(path.endswith(".cs") for path in files))
        definitions = [json.loads(value) for path, value in files.items() if path.endswith(".asmdef")]
        self.assertEqual(1, len(definitions))
        self.assertTrue(definitions[0]["noEngineReferences"])

    def test_optional_boundaries_and_metas_are_owned(self):
        files = scaffold.build_plan("Inventory", True, True, True, "Example")
        for path in files:
            if path.startswith("Assets/") and not path.endswith(".meta"):
                self.assertIn(path + ".meta", files)
        self.assertEqual(5, len([path for path in files if path.endswith(".asmdef")]))
        self.assertEqual(files, scaffold.build_plan("Inventory", True, True, True, "Example"))

    def test_bad_names_and_provider_combination_are_rejected(self):
        for name in ("../Bad", "Bad Name", "lower", "", "A/B"):
            with self.assertRaises(ValueError):
                scaffold.build_plan(name)
        with self.assertRaises(ValueError):
            scaffold.build_plan("Inventory", provider="Example")

    def test_create_is_no_overwrite_and_definition_exports(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory).resolve()
            files = scaffold.build_plan("Inventory", True, True, True)
            scaffold.create(root, files)
            with self.assertRaises(ValueError):
                scaffold.create(root, files)
            config = root / "Tools/UnityArchitect.Packaging/packages/inventory.json"
            result = exporter.export_package(root, config)
            self.assertEqual("com.unityarchitect.inventory", result["package"])

    def test_existing_target_rejects_whole_plan_before_writes(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "Existing.txt").write_text("user")
            with self.assertRaises(ValueError):
                scaffold.create(root, {"New.txt": "new", "Existing.txt": "replacement"})
            self.assertFalse((root / "New.txt").exists())
            self.assertEqual("user", (root / "Existing.txt").read_text())
