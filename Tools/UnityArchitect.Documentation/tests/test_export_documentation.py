from __future__ import annotations

import importlib.util
import io
import json
import sys
import tempfile
import unittest
from contextlib import redirect_stderr
from pathlib import Path
from unittest.mock import patch


SCRIPT = Path(__file__).resolve().parents[1] / "export_documentation.py"
SPEC = importlib.util.spec_from_file_location("ua_documentation_exporter", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
EXPORTER = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = EXPORTER
SPEC.loader.exec_module(EXPORTER)


class DocumentationExporterTests(unittest.TestCase):
    def write_stamp(self, root: Path) -> Path:
        stamp = root / EXPORTER.SOURCE_STAMP_PATH
        stamp.parent.mkdir(parents=True, exist_ok=True)
        stamp.write_text(json.dumps(EXPORTER.source_input_stamp(root)), encoding="utf-8")
        return stamp

    def test_authored_documentation_drift_fails_without_demanding_unity_refresh(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.write_stamp(root)
            (root / "README.md").write_text("New navigation", encoding="utf-8")
            errors = EXPORTER.check_source_inputs(root)
            self.assertEqual(1, len(errors))
            self.assertIn("Authored documentation changed", errors[0])
            self.assertIn("alone does not require Unity refresh", errors[0])

    def test_each_input_group_detects_add_edit_and_delete(self) -> None:
        cases = (
            ("Assets/Game/Example.cs", "Technical inputs changed"),
            ("Assets/Game/Example.asmdef", "Technical inputs changed"),
            ("Assets/Game/Example.asset", "Technical inputs changed"),
            ("Tools/UnityArchitect.Packaging/packages/example.json", "Technical inputs changed"),
            ("Assets/Game/README.md", "Authored documentation changed"),
            (str(EXPORTER.LEDGER_PATH), "Evidence records changed"),
            (str(EXPORTER.INVENTORY_PATH), "Evidence records changed"),
            (str(EXPORTER.CANDIDATES_PATH), "Evidence records changed"),
            ("Tools/UnityArchitect.Documentation/example.py", "tooling changed"),
        )
        for relative, message in cases:
            with self.subTest(path=relative), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                source = root / relative
                source.parent.mkdir(parents=True, exist_ok=True)
                stamp = self.write_stamp(root)
                source.write_text("original", encoding="utf-8")
                self.assertTrue(any(message in item for item in EXPORTER.check_source_inputs(root)))
                self.write_stamp(root)
                source.write_text("edited", encoding="utf-8")
                before = stamp.read_bytes()
                self.assertTrue(any(message in item for item in EXPORTER.check_source_inputs(root)))
                self.assertEqual(before, stamp.read_bytes())
                self.write_stamp(root)
                source.unlink()
                self.assertTrue(any(message in item for item in EXPORTER.check_source_inputs(root)))

    def test_mixed_changes_do_not_hide_technical_or_output_drift(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.write_stamp(root)
            (root / "README.md").write_text("docs", encoding="utf-8")
            source = root / "Assets/Game/Example.cs"
            source.parent.mkdir(parents=True)
            source.write_text("code", encoding="utf-8")
            (root / EXPORTER.OUTPUT_ROOT / "README.md").write_text("edited", encoding="utf-8")
            errors = EXPORTER.check_source_inputs(root)
            self.assertEqual(3, len(errors))
            self.assertTrue(any("Technical inputs changed" in item for item in errors))
            self.assertTrue(any("Authored documentation changed" in item for item in errors))
            self.assertTrue(any("Generated pages changed" in item for item in errors))

    def test_generated_page_add_edit_delete_remains_a_failing_gate(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            self.write_stamp(root)
            page = root / EXPORTER.OUTPUT_ROOT / "Example.md"
            page.write_text("original", encoding="utf-8")
            self.assertTrue(EXPORTER.check_source_inputs(root))
            self.write_stamp(root)
            page.write_text("edited", encoding="utf-8")
            self.assertTrue(EXPORTER.check_source_inputs(root))
            self.write_stamp(root)
            page.unlink()
            self.assertTrue(EXPORTER.check_source_inputs(root))

    def test_legacy_unknown_and_malformed_stamps_fail_without_rewriting(self) -> None:
        cases = ({"schemaVersion": 1}, {"schemaVersion": 999},
                 {"schemaVersion": 2, "inputs": []}, {"schemaVersion": 2, "inputs": {}})
        for value in cases:
            with self.subTest(stamp=value), tempfile.TemporaryDirectory() as directory:
                root = Path(directory)
                stamp = self.write_stamp(root)
                stamp.write_text(json.dumps(value), encoding="utf-8")
                before = stamp.read_bytes()
                self.assertTrue(EXPORTER.check_source_inputs(root))
                self.assertEqual(before, stamp.read_bytes())

    def test_documentation_regeneration_cannot_bypass_evidence_failure(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            stamp = self.write_stamp(root)
            before = stamp.read_bytes()
            (root / "README.md").write_text("changed", encoding="utf-8")
            with patch.object(EXPORTER, "load_evidence", side_effect=EXPORTER.ExportError("stale evidence")):
                with patch.object(EXPORTER, "write_documents") as writer, redirect_stderr(io.StringIO()):
                    self.assertEqual(2, EXPORTER.main(["--project-root", str(root)]))
                    writer.assert_not_called()
            self.assertEqual(before, stamp.read_bytes())

    def test_source_stamp_detects_add_edit_delete_without_library(self) -> None:
        import json
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "Assets/Game/Example.cs"
            source.parent.mkdir(parents=True)
            stamp = root / EXPORTER.SOURCE_STAMP_PATH
            stamp.parent.mkdir(parents=True)
            self.assertTrue(EXPORTER.check_source_inputs(root))
            stamp.write_text(json.dumps(EXPORTER.source_input_stamp(root)))
            self.assertEqual([], EXPORTER.check_source_inputs(root))
            source.write_text("original")
            self.assertTrue(EXPORTER.check_source_inputs(root))
            stamp.write_text(json.dumps(EXPORTER.source_input_stamp(root)))
            source.write_text("edited")
            self.assertTrue(EXPORTER.check_source_inputs(root))
            stamp.write_text(json.dumps(EXPORTER.source_input_stamp(root)))
            source.unlink()
            self.assertTrue(EXPORTER.check_source_inputs(root))

    def test_source_gate_detects_edited_generated_page(self) -> None:
        import json
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            stamp = root / EXPORTER.SOURCE_STAMP_PATH
            stamp.parent.mkdir(parents=True)
            page = stamp.parent / "README.md"
            page.write_text("generated")
            stamp.write_text(json.dumps(EXPORTER.source_input_stamp(root)))
            self.assertEqual([], EXPORTER.check_source_inputs(root))
            page.write_text("manual edit")
            self.assertTrue(EXPORTER.check_source_inputs(root))

    def test_current_module_readmes_are_mapped(self) -> None:
        for owner in ("Authentication", "PlayerProgress", "Optimization"):
            self.assertIn(owner, EXPORTER.OWNER_READMES)
            self.assertTrue((SCRIPT.parents[2] / EXPORTER.OWNER_READMES[owner]).is_file())

    def test_slug_normalizes_stable_document_ids(self) -> None:
        self.assertEqual("ui-navigation", EXPORTER.slug("UI Navigation"))
        self.assertEqual("application-shell", EXPORTER.slug(" ApplicationShell "))

    def test_first_paragraph_skips_headings_lists_and_fences(self) -> None:
        source = """# Module

- setup item

```text
ignored block
```

This is the first useful module overview paragraph.
"""
        self.assertEqual(
            "This is the first useful module overview paragraph.",
            EXPORTER.first_paragraph(source),
        )

    def test_ledger_status_parser_normalizes_known_owner_aliases(self) -> None:
        ledger = """- **Remote Config — Evidence Mapping**
- **Application shell — Runtime Verified**
"""
        self.assertEqual(
            {
                "RemoteConfig": "Evidence Mapping",
                "ApplicationShell": "Runtime Verified",
            },
            EXPORTER.ledger_statuses(ledger),
        )

    def test_output_fingerprint_is_order_independent(self) -> None:
        first = {Path("B.md"): "b", Path("A.md"): "a"}
        second = {Path("A.md"): "a", Path("B.md"): "b"}
        self.assertEqual(
            EXPORTER.output_fingerprint(first),
            EXPORTER.output_fingerprint(second),
        )

    def test_check_reports_missing_expected_document(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            errors = EXPORTER.check_documents(
                Path(directory),
                {Path("README.md"): "expected"},
            )
        self.assertEqual(
            ["Missing generated document: README.md"],
            errors,
        )


if __name__ == "__main__":
    unittest.main()
