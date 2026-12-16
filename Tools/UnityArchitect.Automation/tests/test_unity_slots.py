import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT_DIRECTORY = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SCRIPT_DIRECTORY))
SPEC = importlib.util.spec_from_file_location("unity_slots", SCRIPT_DIRECTORY / "unity_slots.py")
SLOTS = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(SLOTS)


class UnitySlotsTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.project = self.root / "project"
        for name in ("Assets", "Packages", "ProjectSettings", "LocalPackages"):
            (self.project / name).mkdir(parents=True)
        (self.project / "Assets" / "Marker.cs").write_text("// keep", encoding="utf-8")
        (self.project / "Packages" / "manifest.json").write_text(json.dumps({"dependencies": {
            "a": "file:../LocalPackages/a.tgz",
            "b": "1.0.0",
        }}), encoding="utf-8")

    def tearDown(self):
        self.temporary.cleanup()

    def test_linked_folders_adds_local_package_folders(self):
        self.assertEqual(
            SLOTS.linked_folders(self.project),
            ["Assets", "Packages", "ProjectSettings", "LocalPackages"])

    def test_validate_session_rejects_path_characters(self):
        with self.assertRaises(SLOTS.SlotError):
            SLOTS.validate_session("../escape")
        self.assertEqual(SLOTS.validate_session("fix-shop_2"), "fix-shop_2")

    def test_pool_prefers_own_slot_then_new_then_least_recent(self):
        pool = SLOTS.SlotPool(self.root / "slots", 3, process_alive=lambda pid: False)
        self.write_state(pool, 1, "other", "2026-12-16T02:00:00Z")
        self.write_state(pool, 2, "mine", "2026-12-16T01:00:00Z")
        self.assertEqual(pool.candidates("mine"), [2, 3, 1])
        self.assertEqual(pool.candidates("new"), [3, 2, 1])

    def test_pool_skips_slot_locked_by_live_process(self):
        pool = SLOTS.SlotPool(self.root / "slots", 1, process_alive=lambda pid: True)
        self.assertTrue(pool.try_lock(1, "first"))
        self.assertIsNone(pool.acquire("second", 0, monotonic=lambda: 0.0, sleep=lambda _: None))

    def test_pool_reclaims_lock_of_exited_process(self):
        pool = SLOTS.SlotPool(self.root / "slots", 1, process_alive=lambda pid: False)
        self.assertTrue(pool.try_lock(1, "first"))
        self.assertEqual(pool.acquire("second", 0, monotonic=lambda: 0.0, sleep=lambda _: None), 1)

    def test_point_slot_links_worktree_and_falls_back_to_project(self):
        worktree = self.root / "worktree"
        for name in ("Assets", "Packages", "ProjectSettings"):
            (worktree / name).mkdir(parents=True)
        (worktree / "Packages" / "manifest.json").write_text(
            (self.project / "Packages" / "manifest.json").read_text(encoding="utf-8"), encoding="utf-8")
        slot = self.root / "slot"
        slot.mkdir()

        SLOTS.point_slot(slot, worktree, self.project)

        self.assertTrue(SLOTS.is_link(slot / "Assets"))
        self.assertEqual((slot / "Assets").resolve(), (worktree / "Assets").resolve())
        self.assertEqual((slot / "LocalPackages").resolve(), (self.project / "LocalPackages").resolve())

    def test_release_removes_links_without_touching_linked_code(self):
        slots_root = self.root / "slots"
        pool = SLOTS.SlotPool(slots_root, 1, process_alive=lambda pid: False)
        slot = pool.slot_path(1)
        slot.mkdir(parents=True)
        (slot / "Library").mkdir()
        read_only = slot / "Library" / "cached.txt"
        read_only.write_text("x", encoding="utf-8")
        read_only.chmod(0o444)
        SLOTS.point_slot(slot, self.project, self.project)
        self.write_state(pool, 1, "mine", "2026-12-16T00:00:00Z", worktree=self.project)
        arguments = SLOTS.build_parser().parse_args(
            ["--slots-root", str(slots_root), "--max-slots", "1", "release", "--session", "mine"])

        result, exit_code = SLOTS.command_release(arguments, self.project)

        self.assertEqual(exit_code, 0, result)
        self.assertFalse(slot.exists())
        self.assertTrue((self.project / "Assets" / "Marker.cs").is_file())

    def test_read_test_results_reports_failures(self):
        xml = self.root / "results.xml"
        xml.write_text(
            '<test-run total="2" passed="1" failed="1" skipped="0" inconclusive="0">'
            '<test-case fullname="A.Pass" result="Passed"/>'
            '<test-case fullname="A.Fail" result="Failed"><failure><message>boom</message></failure></test-case>'
            '</test-run>', encoding="utf-8")

        result = SLOTS.read_test_results(xml, self.root / "missing.log")

        self.assertEqual(result["status"], "failed")
        self.assertEqual(result["testFailures"], [{"name": "A.Fail", "message": "boom"}])

    def test_read_test_results_without_xml_reports_compiler_errors(self):
        log = self.root / "unity.log"
        log.write_text("Assets/A.cs(1,1): error CS1002: ; expected\n", encoding="utf-8")

        result = SLOTS.read_test_results(self.root / "missing.xml", log)

        self.assertEqual(result["status"], "rejected")
        self.assertEqual(len(result["compilerDiagnostics"]), 1)

    @staticmethod
    def write_state(pool, index, session, last_used, worktree=None):
        slot = pool.slot_path(index)
        slot.mkdir(parents=True, exist_ok=True)
        (slot / "slot.json").write_text(json.dumps({
            "session": session,
            "lastUsedUtc": last_used,
            "worktree": str(worktree or slot),
        }), encoding="utf-8")


if __name__ == "__main__":
    unittest.main()
