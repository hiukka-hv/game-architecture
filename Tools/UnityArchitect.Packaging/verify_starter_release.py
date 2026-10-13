"""Run the actual archived starter content in a separate Unity consumer before release."""

import argparse
import hashlib
import json
import shutil
import subprocess
import xml.etree.ElementTree as xml
from pathlib import Path

import export_starter_archive as archive

RELEASE_TEST = ("Game.Foundation.Validation.ReleaseStartupTests."
                "Startup_WhenImportedFromRelease_ReachesEntryAndShutsDown")


def fingerprint(content: dict) -> str:
    return hashlib.sha256(json.dumps(content, sort_keys=True).encode()).hexdigest()


def snapshot(project: Path) -> str:
    project = project.resolve()
    content = {path.relative_to(project).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
               for path in archive.collect(project)}
    return fingerprint(content)


def validate_result(path: Path, fingerprint: str) -> None:
    result = xml.parse(path).getroot()
    cases = result.findall(".//test-case")
    if (result.get("result") != "Passed" or result.get("total") != "1" or result.get("passed") != "1" or
            result.get("failed") != "0" or len(cases) != 1 or cases[0].get("result") != "Passed" or
            cases[0].get("fullname") != RELEASE_TEST):
        raise ValueError("Release requires exactly one passing startup/shutdown test; inspect the Unity result.")
    properties = {item.get("name"): item.get("value") for item in cases[0].findall("properties/property")}
    if properties.get("FoundationSnapshot") != fingerprint:
        raise ValueError("Unity result does not identify the current release snapshot.")


def verify(project: Path, unity: Path, workspace: Path) -> dict:
    project, workspace = project.resolve(), workspace.resolve()
    if workspace.exists() or workspace == project or project in workspace.parents:
        raise ValueError("Verification workspace must be a new separate directory.")
    fingerprint = snapshot(project)
    release = json.loads((project / "FoundationRelease.json").read_text())
    version = release.get("unityVersion")
    if not version:
        raise ValueError("Regenerate this starter with an explicit verified Unity pin.")
    files = archive.collect(project)
    workspace.mkdir(parents=True)
    for path in files:
        target = workspace / path.relative_to(project)
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, target)
    tests = workspace / "Assets/Validation"
    tests.mkdir()
    templates = Path(__file__).resolve().parent
    definition = json.loads((templates / "Starter/Assets/Game/Tests/PlayMode/UnityArchitect.Game.Starter.Tests.asmdef")
                            .read_text())
    definition["name"] = "UnityArchitect.Starter.ReleaseValidation"
    definition["references"].remove("UnityArchitect.Systems.DistributionProbe")
    (tests / "UnityArchitect.Starter.ReleaseValidation.asmdef").write_text(json.dumps(definition), encoding="utf-8")
    source = (templates / "Proof/ReleaseStartupTests.cs").read_text()
    source = source.replace("SNAPSHOT_PLACEHOLDER", fingerprint).replace("UNITY_VERSION_PLACEHOLDER", version)
    (tests / "ReleaseStartupTests.cs").write_text(source, encoding="utf-8")
    result = workspace / "ReleaseTests.xml"
    print("Testing copied release content in isolated Unity consumer...", flush=True)
    completed = subprocess.run([str(unity), "-batchmode", "-nographics", "-projectPath", str(workspace),
                                "-runTests", "-testPlatform", "PlayMode", "-testFilter",
                                "Game.Foundation.Validation.ReleaseStartupTests", "-testResults", str(result),
                                "-logFile", str(workspace / "ReleaseTests.log")], timeout=900)
    if completed.returncode:
        raise ValueError(f"Unity release validation failed with exit code {completed.returncode}.")
    validate_result(result, fingerprint)
    if snapshot(project) != fingerprint or snapshot(workspace) != fingerprint:
        raise ValueError("Release content changed during import/testing; reconcile the changes before release.")
    report = {"status": "verified", "snapshot": fingerprint, "unityVersion": version,
              "testResultSha256": hashlib.sha256(result.read_bytes()).hexdigest(), "testCount": 1,
              "scope": "Editor startup/shutdown from copied release content; no player/device proof"}
    (project / "FoundationVerification.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("--unity", required=True, type=Path)
    parser.add_argument("--workspace", required=True, type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(verify(args.project, args.unity, args.workspace), indent=2))
    except (ValueError, OSError, subprocess.TimeoutExpired, xml.ParseError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
