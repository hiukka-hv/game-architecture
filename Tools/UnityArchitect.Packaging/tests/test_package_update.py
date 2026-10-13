import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import export_local_packages as exporter
import scaffold_module as scaffold
import update_foundation_packages as updater


class PackageUpdateTests(unittest.TestCase):
    def setup_consumer(self, root):
        source = root / "Source"
        consumer = root / "Consumer"
        scaffold.create(source, scaffold.build_plan("Inventory"))
        config = source / "Tools/UnityArchitect.Packaging/packages/inventory.json"
        exported = exporter.export_package(source, config)
        import shutil
        shutil.copytree(exported["output"], consumer / "Packages/com.unityarchitect.inventory")
        (consumer / "Packages/manifest.json").write_text('{"dependencies":{}}')
        release = {"packages": [{"name": exported["package"], "version": exported["version"]}],
                   "sha256": updater.file_hashes(consumer, "Packages/com.unityarchitect.inventory")}
        (consumer / "FoundationRelease.json").write_text(json.dumps(release))
        (consumer / "Assets/Game").mkdir(parents=True)
        (consumer / "Assets/Game/Owned.txt").write_text("game-owned")
        data = json.loads(config.read_text())
        data["version"] = "0.1.0-beta.2"
        config.write_text(json.dumps(data))
        return source, consumer

    def test_upgrade_retains_game_content_and_recoverable_old_package(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            before = (consumer / "FoundationRelease.json").read_bytes()
            preview = updater.update(source, consumer, ["inventory"])
            self.assertEqual("preview", preview["status"])
            self.assertEqual(before, (consumer / "FoundationRelease.json").read_bytes())
            result = updater.update(source, consumer, ["inventory"], True)
            self.assertEqual("installed", result["status"])
            self.assertEqual("game-owned", (consumer / "Assets/Game/Owned.txt").read_text())
            current = exporter.read_json(consumer / "Packages/com.unityarchitect.inventory/package.json")
            previous = exporter.read_json(Path(result["backup"]) / "com.unityarchitect.inventory/package.json")
            self.assertEqual("0.1.0-beta.2", current["version"])
            self.assertEqual("0.1.0-beta.1", previous["version"])

    def test_modified_package_is_not_overwritten(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            path = consumer / "Packages/com.unityarchitect.inventory/README.md"
            path.write_text("user edit")
            with self.assertRaises(ValueError):
                updater.update(source, consumer, ["inventory"], True)
            self.assertEqual("user edit", path.read_text())
            self.assertFalse((consumer / "FoundationPackageBackups").exists())

    def test_open_consumer_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            (consumer / "Temp").mkdir()
            (consumer / "Temp/UnityLockfile").touch()
            with self.assertRaises(ValueError):
                updater.update(source, consumer, ["inventory"], True)

    def test_manifest_failure_restores_package_and_release(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            before = updater.file_hashes(consumer, "Packages")
            release = (consumer / "FoundationRelease.json").read_bytes()
            with patch("update_foundation_packages.exporter.atomic_write", side_effect=OSError("write failed")):
                with self.assertRaises(OSError):
                    updater.update(source, consumer, ["inventory"], True)
            self.assertEqual(before, updater.file_hashes(consumer, "Packages"))
            self.assertEqual(release, (consumer / "FoundationRelease.json").read_bytes())
