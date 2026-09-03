#!/usr/bin/env python3
"""Index and validate project-local Codex governance without writing files."""

from __future__ import annotations

import argparse
import json
import os
import re
import sys
import tomllib
import unicodedata
from datetime import date
from pathlib import Path
from typing import Any, Dict, Iterable, List, Mapping, Optional


SCHEMA_VERSION = 1
EXCLUDED_ROOTS = {
    ".git",
    "Build",
    "Builds",
    "Library",
    "Logs",
    "Temp",
    "obj",
}
MARKDOWN_LINK_PATTERN = re.compile(r"\[[^\]]+\]\(([^)]+)\)")
FRONTMATTER_PATTERN = re.compile(r"\A---\r?\n(.*?)\r?\n---\r?\n", re.DOTALL)
HEADING_PATTERN = re.compile(r"^#\s+(.+?)\s*$", re.MULTILINE)
SECTION_HEADING_PATTERN = re.compile(r"^(#{2,6})\s+(.+?)\s*$")
DEPENDENCY_PATTERN = re.compile(
    r"Keep (?:the )?dependency direction:[\s\S]{0,180}?`([^`]+)`",
    re.IGNORECASE,
)
TRIGGER_SECTION_NAMES = {
    "applicability",
    "invocation",
    "trigger",
    "triggers",
    "when it applies",
    "when to load",
    "when to use",
}
SCOPE_PATTERN = re.compile(r"These rules apply[^.]*\.", re.IGNORECASE)
KNOWLEDGE_REQUIRED_METADATA = (
    "knowledgeType",
    "topics",
    "scope",
    "claimState",
    "confidence",
    "verifiedAt",
    "evidence",
    "freshness",
    "invalidatedBy",
)
KNOWLEDGE_TYPES = {
    "project-fact",
    "reusable-pattern",
    "decision",
    "investigation",
    "standard",
    "plan",
    "checkpoint",
    "archived",
}
KNOWLEDGE_CLAIM_STATES = {
    "verified",
    "approved",
    "hypothesis",
    "mixed",
    "superseded",
    "archived",
}
KNOWLEDGE_CONFIDENCE = {"high", "medium", "low"}
KNOWLEDGE_FRESHNESS = {
    "source-bound",
    "version-bound",
    "date-bound",
    "device-bound",
    "policy-bound",
    "manual",
}
KNOWLEDGE_QUERY_LIMIT = 6
KNOWLEDGE_QUERY_MAXIMUM = 12
KNOWLEDGE_STOP_WORDS = {
    "a",
    "an",
    "and",
    "cua",
    "cho",
    "for",
    "in",
    "la",
    "of",
    "project",
    "the",
    "to",
    "trong",
    "va",
    "ve",
    "with",
}
CURRENT_FACT_TERMS = {"current", "latest", "newest", "recent", "today"}


class GovernanceError(ValueError):
    """Raised for invalid validator input or configuration."""


def default_project_root() -> Path:
    return Path(__file__).resolve().parents[4]


def _relative(path: Path, project_root: Path) -> str:
    return path.relative_to(project_root).as_posix()


def _read_text(path: Path) -> str:
    try:
        return path.read_text(encoding="utf-8-sig")
    except OSError as error:
        raise GovernanceError(f"Cannot read '{path}': {error}") from error


def _frontmatter(text: str) -> Dict[str, str]:
    match = FRONTMATTER_PATTERN.match(text)
    if match is None:
        return {}

    values: Dict[str, str] = {}
    for line in match.group(1).splitlines():
        if ":" not in line or line[:1].isspace():
            continue
        key, value = line.split(":", 1)
        values[key.strip()] = value.strip().strip('"\'')
    return values


def _first_heading(text: str) -> str:
    match = HEADING_PATTERN.search(text)
    return match.group(1).strip() if match is not None else ""


def _paragraphs(text: str) -> Iterable[str]:
    body = FRONTMATTER_PATTERN.sub("", text, count=1)
    for value in re.split(r"\r?\n\s*\r?\n", body):
        paragraph = " ".join(line.strip() for line in value.splitlines()).strip()
        if not paragraph or paragraph.startswith("#") or paragraph.startswith("```"):
            continue
        if paragraph.startswith(("- ", "1. ", "| ")):
            continue
        yield paragraph


