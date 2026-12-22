#!/usr/bin/env python3
"""Drive Unity import, compilation, and focused tests through filesystem IPC."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import sys
import time
import uuid
from datetime import datetime, timezone
from pathlib import Path
from typing import Callable, Iterable, Sequence


SCHEMA_VERSION = 1
AUTOMATION_ROOT = Path("Library/UnityArchitect/Automation")
REQUEST_RELATIVE_PATH = AUTOMATION_ROOT / "request.json"
ACTIVE_RELATIVE_PATH = AUTOMATION_ROOT / "active.json"
RESULT_RELATIVE_PATH = AUTOMATION_ROOT / "result.json"
QUEUE_RELATIVE_PATH = AUTOMATION_ROOT / "queue"
DEFAULT_QUEUE_TIMEOUT_SECONDS = 600
TERMINAL_STATUSES = {"passed", "failed", "rejected"}
EXCLUDED_ROOTS = {
    ".git",
    "Library",
    "Logs",
    "obj",
    "Temp",
    "UserSettings",
}
MINIMUM_TIMEOUT_SECONDS = 5
MAXIMUM_TIMEOUT_SECONDS = 600
DEFAULT_TEST_RUNNER = "unity-test-runner"
NUNIT_CONTRACT_RUNNER = "nunit-contract"
TEST_RUNNERS = {DEFAULT_TEST_RUNNER, NUNIT_CONTRACT_RUNNER}
OPERATIONS = ("compile", "test", "command")
COMMAND_NAME = re.compile(r"^[a-z]+(\.[a-z]+)*$")


class AutomationInputError(ValueError):
    """Raised when a request cannot be represented safely."""


def project_root_from_script() -> Path:
    return Path(__file__).resolve().parents[2]


def utc_timestamp() -> str:
    return (
        datetime.now(timezone.utc)
        .isoformat(timespec="microseconds")
        .replace("+00:00", "Z")
    )


def file_sha256(path: Path) -> str:
    algorithm = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            algorithm.update(chunk)
    return algorithm.hexdigest()


def normalize_source_path(project_root: Path, raw_path: str) -> tuple[str, Path]:
    if not raw_path or not raw_path.strip():
        raise AutomationInputError("Source paths must be non-empty.")

    candidate_path = Path(raw_path)
    if candidate_path.is_absolute():
        candidate = candidate_path.resolve(strict=False)
    else:
        candidate = (project_root / candidate_path).resolve(strict=False)

    root = project_root.resolve(strict=True)
    try:
        common = os.path.commonpath(
            [os.path.normcase(str(root)), os.path.normcase(str(candidate))]
        )
    except ValueError as error:
        raise AutomationInputError(
            f"Source path '{raw_path}' is outside the project."
        ) from error

    if common != os.path.normcase(str(root)):
        raise AutomationInputError(
            f"Source path '{raw_path}' is outside the project."
        )

    relative = candidate.relative_to(root).as_posix()
    segments = relative.split("/")
    if (
        not relative
        or any(segment in {"", ".", ".."} for segment in segments)
        or segments[0].casefold()
        in {value.casefold() for value in EXCLUDED_ROOTS}
    ):
        raise AutomationInputError(
            f"Source path '{raw_path}' identifies generated or invalid state."
        )

    if candidate.is_dir():
        raise AutomationInputError(
            f"Source path '{relative}' identifies a directory."
        )

    return relative, candidate


def build_source_entries(
    project_root: Path,
    paths: Iterable[str],
) -> list[dict]:
    entries: list[dict] = []
    identities: set[str] = set()
    for raw_path in paths:
        relative, candidate = normalize_source_path(project_root, raw_path)
        if relative in identities:
            raise AutomationInputError(
                f"Duplicate source path '{relative}' is not allowed."
            )
        identities.add(relative)

        exists = candidate.is_file()
        entries.append(
            {
                "path": relative,
                "exists": exists,
                "sha256": file_sha256(candidate) if exists else "",
            }
        )

    if not entries:
        raise AutomationInputError("At least one source path is required.")

    return sorted(entries, key=lambda value: value["path"])


def aggregate_source_hash(entries: Sequence[dict]) -> str:
    canonical = "".join(
        f"{entry['path']}\0"
        f"{'1' if entry['exists'] else '0'}\0"
        f"{entry['sha256']}\n"
        for entry in sorted(entries, key=lambda value: value["path"])
    )
    return hashlib.sha256(canonical.encode("utf-8")).hexdigest()


def build_request(
    operation: str,
    source_entries: Sequence[dict],
    assemblies: Sequence[str],
    test_names: Sequence[str],
    timeout_seconds: int,
    token: str | None = None,
    requested_utc: str | None = None,
    test_runner: str = DEFAULT_TEST_RUNNER,
    command_name: str = "",
    command_arguments: dict | None = None,
) -> dict:
    if operation not in OPERATIONS:
        raise AutomationInputError(f"Unsupported operation '{operation}'.")
    if operation == "command":
        if not COMMAND_NAME.match(command_name or ""):
            raise AutomationInputError(
                "A command request needs a command name such as 'prefab.render'."
            )
        if test_names:
            raise AutomationInputError("Command requests must not name tests.")
    elif command_name:
        raise AutomationInputError("Only command requests can name a command.")
    if not assemblies or any(not value.strip() for value in assemblies):
        raise AutomationInputError(
            "At least one non-empty assembly is required."
        )
    if len(set(assemblies)) != len(assemblies):
        raise AutomationInputError("Duplicate assemblies are not allowed.")
    if len(set(test_names)) != len(test_names):
        raise AutomationInputError("Duplicate test names are not allowed.")
    if test_runner not in TEST_RUNNERS:
        raise AutomationInputError(
            f"Unsupported test runner '{test_runner}'."
        )
    if operation != "test" and test_runner != DEFAULT_TEST_RUNNER:
        raise AutomationInputError(
            "Only test requests can select a test runner."
        )
    if (
        operation == "test"
        and test_runner == NUNIT_CONTRACT_RUNNER
        and not test_names
    ):
        raise AutomationInputError(
            "The NUnit contract runner requires at least one exact "
            "fixture name."
        )
    if (
        timeout_seconds < MINIMUM_TIMEOUT_SECONDS
        or timeout_seconds > MAXIMUM_TIMEOUT_SECONDS
    ):
        raise AutomationInputError(
            f"Timeout must be between {MINIMUM_TIMEOUT_SECONDS} and "
            f"{MAXIMUM_TIMEOUT_SECONDS} seconds."
        )

    return {
        "schemaVersion": SCHEMA_VERSION,
        "token": token or uuid.uuid4().hex,
        "operation": operation,
        "sourceHash": aggregate_source_hash(source_entries),
        "sourceEntries": list(source_entries),
        "requiredAssemblies": list(assemblies),
        "testMode": "EditMode" if operation == "test" else "",
        "testRunner": test_runner,
        "testNames": list(test_names),
        "timeoutSeconds": timeout_seconds,
        "requestedUtc": requested_utc or utc_timestamp(),
        "commandName": command_name if operation == "command" else "",
        "commandArguments": (
            json.dumps(command_arguments or {}, ensure_ascii=False)
            if operation == "command"
            else ""
        ),
    }


def write_json_atomic(path: Path, value: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(f".{path.name}.{uuid.uuid4().hex}.tmp")
    try:
        temporary.write_text(
            json.dumps(value, indent=2, ensure_ascii=False) + "\n",
            encoding="utf-8",
            newline="\n",
        )
        os.replace(temporary, path)
    finally:
        temporary.unlink(missing_ok=True)


def read_json(path: Path) -> dict | None:
    if not path.is_file():
        return None
    try:
        value = json.loads(path.read_text(encoding="utf-8-sig"))
    except (OSError, json.JSONDecodeError):
        return None
    return value if isinstance(value, dict) else None


def terminal_result_matches(result: dict, request: dict) -> bool:
    return (
        result.get("schemaVersion") == SCHEMA_VERSION
        and result.get("token") == request["token"]
        and result.get("operation") == request["operation"]
        and result.get("sourceHash") == request["sourceHash"]
        and result.get("status") in TERMINAL_STATUSES
    )


def summarize_result(result: dict) -> dict:
    """Keep terminal evidence compact without hiding fail-closed signals."""
    summary: dict = {}
    for key in (
        "status",
        "reason",
        "schemaVersion",
        "token",
        "operation",
        "sourceHash",
        "startedUtc",
        "completedUtc",
    ):
        if key in result:
            summary[key] = result[key]

    required_assemblies = result.get("requiredAssemblies")
    discovered_assemblies = result.get("discoveredAssemblies")
    if isinstance(required_assemblies, list):
        summary["requiredAssemblies"] = required_assemblies
    if isinstance(discovered_assemblies, list):
        summary["discoveredAssemblyCount"] = len(discovered_assemblies)
        if isinstance(required_assemblies, list):
            discovered = set(discovered_assemblies)
            missing = [
                assembly
                for assembly in required_assemblies
                if assembly not in discovered
            ]
            summary["requiredAssembliesVerified"] = not missing
            if missing:
                summary["missingAssemblies"] = missing

    for key in (
        "compilerErrorCount",
        "compilerWarningCount",
        "testCount",
        "passedCount",
        "failedCount",
        "skippedCount",
        "inconclusiveCount",
        "durationSeconds",
        "nunitXmlPath",
        "requestPending",
        "active",
        "waitedMilliseconds",
    ):
        if key in result:
            summary[key] = result[key]

    for key in ("compilerDiagnostics", "testFailures"):
        value = result.get(key)
        if value:
            summary[key] = value

    if result.get("commandName"):
        summary["commandName"] = result["commandName"]
        summary["commandOutput"] = parse_command_output(result.get("commandOutput"))

    return summary


def parse_command_output(raw: object) -> object:
    if not isinstance(raw, str) or not raw.strip():
        return {}
    try:
        return json.loads(raw)
    except json.JSONDecodeError:
        return {"unparsed": raw}


def read_command_arguments(raw: str | None) -> dict:
    if not raw:
        return {}
    path = Path(raw)
    text = path.read_text(encoding="utf-8-sig") if path.is_file() else raw
    try:
        value = json.loads(text)
    except json.JSONDecodeError as error:
        raise AutomationInputError(f"Command arguments are not JSON: {error}") from error
    if not isinstance(value, dict):
        raise AutomationInputError("Command arguments must be a JSON object.")
    return value


def is_process_alive(pid: int) -> bool:
    """Reports whether a process exists without signalling it (os.kill terminates on Windows)."""
    if pid <= 0:
        return False
    if os.name != "nt":
        try:
            os.kill(pid, 0)
        except ProcessLookupError:
            return False
        except PermissionError:
            return True
        return True

    import ctypes

    kernel32 = ctypes.windll.kernel32
    handle = kernel32.OpenProcess(0x1000, False, pid)  # PROCESS_QUERY_LIMITED_INFORMATION
    if not handle:
        return False
    try:
        exit_code = ctypes.c_ulong()
        if not kernel32.GetExitCodeProcess(handle, ctypes.byref(exit_code)):
            return False
        return exit_code.value == 259  # STILL_ACTIVE
    finally:
        kernel32.CloseHandle(handle)


def create_ticket(queue_path: Path) -> Path:
    queue_path.mkdir(parents=True, exist_ok=True)
    ticket = queue_path / f"{time.time_ns():020d}-{os.getpid()}-{uuid.uuid4().hex}.json"
    write_json_atomic(ticket, {"pid": os.getpid(), "createdUtc": utc_timestamp()})
    return ticket


def live_tickets(
    queue_path: Path,
    process_alive: Callable[[int], bool] = is_process_alive,
) -> list[Path]:
    """Returns waiting tickets in arrival order, removing those whose process has exited."""
    tickets: list[Path] = []
    for ticket in sorted(queue_path.glob("*.json")):
        owner = read_json(ticket)
        pid = owner.get("pid") if owner else None
        if isinstance(pid, int) and process_alive(pid):
            tickets.append(ticket)
        elif owner is not None:
            ticket.unlink(missing_ok=True)
    return tickets


def wait_for_turn(
    project_root: Path,
    ticket: Path,
    timeout_seconds: int,
    monotonic: Callable[[], float] = time.monotonic,
    sleep: Callable[[float], None] = time.sleep,
    process_alive: Callable[[int], bool] = is_process_alive,
) -> bool:
    """Waits until the ticket is first in line and the Editor holds no request."""
    deadline = monotonic() + timeout_seconds
    request_path = project_root / REQUEST_RELATIVE_PATH
    active_path = project_root / ACTIVE_RELATIVE_PATH
    while True:
        tickets = live_tickets(ticket.parent, process_alive)
        if (
            tickets
            and tickets[0] == ticket
            and not request_path.is_file()
            and not active_path.is_file()
        ):
            return True
        if monotonic() >= deadline:
            return False
        sleep(0.25)


def request_with_queue(
    project_root: Path,
    request: dict,
    wait_seconds: int,
    queue_timeout_seconds: int,
) -> tuple[dict, int]:
    """Holds a queue ticket from before submission until the result is read."""
    ticket = create_ticket(project_root / QUEUE_RELATIVE_PATH)
    try:
        if not wait_for_turn(project_root, ticket, queue_timeout_seconds):
            return (
                {
                    "status": "queued",
                    "reason": (
                        "Another Unity automation request kept the Editor "
                        f"busy for {queue_timeout_seconds} seconds."
                    ),
                },
                3,
            )
        return request_and_wait(project_root, request, wait_seconds)
    finally:
        ticket.unlink(missing_ok=True)


def request_and_wait(
    project_root: Path,
    request: dict,
    wait_seconds: int,
    monotonic: Callable[[], float] = time.monotonic,
    sleep: Callable[[float], None] = time.sleep,
) -> tuple[dict, int]:
    request_path = project_root / REQUEST_RELATIVE_PATH
    active_path = project_root / ACTIVE_RELATIVE_PATH
    result_path = project_root / RESULT_RELATIVE_PATH

    if request_path.is_file() or active_path.is_file():
        return (
            {
                "status": "busy",
                "reason": (
                    "Another Unity automation request is pending or active."
                ),
                "requestPending": request_path.is_file(),
                "active": active_path.is_file(),
            },
            2,
        )

    write_json_atomic(request_path, request)
    started = monotonic()
    deadline = started + wait_seconds
    while True:
        result = read_json(result_path)
        if result is not None and terminal_result_matches(result, request):
            return result, 0 if result["status"] == "passed" else 1

        now = monotonic()
        if now >= deadline:
            return (
                {
                    "schemaVersion": SCHEMA_VERSION,
                    "token": request["token"],
                    "operation": request["operation"],
                    "sourceHash": request["sourceHash"],
                    "status": "pending",
                    "reason": (
                        "The request is still pending. Unity may be closed, "
                        "busy, or waiting for compilation or tests."
                    ),
                    "requestPending": request_path.is_file(),
                    "active": active_path.is_file(),
                    "waitedMilliseconds": round((now - started) * 1000),
                },
                3,
            )

        sleep(min(0.25, max(0.0, deadline - now)))


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description=(
            "Ask the open Unity Editor to refresh source, compile requested "
            "assemblies, and optionally run focused Edit Mode tests."
        )
    )
    parser.add_argument(
        "operation",
        choices=OPERATIONS,
    )
    parser.add_argument(
        "--command",
        default="",
        dest="command_name",
        help="Command to run with the command operation, such as prefab.render.",
    )
    parser.add_argument(
        "--arguments",
        default=None,
        dest="command_arguments",
        help="Command arguments: a JSON object, or the path of a JSON file.",
    )
    parser.add_argument(
        "--project-root",
        type=Path,
        default=project_root_from_script(),
    )
    parser.add_argument(
        "--path",
        action="append",
        required=True,
        dest="paths",
        help=(
            "Changed project path to bind into the freshness hash. "
            "Repeat for multiple paths."
        ),
    )
    parser.add_argument(
        "--assembly",
        action="append",
        required=True,
        dest="assemblies",
        help="Required assembly name without .dll. Repeat as needed.",
    )
    parser.add_argument(
        "--test-name",
        action="append",
        default=[],
        dest="test_names",
        help="Optional fully qualified focused test name.",
    )
    parser.add_argument(
        "--runner",
        choices=tuple(sorted(TEST_RUNNERS)),
        default=DEFAULT_TEST_RUNNER,
        help=(
            "Test execution backend. nunit-contract accepts only exact "
            "NUnit fixture names with a direct "
            '[Property("UnityArchitect.NUnitContract", "ContextFree")] '
            "declaration and bypasses Unity Test Runner prebuild lifecycle. "
            "Use unity-test-runner for unknown compatibility or Unity context/PlayerLoop."
        ),
    )
    parser.add_argument(
        "--wait-seconds",
        type=int,
        default=180,
    )
    parser.add_argument(
        "--queue-timeout",
        type=int,
        default=DEFAULT_QUEUE_TIMEOUT_SECONDS,
        help="Seconds to wait in line while another request uses the Editor.",
    )
    parser.add_argument(
        "--no-queue",
        action="store_true",
        help="Report busy at once instead of waiting in line.",
    )
    parser.add_argument(
        "--full-result",
        action="store_true",
        help="Print the complete Unity result instead of the compact summary.",
    )
    return parser


def main(argv: Sequence[str] | None = None) -> int:
    arguments = build_parser().parse_args(argv)
    try:
        project_root = arguments.project_root.resolve(strict=True)
        if not (project_root / "Assets").is_dir():
            raise AutomationInputError(
                f"'{project_root}' is not a Unity project root."
            )
        source_entries = build_source_entries(
            project_root,
            arguments.paths,
        )
        request = build_request(
            arguments.operation,
            source_entries,
            arguments.assemblies,
            arguments.test_names,
            arguments.wait_seconds,
            test_runner=arguments.runner,
            command_name=arguments.command_name,
            command_arguments=read_command_arguments(arguments.command_arguments),
        )
        if arguments.no_queue:
            result, exit_code = request_and_wait(
                project_root,
                request,
                arguments.wait_seconds,
            )
        else:
            result, exit_code = request_with_queue(
                project_root,
                request,
                arguments.wait_seconds,
                arguments.queue_timeout,
            )
    except (AutomationInputError, OSError) as error:
        result = {
            "status": "requestFailed",
            "reason": str(error),
        }
        exit_code = 2

    output = result if arguments.full_result else summarize_result(result)
    print(json.dumps(output, indent=2, ensure_ascii=False))
    return exit_code


if __name__ == "__main__":
    sys.exit(main())
