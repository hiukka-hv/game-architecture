import hashlib
import json
import sys
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import export_starter_archive as archive
import verify_starter_release as verification


class StarterArchiveTests(unittest.TestCase):
    def create_project(self, root):
        files = {
            "Assets/Game/Scenes/Bootstrap.unity": "starter",
            "Assets/Game/Scenes/Bootstrap.unity.meta": "guid: example",
            "Packages/manifest.json": "{}",
            "ProjectSettings/ProjectSettings.asset": "cloudProjectId: \n",
            ".gitignore": "/Library/\n",
            "Library/cache": "exclude",
            "Logs/editor.log": "exclude",
            "FoundationPackageBackups/old/package.json": "exclude",
        }
        for relative, content in files.items():
            path = root / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(content, encoding="utf-8")
        (root / "FoundationRelease.json").write_text(
            json.dumps({"packages": [], "sha256": {}}), encoding="utf-8")
        (root / "FoundationVerification.json").write_text(json.dumps({
            "status": "verified", "snapshot": verification.snapshot(root)}), encoding="utf-8")

    def test_unverified_and_stale_content_cannot_be_published(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.create_project(root)
            proof = root / "FoundationVerification.json"
            proof.unlink()
            with self.assertRaisesRegex(ValueError, "verify_starter_release"):
                archive.export(root, root / "unverified.zip")
            proof.write_text(json.dumps({"status": "verified", "snapshot": "stale"}))
            with self.assertRaisesRegex(ValueError, "stale"):
                archive.export(root, root / "stale.zip")

    def test_test_results_must_match_the_snapshot_and_exact_pass_count(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "result.xml"
            path.write_text('<test-run result="Passed" total="1" passed="1" failed="0">'
                            '<test-case result="Passed" fullname="' + verification.RELEASE_TEST + '"><properties>'
                            '<property name="FoundationSnapshot" value="expected"/>'
                            '</properties></test-case></test-run>')
            verification.validate_result(path, "expected")
            with self.assertRaisesRegex(ValueError, "snapshot"):
                verification.validate_result(path, "different")
            path.write_text('<test-run result="Passed" total="0" failed="0"/>')
            with self.assertRaisesRegex(ValueError, "exactly one"):
                verification.validate_result(path, "expected")

    def test_archive_is_repeatable_excludes_caches_and_verifies_hashes(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.create_project(root)
            first = archive.export(root, root / "first.zip")
            second = archive.export(root, root / "second.zip")
            self.assertEqual(first["sha256"], second["sha256"])
            with zipfile.ZipFile(root / "first.zip") as bundle:
                names = bundle.namelist()
                self.assertIn(".gitignore", names)
                self.assertFalse(any(name.startswith(("Library/", "Logs/", "FoundationPackageBackups/"))
                                     for name in names))
                hashes = json.loads(bundle.read("TemplateManifest.json"))["sha256"]
                for name, digest in hashes.items():
                    self.assertEqual(digest, hashlib.sha256(bundle.read(name)).hexdigest())

    def test_existing_output_is_not_overwritten(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.create_project(root)
            output = root / "existing.zip"
            output.write_bytes(b"preserve")
            with self.assertRaises(FileExistsError):
                archive.export(root, output)
            self.assertEqual(b"preserve", output.read_bytes())

    def test_linked_cloud_and_open_editor_are_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.create_project(root)
            settings = root / "ProjectSettings/ProjectSettings.asset"
            settings.write_text("cloudProjectId: product-id\n", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "cloud"):
                archive.collect(root)
            settings.write_text("cloudProjectId: \n", encoding="utf-8")
            (root / "Temp").mkdir()
            (root / "Temp/UnityLockfile").touch()
            with self.assertRaisesRegex(ValueError, "Close Unity"):
                archive.collect(root)

    def test_proof_packages_and_changed_package_bytes_are_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.create_project(root)
            release = root / "FoundationRelease.json"
            release.write_text(json.dumps({"packages": [
                {"name": "com.unityarchitect.distribution-probe"}], "sha256": {}}), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Proof"):
                archive.collect(root)
            release.write_text(json.dumps({"packages": [{"name": "com.unityarchitect.core"}],
                                           "sha256": {}}), encoding="utf-8")
            package = root / "Packages/com.unityarchitect.core"
            package.mkdir()
            (package / "package.json").write_text("{}", encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "Package changed"):
                archive.collect(root)
