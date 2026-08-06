"""Request a manifest export from the Unity Editor already owning a project."""

from __future__ import annotations

import hashlib
import json
import os
import time
import uuid
from pathlib import Path
from typing import Callable


REFRESH_REQUEST_RELATIVE_PATH = Path(
    "Library/UnityArchitect/Architecture/refresh.request"
)
DEFAULT_REFRESH_WAIT_SECONDS = 45
MAX_REFRESH_WAIT_SECONDS = 120


def file_fingerprint(path: Path) -> str:
    if not path.is_file():
        return ""
    try:
        return hashlib.sha256(path.read_bytes()).hexdigest()
    except OSError:
        return ""


def valid_manifest(path: Path) -> bool:
    if not path.is_file():
        return False
    try:
        value = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError):
        return False
    return isinstance(value, dict) and isinstance(
        value.get("schemaVersion"),
        int,
    )


def write_refresh_request(path: Path, token: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(f".{path.name}.{uuid.uuid4().hex}.tmp")
    try:
        temporary.write_text(token, encoding="utf-8", newline="\n")
        os.replace(temporary, path)
    finally:
        temporary.unlink(missing_ok=True)


def request_manifest_refresh(
    project_root: Path,
    manifest_path: Path,
    wait_seconds: int = DEFAULT_REFRESH_WAIT_SECONDS,
    monotonic: Callable[[], float] = time.monotonic,
    sleep: Callable[[float], None] = time.sleep,
) -> dict:
    if wait_seconds < 0 or wait_seconds > MAX_REFRESH_WAIT_SECONDS:
        raise ValueError(
            "Manifest refresh wait seconds must be between "
            f"0 and {MAX_REFRESH_WAIT_SECONDS}."
        )

    request_path = project_root / REFRESH_REQUEST_RELATIVE_PATH
    previous_fingerprint = file_fingerprint(manifest_path)
    token = uuid.uuid4().hex
    started = monotonic()
    try:
        write_refresh_request(request_path, token)
    except OSError as error:
        return {
            "requested": False,
            "passed": False,
            "status": "requestFailed",
            "reason": f"Could not write manifest refresh request: {error}",
            "requestPath": REFRESH_REQUEST_RELATIVE_PATH.as_posix(),
            "waitedMilliseconds": 0,
        }

    deadline = started + wait_seconds
    while True:
        current_fingerprint = file_fingerprint(manifest_path)
        request_pending = request_path.is_file()
        manifest_changed = (
            bool(current_fingerprint)
            and current_fingerprint != previous_fingerprint
            and valid_manifest(manifest_path)
        )
        if not request_pending and manifest_changed:
            return {
                "requested": True,
                "passed": True,
                "status": "refreshed",
                "reason": (
                    "The open Unity Editor refreshed project assets and "
                    "exported a new architecture manifest."
                ),
                "requestPath": (
                    REFRESH_REQUEST_RELATIVE_PATH.as_posix()
                ),
                "waitedMilliseconds": round(
                    (monotonic() - started) * 1000
                ),
            }
        if monotonic() >= deadline:
            return {
                "requested": True,
                "passed": False,
                "status": "pending",
                "reason": (
                    "Manifest refresh is pending. The request will be "
                    "processed when the owning Unity Editor is idle or "
                    "opened again."
                ),
                "requestPath": (
                    REFRESH_REQUEST_RELATIVE_PATH.as_posix()
                ),
                "requestPending": request_pending,
                "manifestChanged": manifest_changed,
                "waitedMilliseconds": round(
                    (monotonic() - started) * 1000
                ),
            }
        sleep(min(0.25, max(0.0, deadline - monotonic())))
