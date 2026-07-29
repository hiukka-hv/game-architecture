"""Persist, validate, verify, and summarize an applied agent response."""

from __future__ import annotations

import hashlib
import json
import os
import re
import tempfile
from datetime import datetime, timezone
from pathlib import Path, PurePosixPath
from typing import Callable

from architecture_compile import verify_agent_compilation
from architecture_manifest_refresh import request_manifest_refresh
from architecture_runner import fingerprint, resolve_project_path


APPLICATION_SCHEMA_VERSION = 1
APPROVAL_CODE_PATTERN = re.compile(r"^[0-9A-F]{12}$")
MAX_RECEIPT_BYTES = 200_000
MAX_DIAGNOSTIC_CHARACTERS = 4_000
PENDING_COMPILATION_STATUSES = {"waitingForUnityRefresh"}
PENDING_MANIFEST_STATUSES = {"pending"}


def receipt_relative_path(approval_code: str) -> str:
    if not APPROVAL_CODE_PATTERN.fullmatch(str(approval_code or "")):
        raise ValueError("Application approval code is invalid.")
    return f".agents/runs/apply-{approval_code.casefold()}.json"


def build_application_receipt(
    request: str,
    proposal_fingerprint: str,
    approval_code: str,
    proposal: dict,
    application: dict,
) -> dict:
    payload = {
        "schemaVersion": APPLICATION_SCHEMA_VERSION,
        "request": request,
        "proposalFingerprint": proposal_fingerprint,
        "approvalCode": approval_code,
        "createdAtUtc": datetime.now(timezone.utc).isoformat(),
        "files": application.get("files", []),
        "affectedAssemblies": application.get(
            "affectedAssemblies",
            [],
        ),
        "csharpPaths": sorted(
            {
                str(operation.get("path") or "").replace("\\", "/")
                for operation in proposal.get("operations", [])
                if str(operation.get("path") or "").endswith(".cs")
            }
        ),
    }
    payload["receiptFingerprint"] = fingerprint(payload)
    return payload


def save_application_receipt(
    project_root: Path,
    receipt: dict,
) -> str:
    relative = receipt_relative_path(receipt.get("approvalCode", ""))
    path = project_root.joinpath(*PurePosixPath(relative).parts)
    path.parent.mkdir(parents=True, exist_ok=True)
    content = json.dumps(receipt, ensure_ascii=False, indent=2) + "\n"
    with tempfile.NamedTemporaryFile(
        mode="w",
        encoding="utf-8",
        newline="\n",
        dir=path.parent,
        prefix=f".{path.name}.",
        suffix=".tmp",
        delete=False,
    ) as stream:
        stream.write(content)
        temporary = Path(stream.name)
    try:
        os.replace(temporary, path)
    finally:
        temporary.unlink(missing_ok=True)
    return relative


def load_application_receipt(
    project_root: Path,
    argument: str,
) -> dict:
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
            "Application receipt must be JSON under .agents/runs."
        )
    path = project_root.joinpath(*pure.parts).resolve()
    runs = (project_root / ".agents" / "runs").resolve()
    if runs not in path.parents or not path.is_file():
        raise ValueError("Application receipt does not exist.")
    if path.stat().st_size > MAX_RECEIPT_BYTES:
        raise ValueError("Application receipt exceeds size limit.")
    value = json.loads(path.read_text(encoding="utf-8-sig"))
    if not isinstance(value, dict):
        raise ValueError("Application receipt root must be an object.")
    return value


