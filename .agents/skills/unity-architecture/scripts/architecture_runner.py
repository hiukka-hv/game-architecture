"""Run a bounded coding provider behind architecture approval gates."""

from __future__ import annotations

import hashlib
import json
import os
import subprocess
import tempfile
from pathlib import Path, PurePosixPath
from typing import Any

from architecture_design import build_design_proposal
from architecture_proposal import validate_mutation_proposal
from architecture_review import SENSITIVE_PATTERN, is_within


RUN_SCHEMA_VERSION = 1
MAX_SOURCE_FILES = 4
MAX_SOURCE_BYTES = 120_000
MAX_RESPONSE_BYTES = 2_000_000
MAX_FILE_CONTENT_BYTES = 500_000
DEFAULT_TIMEOUT_SECONDS = 180


def canonical_json(value: Any) -> str:
    return json.dumps(
        value,
        ensure_ascii=False,
        separators=(",", ":"),
        sort_keys=True,
    )


def fingerprint(value: Any) -> str:
    return hashlib.sha256(
        canonical_json(value).encode("utf-8")
    ).hexdigest()


def resolve_project_path(
    project_root: Path,
    relative_path: str,
) -> Path:
    normalized = str(relative_path or "").replace("\\", "/")
    pure = PurePosixPath(normalized)
    if (
        not normalized
        or pure.is_absolute()
        or ".." in pure.parts
        or pure.parts[0] not in {"Assets", "Packages"}
    ):
        raise ValueError(
            f"Runner path must remain under Assets or Packages: {normalized}"
        )
    root = project_root.resolve()
    resolved = root.joinpath(*pure.parts).resolve()
    if not is_within(root, resolved):
        raise ValueError(f"Runner path escapes project root: {normalized}")
    return resolved


def redact_source(text: str) -> str:
    return "\n".join(
        (
            "[REDACTED sensitive-looking line]"
            if SENSITIVE_PATTERN.search(line)
            else line
        )
        for line in text.splitlines()
    )


def select_source_paths(proposal: dict) -> list[str]:
    evidence_paths = []
    for operation in proposal.get("operations", []):
        for evidence in operation.get("evidence", []):
            path = str(evidence.get("path") or "")
            if path and path not in evidence_paths:
                evidence_paths.append(path)

    based_paths = [
        str(entry.get("path") or "")
        for entry in proposal.get("basedOn", [])
        if entry.get("path")
    ]
    editor_paths = [
        path for path in based_paths if "/Editor/" in path
    ]
    ordered = evidence_paths + editor_paths + based_paths
    result = []
    for path in ordered:
        if path and path not in result:
            result.append(path)
        if len(result) >= MAX_SOURCE_FILES:
            break
    return result


def source_bundle(project_root: Path, proposal: dict) -> list[dict]:
    result = []
    total = 0
    based_hashes = {
        str(entry.get("path") or ""): str(entry.get("sha256") or "")
        for entry in proposal.get("basedOn", [])
    }
    for path in select_source_paths(proposal):
        resolved = resolve_project_path(project_root, path)
        if not resolved.is_file():
            raise ValueError(f"Reviewed source is missing: {path}")
        content = resolved.read_text(
            encoding="utf-8-sig",
            errors="replace",
        )
        redacted = redact_source(content)
        encoded_size = len(redacted.encode("utf-8"))
        if total + encoded_size > MAX_SOURCE_BYTES:
            break
        total += encoded_size
        result.append(
            {
                "path": path,
                "sha256": based_hashes.get(path, ""),
                "content": redacted,
            }
        )
    return result


