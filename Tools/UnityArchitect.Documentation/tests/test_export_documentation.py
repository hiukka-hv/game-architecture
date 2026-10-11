from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).resolve().parents[1] / "export_documentation.py"
SPEC = importlib.util.spec_from_file_location("ua_documentation_exporter", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
EXPORTER = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = EXPORTER
SPEC.loader.exec_module(EXPORTER)


class DocumentationExporterTests(unittest.TestCase):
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
