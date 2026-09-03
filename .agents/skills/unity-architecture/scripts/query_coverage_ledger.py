from __future__ import annotations

import argparse
import hashlib
import json
import sys
from collections import Counter
from pathlib import Path
from typing import Any


DEFAULT_LEDGER = (
    Path(__file__).resolve().parents[4]
    / ".agents"
    / "knowledge"
    / "module-public-api-coverage-ledger.md"
)
ENTRY_PREFIX = "- **"
ENTRY_SEPARATOR = " — "
ENTRY_SUFFIX = "**"
MAX_LIST_RESULTS = 25
MAX_DETAIL_RESULTS = 10
MAX_DETAIL_CHARACTERS = 16_000
MAX_TOPICS_PER_ENTRY = 20
MAX_TOPIC_CHARACTERS = 160
VALID_STATUSES = (
    "Inventory Pending",
    "Evidence Mapping",
    "Runtime Verified",
    "Integration Complete / Device Pending",
    "Not Covered",
)


class LedgerError(ValueError):
    pass


def _parse_entry_heading(line: str) -> tuple[str, str] | None:
    if not line.startswith(ENTRY_PREFIX) or not line.endswith(ENTRY_SUFFIX):
        return None

    value = line[len(ENTRY_PREFIX) : -len(ENTRY_SUFFIX)]
    if ENTRY_SEPARATOR not in value:
        return None

    module, status = value.rsplit(ENTRY_SEPARATOR, 1)
    module = module.strip()
    status = status.strip()
    if not module or not status:
        raise LedgerError(f"Invalid module heading: {line}")
    return module, status


def _item_label(text: str) -> str:
    first_line = text.splitlines()[0].strip()
    label = first_line.split(":", 1)[0].strip()
    if len(label) <= MAX_TOPIC_CHARACTERS:
        return label
    return label[: MAX_TOPIC_CHARACTERS - 1] + "…"


def parse_ledger(text: str) -> list[dict[str, Any]]:
    entries: list[dict[str, Any]] = []
    current_entry: dict[str, Any] | None = None
    current_item: dict[str, Any] | None = None
    section: str | None = None
    in_status_snapshot = False

    def finish_item() -> None:
        nonlocal current_item
        if current_entry is None or current_item is None:
            return

        while current_item["lines"] and not current_item["lines"][-1][1].strip():
            current_item["lines"].pop()
        if not current_item["lines"]:
            raise LedgerError(
                f"Empty evidence item in module {current_entry['module']}."
            )

        item_text = "\n".join(value for _, value in current_item["lines"])
        current_entry["items"].append(
            {
                "label": _item_label(item_text),
                "lineStart": current_item["lines"][0][0],
                "lineEnd": current_item["lines"][-1][0],
                "text": item_text,
            }
        )
        current_item = None

    def finish_entry() -> None:
        nonlocal current_entry
        finish_item()
        if current_entry is None:
            return
        if not current_entry["items"]:
            raise LedgerError(
                f"Module {current_entry['module']} has no evidence items."
            )
        current_entry["lineEnd"] = current_entry["items"][-1]["lineEnd"]
        entries.append(current_entry)
        current_entry = None

    for line_number, line in enumerate(text.splitlines(), start=1):
        if line == "## Status Snapshot":
            finish_entry()
            in_status_snapshot = True
            section = None
            continue

        if in_status_snapshot and line.startswith("## "):
            finish_entry()
            in_status_snapshot = False
            section = None
            continue

        if not in_status_snapshot:
            continue

        if line.startswith("### "):
            finish_entry()
            section = line[4:].strip()
            if not section:
                raise LedgerError(f"Empty ledger section at line {line_number}.")
            continue

        heading = _parse_entry_heading(line)
        if heading is not None:
            finish_entry()
            if section is None:
                raise LedgerError(
                    f"Module entry appears before a section at line {line_number}."
                )
            module, status = heading
            if status not in VALID_STATUSES:
                raise LedgerError(
                    f"Module {module} uses unknown status {status!r}."
                )
            current_entry = {
                "module": module,
                "status": status,
                "section": section,
                "lineStart": line_number,
                "items": [],
            }
            continue

        if current_entry is None:
            if line.strip():
                raise LedgerError(
                    f"Unexpected content in Status Snapshot at line {line_number}."
                )
            continue

        if line.startswith("  - "):
            finish_item()
            current_item = {"lines": [(line_number, line[4:])]}
            continue

        if not line.strip():
            if current_item is not None:
                current_item["lines"].append((line_number, ""))
            continue

        if current_item is None or not line.startswith("    "):
            raise LedgerError(
                f"Malformed evidence content for {current_entry['module']} "
                f"at line {line_number}."
            )
        current_item["lines"].append((line_number, line[4:]))

    finish_entry()

    if not entries:
        raise LedgerError("The ledger has no Status Snapshot module entries.")

    duplicates = [
        module
        for module, count in Counter(entry["module"].casefold() for entry in entries).items()
        if count > 1
    ]
    if duplicates:
        raise LedgerError(
            "Duplicate module entries: " + ", ".join(sorted(duplicates)) + "."
        )
    return entries


