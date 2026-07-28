"""Build a bounded, read-only source review packet."""

from __future__ import annotations

import hashlib
import re
from pathlib import Path, PurePosixPath
from typing import Iterable

from architecture_context import (
    GENERIC_TERMS,
    match_term,
    normalize_text,
)
from architecture_plan import build_feature_plan


ALLOWED_ROOTS = {"Assets", "Packages"}
ALLOWED_EXTENSIONS = {
    ".asmdef",
    ".asmref",
    ".asset",
    ".cs",
    ".json",
    ".md",
    ".unity",
}
EXCLUDED_PARTS = {
    ".git",
    "library",
    "logs",
    "obj",
    "temp",
    "usersettings",
}
MAX_FILES = 8
MAX_FILE_BYTES = 2_000_000
MAX_EVIDENCE_LINES = 12
MAX_LINE_CHARACTERS = 220

DECLARATION_PATTERN = re.compile(
    r"\b(class|interface|struct|enum|record)\s+[A-Za-z_]\w*"
)
LIFECYCLE_PATTERN = re.compile(
    r"\b("
    r"Awake|Start|OnDestroy|"
    r"Initialize|InitializeAsync|Shutdown|ShutdownAsync|"
    r"Dispose|DisposeAsync|Execute|ExecuteAsync|"
    r"Run|RunAsync|Load|LoadAsync|Unload|UnloadAsync|Cancel"
    r")\s*\("
)
NAMESPACE_PATTERN = re.compile(
    r"^\s*namespace\s+([A-Za-z_][\w.]*)"
)
USING_PATTERN = re.compile(
    r"^\s*using\s+([A-Za-z_][\w.]*)\s*;"
)
ASSET_STRUCTURE_PATTERN = re.compile(
    r"^\s*(m_Name|m_Script|guid|fileID|references|name|rootNamespace)\s*:",
    re.IGNORECASE,
)
SENSITIVE_PATTERN = re.compile(
    r"password|secret|credential|api[\s_-]*key|"
    r"access[\s_-]*token|auth(?:orization)?[\s_-]*token",
    re.IGNORECASE,
)
CSHARP_AUTHORING_METADATA_PATTERN = re.compile(
    r"^\s*(?:\[\s*)?(?:UnityEngine\.)?CreateAssetMenu\s*\("
    r"|^\s*(?:menuName|fileName|order)\s*=",
    re.IGNORECASE,
)


def is_within(root: Path, candidate: Path) -> bool:
    return candidate == root or root in candidate.parents


def resolve_review_path(
    project_root: Path,
    relative_path: str,
) -> tuple[Path | None, str]:
    normalized = str(relative_path or "").replace("\\", "/")
    pure = PurePosixPath(normalized)
    if (
        not normalized
        or pure.is_absolute()
        or ".." in pure.parts
        or not pure.parts
    ):
        return None, "Path must be a normalized project-relative path."
    if pure.parts[0] not in ALLOWED_ROOTS:
        return None, "Path is outside the allowed Assets/Packages roots."
    if any(part.casefold() in EXCLUDED_PARTS for part in pure.parts):
        return None, "Path targets an excluded generated or repository folder."
    if pure.suffix.casefold() not in ALLOWED_EXTENSIONS:
        return None, "File extension is not allowed for source review."

    resolved_root = project_root.resolve()
    candidate = resolved_root.joinpath(*pure.parts).resolve()
    if not is_within(resolved_root, candidate):
        return None, "Resolved path escapes the Unity project root."
    return candidate, ""


def redact_line(value: str) -> tuple[str, bool]:
    if SENSITIVE_PATTERN.search(value):
        return "[REDACTED sensitive-looking line]", True
    compact = value.strip()
    if len(compact) > MAX_LINE_CHARACTERS:
        return compact[: MAX_LINE_CHARACTERS - 1] + "…", False
    return compact, False


def is_semantic_source_line(value: str, extension: str) -> bool:
    if extension != ".cs":
        return True
    return not CSHARP_AUTHORING_METADATA_PATTERN.search(value)


def project_usings(lines: Iterable[str]) -> list[str]:
    result: list[str] = []
    for line in lines:
        match = USING_PATTERN.match(line)
        if not match:
            continue
        namespace = match.group(1)
        if (
            namespace.startswith("Game")
            or namespace.startswith("UnityArchitect")
        ) and namespace not in result:
            result.append(namespace)
        if len(result) >= 8:
            break
    return result


