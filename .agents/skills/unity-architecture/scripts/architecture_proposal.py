"""Validate a mutation proposal without authorizing or applying it."""

from __future__ import annotations

import hashlib
import json
import re
from pathlib import Path, PurePosixPath
from typing import Mapping, TextIO

from architecture_review import EXCLUDED_PARTS, is_within


MAX_PROPOSAL_BYTES = 1_000_000
MAX_OPERATIONS = 50
MAX_BASED_ON = 20
GUID_PATTERN = re.compile(r"^[0-9a-f]{32}$")
MUTATION_EXTENSIONS = {
    ".anim",
    ".asmdef",
    ".asmref",
    ".asset",
    ".compute",
    ".controller",
    ".cs",
    ".inputactions",
    ".json",
    ".mat",
    ".md",
    ".meta",
    ".overridecontroller",
    ".playable",
    ".prefab",
    ".shader",
    ".unity",
    ".uss",
    ".uxml",
}
def message(
    severity: str,
    code: str,
    text: str,
    path: str = "",
) -> dict:
    result = {
        "severity": severity,
        "code": code,
        "message": text,
    }
    if path:
        result["path"] = path
    return result


def resolve_mutation_path(
    project_root: Path,
    relative_path: str,
    allow_directory: bool = False,
) -> tuple[Path | None, str]:
    normalized = str(relative_path or "").replace("\\", "/")
    pure = PurePosixPath(normalized)
    if (
        not normalized
        or pure.is_absolute()
        or ".." in pure.parts
        or not pure.parts
    ):
        return None, "Path must be normalized and project-relative."
    if pure.parts[0] not in {"Assets", "Packages"}:
        return None, "Mutation path must be under Assets or Packages."
    if any(part.casefold() in EXCLUDED_PARTS for part in pure.parts):
        return None, "Mutation path targets an excluded folder."
    if allow_directory and len(pure.parts) < 2:
        return None, "Directory path cannot target an allowed root."
    if not allow_directory and pure.suffix.casefold() not in MUTATION_EXTENSIONS:
        return None, "Mutation file extension is not allowed."

    root = project_root.resolve()
    resolved = root.joinpath(*pure.parts).resolve()
    if not is_within(root, resolved):
        return None, "Resolved mutation path escapes the project root."
    return resolved, ""


def load_proposal(
    project_root: Path,
    argument: str,
    stdin: TextIO,
) -> dict:
    if argument == "-":
        raw = stdin.read(MAX_PROPOSAL_BYTES + 1)
    else:
        normalized = str(argument or "").replace("\\", "/")
        pure = PurePosixPath(normalized)
        if (
            pure.is_absolute()
            or ".." in pure.parts
            or len(pure.parts) < 3
            or pure.parts[:2] != (".agents", "proposals")
            or pure.suffix.casefold() != ".json"
        ):
            raise ValueError(
                "Proposal file must be a project-relative JSON path under "
                ".agents/proposals, or '-' for stdin."
            )
        root = project_root.resolve()
        path = root.joinpath(*pure.parts).resolve()
        if not is_within(root, path) or not path.is_file():
            raise ValueError("Proposal file does not exist inside the project.")
        if path.stat().st_size > MAX_PROPOSAL_BYTES:
            raise ValueError("Proposal file exceeds the size limit.")
        raw = path.read_text(encoding="utf-8-sig")

    if len(raw.encode("utf-8")) > MAX_PROPOSAL_BYTES:
        raise ValueError("Proposal JSON exceeds the size limit.")
    proposal = json.loads(raw)
    if not isinstance(proposal, dict):
        raise ValueError("Proposal JSON root must be an object.")
    return proposal


def file_hash(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(65536), b""):
            digest.update(chunk)
    return digest.hexdigest()


def text_line_count(path: Path) -> int:
    try:
        with path.open(
            "r",
            encoding="utf-8-sig",
            errors="replace",
        ) as stream:
            return sum(1 for _ in stream)
    except OSError:
        return 0


def assembly_layer(
    name: str,
    assembly_layers: Mapping[str, int],
) -> int | None:
    runtime_name = name.removesuffix(".Editor")
    return assembly_layers.get(runtime_name)


