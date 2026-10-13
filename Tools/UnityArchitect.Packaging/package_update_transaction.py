"""Durable recovery for the managed package updater; never owns consumer Game files."""

import contextlib
import hashlib
import json
import os
import re
import shutil
from pathlib import Path


def hashes(folder: Path) -> dict:
    return {path.relative_to(folder).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
            for path in sorted(folder.rglob("*")) if path.is_file()}


def write_json(path: Path, value: dict) -> None:
    temporary = path.with_suffix(".pending")
    with temporary.open("w", encoding="utf-8", newline="\n") as stream:
        json.dump(value, stream, indent=2)
        stream.write("\n")
        stream.flush()
        os.fsync(stream.fileno())
    os.replace(temporary, path)


@contextlib.contextmanager
def operation_lock(consumer: Path):
    root = consumer / "FoundationPackageBackups"
    root.mkdir(exist_ok=True)
    with (root / ".operation.lock").open("a+b") as stream:
        stream.seek(0, os.SEEK_END)
        if stream.tell() == 0:
            stream.write(b"0")
            stream.flush()
        stream.seek(0)
        try:
            if os.name == "nt":
                import msvcrt
                msvcrt.locking(stream.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(stream, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError as error:
            raise ValueError("Another package update/recovery is active.") from error
        try:
            yield
        finally:
            stream.seek(0)
            if os.name == "nt":
                msvcrt.locking(stream.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(stream, fcntl.LOCK_UN)


def pending(consumer: Path) -> list[Path]:
    result = []
    for path in sorted((consumer / "FoundationPackageBackups").glob("*/transaction.json")):
        data = json.loads(path.read_text(encoding="utf-8"))
        if data.get("state") not in ("committed", "recovered"):
            result.append(path)
    return result


def prepare(consumer: Path, backup: Path, staged: Path, names: list[str], documents: dict) -> dict:
    data = {"schemaVersion": 1, "state": "applying", "packages": {}, "documents": {}}
    for name in names:
        target = consumer / "Packages" / name
        data["packages"][name] = {"existed": target.exists(), "before": hashes(target),
                                  "after": hashes(staged / name)}
    for relative, after in documents.items():
        target = consumer / relative
        saved = backup / "Documents" / relative
        saved.parent.mkdir(parents=True, exist_ok=True)
        before = target.read_bytes() if target.exists() else None
        if before is not None:
            shutil.copy2(target, saved)
        data["documents"][relative] = {
            "before": hashlib.sha256(before).hexdigest() if before is not None else None,
            "after": hashlib.sha256(after).hexdigest() if after is not None else None,
        }
    # Durable intent is published before the first consumer package move.
    write_json(backup / "transaction.json", data)
    return data


def restore(consumer: Path, journal: Path) -> None:
    consumer = consumer.resolve()
    backup = journal.parent.resolve()
    if backup.parent != (consumer / "FoundationPackageBackups").resolve():
        raise ValueError("Recovery journal must belong to this consumer.")
    data = json.loads(journal.read_text(encoding="utf-8"))
    if data.get("schemaVersion") != 1 or data.get("state") != "applying":
        raise ValueError("Only an incomplete managed update can be recovered.")
    allowed_documents = {"FoundationRelease.json", "Packages/manifest.json", "Packages/packages-lock.json"}
    if set(data["documents"]) != allowed_documents:
        raise ValueError("Invalid recovery document scope.")
    # Preflight every path before moving anything; preserve concurrent/user edits.
    for name, item in data["packages"].items():
        if not re.fullmatch(r"com\.unityarchitect\.[a-z0-9.-]+", name):
            raise ValueError("Invalid recovery package name.")
        target = consumer / "Packages" / name
        previous = backup / name
        for folder in (target, previous):
            folder.resolve().relative_to(consumer)
            if folder.is_symlink():
                raise ValueError("Recovery does not follow package symlinks.")
        current = hashes(target)
        if target.exists() and current not in (item["before"], item["after"]):
            raise ValueError(f"Package edited after interruption: {name}; preserve changes first.")
        if item["existed"] and current != item["before"] and hashes(previous) != item["before"]:
            raise ValueError(f"Original package backup is missing or changed: {name}")
    for relative, item in data["documents"].items():
        target = consumer / relative
        target.resolve().relative_to(consumer)
        current = hashlib.sha256(target.read_bytes()).hexdigest() if target.exists() else None
        if current not in (item["before"], item["after"]):
            raise ValueError(f"Document edited after interruption: {relative}")
        saved = backup / "Documents" / relative
        if item["before"] is not None:
            if not saved.is_file() or hashlib.sha256(saved.read_bytes()).hexdigest() != item["before"]:
                raise ValueError(f"Original document backup is missing or changed: {relative}")
    for name, item in data["packages"].items():
        target = consumer / "Packages" / name
        if item["existed"] and target.exists() and hashes(target) == item["before"]:
            continue
        if target.exists():
            displaced = backup / "ReplacedPackages" / name
            displaced.parent.mkdir(exist_ok=True)
            target.rename(displaced)
        if item["existed"]:
            (backup / name).rename(target)
    for relative, item in data["documents"].items():
        target = consumer / relative
        if item["before"] is not None:
            temporary = target.with_suffix(target.suffix + ".recovering")
            shutil.copy2(backup / "Documents" / relative, temporary)
            os.replace(temporary, target)
        elif target.exists():
            displaced = backup / "ReplacedDocuments" / relative
            displaced.parent.mkdir(parents=True, exist_ok=True)
            target.rename(displaced)
    data["state"] = "recovered"
    write_json(journal, data)


def recover(consumer: Path) -> dict:
    consumer = consumer.resolve()
    if (consumer / "Temp/UnityLockfile").exists():
        raise ValueError("Close Unity before recovery.")
    with operation_lock(consumer):
        journals = pending(consumer)
        for journal in journals:
            restore(consumer, journal)
    return {"status": "recovered", "transactions": len(journals)}
