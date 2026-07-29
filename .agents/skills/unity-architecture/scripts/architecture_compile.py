"""Compile applied agent changes without mutating Unity project files."""

from __future__ import annotations

import re
import shutil
import subprocess
import time
import xml.etree.ElementTree as ElementTree
from pathlib import Path
from typing import Callable


MAX_BUILD_OUTPUT_CHARACTERS = 20_000
DEFAULT_WAIT_SECONDS = 30
MAX_WAIT_SECONDS = 120
DEFAULT_COMPILE_TIMEOUT_SECONDS = 180


def normalize_project_path(value: str) -> str:
    return str(value or "").replace("\\", "/").lstrip("./").casefold()


def csharp_operation_paths(proposal: dict) -> list[str]:
    return sorted(
        {
            str(operation.get("path") or "").replace("\\", "/")
            for operation in proposal.get("operations", [])
            if str(operation.get("path") or "")
            .removesuffix(".meta")
            .endswith(".cs")
            and not str(operation.get("path") or "").endswith(".meta")
        }
    )


def affected_assemblies(proposal: dict) -> list[str]:
    result = []
    for value in proposal.get("affectedAssemblies", []):
        assembly = str(value or "")
        if (
            assembly
            and "/" not in assembly
            and "\\" not in assembly
            and assembly not in result
        ):
            result.append(assembly)
    return sorted(result)


def compile_includes(project_path: Path) -> set[str]:
    try:
        root = ElementTree.parse(project_path).getroot()
    except (ElementTree.ParseError, OSError):
        return set()

    includes = set()
    for element in root.iter():
        if element.tag.rsplit("}", 1)[-1] != "Compile":
            continue
        include = element.attrib.get("Include")
        if include:
            includes.add(normalize_project_path(include))
    return includes


def inspect_project_readiness(
    project_root: Path,
    proposal: dict,
) -> dict:
    assemblies = affected_assemblies(proposal)
    sources = csharp_operation_paths(proposal)
    project_files = {
        assembly: project_root / f"{assembly}.csproj"
        for assembly in assemblies
    }
    missing_projects = [
        path.name
        for path in project_files.values()
        if not path.is_file()
    ]
    included_sources = set()
    for path in project_files.values():
        if path.is_file():
            included_sources.update(compile_includes(path))
    missing_sources = [
        path
        for path in sources
        if normalize_project_path(path) not in included_sources
    ]
    return {
        "ready": not missing_projects and not missing_sources,
        "assemblies": assemblies,
        "csharpPaths": sources,
        "missingProjectFiles": missing_projects,
        "missingCsharpPaths": missing_sources,
    }


def wait_for_project_readiness(
    project_root: Path,
    proposal: dict,
    wait_seconds: int = DEFAULT_WAIT_SECONDS,
    monotonic: Callable[[], float] = time.monotonic,
    sleep: Callable[[float], None] = time.sleep,
) -> dict:
    if wait_seconds < 0 or wait_seconds > MAX_WAIT_SECONDS:
        raise ValueError(
            f"Compile wait seconds must be between 0 and {MAX_WAIT_SECONDS}."
        )

    started = monotonic()
    deadline = started + wait_seconds
    while True:
        state = inspect_project_readiness(project_root, proposal)
        if state["ready"] or monotonic() >= deadline:
            state["waitedMilliseconds"] = round(
                (monotonic() - started) * 1000
            )
            return state
        sleep(min(0.25, max(0.0, deadline - monotonic())))


def compact_output(value: str) -> str:
    if len(value) <= MAX_BUILD_OUTPUT_CHARACTERS:
        return value
    half = MAX_BUILD_OUTPUT_CHARACTERS // 2
    return (
        value[:half]
        + "\n... build output truncated ...\n"
        + value[-half:]
    )


def output_count(output: str, label: str) -> int:
    matches = re.findall(
        rf"^\s*(\d+)\s+{re.escape(label)}\(s\)\s*$",
        output,
        flags=re.IGNORECASE | re.MULTILINE,
    )
    return int(matches[-1]) if matches else 0


def verify_agent_compilation(
    project_root: Path,
    proposal: dict,
    wait_seconds: int = DEFAULT_WAIT_SECONDS,
    compile_timeout_seconds: int = DEFAULT_COMPILE_TIMEOUT_SECONDS,
    dotnet_path: str | None = None,
    command_runner: Callable[..., subprocess.CompletedProcess[str]] = (
        subprocess.run
    ),
    monotonic: Callable[[], float] = time.monotonic,
    sleep: Callable[[float], None] = time.sleep,
) -> dict:
    if compile_timeout_seconds < 1 or compile_timeout_seconds > 900:
        raise ValueError(
            "Compile timeout seconds must be between 1 and 900."
        )

    sources = csharp_operation_paths(proposal)
    if not sources:
        return {
            "requested": True,
            "passed": True,
            "status": "skipped",
            "reason": "No C# operations require compilation.",
            "assemblies": affected_assemblies(proposal),
            "builds": [],
        }

    readiness = wait_for_project_readiness(
        project_root,
        proposal,
        wait_seconds,
        monotonic,
        sleep,
    )
    if not readiness["ready"]:
        return {
            "requested": True,
            "passed": False,
            "status": "waitingForUnityRefresh",
            "reason": (
                "Unity-generated project files do not include every applied "
                "C# path. Refresh or focus the open Unity Editor and retry."
            ),
            "readiness": readiness,
            "builds": [],
        }

    executable = dotnet_path or shutil.which("dotnet")
    if not executable:
        return {
            "requested": True,
            "passed": False,
            "status": "compileUnavailable",
            "reason": "The dotnet executable is unavailable.",
            "readiness": readiness,
            "builds": [],
        }

    builds = []
    for assembly in readiness["assemblies"]:
        project_path = project_root / f"{assembly}.csproj"
        started = monotonic()
        try:
            completed = command_runner(
                [
                    executable,
                    "build",
                    str(project_path),
                    "--nologo",
                    "-v:minimal",
                ],
                cwd=project_root,
                capture_output=True,
                text=True,
                encoding="utf-8",
                errors="replace",
                shell=False,
                timeout=compile_timeout_seconds,
                check=False,
            )
            output = "\n".join(
                value.strip()
                for value in (completed.stdout, completed.stderr)
                if value and value.strip()
            )
            builds.append(
                {
                    "assembly": assembly,
                    "project": project_path.name,
                    "passed": completed.returncode == 0,
                    "exitCode": completed.returncode,
                    "warnings": output_count(output, "Warning"),
                    "errors": output_count(output, "Error"),
                    "elapsedMilliseconds": round(
                        (monotonic() - started) * 1000
                    ),
                    "output": compact_output(output),
                }
            )
        except subprocess.TimeoutExpired as error:
            output = "\n".join(
                str(value)
                for value in (error.stdout, error.stderr)
                if value
            )
            builds.append(
                {
                    "assembly": assembly,
                    "project": project_path.name,
                    "passed": False,
                    "exitCode": None,
                    "warnings": 0,
                    "errors": 1,
                    "elapsedMilliseconds": round(
                        (monotonic() - started) * 1000
                    ),
                    "output": compact_output(
                        output or "Compilation timed out."
                    ),
                }
            )

    passed = bool(builds) and all(build["passed"] for build in builds)
    return {
        "requested": True,
        "passed": passed,
        "status": "passed" if passed else "compileFailed",
        "reason": (
            "Every affected assembly compiled successfully."
            if passed
            else "One or more affected assemblies failed compilation."
        ),
        "readiness": readiness,
        "builds": builds,
    }
