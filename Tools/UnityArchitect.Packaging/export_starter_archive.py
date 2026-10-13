"""Archive an authored minimal starter using an explicit allowlist, never a whole project copy."""

import argparse
import hashlib
import json
import re
import zipfile
from pathlib import Path

import export_local_packages as exporter
from update_foundation_packages import file_hashes


def collect(project: Path) -> list[Path]:
    project = project.resolve()
    release = exporter.read_json(project / "FoundationRelease.json")
    names = {item["name"] for item in release["packages"]}
    if "com.unityarchitect.distribution-probe" in names:
        raise ValueError("Proof consumers are not distributable starter artifacts.")
    if (project / "Temp/UnityLockfile").exists():
        raise ValueError("Close Unity before taking the starter snapshot.")
    if not (project / "Assets/Game/Scenes/Bootstrap.unity").is_file():
        raise ValueError("Author and validate starter scenes before archiving.")
    settings = project / "ProjectSettings/ProjectSettings.asset"
    if settings.exists():
        match = re.search(r"^\s*cloudProjectId:[ \t]*([^\r\n]*)", settings.read_text(), re.MULTILINE)
        if match and match.group(1).strip().strip('"'):
            raise ValueError("Remove the product cloud linkage before distributing a starter.")
    files = []
    for folder in ("Assets/Game", "Assets/AddressableAssetsData"):
        files.extend(path for path in (project / folder).rglob("*") if path.is_file())
        meta = project / (folder + ".meta")
        if meta.exists():
            files.append(meta)
    for name in sorted(names):
        prefix = "Packages/" + name + "/"
        expected = {path: digest for path, digest in release["sha256"].items() if path.startswith(prefix)}
        if file_hashes(project, prefix) != expected:
            raise ValueError(f"Package changed after release snapshot: {name}")
        files.extend(path for path in (project / prefix).rglob("*") if path.is_file())
    # Project settings are authored in the clean consumer, never copied from the source title.
    files.extend(path for path in (project / "ProjectSettings").glob("*") if path.is_file())
    for relative in ("Packages/manifest.json", "Packages/packages-lock.json", "README.md",
                     "AGENTS.md", "FoundationRelease.json", ".gitignore", ".gitattributes"):
        path = project / relative
        if path.exists():
            files.append(path)
    for path in files:
        resolved = path.resolve()
        resolved.relative_to(project)
        if path.is_symlink():
            raise ValueError(f"Symlinks are not distributable: {path.name}")
    return sorted(set(files))


def export(project: Path, output: Path) -> dict:
    project = project.resolve()
    output = output.resolve()
    files = collect(project)
    from verify_starter_release import fingerprint, snapshot
    proof_path = project / "FoundationVerification.json"
    if not proof_path.is_file():
        raise ValueError("Run verify_starter_release.py before exporting a starter.")
    proof = exporter.read_json(proof_path)
    if proof.get("status") != "verified" or proof.get("snapshot") != snapshot(project):
        raise ValueError("Starter verification is stale or unsuccessful; verify current content before export.")
    files.append(proof_path)
    output.parent.mkdir(parents=True, exist_ok=True)
    manifest = {path.relative_to(project).as_posix(): hashlib.sha256(path.read_bytes()).hexdigest()
                for path in files}
    captured = {path: digest for path, digest in manifest.items() if path != "FoundationVerification.json"}
    if fingerprint(captured) != proof["snapshot"]:
        raise ValueError("Starter changed while preparing the archive; verify current content again.")
    created = False
    try:
        with zipfile.ZipFile(output, "x", compression=zipfile.ZIP_DEFLATED) as archive:
            created = True
            for path in files:
                info = zipfile.ZipInfo(path.relative_to(project).as_posix(), (1980, 1, 1, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                archive.writestr(info, path.read_bytes())
            info = zipfile.ZipInfo("TemplateManifest.json", (1980, 1, 1, 0, 0, 0))
            archive.writestr(info, json.dumps({"sha256": manifest}, indent=2) + "\n")
        with zipfile.ZipFile(output) as archive:
            for relative, expected in manifest.items():
                if hashlib.sha256(archive.read(relative)).hexdigest() != expected:
                    raise ValueError(f"Archive content mismatch: {relative}")
    except Exception:
        if created:
            output.unlink()
        raise
    return {"status": "exported", "fileCount": len(files), "output": str(output),
            "sha256": hashlib.sha256(output.read_bytes()).hexdigest()}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    try:
        print(json.dumps(export(args.project, args.output), indent=2))
    except (ValueError, OSError, exporter.ExportError) as error:
        print(json.dumps({"status": "failed", "error": str(error)}))
        raise SystemExit(1)