def validate_application_receipt(
    project_root: Path,
    receipt: dict,
) -> dict:
    messages = []
    if receipt.get("schemaVersion") != APPLICATION_SCHEMA_VERSION:
        messages.append("Unsupported application receipt schemaVersion.")
    approval_code = str(receipt.get("approvalCode") or "")
    if not APPROVAL_CODE_PATTERN.fullmatch(approval_code):
        messages.append("Application receipt approval code is invalid.")

    expected_fingerprint = str(
        receipt.get("receiptFingerprint") or ""
    )
    fingerprint_payload = {
        key: value
        for key, value in receipt.items()
        if key != "receiptFingerprint"
    }
    if expected_fingerprint != fingerprint(fingerprint_payload):
        messages.append("Application receipt fingerprint is invalid.")

    files = receipt.get("files")
    if not isinstance(files, list) or not files:
        files = []
        messages.append("Application receipt files must be non-empty.")

    normalized_files = []
    seen = set()
    for entry in files:
        if not isinstance(entry, dict):
            messages.append("Application receipt file entry is invalid.")
            continue
        path = str(entry.get("path") or "").replace("\\", "/")
        expected_hash = str(entry.get("sha256") or "")
        if path in seen:
            messages.append(f"Application receipt repeats path: {path}")
            continue
        seen.add(path)
        try:
            resolved = resolve_project_path(project_root, path)
        except ValueError as error:
            messages.append(str(error))
            continue
        if not resolved.is_file():
            messages.append(f"Applied file is missing: {path}")
            continue
        actual_hash = hashlib.sha256(
            resolved.read_bytes()
        ).hexdigest()
        if actual_hash != expected_hash:
            messages.append(f"Applied file hash changed: {path}")
        normalized_files.append(
            {
                "path": path,
                "sha256": expected_hash,
            }
        )

    assemblies = receipt.get("affectedAssemblies")
    if (
        not isinstance(assemblies, list)
        or not all(isinstance(value, str) and value for value in assemblies)
    ):
        assemblies = []
        messages.append("Application receipt assemblies are invalid.")

    csharp_paths = receipt.get("csharpPaths")
    if (
        not isinstance(csharp_paths, list)
        or not all(
            isinstance(value, str) and value.endswith(".cs")
            for value in csharp_paths
        )
    ):
        csharp_paths = []
        messages.append("Application receipt C# paths are invalid.")
    for path in csharp_paths:
        if path not in seen:
            messages.append(
                f"Application C# path is absent from receipt files: {path}"
            )

    return {
        "valid": not messages,
        "messages": messages,
        "files": normalized_files,
        "affectedAssemblies": sorted(set(assemblies)),
        "csharpPaths": sorted(set(csharp_paths)),
    }


def receipt_compile_proposal(validation: dict) -> dict:
    return {
        "operations": [
            {"operation": "edit", "path": path}
            for path in validation.get("csharpPaths", [])
        ],
        "affectedAssemblies": validation.get(
            "affectedAssemblies",
            [],
        ),
    }


def verification_is_pending(verification: dict | None) -> bool:
    if not verification or verification.get("passed"):
        return False

    receipt = verification.get("receipt", {})
    if not receipt.get("valid", True):
        return False

    compilation = verification.get("compilation", {})
    if compilation.get("status") in PENDING_COMPILATION_STATUSES:
        return True

    manifest = verification.get("manifest", {})
    return (
        bool(compilation.get("passed"))
        and manifest.get("status") in PENDING_MANIFEST_STATUSES
    )


def verify_application_receipt(
    project_root: Path,
    manifest_path: Path,
    receipt: dict,
    stale_finder: Callable[[Path, Path], list[str]],
    compile_wait_seconds: int,
    compile_timeout_seconds: int,
    manifest_wait_seconds: int,
) -> tuple[dict, list[str]]:
    receipt_validation = validate_application_receipt(
        project_root,
        receipt,
    )
    if not receipt_validation["valid"]:
        stale_inputs = stale_finder(project_root, manifest_path)
        return (
            {
                "requested": True,
                "passed": False,
                "receipt": receipt_validation,
                "compilation": {
                    "requested": False,
                    "passed": False,
                    "status": "blockedByReceipt",
                },
                "manifest": {
                    "requested": False,
                    "passed": False,
                    "status": "blockedByReceipt",
                },
            },
            stale_inputs,
        )

    compilation = verify_agent_compilation(
        project_root,
        receipt_compile_proposal(receipt_validation),
        wait_seconds=compile_wait_seconds,
        compile_timeout_seconds=compile_timeout_seconds,
    )
    stale_inputs = stale_finder(project_root, manifest_path)
    if compilation.get("status") in PENDING_COMPILATION_STATUSES:
        manifest_refresh = {
            "requested": False,
            "passed": False,
            "status": "waitingForUnityImport",
            "reason": (
                "Manifest refresh will be requested after Unity imports the "
                "applied C# paths and compilation passes."
            ),
        }
    elif not compilation.get("passed"):
        manifest_refresh = {
            "requested": False,
            "passed": False,
            "status": "blockedByCompilation",
            "reason": (
                "Manifest refresh was not requested because compilation "
                "did not pass."
            ),
        }
    elif stale_inputs:
        manifest_refresh = request_manifest_refresh(
            project_root,
            manifest_path,
            wait_seconds=manifest_wait_seconds,
        )
    else:
        manifest_refresh = {
            "requested": False,
            "passed": True,
            "status": "skipped",
            "reason": "The architecture manifest is already fresh.",
        }

    stale_inputs = stale_finder(project_root, manifest_path)
    if manifest_refresh.get("requested") and not stale_inputs:
        manifest_refresh["passed"] = True
        manifest_refresh["status"] = "refreshed"
    elif manifest_refresh.get("passed") and stale_inputs:
        manifest_refresh["passed"] = False
        manifest_refresh["status"] = "staleAfterRefresh"
        manifest_refresh["reason"] = (
            "Unity exported a manifest, but newer architecture inputs remain."
        )

    verification = {
        "requested": True,
        "passed": (
            bool(compilation.get("passed"))
            and bool(manifest_refresh.get("passed"))
        ),
        "receipt": receipt_validation,
        "compilation": compilation,
        "manifest": manifest_refresh,
    }
    verification["pending"] = verification_is_pending(verification)
    verification["status"] = (
        "passed"
        if verification["passed"]
        else "pending"
        if verification["pending"]
        else "failed"
    )
    return verification, stale_inputs