def namespaces(lines: Iterable[str]) -> list[str]:
    result: list[str] = []
    for line in lines:
        match = NAMESPACE_PATTERN.match(line)
        if match and match.group(1) not in result:
            result.append(match.group(1))
        if len(result) >= 3:
            break
    return result


def evidence_lines(
    lines: list[str],
    terms: list[str],
    extension: str,
) -> tuple[list[dict], bool]:
    candidates: dict[int, set[str]] = {}
    priorities: dict[int, int] = {}

    def add(index: int, tag: str, priority: int) -> None:
        if index < 0 or index >= len(lines):
            return
        if not is_semantic_source_line(lines[index], extension):
            return
        candidates.setdefault(index, set()).add(tag)
        priorities[index] = min(priority, priorities.get(index, priority))

    for index, line in enumerate(lines):
        normalized = normalize_text(line)
        matched = (
            [term for term in terms if match_term(term, normalized)]
            if is_semantic_source_line(line, extension)
            else []
        )
        if matched:
            add(index, "term:" + ",".join(matched), 0)
            add(index - 1, "term-context", 3)
            add(index + 1, "term-context", 3)
        if extension == ".cs":
            if DECLARATION_PATTERN.search(line):
                add(index, "declaration", 1)
            if LIFECYCLE_PATTERN.search(line):
                add(index, "lifecycle", 2)
        elif ASSET_STRUCTURE_PATTERN.match(line):
            add(index, "asset-structure", 2)

    ordered = sorted(
        candidates,
        key=lambda index: (priorities[index], index),
    )
    truncated = len(ordered) > MAX_EVIDENCE_LINES
    selected = sorted(ordered[:MAX_EVIDENCE_LINES])
    result = []
    for index in selected:
        text, redacted = redact_line(lines[index])
        tags = sorted(candidates[index])
        if redacted:
            tags.append("redacted")
        result.append(
            {
                "line": index + 1,
                "text": text,
                "tags": tags,
            }
        )
    return result, truncated


def review_file(
    project_root: Path,
    path_entry: dict,
    terms: list[str],
) -> dict:
    relative_path = str(path_entry.get("path") or "")
    resolved, error = resolve_review_path(project_root, relative_path)
    base = {
        "path": relative_path,
        "kind": path_entry.get("kind"),
        "selectionReason": path_entry.get("reason"),
    }
    if error:
        return {
            **base,
            "status": "skipped",
            "reason": error,
        }
    if resolved is None or not resolved.is_file():
        return {
            **base,
            "status": "skipped",
            "reason": "File does not exist.",
        }

    size = resolved.stat().st_size
    if size > MAX_FILE_BYTES:
        return {
            **base,
            "status": "skipped",
            "sizeBytes": size,
            "reason": (
                f"File exceeds the {MAX_FILE_BYTES}-byte review limit."
            ),
        }

    content = resolved.read_bytes()
    if b"\x00" in content:
        return {
            **base,
            "status": "skipped",
            "sizeBytes": size,
            "reason": "Binary content is not allowed.",
        }

    text = content.decode("utf-8-sig", errors="replace")
    lines = text.splitlines()
    extension = resolved.suffix.casefold()
    evidence, truncated = evidence_lines(lines, terms, extension)
    searchable_text = "\n".join(
        line
        for line in lines
        if is_semantic_source_line(line, extension)
    )
    normalized_text = normalize_text(searchable_text)
    matched_terms = [
        term for term in terms if match_term(term, normalized_text)
    ]
    return {
        **base,
        "status": "reviewed",
        "sizeBytes": size,
        "sha256": hashlib.sha256(content).hexdigest(),
        "lineCount": len(lines),
        "extension": extension,
        "matchedTerms": matched_terms,
        "namespaces": namespaces(lines) if extension == ".cs" else [],
        "projectUsings": (
            project_usings(lines) if extension == ".cs" else []
        ),
        "evidenceLines": evidence,
        "evidenceTruncated": truncated,
    }