def load_ledger(path: Path) -> tuple[list[dict[str, Any]], str]:
    source = path.read_bytes()
    text = source.decode("utf-8")
    return parse_ledger(text), hashlib.sha256(source).hexdigest()


def _source_name(path: Path) -> str:
    resolved = path.resolve()
    try:
        return resolved.relative_to(Path.cwd().resolve()).as_posix()
    except ValueError:
        return resolved.as_posix()


def _base_result(path: Path, fingerprint: str, command: str) -> dict[str, Any]:
    return {
        "schemaVersion": 1,
        "source": _source_name(path),
        "sourceSha256": fingerprint,
        "command": command,
    }


def _entry_metadata(entry: dict[str, Any]) -> dict[str, Any]:
    topics = [item["label"] for item in entry["items"]]
    return {
        "module": entry["module"],
        "status": entry["status"],
        "section": entry["section"],
        "lineStart": entry["lineStart"],
        "lineEnd": entry["lineEnd"],
        "itemCount": len(entry["items"]),
        "topics": topics[:MAX_TOPICS_PER_ENTRY],
        "topicsTruncated": len(topics) > MAX_TOPICS_PER_ENTRY,
    }


def build_summary_result(
    entries: list[dict[str, Any]],
    path: Path,
    fingerprint: str,
) -> dict[str, Any]:
    result = _base_result(path, fingerprint, "summary")
    section_counts = Counter(entry["section"] for entry in entries)
    status_counts = Counter(entry["status"] for entry in entries)
    result.update(
        {
            "totalEntries": len(entries),
            "sections": [
                {"name": section, "count": count}
                for section, count in section_counts.items()
            ],
            "statuses": [
                {"name": status, "count": status_counts.get(status, 0)}
                for status in VALID_STATUSES
                if status_counts.get(status, 0) > 0
            ],
        }
    )
    return result


def _contains(value: str, selector: str | None) -> bool:
    return selector is None or selector.casefold() in value.casefold()


def build_list_result(
    entries: list[dict[str, Any]],
    path: Path,
    fingerprint: str,
    module: str | None,
    status: str | None,
    section: str | None,
    limit: int,
) -> dict[str, Any]:
    if not any((module, status, section)):
        raise LedgerError("The list command requires at least one selector.")
    if limit < 1 or limit > MAX_LIST_RESULTS:
        raise LedgerError(f"List limit must be between 1 and {MAX_LIST_RESULTS}.")

    matches = [
        entry
        for entry in entries
        if _contains(entry["module"], module)
        and _contains(entry["status"], status)
        and _contains(entry["section"], section)
    ]
    result = _base_result(path, fingerprint, "list")
    result.update(
        {
            "selectors": {
                "module": module,
                "status": status,
                "section": section,
            },
            "totalMatches": len(matches),
            "returned": min(len(matches), limit),
            "truncated": len(matches) > limit,
            "entries": [_entry_metadata(entry) for entry in matches[:limit]],
        }
    )
    return result