def _description(text: str, metadata: Mapping[str, str]) -> str:
    if metadata.get("description"):
        return metadata["description"]
    return next(iter(_paragraphs(text)), "")


def _section_trigger(text: str) -> str:
    lines = FRONTMATTER_PATTERN.sub("", text, count=1).splitlines()
    collecting = False
    values: List[str] = []
    for line in lines:
        heading = SECTION_HEADING_PATTERN.match(line)
        if heading is not None:
            if collecting:
                break
            normalized = re.sub(r"\s+", " ", heading.group(2)).strip().casefold()
            collecting = normalized in TRIGGER_SECTION_NAMES
            continue
        if not collecting:
            continue
        stripped = line.strip()
        if not stripped:
            if values:
                break
            continue
        stripped = re.sub(r"^(?:[-*+]\s+|\d+[.)]\s+)", "", stripped)
        values.append(stripped)
    return " ".join(values)


def _trigger(
    text: str,
    metadata: Mapping[str, str],
    kind: str,
    relative_path: str,
) -> str:
    declared = metadata.get("trigger")
    if declared:
        return declared

    if kind == "skill" and metadata.get("description"):
        return metadata["description"]

    if kind == "agent-rules":
        preamble = FRONTMATTER_PATTERN.sub("", text, count=1)[:2000]
        scope = SCOPE_PATTERN.search(preamble)
        if scope is not None:
            return " ".join(scope.group(0).split())
        parent = Path(relative_path).parent.as_posix()
        if parent == ".":
            return (
                "Applies to the entire repository; the nearest nested AGENTS.md "
                "owns local conventions."
            )
        return (
            f"Applies to files under '{parent}/'; the nearest nested AGENTS.md "
            "owns local conventions."
        )

    section_trigger = _section_trigger(text)
    if section_trigger:
        return section_trigger

    return "Load only when explicitly referenced by governing instructions or the current task."


def _references(text: str) -> List[str]:
    values: List[str] = []
    for match in MARKDOWN_LINK_PATTERN.finditer(text):
        target = match.group(1).split("#", 1)[0].strip()
        if target and not target.startswith(("http://", "https://", "mailto:")):
            values.append(target)
    return list(dict.fromkeys(values))


def _kind(path: Path, project_root: Path) -> str:
    relative = _relative(path, project_root)
    if path.name == "AGENTS.md":
        return "agent-rules"
    if path.name == "SKILL.md":
        return "skill"
    if "/references/" in f"/{relative}":
        return "skill-reference"
    if relative.startswith(".agents/knowledge/"):
        return "knowledge" if path.suffix.lower() == ".md" else "evidence-data"
    if relative == ".agents/agent-orchestration.json":
        return "routing-policy"
    if relative == ".agents/unity-architecture.json":
        return "architecture-profile"
    if relative.startswith(".codex/"):
        return "codex-config"
    return "governance"


def _split_metadata_list(value: str) -> List[str]:
    return [item.strip() for item in value.split(",") if item.strip()]


def _knowledge_metadata(metadata: Mapping[str, str], name: str) -> Dict[str, Any]:
    present = [key for key in KNOWLEDGE_REQUIRED_METADATA if metadata.get(key)]
    missing = [key for key in KNOWLEDGE_REQUIRED_METADATA if not metadata.get(key)]
    if not present:
        return {
            "metadataState": "legacy",
            "authority": "navigation-only",
            "freshnessState": "unknown",
            "inactive": "(Archived)" in name,
        }

    claim_state = metadata.get("claimState", "").casefold()
    inactive = claim_state in {"archived", "superseded"} or "(Archived)" in name
    complete = not missing
    navigation_only = not complete or inactive or claim_state in {"hypothesis", "mixed"}
    return {
        "metadataState": "complete" if complete else "partial",
        "knowledgeType": metadata.get("knowledgeType", ""),
        "topics": _split_metadata_list(metadata.get("topics", "")),
        "scope": metadata.get("scope", ""),
        "claimState": metadata.get("claimState", ""),
        "confidence": metadata.get("confidence", ""),
        "verifiedAt": metadata.get("verifiedAt", ""),
        "evidence": metadata.get("evidence", ""),
        "freshness": metadata.get("freshness", ""),
        "invalidatedBy": metadata.get("invalidatedBy", ""),
        "missingMetadata": missing,
        "authority": "navigation-only" if navigation_only else "supporting-evidence",
        "freshnessState": "inactive" if inactive else "requires-reconciliation",
        "inactive": inactive,
    }