def compact_diagnostic(value: str) -> str:
    if len(value) <= MAX_DIAGNOSTIC_CHARACTERS:
        return value
    return value[-MAX_DIAGNOSTIC_CHARACTERS:]


def build_application_report(
    receipt: dict,
    receipt_path: str,
    verification: dict | None,
    manifest_refresh_required: bool,
    applied: bool,
) -> dict:
    verification_requested = verification is not None
    verified = bool(verification and verification.get("passed"))
    pending = verification_is_pending(verification)
    if verified:
        outcome = "verified"
    elif pending:
        outcome = (
            "appliedVerificationPending"
            if applied
            else "verificationPending"
        )
    elif verification_requested:
        outcome = (
            "appliedVerificationFailed"
            if applied
            else "verificationFailed"
        )
    else:
        outcome = "appliedUnverified"

    compilation = (
        verification.get("compilation", {})
        if verification
        else {}
    )
    builds = []
    diagnostics = []
    for build in compilation.get("builds", []):
        builds.append(
            {
                "assembly": build.get("assembly"),
                "passed": build.get("passed"),
                "warnings": build.get("warnings", 0),
                "errors": build.get("errors", 0),
                "elapsedMilliseconds": build.get(
                    "elapsedMilliseconds",
                    0,
                ),
            }
        )
        if not build.get("passed") and build.get("output"):
            diagnostics.append(
                {
                    "assembly": build.get("assembly"),
                    "output": compact_diagnostic(build["output"]),
                }
            )

    retry = (
        "python .agents/skills/unity-architecture/scripts/"
        "query_architecture.py verify-agent-application "
        f"{receipt_path} --compact"
        if receipt_path
        else ""
    )
    next_actions = []
    compilation_status = compilation.get("status")
    manifest_status = (
        verification.get("manifest", {}).get("status")
        if verification
        else ""
    )
    if pending:
        if compilation_status in PENDING_COMPILATION_STATUSES:
            next_actions.append(
                "Open or focus the owning Unity Editor and wait for it to "
                "import the applied C# paths into generated project files."
            )
        elif manifest_status in PENDING_MANIFEST_STATUSES:
            next_actions.append(
                "Open or focus the owning Unity Editor so the pending "
                "manifest request can complete."
            )
        if retry:
            next_actions.append(retry)
    elif not verification_requested:
        if retry:
            next_actions.append(retry)
        else:
            next_actions.append(
                "Application receipt was not saved; inspect the full apply "
                "result before continuing."
            )
    elif not verified:
        receipt_validation = verification.get("receipt", {})
        if receipt_validation.get("valid", True) and retry:
            next_actions.append(retry)
        else:
            next_actions.append(
                "Request a new architecture review because applied file "
                "hashes no longer match the receipt."
            )

    return {
        "schemaVersion": APPLICATION_SCHEMA_VERSION,
        "outcome": outcome,
        "applied": True,
        "appliedThisRun": applied,
        "verified": verified,
        "verificationPending": pending,
        "approvalCode": receipt.get("approvalCode"),
        "receiptPath": receipt_path,
        "files": receipt.get("files", []),
        "assemblies": builds,
        "manifest": {
            "fresh": not manifest_refresh_required,
            "status": (
                verification.get("manifest", {}).get("status")
                if verification
                else "notRequested"
            ),
        },
        "diagnostics": diagnostics,
        "nextActions": next_actions,
        "commitCreated": False,
    }