def build_agent_prompt(run_package: dict) -> str:
    payload = {
        "role": (
            "Implement only the approved architecture proposal. "
            "Return raw JSON and do not mutate the workspace."
        ),
        "responseContract": {
            "schemaVersion": RUN_SCHEMA_VERSION,
            "request": run_package["request"],
            "proposalFingerprint": run_package[
                "proposalFingerprint"
            ],
            "files": [
                {
                    "path": "one allowed non-meta operation path",
                    "content": "complete UTF-8 file content",
                }
            ],
            "summary": "short implementation summary",
        },
        "rules": [
            "Return JSON only, without Markdown fences.",
            "Return exactly one file for each non-meta create/edit operation.",
            "Do not return .meta content; the runner owns paired meta files.",
            "Do not add, delete, rename, or reference paths outside proposal.",
            "Satisfy every contentRequirements entry.",
            "Preserve repository architecture and Editor/runtime boundaries.",
        ],
        "runPackage": run_package,
    }
    return json.dumps(payload, ensure_ascii=False, indent=2)


def build_run_package(
    project_root: Path,
    request: str,
    proposal: dict,
) -> dict:
    package = {
        "schemaVersion": RUN_SCHEMA_VERSION,
        "request": request,
        "proposalFingerprint": fingerprint(proposal),
        "proposal": proposal,
        "sourceFiles": source_bundle(project_root, proposal),
        "mutationAuthorized": False,
    }
    package["prompt"] = build_agent_prompt(package)
    return package


def prepare_agent_run_from_proposal(
    project_root: Path,
    manifest: dict,
    request: str,
    proposal: dict,
    assembly_layers: dict[str, int],
) -> dict:
    validation = validate_mutation_proposal(
        project_root,
        manifest,
        proposal,
        assembly_layers,
    )
    if not validation.get("valid"):
        details = "; ".join(
            str(entry.get("message") or "")
            for entry in validation.get("messages", [])[:5]
            if entry.get("message")
        )
        raise ValueError(
            "Approved proposal is no longer valid"
            + (f": {details}" if details else ".")
        )
    if proposal.get("request") != request:
        raise ValueError(
            "Approved proposal request does not match the agent run request."
        )
    return build_run_package(project_root, request, proposal)


def prepare_agent_run(
    project_root: Path,
    manifest: dict,
    request: str,
    maximum: int,
    assembly_layers: dict[str, int],
) -> dict:
    design = build_design_proposal(
        project_root,
        manifest,
        request,
        maximum,
        assembly_layers,
    )
    validation = design.get("proposalValidation") or {}
    if not design.get("designReady") or not validation.get("valid"):
        raise ValueError(
            "Architecture design is not valid enough for an agent run."
        )
    return build_run_package(
        project_root,
        request,
        design["proposal"],
    )


def expected_content_operations(proposal: dict) -> list[dict]:
    result = []
    for operation in proposal.get("operations", []):
        path = str(operation.get("path") or "")
        action = str(operation.get("operation") or "")
        if path.endswith(".meta"):
            continue
        if action not in {"create", "edit"}:
            raise ValueError(
                "Agent runner currently supports create/edit operations only."
            )
        result.append(operation)
    return result