def _normalize_search_text(value: str) -> str:
    decomposed = unicodedata.normalize("NFKD", value)
    ascii_text = "".join(character for character in decomposed if not unicodedata.combining(character))
    split_identifiers = re.sub(r"(?<=[a-z0-9])(?=[A-Z])", " ", ascii_text)
    return " ".join(re.findall(r"[a-z0-9]+", split_identifiers.casefold()))


def _knowledge_query_terms(query: str) -> List[str]:
    return list(
        dict.fromkeys(
            term
            for term in _normalize_search_text(query).split()
            if len(term) > 1 and term not in KNOWLEDGE_STOP_WORDS
        )
    )


def query_knowledge(
    index: Mapping[str, Any],
    query: str,
    maximum: int = KNOWLEDGE_QUERY_LIMIT,
    include_inactive: bool = False,
) -> Dict[str, Any]:
    if not query.strip():
        raise GovernanceError("Knowledge query must not be empty.")
    if maximum < 1 or maximum > KNOWLEDGE_QUERY_MAXIMUM:
        raise GovernanceError(
            f"--max-results must be between 1 and {KNOWLEDGE_QUERY_MAXIMUM}."
        )

    terms = _knowledge_query_terms(query)
    if not terms:
        raise GovernanceError("Knowledge query has no distinctive searchable terms.")

    current_fact_requested = bool(CURRENT_FACT_TERMS.intersection(terms))
    ranked: List[tuple[int, str, Dict[str, Any], List[str]]] = []
    corpus_matches: set[str] = set()
    for item in index["items"]:
        if item["kind"] != "knowledge":
            continue
        knowledge = dict(item.get("knowledge", {}))
        if knowledge.get("inactive") and not include_inactive:
            continue

        fields = {
            "name": _normalize_search_text(item["name"]),
            "description": _normalize_search_text(item["description"]),
            "trigger": _normalize_search_text(item["trigger"]),
            "topics": _normalize_search_text(" ".join(knowledge.get("topics", []))),
            "scope": _normalize_search_text(str(knowledge.get("scope", ""))),
            "type": _normalize_search_text(str(knowledge.get("knowledgeType", ""))),
        }
        field_tokens = {key: set(value.split()) for key, value in fields.items()}
        score = 0
        matched: List[str] = []
        weights = {
            "topics": 8,
            "name": 6,
            "trigger": 4,
            "description": 3,
            "scope": 2,
            "type": 2,
        }
        for term in terms:
            term_score = sum(
                weight for field, weight in weights.items() if term in field_tokens[field]
            )
            if term_score:
                matched.append(term)
                corpus_matches.add(term)
                score += term_score
        if not score:
            continue

        if (
            current_fact_requested
            and knowledge.get("freshness") == "date-bound"
        ):
            knowledge["authority"] = "navigation-only"
            knowledge["freshnessState"] = "requires-external-refresh"

        ranked.append((score, item["path"], knowledge, matched))

    ranked.sort(key=lambda value: (-value[0], value[1]))
    results = []
    items_by_path = {item["path"]: item for item in index["items"]}
    for score, path, knowledge, matched in ranked[:maximum]:
        item = items_by_path[path]
        results.append(
            {
                "path": path,
                "name": item["name"],
                "description": item["description"],
                "trigger": item["trigger"],
                "knowledge": knowledge,
                "score": score,
                "matchedTerms": matched,
                "approxTokens": item["approxTokens"],
            }
        )

    return {
        "schemaVersion": SCHEMA_VERSION,
        "request": query,
        "searchTerms": terms,
        "unmatchedTerms": [term for term in terms if term not in corpus_matches],
        "limits": {"maximum": maximum, "returned": len(results)},
        "items": results,
        "limitations": [
            "Results are navigation or supporting evidence, never mutation authority.",
            "Current repository, configuration, generated, live, or device evidence "
            "outranks stored knowledge.",
            "Open only the smallest relevant record set and reconcile its freshness "
            "before using a claim.",
        ],
    }


