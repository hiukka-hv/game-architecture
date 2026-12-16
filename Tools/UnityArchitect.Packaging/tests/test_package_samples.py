from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import export_local_packages as exporter


class PackageSamplesTests(unittest.TestCase):
    def setUp(self):
        self._temporary = tempfile.TemporaryDirectory()
        self.root = Path(self._temporary.name)
        source = self.root / "Assets" / "Template"
        (source / "Runtime").mkdir(parents=True)
        (source.parent / "Template.meta").write_text("template-folder\n", encoding="utf-8")
        (source / "Runtime.meta").write_text("runtime-folder\n", encoding="utf-8")
        (source / "Runtime" / "Template.asmdef").write_text('{"name": "Template"}', encoding="utf-8")
        (source / "Runtime" / "Template.asmdef.meta").write_text("asmdef\n", encoding="utf-8")
        example = source / "Examples" / "Demo"
        example.mkdir(parents=True)
        (source / "Examples.meta").write_text("examples-folder\n", encoding="utf-8")
        (example.parent / "Demo.meta").write_text("demo-folder\n", encoding="utf-8")
        (example / "Demo.asset").write_text("demo\n", encoding="utf-8")
        (example / "Demo.asset.meta").write_text("demo-asset\n", encoding="utf-8")
        docs = self.root / "Docs"
        docs.mkdir()
        (docs / "README.md").write_text("# {{DISPLAY_NAME}}\n", encoding="utf-8")
        (docs / "CHANGELOG.md").write_text("# Changelog\n", encoding="utf-8")

    def tearDown(self):
        self._temporary.cleanup()

    def definition(self, samples):
        return {
            "schemaVersion": exporter.CONFIG_SCHEMA_VERSION,
            "name": "com.example.template",
            "version": "1.0.0-beta.1",
            "displayName": "Template",
            "description": "Template package.",
            "unity": "6000.3",
            "outputDirectory": "Build/UnityArchitectPackages/com.example.template",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/Template",
                    "sourceDirectoryMeta": "Assets/Template.meta",
                    "targetDirectory": "Template",
                    "excludedDirectories": ["Examples/Demo"],
                },
                {
                    "sourceDirectory": "Assets/Template/Examples/Demo",
                    "sourceDirectoryMeta": "Assets/Template/Examples/Demo.meta",
                    "targetDirectory": "Samples~/Demo",
                },
            ],
            "documentation": {"readmeSource": "Docs/README.md", "changelogSource": "Docs/CHANGELOG.md"},
            "samples": samples,
        }

    def export(self, definition):
        config = self.root / "package.json"
        config.write_text(json.dumps(definition), encoding="utf-8")
        exporter.export_package(self.root, config)
        return self.root / definition["outputDirectory"]

    def test_sample_ships_under_samples_and_is_listed_in_the_manifest(self):
        sample = {"displayName": "Demo", "description": "A demo.", "path": "Samples~/Demo"}
        output = self.export(self.definition([sample]))

        self.assertTrue((output / "Samples~" / "Demo" / "Demo.asset").is_file())
        self.assertTrue((output / "Samples~" / "Demo" / "Demo.asset.meta").is_file())
        self.assertFalse((output / "Samples~.meta").exists())
        self.assertFalse((output / "Template" / "Examples" / "Demo").exists())
        manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
        self.assertEqual([sample], manifest["samples"])

    def test_samples_folder_without_a_sample_entry_is_refused(self):
        with self.assertRaisesRegex(exporter.ExportError, "no sample names it"):
            self.export(self.definition([]))

    def test_sample_path_outside_samples_is_refused(self):
        sample = {"displayName": "Demo", "description": "A demo.", "path": "Template"}
        with self.assertRaisesRegex(exporter.ExportError, "must be under Samples~/"):
            self.export(self.definition([sample]))

    def test_code_stays_in_the_package_and_content_ships_as_a_sample(self):
        source = self.root / "Assets" / "Template"
        (source / "Runtime" / "Screen.cs").write_text("class Screen {}", encoding="utf-8")
        (source / "Runtime" / "Screen.cs.meta").write_text("screen-script\n", encoding="utf-8")
        (source / "Runtime" / "Screen.prefab").write_text("prefab\n", encoding="utf-8")
        (source / "Runtime" / "Screen.prefab.meta").write_text("screen-prefab\n", encoding="utf-8")
        (source / "Editor").mkdir()
        (source / "Editor.meta").write_text("editor-folder\n", encoding="utf-8")
        (source / "Editor" / "Window.uss").write_text("x {}", encoding="utf-8")
        (source / "Editor" / "Window.uss.meta").write_text("window-style\n", encoding="utf-8")
        (source / "Configs").mkdir()
        (source / "Configs.meta").write_text("configs-folder\n", encoding="utf-8")
        (source / "Configs" / "Default.asset").write_text("config\n", encoding="utf-8")
        (source / "Configs" / "Default.asset.meta").write_text("default-config\n", encoding="utf-8")
        definition = self.definition([{"displayName": "Content", "description": "Scenes and configs.",
                                       "path": "Samples~/Content"}])
        definition["contentMappings"] = [
            dict(definition["contentMappings"][0], files="code", excludedDirectories=["Examples"]),
            {"sourceDirectory": "Assets/Template", "sourceDirectoryMeta": "Assets/Template.meta",
             "targetDirectory": "Samples~/Content", "files": "content", "excludedDirectories": ["Examples"]},
        ]

        output = self.export(definition)

        package = sorted(p.relative_to(output / "Template").as_posix() for p in (output / "Template").rglob("*"))
        self.assertEqual(["Editor", "Editor.meta", "Editor/Window.uss", "Editor/Window.uss.meta", "Runtime",
                          "Runtime.meta", "Runtime/Screen.cs", "Runtime/Screen.cs.meta", "Runtime/Template.asmdef",
                          "Runtime/Template.asmdef.meta"], package)
        sample = output / "Samples~" / "Content"
        content = sorted(p.relative_to(sample).as_posix() for p in sample.rglob("*") if p.is_file())
        self.assertEqual(["Configs/Default.asset", "Configs/Default.asset.meta", "Runtime/Screen.prefab",
                          "Runtime/Screen.prefab.meta"], content, "content keeps file GUIDs, not folder metas")
        self.assertNotEqual("template-folder\n", (output / "Samples~" / "Content.meta").read_text(encoding="utf-8"))

    def test_unknown_file_selection_is_refused(self):
        definition = self.definition([{"displayName": "Demo", "description": "A demo.", "path": "Samples~/Demo"}])
        definition["contentMappings"][0]["files"] = "art"
        with self.assertRaisesRegex(exporter.ExportError, "files must be one of"):
            self.export(definition)


if __name__ == "__main__":
    unittest.main()
