#!/usr/bin/env python3
"""Run Edit Mode tests for several sessions in parallel through reusable project slots.

Unity locks a project folder to one process. A slot is a separate project folder with its own warm Library whose
Assets, Packages and ProjectSettings are junctions to one session's git worktree, so each session tests its own code
in its own batch-mode Unity while the developer's Editor keeps the main project open. A session keeps its slot
between runs, so later runs only recompile what the session changed. When every slot is busy, a run waits in line.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import time
import xml.etree.ElementTree as ElementTree
from datetime import datetime, timezone
from pathlib import Path
from typing import Callable, Sequence

sys.path.insert(0, str(Path(__file__).resolve().parent))
import unity_automation as automation  # noqa: E402

PROJECT_FOLDERS = ("Assets", "Packages", "ProjectSettings")
DEFAULT_MAX_SLOTS = 3
DEFAULT_QUEUE_TIMEOUT_SECONDS = 1800
DEFAULT_RUN_TIMEOUT_SECONDS = 1800
SESSION_NAME = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")
LOCAL_PACKAGE = re.compile(r'"file:\.\./([^/"\\]+)')


class SlotError(RuntimeError):
    """Raised when a slot, worktree or Unity run cannot be prepared safely."""


def default_slots_root(project_root: Path) -> Path:
    # Under the home folder: Microsoft Store Python redirects writes under %LOCALAPPDATA% where Unity cannot see them.
    return Path.home() / ".unityarchitect-slots" / project_root.name


def default_worktree(project_root: Path, session: str) -> Path:
    return project_root.parent / f"{project_root.name}-sessions" / session


def validate_session(session: str) -> str:
    if not SESSION_NAME.fullmatch(session or ""):
        raise SlotError(f"Session name '{session}' must be 1-64 letters, digits, '.', '_' or '-'.")
    return session


def linked_folders(project_root: Path) -> list[str]:
    """Project folders a slot links: the Unity folders plus local package folders the manifest names."""
    names = list(PROJECT_FOLDERS)
    manifest = project_root / "Packages" / "manifest.json"
    if manifest.is_file():
        for name in LOCAL_PACKAGE.findall(manifest.read_text(encoding="utf-8-sig")):
            if name not in names and name != "..":
                names.append(name)
    return names


def find_unity(project_root: Path) -> Path:
    override = os.environ.get("UNITY_EXE")
    if override:
        return Path(override)
    version_file = project_root / "ProjectSettings" / "ProjectVersion.txt"
    match = re.search(r"m_EditorVersion:\s*(\S+)", version_file.read_text(encoding="utf-8"))
    if match is None:
        raise SlotError(f"{version_file} names no editor version.")
    roots = [Path(os.environ.get("ProgramFiles", r"C:\Program Files")) / "Unity" / "Hub" / "Editor"]
    hub_setting = Path(os.environ.get("APPDATA", "")) / "UnityHub" / "secondaryInstallPath.json"
    if hub_setting.is_file():
        secondary = json.loads(hub_setting.read_text(encoding="utf-8-sig") or '""')
        if secondary:
            roots.append(Path(secondary))
    for root in roots:
        candidate = root / match.group(1) / "Editor" / "Unity.exe"
        if candidate.is_file():
            return candidate
    raise SlotError(f"Unity {match.group(1)} is not installed; set UNITY_EXE.")


def is_link(path: Path) -> bool:
    return path.is_symlink() or (hasattr(path, "is_junction") and path.is_junction())


def link_folder(link: Path, target: Path) -> None:
    if is_link(link):
        os.rmdir(link)
    elif link.exists():
        raise SlotError(f"{link} is a real folder, not a slot link; refusing to replace it.")
    if os.name == "nt":
        result = subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(target)], capture_output=True, text=True)
        if result.returncode != 0:
            raise SlotError(f"Could not link {link} to {target}: {result.stdout}{result.stderr}".strip())
    else:
        link.symlink_to(target, target_is_directory=True)


def unlink_folders(slot: Path, names: Sequence[str]) -> None:
    for name in names:
        link = slot / name
        if is_link(link):
            os.rmdir(link)


def point_slot(slot: Path, worktree: Path, project_root: Path) -> None:
    """Links every project folder of the slot to the worktree, or to the main project when the worktree lacks it."""
    for name in linked_folders(worktree):
        source = worktree / name if (worktree / name).is_dir() else project_root / name
        if not source.is_dir():
            raise SlotError(f"Neither {worktree} nor {project_root} has '{name}'.")
        link_folder(slot / name, source)


def clear_read_only(function: Callable[[str], None], path: str, _: BaseException) -> None:
    """Lets rmtree delete files Unity keeps read-only, such as Library/PackageCache content."""
    os.chmod(path, stat.S_IWRITE)
    function(path)


def copy_library(project_root: Path, slot: Path) -> None:
    source = project_root / "Library"
    if not source.is_dir():
        return
    if os.name == "nt":
        result = subprocess.run(
            ["robocopy", str(source), str(slot / "Library"), "/E", "/MT:16", "/NFL", "/NDL", "/NJH", "/NJS", "/NP"],
            capture_output=True, text=True)
        if result.returncode >= 8:
            raise SlotError(f"Copying Library failed (robocopy {result.returncode}).")
    else:
        shutil.copytree(source, slot / "Library", dirs_exist_ok=True)


class SlotPool:
    """Assigns slots to sessions with one lock file per running slot. Single process per call; files are the state."""

    def __init__(
        self,
        root: Path,
        max_slots: int,
        process_alive: Callable[[int], bool] = automation.is_process_alive,
    ):
        self.root = root
        self.max_slots = max_slots
        self.process_alive = process_alive

    def slot_path(self, index: int) -> Path:
        return self.root / f"slot{index}"

    def state(self, index: int) -> dict:
        return automation.read_json(self.slot_path(index) / "slot.json") or {}

    def is_locked(self, index: int) -> bool:
        lock = self.root / f"slot{index}.lock"
        owner = automation.read_json(lock)
        if owner and isinstance(owner.get("pid"), int) and self.process_alive(owner["pid"]):
            return True
        lock.unlink(missing_ok=True)
        return False

    def try_lock(self, index: int, session: str) -> bool:
        self.root.mkdir(parents=True, exist_ok=True)
        if self.is_locked(index):
            return False
        lock = self.root / f"slot{index}.lock"
        try:
            descriptor = os.open(lock, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
        except FileExistsError:
            return False
        with os.fdopen(descriptor, "w", encoding="utf-8") as stream:
            json.dump({"pid": os.getpid(), "session": session}, stream)
        return True

    def unlock(self, index: int) -> None:
        (self.root / f"slot{index}.lock").unlink(missing_ok=True)

    def candidates(self, session: str) -> list[int]:
        """Slot order for a session: its own slot, then a new slot, then the least recently used other slot."""
        indexes = range(1, self.max_slots + 1)
        own = [index for index in indexes if self.state(index).get("session") == session]
        new = [index for index in indexes if not self.slot_path(index).exists()]
        others = sorted(
            (index for index in indexes if index not in own and index not in new),
            key=lambda index: self.state(index).get("lastUsedUtc", ""))
        return own + new[:1] + others

    def acquire(
        self,
        session: str,
        timeout_seconds: int,
        monotonic: Callable[[], float] = time.monotonic,
        sleep: Callable[[float], None] = time.sleep,
    ) -> int | None:
        deadline = monotonic() + timeout_seconds
        while True:
            for index in self.candidates(session):
                if self.try_lock(index, session):
                    return index
            if monotonic() >= deadline:
                return None
            sleep(1.0)


def ensure_worktree(project_root: Path, worktree: Path) -> None:
    if (worktree / "Assets").is_dir():
        return
    worktree.parent.mkdir(parents=True, exist_ok=True)
    result = subprocess.run(
        ["git", "-C", str(project_root), "worktree", "add", "--detach", str(worktree), "HEAD"],
        capture_output=True, text=True)
    if result.returncode != 0:
        raise SlotError(f"git worktree add failed: {result.stderr.strip()}")


def prepare_slot(pool: SlotPool, index: int, session: str, worktree: Path, project_root: Path) -> Path:
    slot = pool.slot_path(index)
    if not slot.exists():
        slot.mkdir(parents=True)
        copy_library(project_root, slot)
    point_slot(slot, worktree, project_root)
    automation.write_json_atomic(slot / "slot.json", {
        "session": session,
        "worktree": str(worktree),
        "lastUsedUtc": automation.utc_timestamp(),
    })
    return slot


def read_test_results(xml_path: Path, log_path: Path) -> dict:
    if not xml_path.is_file():
        log = log_path.read_text(encoding="utf-8", errors="replace") if log_path.is_file() else ""
        errors = sorted(set(re.findall(r"^.*error CS\d+.*$", log, re.MULTILINE)))
        return {"status": "rejected", "reason": "Unity wrote no test results.", "compilerDiagnostics": errors[:20]}
    run = ElementTree.parse(xml_path).getroot()
    failures = [
        {"name": case.get("fullname"), "message": (case.findtext("failure/message") or "").strip()[:2000]}
        for case in run.iter("test-case") if case.get("result") == "Failed"
    ]
    counts = {key: int(run.get(key, "0")) for key in ("total", "passed", "failed", "skipped", "inconclusive")}
    status = "passed" if counts["failed"] == 0 and counts["total"] > 0 else "failed"
    result = {
        "status": status,
        "testCount": counts["total"],
        "passedCount": counts["passed"],
        "failedCount": counts["failed"],
        "skippedCount": counts["skipped"],
        "inconclusiveCount": counts["inconclusive"],
    }
    if counts["total"] == 0:
        result["reason"] = "The filter discovered no tests."
    if failures:
        result["testFailures"] = failures
    return result


def run_tests(
    unity: Path,
    slot: Path,
    session: str,
    assemblies: Sequence[str],
    test_names: Sequence[str],
    timeout_seconds: int,
) -> dict:
    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S")
    results = slot.parent / "results"
    results.mkdir(parents=True, exist_ok=True)
    xml_path = results / f"{session}-{stamp}.xml"
    log_path = results / f"{session}-{stamp}.log"
    command = [
        str(unity), "-batchmode", "-projectPath", str(slot), "-runTests", "-testPlatform", "EditMode",
        "-assemblyNames", ";".join(assemblies), "-testResults", str(xml_path), "-logFile", str(log_path),
    ]
    if test_names:
        command += ["-testFilter", ";".join(test_names)]
    started = time.monotonic()
    try:
        subprocess.run(command, timeout=timeout_seconds, check=False)
    except subprocess.TimeoutExpired:
        return {"status": "rejected", "reason": f"Unity did not finish in {timeout_seconds} seconds.",
                "logPath": str(log_path)}
    result = read_test_results(xml_path, log_path)
    result.update({"durationSeconds": round(time.monotonic() - started), "nunitXmlPath": str(xml_path),
                   "logPath": str(log_path)})
    return result


def command_test(arguments: argparse.Namespace, project_root: Path) -> tuple[dict, int]:
    session = validate_session(arguments.session)
    worktree = (arguments.worktree or default_worktree(project_root, session)).resolve()
    ensure_worktree(project_root, worktree)
    pool = SlotPool(arguments.slots_root or default_slots_root(project_root), arguments.max_slots)
    index = pool.acquire(session, arguments.queue_timeout)
    if index is None:
        return {"status": "queued", "reason": f"Every slot stayed busy for {arguments.queue_timeout} seconds."}, 3
    try:
        slot = prepare_slot(pool, index, session, worktree, project_root)
        result = run_tests(find_unity(project_root), slot, session, arguments.assemblies, arguments.test_names,
                           arguments.run_timeout)
    finally:
        pool.unlock(index)
    result.update({"session": session, "slot": index, "worktree": str(worktree)})
    return result, 0 if result["status"] == "passed" else 1


def command_list(arguments: argparse.Namespace, project_root: Path) -> tuple[dict, int]:
    pool = SlotPool(arguments.slots_root or default_slots_root(project_root), arguments.max_slots)
    slots = []
    for index in range(1, arguments.max_slots + 1):
        if pool.slot_path(index).exists():
            slots.append({"slot": index, "busy": pool.is_locked(index), **pool.state(index)})
    return {"status": "passed", "root": str(pool.root), "slots": slots}, 0


def command_release(arguments: argparse.Namespace, project_root: Path) -> tuple[dict, int]:
    """Deletes the session's slot (links first, so no linked folder is touched) and optionally its worktree."""
    session = validate_session(arguments.session)
    pool = SlotPool(arguments.slots_root or default_slots_root(project_root), arguments.max_slots)
    released = []
    for index in range(1, arguments.max_slots + 1):
        state = pool.state(index)
        if state.get("session") != session:
            continue
        if not pool.try_lock(index, session):
            return {"status": "rejected", "reason": f"Slot {index} is running tests."}, 1
        try:
            slot = pool.slot_path(index)
            unlink_folders(slot, linked_folders(Path(state.get("worktree", project_root))) + list(PROJECT_FOLDERS))
            if any(is_link(child) for child in slot.iterdir()):
                raise SlotError(f"{slot} still holds a link; not deleting it.")
            shutil.rmtree(slot, onexc=clear_read_only)
            released.append(index)
        finally:
            pool.unlock(index)
    if arguments.remove_worktree:
        worktree = (arguments.worktree or default_worktree(project_root, session)).resolve()
        subprocess.run(["git", "-C", str(project_root), "worktree", "remove", "--force", str(worktree)],
                       capture_output=True, text=True, check=False)
    return {"status": "passed", "session": session, "releasedSlots": released}, 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project-root", type=Path, default=automation.project_root_from_script())
    parser.add_argument("--slots-root", type=Path)
    parser.add_argument("--max-slots", type=int, default=DEFAULT_MAX_SLOTS)
    commands = parser.add_subparsers(dest="command", required=True)
    test = commands.add_parser("test", help="Run Edit Mode tests of a session in its slot.")
    test.add_argument("--session", required=True)
    test.add_argument("--worktree", type=Path, help="Session code folder; default <repo>-sessions/<session>.")
    test.add_argument("--assembly", action="append", required=True, dest="assemblies")
    test.add_argument("--test-name", action="append", default=[], dest="test_names")
    test.add_argument("--queue-timeout", type=int, default=DEFAULT_QUEUE_TIMEOUT_SECONDS)
    test.add_argument("--run-timeout", type=int, default=DEFAULT_RUN_TIMEOUT_SECONDS)
    commands.add_parser("list", help="Show slots, their sessions and whether they are running.")
    release = commands.add_parser("release", help="Delete a session's slot.")
    release.add_argument("--session", required=True)
    release.add_argument("--worktree", type=Path)
    release.add_argument("--remove-worktree", action="store_true")
    return parser


def main(argv: Sequence[str] | None = None) -> int:
    arguments = build_parser().parse_args(argv)
    handlers = {"test": command_test, "list": command_list, "release": command_release}
    try:
        project_root = arguments.project_root.resolve(strict=True)
        if not (project_root / "Assets").is_dir():
            raise SlotError(f"'{project_root}' is not a Unity project root.")
        result, exit_code = handlers[arguments.command](arguments, project_root)
    except (SlotError, OSError, subprocess.SubprocessError) as error:
        result, exit_code = {"status": "requestFailed", "reason": str(error)}, 2
    print(json.dumps(result, indent=2, ensure_ascii=False))
    return exit_code


if __name__ == "__main__":
    sys.exit(main())