def discover_governance_files(project_root: Path) -> List[Path]:
    paths: List[Path] = []
    for current, directories, files in os.walk(project_root, topdown=True):
        directories[:] = [
            directory for directory in directories if directory not in EXCLUDED_ROOTS
        ]
        if "AGENTS.md" in files:
            paths.append(Path(current) / "AGENTS.md")

    patterns = (
        ".agents/agent-orchestration.json",
        ".agents/unity-architecture.json",
        ".agents/skills/*/SKILL.md",
        ".agents/skills/*/references/*.md",
        ".agents/knowledge/*.md",
        ".agents/knowledge/*.json",
        ".codex/*.toml",
        ".codex/environments/*.toml",
    )
    for pattern in patterns:
        paths.extend(path for path in project_root.glob(pattern) if path.is_file())
    return sorted(set(paths), key=lambda item: _relative(item, project_root))


def build_index(project_root: Path) -> Dict[str, Any]:
    items: List[Dict[str, Any]] = []
    for path in discover_governance_files(project_root):
        size = path.stat().st_size
        text = _read_text(path) if path.suffix.lower() == ".md" else ""
        metadata = _frontmatter(text) if text else {}
        name = metadata.get("name") or _first_heading(text) or path.stem
        description = _description(text, metadata) if text else "Machine-readable configuration or evidence."
        relative = _relative(path, project_root)
        kind = _kind(path, project_root)
        item: Dict[str, Any] = {
                "path": relative,
                "kind": kind,
                "name": name,
                "description": description,
                "trigger": (
                    _trigger(text, metadata, kind, relative)
                    if text
                    else "Loaded by its owning tool."
                ),
                "responsibility": _first_heading(text) or name,
                "references": _references(text) if text else [],
                "bytes": size,
                "approxTokens": (size + 3) // 4,
            }
        if kind == "knowledge":
            item["knowledge"] = _knowledge_metadata(metadata, name)
        items.append(item)

    return {
        "schemaVersion": SCHEMA_VERSION,
        "projectRoot": project_root.as_posix(),
        "items": items,
        "summary": {
            "files": len(items),
            "bytes": sum(item["bytes"] for item in items),
            "approxTokens": sum(item["approxTokens"] for item in items),
        },
    }


def _message(
    severity: str,
    code: str,
    path: str,
    detail: str,
) -> Dict[str, str]:
    return {
        "severity": severity,
        "code": code,
        "path": path,
        "detail": detail,
    }


def _check_structured_files(project_root: Path) -> List[Dict[str, str]]:
    messages: List[Dict[str, str]] = []
    for path in discover_governance_files(project_root):
        relative = _relative(path, project_root)
        try:
            if path.suffix.lower() == ".json":
                json.loads(_read_text(path))
            elif path.suffix.lower() == ".toml":
                tomllib.loads(_read_text(path))
        except (json.JSONDecodeError, tomllib.TOMLDecodeError) as error:
            messages.append(_message("error", "INVALID_STRUCTURED_FILE", relative, str(error)))
    return messages


def _check_markdown_links(project_root: Path) -> List[Dict[str, str]]:
    messages: List[Dict[str, str]] = []
    for path in discover_governance_files(project_root):
        if path.suffix.lower() != ".md":
            continue
        relative = _relative(path, project_root)
        for target in _references(_read_text(path)):
            target_path = (path.parent / target).resolve()
            try:
                target_path.relative_to(project_root.resolve())
            except ValueError:
                messages.append(
                    _message("error", "REFERENCE_ESCAPES_PROJECT", relative, target)
                )
                continue
            if not target_path.exists():
                messages.append(_message("error", "MISSING_REFERENCE", relative, target))
    return messages


def _check_skill_metadata(project_root: Path) -> List[Dict[str, str]]:
    messages: List[Dict[str, str]] = []
    for path in project_root.glob(".agents/skills/*/SKILL.md"):
        relative = _relative(path, project_root)
        metadata = _frontmatter(_read_text(path))
        missing = [key for key in ("name", "description") if not metadata.get(key)]
        if missing:
            messages.append(
                _message(
                    "error",
                    "INVALID_SKILL_METADATA",
                    relative,
                    f"Missing: {', '.join(missing)}",
                )
            )
    return messages