def infer_assembly(
    project_root: Path,
    manifest: dict,
    relative_path: str,
    resolved: Path,
) -> str:
    asset_path = relative_path.removesuffix(".meta")
    for entry in manifest.get("typeIndex", []):
        if entry.get("sourcePath") == asset_path:
            return str(entry.get("assembly") or "")

    source_path = resolved
    if relative_path.endswith(".meta"):
        source_path = Path(str(resolved)[: -len(".meta")])
    if source_path.suffix.casefold() != ".cs":
        return ""

    root = project_root.resolve()
    parent = source_path.parent
    while is_within(root, parent):
        asmdefs = sorted(parent.glob("*.asmdef"))
        if len(asmdefs) == 1:
            try:
                data = json.loads(asmdefs[0].read_text(encoding="utf-8-sig"))
                return str(data.get("name") or "")
            except (OSError, ValueError, json.JSONDecodeError):
                return ""
        if parent == root:
            break
        parent = parent.parent
    return ""


def existing_meta_guids(project_root: Path) -> set[str]:
    result: set[str] = set()
    guid_line = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$")
    for root_name in ("Assets", "Packages"):
        root = project_root / root_name
        if not root.is_dir():
            continue
        for meta in root.rglob("*.meta"):
            try:
                with meta.open(
                    "r",
                    encoding="utf-8-sig",
                    errors="replace",
                ) as stream:
                    for index, line in enumerate(stream):
                        match = guid_line.match(line.strip())
                        if match:
                            result.add(match.group(1))
                            break
                        if index >= 12:
                            break
            except OSError:
                continue
    return result