def unresolved_decisions(
    plan: dict,
    remaining_unmatched: list[str],
) -> list[dict]:
    result = []
    for gate in plan.get("decisionGates", []):
        gate_id = gate.get("id")
        if gate_id == "mutation-approval":
            continue
        if gate_id == "unmatched-concepts" and not remaining_unmatched:
            continue
        result.append(
            {
                "id": gate_id,
                "question": gate.get("question"),
                "evidence": (
                    remaining_unmatched
                    if gate_id == "unmatched-concepts"
                    else gate.get("evidence", [])
                ),
            }
        )
    return result


def build_source_review(
    project_root: Path,
    manifest: dict,
    request: str,
    maximum: int,
) -> dict:
    plan = build_feature_plan(manifest, request, maximum)
    terms = plan.get("evidenceDigest", {}).get("searchTerms", [])
    distinctive_terms = [
        term for term in terms if term not in GENERIC_TERMS
    ]
    evidence_terms = distinctive_terms or terms
    inspect_first = plan.get("filePlan", {}).get("inspectFirst", [])
    file_limit = min(maximum, MAX_FILES)
    evidence = [
        review_file(project_root, entry, evidence_terms)
        for entry in inspect_first[:file_limit]
    ]
    reviewed = [
        entry for entry in evidence if entry.get("status") == "reviewed"
    ]
    skipped = [
        entry for entry in evidence if entry.get("status") != "reviewed"
    ]
    plan_unmatched = plan.get("evidenceDigest", {}).get(
        "unmatchedTerms",
        [],
    )
    source_matched = {
        term
        for entry in reviewed
        for term in entry.get("matchedTerms", [])
    }
    found_in_source = [
        term for term in plan_unmatched if term in source_matched
    ]
    remaining_unmatched = [
        term for term in plan_unmatched if term not in source_matched
    ]

    if reviewed and not skipped:
        status = "source-evidence-ready"
    elif reviewed:
        status = "partial-source-evidence"
    else:
        status = "no-source-evidence"

    return {
        "request": request,
        "reviewStatus": status,
        "mutationAuthorized": False,
        "reviewLimits": {
            "maxFiles": file_limit,
            "maxFileBytes": MAX_FILE_BYTES,
            "maxEvidenceLinesPerFile": MAX_EVIDENCE_LINES,
            "allowedRoots": sorted(ALLOWED_ROOTS),
            "allowedExtensions": sorted(ALLOWED_EXTENSIONS),
        },
        "planReference": {
            "readiness": plan.get("readiness"),
            "intent": plan.get("intent", {}),
            "ownershipCandidates": [
                {
                    key: candidate.get(key)
                    for key in (
                        "kind",
                        "owner",
                        "layer",
                        "assembly",
                        "scope",
                        "pipeline",
                    )
                    if candidate.get(key) not in (None, "", [])
                }
                for candidate in plan.get("ownershipCandidates", [])
            ],
            "workstreams": [
                {
                    "area": workstream.get("area"),
                    "evidence": workstream.get("evidence", []),
                }
                for workstream in plan.get("workstreams", [])
            ],
            "validationPlan": plan.get("validationPlan", []),
        },
        "sourceResolution": {
            "previouslyUnmatchedTermsFoundInSource": found_in_source,
            "remainingUnmatchedTerms": remaining_unmatched,
        },
        "sourceEvidence": evidence,
        "unresolvedDecisions": unresolved_decisions(
            plan,
            remaining_unmatched,
        ),
        "mutationProposalTemplate": {
            "basedOn": [
                {
                    "path": entry.get("path"),
                    "sha256": entry.get("sha256"),
                }
                for entry in reviewed
            ],
            "operations": [],
            "operationFields": [
                "operation: create | edit | delete",
                "path: exact project-relative path",
                "rationale: behavior and invariant",
                "evidence: source path plus line",
                "validation: focused checks",
            ],
            "status": (
                "Empty until an agent interprets this packet and presents "
                "an exact proposal for user approval."
            ),
        },
        "skippedCount": len(skipped),
        "boundaries": [
            "Evidence lines are bounded extracts, not complete source files.",
            "A missing term match does not prove missing behavior.",
            "Hashes identify the reviewed source version; re-review changed "
            "files before proposing mutations.",
            "This packet does not authorize or perform repository mutations.",
        ],
    }