def validate_agent_response(
    run_package: dict,
    response: dict,
) -> dict:
    messages = []
    if response.get("schemaVersion") != RUN_SCHEMA_VERSION:
        messages.append("Unsupported agent response schemaVersion.")
    if response.get("request") != run_package.get("request"):
        messages.append("Agent response request does not match the run.")
    if (
        response.get("proposalFingerprint")
        != run_package.get("proposalFingerprint")
    ):
        messages.append("Agent response proposal fingerprint is stale.")

    expected = {
        str(operation.get("path") or ""): operation
        for operation in expected_content_operations(
            run_package.get("proposal", {})
        )
    }
    files = response.get("files")
    if not isinstance(files, list):
        files = []
        messages.append("Agent response files must be a list.")

    returned: dict[str, str] = {}
    for entry in files:
        if not isinstance(entry, dict):
            messages.append("Every agent file entry must be an object.")
            continue
        path = str(entry.get("path") or "").replace("\\", "/")
        content = entry.get("content")
        if path in returned:
            messages.append(f"Agent returned duplicate path: {path}")
            continue
        if path not in expected:
            messages.append(f"Agent returned an unapproved path: {path}")
            continue
        if not isinstance(content, str) or not content.strip():
            messages.append(f"Agent returned empty content: {path}")
            continue
        encoded = content.encode("utf-8")
        if len(encoded) > MAX_FILE_CONTENT_BYTES:
            messages.append(f"Agent content exceeds size limit: {path}")
            continue
        if "\x00" in content:
            messages.append(f"Agent content contains NUL bytes: {path}")
            continue
        if SENSITIVE_PATTERN.search(content):
            messages.append(
                f"Agent content contains sensitive-looking text: {path}"
            )
            continue
        returned[path] = content

    missing = sorted(set(expected) - set(returned))
    for path in missing:
        messages.append(f"Agent omitted required path: {path}")

    normalized_response = {
        "schemaVersion": RUN_SCHEMA_VERSION,
        "request": response.get("request"),
        "proposalFingerprint": response.get("proposalFingerprint"),
        "files": [
            {"path": path, "content": returned[path]}
            for path in sorted(returned)
        ],
        "summary": str(response.get("summary") or ""),
    }
    valid = not messages
    approval_code = (
        fingerprint(normalized_response)[:12].upper()
        if valid
        else ""
    )
    return {
        "valid": valid,
        "mutationAuthorized": False,
        "approvalCode": approval_code,
        "messages": messages,
        "response": normalized_response,
        "summary": {
            "expectedFiles": len(expected),
            "returnedFiles": len(returned),
            "errors": len(messages),
        },
        "boundaries": [
            "Validation does not apply files.",
            "Approval code binds the exact normalized response.",
            "Revalidate against fresh architecture evidence before apply.",
        ],
    }


def load_provider_config(project_root: Path, config_path: str) -> dict:
    normalized = str(config_path or "").replace("\\", "/")
    if normalized != ".agents/agent-runner.local.json":
        raise ValueError(
            "Provider config must be .agents/agent-runner.local.json."
        )
    path = project_root / ".agents" / "agent-runner.local.json"
    if not path.is_file():
        raise ValueError("Local provider config does not exist.")
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    if data.get("schemaVersion") != RUN_SCHEMA_VERSION:
        raise ValueError("Unsupported provider config schemaVersion.")
    command = data.get("command")
    if (
        not isinstance(command, list)
        or not command
        or len(command) > 20
        or not all(isinstance(value, str) and value for value in command)
    ):
        raise ValueError("Provider command must be a non-empty string list.")
    timeout = data.get("timeoutSeconds", DEFAULT_TIMEOUT_SECONDS)
    if not isinstance(timeout, int) or timeout < 1 or timeout > 900:
        raise ValueError("Provider timeoutSeconds must be between 1 and 900.")
    return {"command": command, "timeoutSeconds": timeout}


def load_agent_response(
    project_root: Path,
    argument: str,
    stdin,
) -> dict:
    if argument == "-":
        raw = stdin.read(MAX_RESPONSE_BYTES + 1)
    else:
        normalized = str(argument or "").replace("\\", "/")
        pure = PurePosixPath(normalized)
        if (
            pure.is_absolute()
            or ".." in pure.parts
            or len(pure.parts) < 3
            or pure.parts[:2] != (".agents", "runs")
            or pure.suffix.casefold() != ".json"
        ):
            raise ValueError(
                "Agent response must be JSON under .agents/runs or '-'."
            )
        path = project_root.joinpath(*pure.parts).resolve()
        if not is_within(project_root.resolve(), path) or not path.is_file():
            raise ValueError("Agent response file does not exist.")
        if path.stat().st_size > MAX_RESPONSE_BYTES:
            raise ValueError("Agent response exceeds size limit.")
        raw = path.read_text(encoding="utf-8-sig")
    if len(raw.encode("utf-8")) > MAX_RESPONSE_BYTES:
        raise ValueError("Agent response exceeds size limit.")
    response = json.loads(raw)
    if not isinstance(response, dict):
        raise ValueError("Agent response root must be an object.")
    return response


