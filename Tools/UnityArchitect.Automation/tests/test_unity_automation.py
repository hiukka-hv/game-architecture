import importlib.util
import json
import tempfile
import unittest
from pathlib import Path
from unittest import mock


SCRIPT_PATH = (
    Path(__file__).resolve().parents[1] / "unity_automation.py"
)
SPEC = importlib.util.spec_from_file_location(
    "unity_automation",
    SCRIPT_PATH,
)
AUTOMATION = importlib.util.module_from_spec(SPEC)
assert SPEC.loader is not None
SPEC.loader.exec_module(AUTOMATION)


class UnityAutomationTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        (self.root / "Assets").mkdir()

    def tearDown(self):
        self.temporary.cleanup()

    def test_aggregate_source_hash_matches_csharp_vector(self):
        entries = [
            {
                "path": "Assets/B.cs",
                "exists": False,
                "sha256": "",
            },
            {
                "path": "Assets/A.cs",
                "exists": True,
                "sha256": "a" * 64,
            },
        ]

        result = AUTOMATION.aggregate_source_hash(entries)

        self.assertEqual(
            "843a745d669992397f89c75997a8918c0382f306"
            "83a998264faf1e65a17231d0",
            result,
        )

    def test_build_source_entries_hashes_existing_and_missing_files(self):
        source = self.root / "Assets" / "Current.cs"
        source.write_text("current\n", encoding="utf-8")

        entries = AUTOMATION.build_source_entries(
            self.root,
            ["Assets/Current.cs", "Assets/Deleted.cs"],
        )

        self.assertEqual(
            ["Assets/Current.cs", "Assets/Deleted.cs"],
            [entry["path"] for entry in entries],
        )
        self.assertTrue(entries[0]["exists"])
        self.assertEqual(64, len(entries[0]["sha256"]))
        self.assertFalse(entries[1]["exists"])
        self.assertEqual("", entries[1]["sha256"])

    def test_build_source_entries_rejects_project_escape(self):
        with self.assertRaises(AUTOMATION.AutomationInputError):
            AUTOMATION.build_source_entries(
                self.root,
                ["../Outside.cs"],
            )

    def test_terminal_result_matches_rejects_stale_token(self):
        request = self._request()
        result = {
            "schemaVersion": 1,
            "token": "f" * 32,
            "operation": request["operation"],
            "sourceHash": request["sourceHash"],
            "status": "passed",
        }

        self.assertFalse(
            AUTOMATION.terminal_result_matches(result, request)
        )

    def test_build_request_uses_unity_test_runner_by_default(self):
        request = self._request()

        self.assertEqual(
            AUTOMATION.DEFAULT_TEST_RUNNER,
            request["testRunner"],
        )

    def test_build_request_nunit_contract_requires_exact_fixture(self):
        entries = [
            {
                "path": "Assets/Example.cs",
                "exists": False,
                "sha256": "",
            }
        ]

        with self.assertRaises(AUTOMATION.AutomationInputError):
            AUTOMATION.build_request(
                "test",
                entries,
                ["Tests"],
                [],
                5,
                test_runner=AUTOMATION.NUNIT_CONTRACT_RUNNER,
            )

    def test_build_request_compile_rejects_nunit_contract_runner(self):
        entries = [
            {
                "path": "Assets/Example.cs",
                "exists": False,
                "sha256": "",
            }
        ]

        with self.assertRaises(AUTOMATION.AutomationInputError):
            AUTOMATION.build_request(
                "compile",
                entries,
                ["Tests"],
                [],
                5,
                test_runner=AUTOMATION.NUNIT_CONTRACT_RUNNER,
            )

    def test_build_request_command_carries_name_and_arguments(self):
        request = AUTOMATION.build_request(
            "command",
            self._entries(),
            ["Tests"],
            [],
            5,
            command_name="prefab.render",
            command_arguments={"prefab": "Assets/Example.prefab"},
        )

        self.assertEqual("prefab.render", request["commandName"])
        self.assertEqual({"prefab": "Assets/Example.prefab"}, json.loads(request["commandArguments"]))
        self.assertEqual("", request["testMode"])

    def test_build_request_command_rejects_bad_names_and_tests(self):
        for name, tests in (("", []), ("Prefab.Render", []), ("prefab..render", []), ("prefab.render", ["A"])):
            with self.subTest(name=name), self.assertRaises(AUTOMATION.AutomationInputError):
                AUTOMATION.build_request("command", self._entries(), ["Tests"], tests, 5, command_name=name)

    def test_build_request_only_commands_name_a_command(self):
        with self.assertRaises(AUTOMATION.AutomationInputError):
            AUTOMATION.build_request("compile", self._entries(), ["Tests"], [], 5, command_name="prefab.render")

    def test_summarize_result_parses_command_output(self):
        summary = AUTOMATION.summarize_result(
            {"status": "passed", "commandName": "prefab.check", "commandOutput": '{"findings": []}'}
        )

        self.assertEqual({"findings": []}, summary["commandOutput"])

    def test_read_command_arguments_accepts_inline_json_and_rejects_lists(self):
        self.assertEqual({"a": 1}, AUTOMATION.read_command_arguments('{"a": 1}'))
        with self.assertRaises(AUTOMATION.AutomationInputError):
            AUTOMATION.read_command_arguments("[1]")

    @staticmethod
    def _entries():
        return [{"path": "Assets/Example.cs", "exists": False, "sha256": ""}]

    def test_summarize_result_keeps_freshness_and_omits_full_discovery(self):
        result = {
            "schemaVersion": 1,
            "token": "0123456789abcdef0123456789abcdef",
            "operation": "test",
            "sourceHash": "a" * 64,
            "status": "passed",
            "reason": "Focused tests passed.",
            "requiredAssemblies": ["Tests"],
            "discoveredAssemblies": ["Runtime", "Tests"],
            "compilerErrorCount": 0,
            "compilerWarningCount": 0,
            "compilerDiagnostics": [],
            "testCount": 2,
            "passedCount": 2,
            "testFailures": [],
        }

        summary = AUTOMATION.summarize_result(result)

        self.assertEqual("passed", summary["status"])
        self.assertEqual(result["token"], summary["token"])
        self.assertEqual(result["sourceHash"], summary["sourceHash"])
        self.assertEqual(2, summary["discoveredAssemblyCount"])
        self.assertTrue(summary["requiredAssembliesVerified"])
        self.assertNotIn("discoveredAssemblies", summary)
        self.assertNotIn("compilerDiagnostics", summary)
        self.assertNotIn("testFailures", summary)

    def test_summarize_result_reports_missing_required_assemblies(self):
        summary = AUTOMATION.summarize_result(
            {
                "status": "failed",
                "requiredAssemblies": ["Runtime", "Tests"],
                "discoveredAssemblies": ["Runtime"],
            }
        )

        self.assertFalse(summary["requiredAssembliesVerified"])
        self.assertEqual(["Tests"], summary["missingAssemblies"])

    def test_request_and_wait_accepts_only_matching_terminal_result(self):
        request = self._request()
        result_path = self.root / AUTOMATION.RESULT_RELATIVE_PATH
        clock = mock.Mock(side_effect=[0.0, 0.0, 0.1])

        def write_matching_result(_duration):
            AUTOMATION.write_json_atomic(
                result_path,
                {
                    "schemaVersion": 1,
                    "token": request["token"],
                    "operation": request["operation"],
                    "sourceHash": request["sourceHash"],
                    "status": "passed",
                },
            )

        result, exit_code = AUTOMATION.request_and_wait(
            self.root,
            request,
            5,
            monotonic=clock,
            sleep=write_matching_result,
        )

        self.assertEqual(0, exit_code)
        self.assertEqual("passed", result["status"])

    def test_request_and_wait_when_request_exists_returns_busy(self):
        request_path = self.root / AUTOMATION.REQUEST_RELATIVE_PATH
        request_path.parent.mkdir(parents=True)
        request_path.write_text("{}\n", encoding="utf-8")

        result, exit_code = AUTOMATION.request_and_wait(
            self.root,
            self._request(),
            5,
        )

        self.assertEqual(2, exit_code)
        self.assertEqual("busy", result["status"])

    def test_write_json_atomic_leaves_no_temporary_file(self):
        path = self.root / AUTOMATION.REQUEST_RELATIVE_PATH

        AUTOMATION.write_json_atomic(path, {"value": 1})

        self.assertEqual(
            {"value": 1},
            json.loads(path.read_text(encoding="utf-8")),
        )
        self.assertEqual(
            [],
            list(path.parent.glob(".request.json.*.tmp")),
        )

    def _request(self):
        entries = [
            {
                "path": "Assets/Example.cs",
                "exists": False,
                "sha256": "",
            }
        ]
        return AUTOMATION.build_request(
            "compile",
            entries,
            ["Tests"],
            [],
            5,
            token="0123456789abcdef0123456789abcdef",
            requested_utc="2026-08-22T00:00:00.000000Z",
        )

    def test_live_tickets_drops_tickets_of_exited_processes(self):
        queue = self.root / "queue"
        queue.mkdir()
        (queue / "1.json").write_text(json.dumps({"pid": 11}), encoding="utf-8")
        (queue / "2.json").write_text(json.dumps({"pid": 22}), encoding="utf-8")

        tickets = AUTOMATION.live_tickets(queue, process_alive=lambda pid: pid == 22)

        self.assertEqual([ticket.name for ticket in tickets], ["2.json"])
        self.assertFalse((queue / "1.json").exists())

    def test_wait_for_turn_waits_behind_earlier_ticket(self):
        queue = self.root / AUTOMATION.QUEUE_RELATIVE_PATH
        queue.mkdir(parents=True)
        (queue / "1.json").write_text(json.dumps({"pid": 11}), encoding="utf-8")
        mine = queue / "2.json"
        mine.write_text(json.dumps({"pid": 22}), encoding="utf-8")
        clock = iter(range(100))

        turn = AUTOMATION.wait_for_turn(
            self.root, mine, 3,
            monotonic=lambda: float(next(clock)),
            sleep=lambda _: None,
            process_alive=lambda pid: True)

        self.assertFalse(turn)

    def test_wait_for_turn_waits_while_editor_holds_a_request(self):
        queue = self.root / AUTOMATION.QUEUE_RELATIVE_PATH
        queue.mkdir(parents=True)
        mine = queue / "1.json"
        mine.write_text(json.dumps({"pid": 11}), encoding="utf-8")
        active = self.root / AUTOMATION.ACTIVE_RELATIVE_PATH
        active.write_text("{}", encoding="utf-8")
        clock = iter(range(100))

        def sleep(_):
            active.unlink(missing_ok=True)

        turn = AUTOMATION.wait_for_turn(
            self.root, mine, 10,
            monotonic=lambda: float(next(clock)),
            sleep=sleep,
            process_alive=lambda pid: True)

        self.assertTrue(turn)


if __name__ == "__main__":
    unittest.main()
