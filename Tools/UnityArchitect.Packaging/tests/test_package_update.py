import json
import sys
import tempfile
import unittest
import subprocess
import shutil
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import export_local_packages as exporter
import scaffold_module as scaffold
import update_foundation_packages as updater
import package_update_transaction as transaction


class PackageUpdateTests(unittest.TestCase):
    def test_interruption_after_old_package_move_is_recoverable(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            before = updater.file_hashes(consumer, "Packages")
            original = Path.rename
            target = consumer / "Packages/com.unityarchitect.inventory"
            def interrupt_after_move(path, destination):
                result = original(path, destination)
                if path == target:
                    raise KeyboardInterrupt()
                return result
            with patch.object(Path, "rename", interrupt_after_move):
                with self.assertRaises(KeyboardInterrupt):
                    updater.update(source, consumer, ["inventory"], True)
            transaction.recover(consumer)
            self.assertEqual(before, updater.file_hashes(consumer, "Packages"))

    def test_interruption_between_manifest_and_release_is_recoverable(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            before = updater.file_hashes(consumer, "Packages")
            release = (consumer / "FoundationRelease.json").read_bytes()
            original = exporter.atomic_write
            def interrupt_release(path, content):
                if path.name == "FoundationRelease.json":
                    raise KeyboardInterrupt()
                return original(path, content)
            with patch("update_foundation_packages.exporter.atomic_write", interrupt_release):
                with self.assertRaises(KeyboardInterrupt):
                    updater.update(source, consumer, ["inventory"], True)
            transaction.recover(consumer)
            self.assertEqual(before, updater.file_hashes(consumer, "Packages"))
            self.assertEqual(release, (consumer / "FoundationRelease.json").read_bytes())

    def test_real_git_clone_preserves_hashes_with_autocrlf_and_can_update(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory).resolve()
            source, consumer = self.setup_consumer(root)
            template = Path(__file__).resolve().parents[1] / "Starter/.gitattributes"
            shutil.copy2(template, consumer / ".gitattributes")
            def git(*args, cwd=consumer):
                subprocess.run(["git", *args], cwd=cwd, check=True, capture_output=True)
            git("init", "-q")
            git("config", "core.autocrlf", "true")
            git("add", ".")
            git("-c", "user.name=Packaging Test", "-c", "user.email=test@example.invalid",
                "commit", "-qm", "fixture")
            clone = root / "ClonedConsumer"
            git("clone", "-q", "-c", "core.autocrlf=true", str(consumer), str(clone), cwd=root)
            self.assertEqual(updater.file_hashes(consumer, "Packages/com.unityarchitect.inventory"),
                             updater.file_hashes(clone, "Packages/com.unityarchitect.inventory"))
            self.assertEqual("installed", updater.update(source, clone, ["inventory"], True)["status"])

    def test_hard_process_exit_is_recoverable(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            before = updater.file_hashes(consumer, "Packages")
            code = ("import os,sys; from pathlib import Path; "
                    "sys.path.insert(0,sys.argv[1]); import update_foundation_packages as u; "
                    "u.exporter.atomic_write=lambda *args: os._exit(71); "
                    "u.update(Path(sys.argv[2]),Path(sys.argv[3]),['inventory'],True)")
            result = subprocess.run([sys.executable, "-B", "-c", code,
                                     str(Path(__file__).resolve().parents[1]), str(source), str(consumer)])
            self.assertEqual(71, result.returncode)
            self.assertEqual(1, transaction.recover(consumer)["transactions"])
            self.assertEqual(before, updater.file_hashes(consumer, "Packages"))

    def test_interrupted_publication_recovers_packages_and_lockfile(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            lock = consumer / "Packages/packages-lock.json"
            lock.write_text('{"dependencies":{}}')
            before = updater.file_hashes(consumer, "Packages")
            release = (consumer / "FoundationRelease.json").read_bytes()
            with patch("update_foundation_packages.exporter.atomic_write", side_effect=KeyboardInterrupt):
                with self.assertRaises(KeyboardInterrupt):
                    updater.update(source, consumer, ["inventory"], True)
            self.assertEqual(1, len(transaction.pending(consumer)))
            with self.assertRaisesRegex(ValueError, "Incomplete"):
                updater.update(source, consumer, ["inventory"])
            self.assertEqual(1, transaction.recover(consumer)["transactions"])
            self.assertEqual(before, updater.file_hashes(consumer, "Packages"))
            self.assertEqual(release, (consumer / "FoundationRelease.json").read_bytes())
            self.assertEqual(0, transaction.recover(consumer)["transactions"])

    def test_recovery_refuses_to_overwrite_post_interruption_edits(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            with patch("update_foundation_packages.exporter.atomic_write", side_effect=KeyboardInterrupt):
                with self.assertRaises(KeyboardInterrupt):
                    updater.update(source, consumer, ["inventory"], True)
            edited = consumer / "Packages/com.unityarchitect.inventory/README.md"
            edited.write_text("keep my repair")
            with self.assertRaisesRegex(ValueError, "edited after interruption"):
                transaction.recover(consumer)
            self.assertEqual("keep my repair", edited.read_text())

    def test_concurrent_operation_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            with transaction.operation_lock(consumer):
                with self.assertRaisesRegex(ValueError, "active"):
                    updater.update(source, consumer, ["inventory"], True)

    def test_downgrade_is_rejected_before_writes(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            updater.update(source, consumer, ["inventory"], True)
            config = source / "Tools/UnityArchitect.Packaging/packages/inventory.json"
            data = exporter.read_json(config)
            data["version"] = "0.1.0-beta.1"
            config.write_text(json.dumps(data))
            before = updater.file_hashes(consumer, "")
            with self.assertRaisesRegex(ValueError, "downgrade"):
                updater.update(source, consumer, ["inventory"], True)
            self.assertEqual(before, updater.file_hashes(consumer, ""))

    def test_unchanged_consumer_requirement_is_checked(self):
        with tempfile.TemporaryDirectory() as directory:
            source, consumer = self.setup_consumer(Path(directory).resolve())
            other = consumer / "Packages/com.unityarchitect.other"
            other.mkdir()
            (other / "package.json").write_text(json.dumps({
                "name": "com.unityarchitect.other", "version": "0.1.0-beta.1",
                "dependencies": {"com.unityarchitect.inventory": "0.1.0-beta.3"}}))
            before = updater.file_hashes(consumer, "")
            with self.assertRaisesRegex(ValueError, "Dependency conflict.*other"):
                updater.update(source, consumer, ["inventory"], True)
            self.assertEqual(before, updater.file_hashes(consumer, ""))

    def test_final_graph_cycle_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            with self.assertRaisesRegex(ValueError, "cycle"):
                updater.validate_consumer_graph(root, [
                    {"name": "com.unityarchitect.a", "version": "0.1.0-beta.1",
                     "dependencies": {"com.unityarchitect.b": "0.1.0-beta.1"}},
                    {"name": "com.unityarchitect.b", "version": "0.1.0-beta.1",
                     "dependencies": {"com.unityarchitect.a": "0.1.0-beta.1"}},
                ], {"dependencies": {}})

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
