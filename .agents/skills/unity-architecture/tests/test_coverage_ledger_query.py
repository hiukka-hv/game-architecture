from __future__ import annotations

import hashlib
import sys
import tempfile
import unittest
from pathlib import Path


SKILL_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SKILL_ROOT / "scripts"))

from query_coverage_ledger import (  # noqa: E402
    LedgerError,
    build_detail_result,
    build_list_result,
    build_summary_result,
    load_ledger,
    parse_ledger,
)


LEDGER = """# Module Public API Coverage Ledger

## Status Snapshot

### Foundation

- **Core — Runtime Verified**
  - Validation: Core passes.
  - Gap: No local gap.

### Reusable Modules

- **Audio — Evidence Mapping**
  - Verified contract: Audio behavior passes.
  - Gap: Device evidence remains pending.
- **Save — Inventory Pending**
  - Gap: Save evidence remains pending.

## Phase C0 Evidence Target

This content is outside the Status Snapshot.
"""


class CoverageLedgerQueryTests(unittest.TestCase):
    def test_summary_returns_aggregate_metadata_without_evidence_text(self) -> None:
        entries = parse_ledger(LEDGER)

        result = build_summary_result(entries, Path("ledger.md"), "fingerprint")

        self.assertEqual(3, result["totalEntries"])
        self.assertEqual(
            [
                {"name": "Foundation", "count": 1},
                {"name": "Reusable Modules", "count": 2},
            ],
            result["sections"],
        )
        self.assertNotIn("items", result)

    def test_list_filters_metadata_and_excludes_evidence_body(self) -> None:
        entries = parse_ledger(LEDGER)

        result = build_list_result(
            entries,
            Path("ledger.md"),
            "fingerprint",
            module="Aud",
            status="Mapping",
            section="Reusable",
            limit=10,
        )

        self.assertEqual(1, result["totalMatches"])
        self.assertEqual("Audio", result["entries"][0]["module"])
        self.assertEqual(["Verified contract", "Gap"], result["entries"][0]["topics"])
        self.assertNotIn("text", result["entries"][0])

    def test_list_requires_a_selector_and_enforces_hard_limit(self) -> None:
        entries = parse_ledger(LEDGER)

        with self.assertRaises(LedgerError):
            build_list_result(
                entries,
                Path("ledger.md"),
                "fingerprint",
                module=None,
                status=None,
                section=None,
                limit=10,
            )
        with self.assertRaises(LedgerError):
            build_list_result(
                entries,
                Path("ledger.md"),
                "fingerprint",
                module="Audio",
                status=None,
                section=None,
                limit=26,
            )

    def test_detail_requires_an_exact_module_and_returns_matching_item(self) -> None:
        entries = parse_ledger(LEDGER)

        with self.assertRaises(LedgerError):
            build_detail_result(
                entries,
                Path("ledger.md"),
                "fingerprint",
                module="Au",
                item_selector="Gap",
                limit=5,
                max_characters=1_000,
            )

        result = build_detail_result(
            entries,
            Path("ledger.md"),
            "fingerprint",
            module="Audio",
            item_selector="device",
            limit=5,
            max_characters=1_000,
        )

        self.assertEqual(1, result["totalMatches"])
        self.assertEqual("Gap", result["items"][0]["label"])
        self.assertIn("Device evidence", result["items"][0]["text"])

    def test_detail_reports_content_truncation(self) -> None:
        long_ledger = LEDGER.replace(
            "Device evidence remains pending.",
            "D" * 600,
        )
        entries = parse_ledger(long_ledger)

        result = build_detail_result(
            entries,
            Path("ledger.md"),
            "fingerprint",
            module="Audio",
            item_selector="Gap",
            limit=5,
            max_characters=256,
        )

        self.assertTrue(result["truncated"])
        self.assertTrue(result["items"][0]["contentTruncated"])
        self.assertLessEqual(result["characterCount"], 256)

    def test_parser_fails_closed_for_duplicate_or_unknown_status(self) -> None:
        duplicate = LEDGER.replace(
            "## Phase C0 Evidence Target",
            "- **audio — Evidence Mapping**\n"
            "  - Gap: Duplicate entry.\n\n"
            "## Phase C0 Evidence Target",
        )
        unknown = LEDGER.replace("Inventory Pending", "Nearly Done")

        with self.assertRaises(LedgerError):
            parse_ledger(duplicate)
        with self.assertRaises(LedgerError):
            parse_ledger(unknown)

    def test_loading_is_read_only_and_hashes_the_exact_source(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "ledger.md"
            path.write_text(LEDGER, encoding="utf-8", newline="\n")
            before = path.read_bytes()

            entries, fingerprint = load_ledger(path)

            after = path.read_bytes()

        self.assertEqual(3, len(entries))
        self.assertEqual(before, after)
        self.assertEqual(hashlib.sha256(before).hexdigest(), fingerprint)


if __name__ == "__main__":
    unittest.main()
