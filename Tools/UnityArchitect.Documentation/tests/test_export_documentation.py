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