def _check_knowledge_metadata(project_root: Path) -> List[Dict[str, str]]:
    messages: List[Dict[str, str]] = []
    legacy_count = 0
    for path in project_root.glob(".agents/knowledge/*.md"):
        text = _read_text(path)
        metadata = _frontmatter(text)
        present = [key for key in KNOWLEDGE_REQUIRED_METADATA if metadata.get(key)]
        if not present:
            legacy_count += 1
            continue

        relative = _relative(path, project_root)
        missing = [key for key in KNOWLEDGE_REQUIRED_METADATA if not metadata.get(key)]
        if missing:
            messages.append(
                _message(
                    "error",
                    "INCOMPLETE_KNOWLEDGE_METADATA",
                    relative,
                    f"Missing: {', '.join(missing)}",
                )
            )
            continue

        enum_fields = (
            ("knowledgeType", KNOWLEDGE_TYPES),
            ("claimState", KNOWLEDGE_CLAIM_STATES),
            ("confidence", KNOWLEDGE_CONFIDENCE),
            ("freshness", KNOWLEDGE_FRESHNESS),
        )
        for field, allowed in enum_fields:
            value = metadata[field].casefold()
            if value not in allowed:
                messages.append(
                    _message(
                        "error",
                        "INVALID_KNOWLEDGE_METADATA",
                        relative,
                        f"{field}='{metadata[field]}' is not one of {sorted(allowed)}.",
                    )
                )

        if not _split_metadata_list(metadata["topics"]):
            messages.append(
                _message(
                    "error",
                    "INVALID_KNOWLEDGE_METADATA",
                    relative,
                    "topics must contain at least one value.",
                )
            )
        try:
            date.fromisoformat(metadata["verifiedAt"])
        except ValueError:
            messages.append(
                _message(
                    "error",
                    "INVALID_KNOWLEDGE_METADATA",
                    relative,
                    "verifiedAt must use YYYY-MM-DD.",
                )
            )

        claim_state = metadata["claimState"].casefold()
        has_hypotheses = re.search(
            r"^##\s+Hypotheses\s*$", text, re.IGNORECASE | re.MULTILINE
        ) is not None
        if claim_state in {"hypothesis", "mixed"} and not has_hypotheses:
            messages.append(
                _message(
                    "error",
                    "KNOWLEDGE_HYPOTHESIS_NOT_SEPARATED",
                    relative,
                    "hypothesis or mixed records require a dedicated '## Hypotheses' section.",
                )
            )
        elif has_hypotheses and claim_state not in {"hypothesis", "mixed"}:
            messages.append(
                _message(
                    "error",
                    "KNOWLEDGE_CLAIM_STATE_MISMATCH",
                    relative,
                    "records with a '## Hypotheses' section require hypothesis or mixed claimState.",
                )
            )

    if legacy_count:
        messages.append(
            _message(
                "info",
                "LEGACY_KNOWLEDGE_METADATA",
                ".agents/knowledge",
                f"{legacy_count} records have no structured knowledge metadata and remain navigation-only.",
            )
        )
    return messages


def _check_archived_agent_references(project_root: Path) -> List[Dict[str, str]]:
    messages: List[Dict[str, str]] = []
    archived: set[Path] = set()
    for path in project_root.glob(".agents/knowledge/*.md"):
        if "(Archived)" in _first_heading(_read_text(path)):
            archived.add(path.resolve())

    for path in (
        item
        for item in discover_governance_files(project_root)
        if item.name == "AGENTS.md"
    ):
        text = _read_text(path)
        relative = _relative(path, project_root)
        for target in _references(text):
            resolved = (path.parent / target).resolve()
            if resolved not in archived:
                continue
            surrounding = text[max(0, text.find(target) - 180) : text.find(target) + 240]
            if not re.search(r"explicit|only when|resume|histor", surrounding, re.IGNORECASE):
                messages.append(
                    _message(
                        "error",
                        "ARCHIVED_REFERENCE_MARKED_CURRENT",
                        relative,
                        target,
                    )
                )
    return messages


def _check_dependency_direction(project_root: Path) -> List[Dict[str, str]]:
    root_path = project_root / "AGENTS.md"
    authoring_path = (
        project_root
        / ".agents/skills/unity-architecture/references/unity-authoring-conventions.md"
    )
    if not root_path.is_file() or not authoring_path.is_file():
        return []

    root_match = DEPENDENCY_PATTERN.search(_read_text(root_path))
    authoring_match = DEPENDENCY_PATTERN.search(_read_text(authoring_path))
    if root_match is None or authoring_match is None:
        return [
            _message(
                "error",
                "DEPENDENCY_DIRECTION_MISSING",
                "AGENTS.md",
                "Root and authoring standards must declare the dependency direction.",
            )
        ]
    normalize = lambda value: re.sub(r"\s+", "", value)
    if normalize(root_match.group(1)) == normalize(authoring_match.group(1)):
        return []
    return [
        _message(
            "error",
            "DEPENDENCY_DIRECTION_DRIFT",
            _relative(authoring_path, project_root),
            f"Root='{root_match.group(1)}'; authoring='{authoring_match.group(1)}'",
        )
    ]