def validate_mutation_proposal(
    project_root: Path,
    manifest: dict,
    proposal: dict,
    assembly_layers: Mapping[str, int] | None = None,
) -> dict:
    messages: list[dict] = []
    configured_layers = assembly_layers or {}
    if proposal.get("approved") or proposal.get("mutationAuthorized"):
        messages.append(
            message(
                "error",
                "SELF_AUTHORIZATION",
                "A proposal cannot authorize or approve itself.",
            )
        )

    request = proposal.get("request")
    if not isinstance(request, str) or not request.strip():
        messages.append(
            message("error", "REQUEST_REQUIRED", "request is required.")
        )

    based_on = proposal.get("basedOn", [])
    if not isinstance(based_on, list) or len(based_on) > MAX_BASED_ON:
        messages.append(
            message(
                "error",
                "BASED_ON_INVALID",
                f"basedOn must contain at most {MAX_BASED_ON} entries.",
            )
        )
        based_on = []

    based_hashes: dict[str, str] = {}
    based_line_counts: dict[str, int] = {}
    for entry in based_on:
        if not isinstance(entry, dict):
            messages.append(
                message("error", "BASED_ON_ENTRY_INVALID", "Entry must be an object.")
            )
            continue
        path = str(entry.get("path") or "")
        expected = str(entry.get("sha256") or "").casefold()
        resolved, error = resolve_mutation_path(project_root, path)
        if error:
            messages.append(message("error", "BASED_ON_PATH", error, path))
            continue
        if path in based_hashes:
            messages.append(
                message("error", "BASED_ON_DUPLICATE", "Duplicate basedOn path.", path)
            )
            continue
        if resolved is None or not resolved.is_file():
            messages.append(
                message("error", "BASED_ON_MISSING", "Evidence file is missing.", path)
            )
            continue
        if not re.fullmatch(r"[0-9a-f]{64}", expected):
            messages.append(
                message("error", "HASH_INVALID", "sha256 must be 64 hex characters.", path)
            )
            continue
        current = file_hash(resolved)
        if current != expected:
            messages.append(
                message(
                    "error",
                    "HASH_STALE",
                    "Current source hash differs from reviewed evidence.",
                    path,
                )
            )
        based_hashes[path] = expected
        based_line_counts[path] = text_line_count(resolved)

    operations = proposal.get("operations", [])
    if (
        not isinstance(operations, list)
        or not operations
        or len(operations) > MAX_OPERATIONS
    ):
        messages.append(
            message(
                "error",
                "OPERATIONS_INVALID",
                f"operations must contain 1-{MAX_OPERATIONS} entries.",
            )
        )
        operations = []

    operation_by_path: dict[str, dict] = {}
    inferred_assemblies: set[str] = set()
    proposed_guids: set[str] = set()
    for operation in operations:
        if not isinstance(operation, dict):
            messages.append(
                message("error", "OPERATION_INVALID", "Operation must be an object.")
            )
            continue
        action = str(operation.get("operation") or "")
        resource_type = str(operation.get("resourceType") or "file")
        path = str(operation.get("path") or "").replace("\\", "/")
        if resource_type not in {"file", "directory"}:
            messages.append(
                message(
                    "error",
                    "RESOURCE_TYPE_INVALID",
                    "Use file or directory.",
                    path,
                )
            )
        if resource_type == "directory" and action != "create":
            messages.append(
                message(
                    "error",
                    "DIRECTORY_ACTION_INVALID",
                    "Directory operations only support create.",
                    path,
                )
            )
        if resource_type == "directory" and path.endswith(".meta"):
            messages.append(
                message(
                    "error",
                    "DIRECTORY_PATH_INVALID",
                    "Directory operation path cannot end with .meta.",
                    path,
                )
            )
        resolved, error = resolve_mutation_path(
            project_root,
            path,
            allow_directory=resource_type == "directory",
        )
        if action not in {"create", "edit", "delete"}:
            messages.append(
                message("error", "ACTION_INVALID", "Use create, edit, or delete.", path)
            )
        if error:
            messages.append(message("error", "OPERATION_PATH", error, path))
            continue
        if path in operation_by_path:
            messages.append(
                message("error", "OPERATION_DUPLICATE", "Duplicate operation path.", path)
            )
            continue
        operation_by_path[path] = operation

        exists = resolved is not None and resolved.exists()
        if action == "create" and exists:
            messages.append(
                message("error", "CREATE_EXISTS", "Create target already exists.", path)
            )
        if action in {"edit", "delete"} and not exists:
            messages.append(
                message("error", "TARGET_MISSING", "Edit/delete target is missing.", path)
            )
        if action in {"edit", "delete"} and path not in based_hashes:
            messages.append(
                message(
                    "error",
                    "EVIDENCE_HASH_REQUIRED",
                    "Edit/delete target must appear in basedOn.",
                    path,
                )
            )
        if action == "delete":
            messages.append(
                message(
                    "warning",
                    "DESTRUCTIVE_OPERATION",
                    "Delete requires separate destructive approval.",
                    path,
                )
            )

        rationale = operation.get("rationale")
        if not isinstance(rationale, str) or len(rationale.strip()) < 12:
            messages.append(
                message(
                    "error",
                    "RATIONALE_REQUIRED",
                    "Provide a concrete rationale of at least 12 characters.",
                    path,
                )
            )
        validation = operation.get("validation")
        if (
            not isinstance(validation, list)
            or not validation
            or not all(isinstance(value, str) and value.strip() for value in validation)
        ):
            messages.append(
                message(
                    "error",
                    "VALIDATION_REQUIRED",
                    "Provide at least one focused validation check.",
                    path,
                )
            )

        evidence = operation.get("evidence")
        if not isinstance(evidence, list) or not evidence:
            messages.append(
                message(
                    "error",
                    "LINE_EVIDENCE_REQUIRED",
                    "Provide at least one source path and line.",
                    path,
                )
            )
        else:
            for item in evidence:
                if not isinstance(item, dict):
                    messages.append(
                        message("error", "LINE_EVIDENCE_INVALID", "Evidence must be an object.", path)
                    )
                    continue
                evidence_path = str(item.get("path") or "")
                line = item.get("line")
                if evidence_path not in based_hashes:
                    messages.append(
                        message(
                            "error",
                            "LINE_EVIDENCE_UNHASHED",
                            "Evidence path must appear in basedOn.",
                            evidence_path,
                        )
                    )
                if (
                    not isinstance(line, int)
                    or line <= 0
                    or line > based_line_counts.get(evidence_path, 0)
                ):
                    messages.append(
                        message(
                            "error",
                            "LINE_EVIDENCE_RANGE",
                            "Evidence line is outside the current file.",
                            evidence_path,
                        )
                    )

        if resolved is not None and resource_type == "file":
            assembly = infer_assembly(project_root, manifest, path, resolved)
            if path.removesuffix(".meta").endswith(".cs") and not assembly:
                messages.append(
                    message(
                        "error",
                        "ASSEMBLY_OWNER_UNKNOWN",
                        "C# target has no manifest or nearest asmdef owner.",
                        path,
                    )
                )
            if assembly:
                inferred_assemblies.add(assembly)

        if action == "create" and path.endswith(".meta"):
            guid = str(operation.get("metaGuid") or "").casefold()
            if not GUID_PATTERN.fullmatch(guid):
                messages.append(
                    message(
                        "error",
                        "META_GUID_INVALID",
                        "Created .meta requires a 32-character lowercase hex metaGuid.",
                        path,
                    )
                )
            elif guid in proposed_guids:
                messages.append(
                    message("error", "META_GUID_DUPLICATE", "Duplicate proposal GUID.", path)
                )
            else:
                proposed_guids.add(guid)

    for path, operation in operation_by_path.items():
        action = operation.get("operation")
        resource_type = operation.get("resourceType") or "file"
        if path.endswith(".meta"):
            asset_path = path[: -len(".meta")]
            pair = operation_by_path.get(asset_path)
            if not pair or pair.get("operation") != action:
                messages.append(
                    message("error", "META_PAIR_REQUIRED", "Meta operation must match its asset.", path)
                )
        elif action in {"create", "delete"}:
            meta = operation_by_path.get(path + ".meta")
            if not meta or meta.get("operation") != action:
                messages.append(
                    message(
                        "error",
                        "META_PAIR_REQUIRED",
                        "Create/delete requires the matching .meta operation.",
                        path,
                    )
                )
            elif (
                resource_type == "directory"
                and (meta.get("resourceType") or "file") != "file"
            ):
                messages.append(
                    message(
                        "error",
                        "META_RESOURCE_TYPE",
                        "Directory meta must be a file operation.",
                        path + ".meta",
                    )
                )

    if proposed_guids:
        collisions = proposed_guids.intersection(existing_meta_guids(project_root))
        for guid in sorted(collisions):
            messages.append(
                message(
                    "error",
                    "META_GUID_COLLISION",
                    f"Proposed GUID already exists: {guid}.",
                )
            )

    known_assemblies = {
        entry.get("name"): entry
        for entry in manifest.get("assemblies", [])
        if entry.get("name")
    }
    affected = proposal.get("affectedAssemblies", [])
    if not isinstance(affected, list):
        affected = []
        messages.append(
            message("error", "AFFECTED_ASSEMBLIES_INVALID", "Use an assembly name list.")
        )
    affected_set = {str(value) for value in affected}
    for name in sorted(affected_set):
        if name not in known_assemblies:
            messages.append(
                message("error", "ASSEMBLY_UNKNOWN", f"Unknown assembly: {name}.")
            )
    for name in sorted(inferred_assemblies - affected_set):
        messages.append(
            message(
                "error",
                "ASSEMBLY_NOT_DECLARED",
                f"Operation affects undeclared assembly: {name}.",
            )
        )

    references = proposal.get("assemblyReferencesAdded", [])
    if not isinstance(references, list):
        references = []
        messages.append(
            message("error", "REFERENCES_INVALID", "Use a reference object list.")
        )
    for reference in references:
        if not isinstance(reference, dict):
            messages.append(
                message("error", "REFERENCE_INVALID", "Reference must be an object.")
            )
            continue
        source = str(reference.get("from") or "")
        target = str(reference.get("to") or "")
        if source not in known_assemblies or target not in known_assemblies:
            messages.append(
                message(
                    "error",
                    "REFERENCE_ASSEMBLY_UNKNOWN",
                    f"Unknown reference edge: {source} -> {target}.",
                )
            )
            continue
        source_info = known_assemblies[source]
        target_info = known_assemblies[target]
        source_layer = assembly_layer(source, configured_layers)
        target_layer = assembly_layer(target, configured_layers)
        if not source_info.get("editorOnly") and target_info.get("editorOnly"):
            messages.append(
                message(
                    "error",
                    "RUNTIME_TO_EDITOR_REFERENCE",
                    f"Runtime assembly cannot reference Editor assembly: {source} -> {target}.",
                )
            )
        if source_layer is None or target_layer is None:
            messages.append(
                message(
                    "error",
                    "ASSEMBLY_LAYER_UNKNOWN",
                    "Architecture profile has no layer for reference edge: "
                    f"{source} -> {target}.",
                )
            )
        elif (
            source_layer is not None
            and target_layer is not None
            and source_layer < target_layer
        ):
            messages.append(
                message(
                    "error",
                    "DEPENDENCY_DIRECTION",
                    f"Reference violates layer direction: {source} -> {target}.",
                )
            )

    errors = [entry for entry in messages if entry["severity"] == "error"]
    warnings = [entry for entry in messages if entry["severity"] == "warning"]
    return {
        "request": request,
        "valid": not errors,
        "readyForUserReview": not errors,
        "mutationAuthorized": False,
        "requiresExplicitApproval": True,
        "requiresDestructiveApproval": any(
            operation.get("operation") == "delete"
            for operation in operations
            if isinstance(operation, dict)
        ),
        "summary": {
            "operations": len(operations),
            "basedOn": len(based_hashes),
            "affectedAssemblies": sorted(affected_set),
            "errors": len(errors),
            "warnings": len(warnings),
        },
        "messages": messages,
        "boundaries": [
            "Validation does not approve or apply the proposal.",
            "User approval must happen outside proposal JSON.",
            "Passing static checks does not replace compilation or runtime validation.",
        ],
    }