def build_detail_result(
    entries: list[dict[str, Any]],
    path: Path,
    fingerprint: str,
    module: str,
    item_selector: str,
    limit: int,
    max_characters: int,
) -> dict[str, Any]:
    if limit < 1 or limit > MAX_DETAIL_RESULTS:
        raise LedgerError(
            f"Detail limit must be between 1 and {MAX_DETAIL_RESULTS}."
        )
    if max_characters < 256 or max_characters > MAX_DETAIL_CHARACTERS:
        raise LedgerError(
            "Detail character limit must be between 256 and "
            f"{MAX_DETAIL_CHARACTERS}."
        )

    exact_matches = [
        entry for entry in entries if entry["module"].casefold() == module.casefold()
    ]
    if len(exact_matches) != 1:
        candidates = [
            entry["module"]
            for entry in entries
            if module.casefold() in entry["module"].casefold()
        ][:MAX_LIST_RESULTS]
        suffix = f" Candidates: {', '.join(candidates)}." if candidates else ""
        raise LedgerError(f"Detail requires one exact module name.{suffix}")

    entry = exact_matches[0]
    matches = [
        item
        for item in entry["items"]
        if item_selector.casefold() in item["text"].casefold()
    ]
    returned_items: list[dict[str, Any]] = []
    used_characters = 0
    content_truncated = False
    for item in matches[:limit]:
        remaining = max_characters - used_characters
        if remaining <= 0:
            content_truncated = True
            break
        text = item["text"]
        item_truncated = len(text) > remaining
        if item_truncated:
            text = text[: max(0, remaining - 1)] + "…"
            content_truncated = True
        returned_items.append(
            {
                "label": item["label"],
                "lineStart": item["lineStart"],
                "lineEnd": item["lineEnd"],
                "text": text,
                "contentTruncated": item_truncated,
            }
        )
        used_characters += len(text)
        if item_truncated:
            break

    result = _base_result(path, fingerprint, "detail")
    result.update(
        {
            "module": _entry_metadata(entry),
            "itemSelector": item_selector,
            "totalMatches": len(matches),
            "returned": len(returned_items),
            "truncated": len(matches) > len(returned_items) or content_truncated,
            "characterCount": used_characters,
            "items": returned_items,
        }
    )
    return result


def _add_output_arguments(parser: argparse.ArgumentParser) -> None:
    parser.add_argument(
        "--compact",
        action="store_true",
        help="Emit compact JSON.",
    )


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Query the public API coverage ledger without loading it in full."
    )
    parser.add_argument(
        "--ledger",
        type=Path,
        default=DEFAULT_LEDGER,
        help="Ledger Markdown path.",
    )
    commands = parser.add_subparsers(dest="command", required=True)

    summary = commands.add_parser("summary", help="Return aggregate metadata only.")
    _add_output_arguments(summary)

    list_command = commands.add_parser(
        "list",
        help="List bounded module metadata using at least one selector.",
    )
    list_command.add_argument("--module")
    list_command.add_argument("--status")
    list_command.add_argument("--section")
    list_command.add_argument("--limit", type=int, default=10)
    _add_output_arguments(list_command)

    detail = commands.add_parser(
        "detail",
        help="Return bounded evidence items for one exact module.",
    )
    detail.add_argument("--module", required=True)
    detail.add_argument("--item", required=True, dest="item_selector")
    detail.add_argument("--limit", type=int, default=5)
    detail.add_argument("--max-characters", type=int, default=8_000)
    _add_output_arguments(detail)
    return parser


def main(argv: list[str] | None = None) -> int:
    args = build_parser().parse_args(argv)
    try:
        entries, fingerprint = load_ledger(args.ledger)
        if args.command == "summary":
            result = build_summary_result(entries, args.ledger, fingerprint)
        elif args.command == "list":
            result = build_list_result(
                entries,
                args.ledger,
                fingerprint,
                args.module,
                args.status,
                args.section,
                args.limit,
            )
        else:
            result = build_detail_result(
                entries,
                args.ledger,
                fingerprint,
                args.module,
                args.item_selector,
                args.limit,
                args.max_characters,
            )
    except (LedgerError, OSError, UnicodeError) as error:
        print(
            json.dumps(
                {"schemaVersion": 1, "status": "error", "message": str(error)},
                separators=(",", ":"),
            ),
            file=sys.stderr,
        )
        return 2

    print(
        json.dumps(
            result,
            indent=None if args.compact else 2,
            separators=(",", ":") if args.compact else None,
            ensure_ascii=False,
        )
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