def _check_unity_observation_policy(project_root: Path) -> List[Dict[str, str]]:
    config_path = project_root / ".agents/agent-orchestration.json"
    if not config_path.is_file():
        return []
    config = json.loads(_read_text(config_path))
    action = config.get("actions", {}).get("unityObservation")
    if not isinstance(action, dict):
        return [
            _message(
                "error",
                "UNITY_OBSERVATION_APPROVAL_MISSING",
                _relative(config_path, project_root),
                "Routing policy must model explicit Unity observation authorization.",
            )
        ]
    if action.get("requiresExactChanges") is not False:
        return [
            _message(
                "error",
                "UNITY_OBSERVATION_APPROVAL_INVALID",
                _relative(config_path, project_root),
                "Unity observation authorization must not require an exact mutation list.",
            )
        ]
    return []


def _context_messages(index: Mapping[str, Any]) -> List[Dict[str, str]]:
    messages: List[Dict[str, str]] = []
    for item in index["items"]:
        if item["kind"] in {"agent-rules", "skill", "skill-reference"} and item["approxTokens"] > 5000:
            messages.append(
                _message(
                    "warning",
                    "HIGH_CONTEXT_INSTRUCTION",
                    item["path"],
                    f"Approximately {item['approxTokens']} tokens.",
                )
            )
        if item["kind"] == "evidence-data" and item["approxTokens"] > 25000:
            messages.append(
                _message(
                    "info",
                    "QUERY_ONLY_EVIDENCE",
                    item["path"],
                    f"Approximately {item['approxTokens']} tokens; use a bounded query.",
                )
            )
    return messages


def validate(project_root: Path) -> Dict[str, Any]:
    index = build_index(project_root)
    messages: List[Dict[str, str]] = []
    messages.extend(_check_structured_files(project_root))
    messages.extend(_check_markdown_links(project_root))
    messages.extend(_check_skill_metadata(project_root))
    messages.extend(_check_knowledge_metadata(project_root))
    messages.extend(_check_archived_agent_references(project_root))
    messages.extend(_check_dependency_direction(project_root))
    messages.extend(_check_unity_observation_policy(project_root))
    messages.extend(_context_messages(index))
    errors = sum(message["severity"] == "error" for message in messages)
    warnings = sum(message["severity"] == "warning" for message in messages)
    return {
        "schemaVersion": SCHEMA_VERSION,
        "status": "error" if errors else "warning" if warnings else "ok",
        "summary": {
            "files": index["summary"]["files"],
            "errors": errors,
            "warnings": warnings,
            "info": sum(message["severity"] == "info" for message in messages),
        },
        "messages": messages,
    }


def create_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Index, query, or validate project-local Codex governance."
    )
    parser.add_argument("command", choices=("index", "knowledge", "check"))
    parser.add_argument("query", nargs="?")
    parser.add_argument("--project-root", type=Path, default=default_project_root())
    parser.add_argument("--max-results", type=int, default=KNOWLEDGE_QUERY_LIMIT)
    parser.add_argument("--include-inactive", action="store_true")
    parser.add_argument("--compact", action="store_true")
    return parser


def main(argv: Optional[List[str]] = None) -> int:
    args = create_parser().parse_args(argv)
    project_root = args.project_root.resolve()
    try:
        if args.command == "index":
            result = build_index(project_root)
        elif args.command == "knowledge":
            result = query_knowledge(
                build_index(project_root),
                args.query or "",
                args.max_results,
                args.include_inactive,
            )
        else:
            result = validate(project_root)
    except GovernanceError as error:
        print(
            json.dumps(
                {
                    "schemaVersion": SCHEMA_VERSION,
                    "status": "error",
                    "error": str(error),
                }
            )
        )
        return 2

    print(
        json.dumps(
            result,
            ensure_ascii=False,
            separators=(",", ":") if args.compact else None,
            indent=None if args.compact else 2,
        )
    )
    if args.command == "check" and result["status"] == "error":
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