def run_agent_provider(
    project_root: Path,
    run_package: dict,
    provider_config: dict,
) -> dict:
    with tempfile.TemporaryDirectory(
        prefix="unity-architecture-agent-"
    ) as provider_directory:
        completed = subprocess.run(
            provider_config["command"],
            input=run_package["prompt"],
            text=True,
            encoding="utf-8",
            errors="replace",
            cwd=provider_directory,
            capture_output=True,
            shell=False,
            timeout=provider_config["timeoutSeconds"],
            check=False,
        )
    if completed.returncode != 0:
        stderr = completed.stderr.strip()
        raise ValueError(
            "Coding provider failed"
            + (f": {stderr[:500]}" if stderr else ".")
        )
    if len(completed.stdout.encode("utf-8")) > MAX_RESPONSE_BYTES:
        raise ValueError("Coding provider response exceeds size limit.")
    response = json.loads(completed.stdout)
    if not isinstance(response, dict):
        raise ValueError("Coding provider response root must be an object.")
    return validate_agent_response(run_package, response)


def meta_content(operation: dict) -> str:
    guid = str(operation.get("metaGuid") or "")
    return f"fileFormatVersion: 2\nguid: {guid}\n"


def apply_agent_response(
    project_root: Path,
    run_package: dict,
    response: dict,
    approval_code: str,
) -> dict:
    validation = validate_agent_response(run_package, response)
    if not validation.get("valid"):
        raise ValueError("Agent response is not valid.")
    if approval_code != validation.get("approvalCode"):
        raise ValueError("Approval code does not match the exact response.")

    proposal = run_package.get("proposal", {})
    returned = {
        entry["path"]: entry["content"]
        for entry in validation["response"]["files"]
    }
    planned: list[tuple[Path, str, str]] = []
    for operation in proposal.get("operations", []):
        path = str(operation.get("path") or "")
        action = str(operation.get("operation") or "")
        resolved = resolve_project_path(project_root, path)
        content = (
            meta_content(operation)
            if path.endswith(".meta")
            else returned[path]
        )
        exists = resolved.exists()
        if action == "create" and exists:
            raise ValueError(f"Create target now exists: {path}")
        if action == "edit" and not exists:
            raise ValueError(f"Edit target is now missing: {path}")
        if action not in {"create", "edit"}:
            raise ValueError("Runner apply does not support delete.")
        planned.append((resolved, action, content))

    originals: dict[Path, bytes | None] = {}
    temporary_paths: list[Path] = []
    applied: list[str] = []
    try:
        for path, _, content in planned:
            if not path.parent.is_dir():
                raise ValueError(
                    "Operation parent directory is missing and was not "
                    f"approved: {path.parent}"
                )
            originals[path] = path.read_bytes() if path.exists() else None
            with tempfile.NamedTemporaryFile(
                mode="w",
                encoding="utf-8",
                newline="\n",
                dir=path.parent,
                prefix=f".{path.name}.",
                suffix=".agent-tmp",
                delete=False,
            ) as stream:
                stream.write(content)
                temporary = Path(stream.name)
            temporary_paths.append(temporary)
            os.replace(temporary, path)
            temporary_paths.remove(temporary)
            applied.append(path.relative_to(project_root).as_posix())
    except Exception:
        for temporary in temporary_paths:
            temporary.unlink(missing_ok=True)
        for path, original in originals.items():
            if original is None:
                path.unlink(missing_ok=True)
            else:
                path.write_bytes(original)
        raise

    return {
        "applied": True,
        "approvalCode": approval_code,
        "paths": applied,
        "files": [
            {
                "path": path,
                "sha256": hashlib.sha256(
                    resolve_project_path(
                        project_root,
                        path,
                    ).read_bytes()
                ).hexdigest(),
            }
            for path in applied
        ],
        "affectedAssemblies": proposal.get(
            "affectedAssemblies",
            [],
        ),
        "commitCreated": False,
        "boundaries": [
            "Files were applied only after exact-response approval.",
            "Compilation and diff review are separate post-apply validations.",
            "The runner never commits automatically.",
        ],
    }
