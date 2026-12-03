import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import create_foundation_starter as starter


class FoundationStarterTests(unittest.TestCase):
    def test_starter_owns_its_verified_editor_pin_and_explicit_config_list(self):
        template = Path(__file__).resolve().parents[1] / "Starter/ProjectSettings/ProjectVersion.txt"
        self.assertIn("m_EditorVersion: 6000.3.10f1", template.read_text())
        self.assertEqual(("GameRuntimeConfig.cs", "GameRuntimeMode.cs", "GameRuntimeOptions.cs"),
                         starter.GAME_CONFIG_FILES)

    def test_minimal_selection_excludes_provider_sdks(self):
        root = Path(__file__).resolve().parents[3]
        configs = starter.select_packages(root, list(starter.DEFAULT_PACKAGES))
        names = {path.stem for path in configs}
        self.assertEqual({"core", "editor-ui", "gameflow", "bootstrap", "scene", "logging", "transition"}, names)

    def test_unknown_selection_is_rejected(self):
        with self.assertRaises(ValueError):
            starter.select_packages(Path(__file__).resolve().parents[3], ["unknown-provider"])

    def test_existing_project_and_source_descendant_are_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory).resolve()
            with self.assertRaises(ValueError):
                starter.create(root, root)
            with self.assertRaises(ValueError):
                starter.create(root, root / "NewProject")

    def test_version_selection_is_numeric_and_rejects_floating_identifier(self):
        self.assertGreater(starter.version_key("2.10.3"), starter.version_key("2.9.1"))
        with self.assertRaises(ValueError):
            starter.version_key("latest")

    def test_runtime_templates_do_not_reference_optional_sdk_assemblies(self):
        path = Path(__file__).resolve().parents[1] / "Starter/Assets/Game/Runtime/UnityArchitect.Game.asmdef"
        refs = json.loads(path.read_text())["references"]
        self.assertFalse(any("Firebase" in item or "Authentication" in item or "Advertising" in item for item in refs))
