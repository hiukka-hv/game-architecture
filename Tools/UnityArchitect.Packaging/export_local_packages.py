#!/usr/bin/env python3
"""Export deterministic local UPM packages from the Unity Architect source tree."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any


CONFIG_SCHEMA_VERSION = 3
PACKAGE_NAME_PATTERN = re.compile(r"^[a-z0-9]+(?:[.-][a-z0-9]+)+$")
VERSION_PATTERN = re.compile(
    r"^0\.1\.0-beta\.[1-9][0-9]*$|^[1-9][0-9]*\.[0-9]+\.[0-9]+(?:-beta\.[1-9][0-9]*)?$"
)
BETA_VERSION_PATTERN = re.compile(r"^0\.1\.0-beta\.([1-9][0-9]*)$")
FILES_ALL = "all"
FILES_CODE = "code"
FILES_CONTENT = "content"
FILE_SELECTIONS = {FILES_ALL, FILES_CODE, FILES_CONTENT}
CODE_SUFFIXES = {".cs", ".asmdef", ".asmref", ".md", ".mm"}
ALLOWED_SOURCE_SUFFIXES = {
    ".asmdef",
    ".cs",
    ".md",
    ".meta",
    ".anim",
    ".asset",
    ".controller",
    ".inputactions",
    ".mat",
    ".mm",
    ".mp3",
    ".ogg",
    ".otf",
    ".png",
    ".prefab",
    ".shader",
    ".tss",
    ".ttf",
    ".unity",
    ".wav",
    ".uss",
    ".uxml",
}
ALLOWED_ROOT_IMPORTERS = {"TextScriptImporter"}


class ExportError(RuntimeError):
    """Raised when an export definition or source tree is invalid."""


def read_json(path: Path) -> dict[str, Any]:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except FileNotFoundError as error:
        raise ExportError(f"Configuration file does not exist: {path}") from error
    except json.JSONDecodeError as error:
        raise ExportError(f"Invalid JSON in {path}: {error}") from error

    if not isinstance(data, dict):
        raise ExportError(f"Expected a JSON object in {path}.")
    return data


def require_text(data: dict[str, Any], field: str, config_path: Path) -> str:
    value = data.get(field)
    if not isinstance(value, str) or not value.strip():
        raise ExportError(f"'{field}' must be non-empty in {config_path}.")
    return value.strip()


def resolve_inside(root: Path, relative_path: str, label: str) -> Path:
    relative = Path(relative_path)
    if relative.is_absolute():
        raise ExportError(f"{label} must be repository-relative: {relative}")
    lexical_root = Path(os.path.abspath(root))
    lexical_candidate = Path(os.path.abspath(lexical_root / relative))
    try:
        lexical_candidate.relative_to(lexical_root)
    except ValueError as error:
        raise ExportError(
            f"{label} escapes the repository root: {lexical_candidate}"
        ) from error
    return lexical_candidate.resolve()


def validate_package_relative_path(value: str, label: str) -> str:
    candidate = Path(value)
    if candidate.is_absolute() or not candidate.parts:
        raise ExportError(f"{label} must be a package-relative path: {value}")
    if any(part in ("", ".", "..") for part in candidate.parts):
        raise ExportError(f"{label} contains an unsafe path segment: {value}")
    return candidate.as_posix()


def validate_definition(
    repository_root: Path,
    config_path: Path,
    definition: dict[str, Any],
) -> dict[str, Any]:
    if definition.get("schemaVersion") != CONFIG_SCHEMA_VERSION:
        raise ExportError(
            f"Unsupported schemaVersion in {config_path}; "
            f"expected {CONFIG_SCHEMA_VERSION}."
        )

    package_name = require_text(definition, "name", config_path)
    version = require_text(definition, "version", config_path)
    display_name = require_text(definition, "displayName", config_path)
    description = require_text(definition, "description", config_path)
    unity_version = require_text(definition, "unity", config_path)
    output_directory = resolve_inside(
        repository_root,
        require_text(definition, "outputDirectory", config_path),
        "outputDirectory",
    )
    output_root = (repository_root / "Build" / "UnityArchitectPackages").resolve()

    if not PACKAGE_NAME_PATTERN.fullmatch(package_name):
        raise ExportError(f"Invalid UPM package name '{package_name}'.")
    if not VERSION_PATTERN.fullmatch(version):
        raise ExportError(
            f"Version '{version}' must be 0.1.0-beta.N, X.Y.Z-beta.N or a stable SemVer release."
        )
    if not re.fullmatch(r"[0-9]+\.[0-9]+", unity_version):
        raise ExportError(f"Invalid Unity compatibility version '{unity_version}'.")
    try:
        output_directory.relative_to(output_root)
    except ValueError as error:
        raise ExportError(
            f"outputDirectory must stay under {output_root}: {output_directory}"
        ) from error
    if output_directory == output_root:
        raise ExportError("outputDirectory must identify one package, not the output root.")

    dependencies = definition.get("dependencies", {})
    if not isinstance(dependencies, dict) or any(
        not isinstance(key, str) or not isinstance(value, str)
        for key, value in dependencies.items()
    ):
        raise ExportError(f"'dependencies' must be a string map in {config_path}.")

    consumer_dependencies = definition.get("consumerDependencies", {})
    if not isinstance(consumer_dependencies, dict) or any(
        not isinstance(key, str) or not isinstance(value, str)
        for key, value in consumer_dependencies.items()
    ):
        raise ExportError(
            f"'consumerDependencies' must be a string map in {config_path}."
        )

    raw_consumer_assets = definition.get("consumerAssets", [])
    if not isinstance(raw_consumer_assets, list) or any(
        not isinstance(value, str) for value in raw_consumer_assets
    ):
        raise ExportError(f"'consumerAssets' must be a string list in {config_path}.")
    consumer_assets = []
    for value in raw_consumer_assets:
        folder = resolve_inside(repository_root, value, "consumerAssets entry")
        if not folder.is_dir():
            raise ExportError(f"Consumer asset folder does not exist: {folder}")
        consumer_assets.append(folder)

    raw_documentation = definition.get("documentation")
    if not isinstance(raw_documentation, dict):
        raise ExportError(f"'documentation' must be an object in {config_path}.")
    documentation = {}
    for field in ("readmeSource", "changelogSource"):
        source = resolve_inside(
            repository_root,
            require_text(raw_documentation, field, config_path),
            f"documentation.{field}",
        )
        if not source.is_file():
            raise ExportError(f"Documentation template does not exist: {source}")
        documentation[field] = source

    raw_mappings = definition.get("contentMappings")
    if not isinstance(raw_mappings, list) or not raw_mappings:
        raise ExportError(f"'contentMappings' must be a non-empty list in {config_path}.")
    content_mappings: list[dict[str, Any]] = []
    target_files: dict[str, set[str]] = {}
    assembly_definition_directories: dict[str, list[str]] = {}
    for index, raw_mapping in enumerate(raw_mappings):
        if not isinstance(raw_mapping, dict):
            raise ExportError(f"contentMappings[{index}] must be an object.")
        source_directory = resolve_inside(
            repository_root,
            require_text(raw_mapping, "sourceDirectory", config_path),
            f"contentMappings[{index}].sourceDirectory",
        )
        source_directory_meta = resolve_inside(
            repository_root,
            require_text(raw_mapping, "sourceDirectoryMeta", config_path),
            f"contentMappings[{index}].sourceDirectoryMeta",
        )
        target_directory = validate_package_relative_path(
            require_text(raw_mapping, "targetDirectory", config_path),
            f"contentMappings[{index}].targetDirectory",
        )
        if not source_directory.is_dir():
            raise ExportError(f"Source directory does not exist: {source_directory}")
        if not source_directory_meta.is_file():
            raise ExportError(
                f"Source directory meta does not exist: {source_directory_meta}"
            )
        raw_excluded_files = raw_mapping.get("excludedFiles", [])
        if not isinstance(raw_excluded_files, list):
            raise ExportError(
                f"contentMappings[{index}].excludedFiles must be a list."
            )
        excluded_files: set[str] = set()
        for excluded_index, raw_excluded_file in enumerate(raw_excluded_files):
            excluded_file = validate_package_relative_path(
                raw_excluded_file,
                f"contentMappings[{index}].excludedFiles[{excluded_index}]",
            )
            if excluded_file in excluded_files:
                raise ExportError(
                    f"contentMappings[{index}].excludedFiles contains "
                    f"'{excluded_file}' more than once."
                )
            if not (source_directory / excluded_file).is_file():
                raise ExportError(
                    f"Excluded source file does not exist: "
                    f"{source_directory / excluded_file}"
                )
            excluded_files.add(excluded_file)
        raw_excluded_directories = raw_mapping.get("excludedDirectories", [])
        if not isinstance(raw_excluded_directories, list):
            raise ExportError(
                f"contentMappings[{index}].excludedDirectories must be a list."
            )
        for excluded_index, raw_excluded_directory in enumerate(raw_excluded_directories):
            excluded_directory = validate_package_relative_path(
                raw_excluded_directory,
                f"contentMappings[{index}].excludedDirectories[{excluded_index}]",
            )
            if not (source_directory / excluded_directory).is_dir():
                raise ExportError(
                    f"Excluded source directory does not exist: "
                    f"{source_directory / excluded_directory}"
                )
            excluded_files.add(excluded_directory + "/")
            excluded_files.add(excluded_directory + ".meta")
        files = raw_mapping.get("files", FILES_ALL)
        if files not in FILE_SELECTIONS:
            raise ExportError(
                f"contentMappings[{index}].files must be one of {sorted(FILE_SELECTIONS)}."
            )
        source_files = collect_source_files(source_directory, excluded_files, files)
        occupied_paths = target_files.setdefault(target_directory, set())
        for source_path in source_files:
            relative = source_path.relative_to(source_directory).as_posix()
            if relative in occupied_paths:
                raise ExportError(
                    "Package content collision at "
                    f"{target_directory}/{relative} from {source_directory}."
                )
            occupied_paths.add(relative)
            if source_path.suffix.lower() == ".asmdef":
                assembly_output_directory = (
                    Path(target_directory) / Path(relative).parent
                ).as_posix()
                assembly_definition_directories.setdefault(
                    assembly_output_directory, []
                ).append(f"{target_directory}/{relative}")
        content_mappings.append(
            {
                "sourceDirectory": source_directory,
                "sourceDirectoryMeta": source_directory_meta,
                "targetDirectory": target_directory,
                "excludedFiles": excluded_files,
                "files": files,
            }
        )

    # A mapping may hold only assets, such as sample configs; the package as a whole needs code.
    if not assembly_definition_directories:
        raise ExportError("Package source contains no assembly definition.")

    for assembly_output_directory, assembly_definitions in sorted(
        assembly_definition_directories.items()
    ):
        if len(assembly_definitions) > 1:
            raise ExportError(
                f"Target directory '{assembly_output_directory}' contains multiple "
                "assembly "
                f"definitions: {sorted(assembly_definitions)}"
            )

    raw_root_files = definition.get("rootFiles", [])
    if not isinstance(raw_root_files, list):
        raise ExportError(f"'rootFiles' must be a list in {config_path}.")
    root_files: list[dict[str, Any]] = []
    reserved_targets = {"package.json", "README.md", "CHANGELOG.md"}
    root_targets: set[str] = set()
    for index, raw_root_file in enumerate(raw_root_files):
        if not isinstance(raw_root_file, dict):
            raise ExportError(f"rootFiles[{index}] must be an object.")
        source = resolve_inside(
            repository_root,
            require_text(raw_root_file, "source", config_path),
            f"rootFiles[{index}].source",
        )
        target = validate_package_relative_path(
            require_text(raw_root_file, "target", config_path),
            f"rootFiles[{index}].target",
        )
        importer = require_text(raw_root_file, "importer", config_path)
        if "/" in target:
            raise ExportError(f"rootFiles[{index}].target must be at package root: {target}")
        if target in reserved_targets or target in root_targets:
            raise ExportError(f"Duplicate or reserved package root target: {target}")
        if importer not in ALLOWED_ROOT_IMPORTERS:
            raise ExportError(f"Unsupported importer '{importer}' for root file {target}.")
        if not source.is_file():
            raise ExportError(f"Package root source file does not exist: {source}")
        root_targets.add(target)
        root_files.append({"source": source, "target": target, "importer": importer})

    samples = validate_samples(definition.get("samples", []), content_mappings, config_path)

    return {
        "name": package_name,
        "version": version,
        "displayName": display_name,
        "description": description,
        "unity": unity_version,
        "contentMappings": content_mappings,
        "rootFiles": root_files,
        "outputDirectory": output_directory,
        "outputRoot": output_root,
        "dependencies": dict(sorted(dependencies.items())),
        "consumerDependencies": dict(sorted(consumer_dependencies.items())),
        "consumerAssets": consumer_assets,
        "documentation": documentation,
        "samples": samples,
    }


SAMPLES_DIRECTORY = "Samples~"


def validate_samples(
    raw_samples: Any,
    content_mappings: list[dict[str, Any]],
    config_path: Path,
) -> list[dict[str, str]]:
    """Package Manager samples: each names a folder under Samples~ that a content mapping fills."""
    if not isinstance(raw_samples, list):
        raise ExportError(f"'samples' must be a list in {config_path}.")
    targets = {mapping["targetDirectory"] for mapping in content_mappings}
    samples: list[dict[str, str]] = []
    paths: set[str] = set()
    for index, raw_sample in enumerate(raw_samples):
        if not isinstance(raw_sample, dict):
            raise ExportError(f"samples[{index}] must be an object.")
        display_name = require_text(raw_sample, "displayName", config_path)
        description = require_text(raw_sample, "description", config_path)
        path = validate_package_relative_path(
            require_text(raw_sample, "path", config_path), f"samples[{index}].path"
        )
        if not path.startswith(SAMPLES_DIRECTORY + "/"):
            raise ExportError(f"samples[{index}].path must be under {SAMPLES_DIRECTORY}/: {path}")
        if path not in targets:
            raise ExportError(f"samples[{index}].path '{path}' is not the target of a content mapping.")
        if path in paths:
            raise ExportError(f"samples[{index}].path '{path}' is listed twice.")
        paths.add(path)
        samples.append({"displayName": display_name, "description": description, "path": path})
    for target in targets:
        if target.startswith(SAMPLES_DIRECTORY + "/") and target not in paths:
            raise ExportError(f"Content mapping target '{target}' is under {SAMPLES_DIRECTORY} but no sample names it.")
    return samples


def is_excluded(relative: str, exclusions: set[str]) -> bool:
    """Exact files, plus whole directories written with a trailing slash."""
    return relative in exclusions or any(
        entry.endswith("/") and relative.startswith(entry) for entry in exclusions
    )


def is_code(relative: str) -> bool:
    """Scripts, assembly definitions, docs and everything in an Editor folder: what a package keeps when its
    content (scenes, prefabs, configs, art) ships as a sample."""
    return Path(relative).suffix.lower() in CODE_SUFFIXES or "Editor" in relative.split("/")[:-1]


def select_files(files: list[Path], source_directory: Path, selection: str) -> list[Path]:
    """Keeps the code or the content of a mapping; a .meta goes with its file, a folder's with any file kept in it.
    Content leaves out folder metas: the code keeps those folders, and a sample's folders get GUIDs of their own."""
    if selection == FILES_ALL:
        return files
    kept = {
        path.relative_to(source_directory).as_posix()
        for path in files
        if path.suffix.lower() != ".meta"
        and is_code(path.relative_to(source_directory).as_posix()) == (selection == FILES_CODE)
    }
    folders = {"/".join(item.split("/")[:depth]) for item in kept for depth in range(1, item.count("/") + 1)}
    result = []
    for path in files:
        relative = path.relative_to(source_directory).as_posix()
        owner = relative[: -len(".meta")] if relative.endswith(".meta") else relative
        if owner in kept or (owner in folders and selection == FILES_CODE):
            result.append(path)
    return result


def collect_source_files(
    source_directory: Path,
    excluded_files: set[str] | None = None,
    selection: str = "all",
) -> list[Path]:
    exclusions = excluded_files or set()
    files = sorted(
        (
            path
            for path in source_directory.rglob("*")
            if path.is_file() and not is_excluded(path.relative_to(source_directory).as_posix(), exclusions)
        ),
        key=lambda path: path.relative_to(source_directory).as_posix(),
    )
    files = select_files(files, source_directory, selection)
    unexpected = [
        path
        for path in files
        if path.suffix.lower() not in ALLOWED_SOURCE_SUFFIXES
    ]
    if unexpected:
        relative = ", ".join(
            path.relative_to(source_directory).as_posix() for path in unexpected
        )
        raise ExportError(f"Unexpected source files in package boundary: {relative}")
    present = set(files)
    unimported = [
        path
        for path in files
        if path.suffix.lower() != ".meta" and Path(str(path) + ".meta") not in present
    ]
    if unimported:
        relative = ", ".join(
            path.relative_to(source_directory).as_posix() for path in unimported
        )
        # Unity ignores package files without a .meta; open the project in Unity to import them first.
        raise ExportError(f"Source files without a .meta (not imported by Unity yet): {relative}")
    return files


def package_manifest(definition: dict[str, Any]) -> dict[str, Any]:
    manifest: dict[str, Any] = {
        "name": definition["name"],
        "version": definition["version"],
        "displayName": definition["displayName"],
        "description": definition["description"],
        "unity": definition["unity"],
        "author": {"name": "Unity Architect"},
        "keywords": ["architecture", "dependency-injection", "modules"],
    }
    if definition["dependencies"]:
        manifest["dependencies"] = definition["dependencies"]
    if definition.get("samples"):
        manifest["samples"] = definition["samples"]
    return manifest


def render_documentation_template(
    source: Path,
    definition: dict[str, Any],
) -> str:
    content = source.read_text(encoding="utf-8")
    replacements = {
        "{{DISPLAY_NAME}}": definition["displayName"],
        "{{DESCRIPTION}}": definition["description"],
        "{{VERSION}}": definition["version"],
        "{{UNITY_VERSION}}": definition["unity"],
        "{{PACKAGE_NAME}}": definition["name"],
    }
    for token, value in replacements.items():
        content = content.replace(token, value)
    unresolved = sorted(set(re.findall(r"\{\{[A-Z0-9_]+\}\}", content)))
    if unresolved:
        raise ExportError(
            f"Unsupported documentation tokens in {source}: {unresolved}"
        )
    return content


def readme_text(definition: dict[str, Any]) -> str:
    return render_documentation_template(
        definition["documentation"]["readmeSource"],
        definition,
    )


def changelog_text(definition: dict[str, Any]) -> str:
    return render_documentation_template(
        definition["documentation"]["changelogSource"],
        definition,
    )


def generated_meta_text(
    package_name: str,
    file_name: str,
    importer_override: str | None = None,
) -> str:
    guid = hashlib.sha256(
        f"unityarchitect-package:{package_name}:{file_name}".encode("utf-8")
    ).hexdigest()[:32]
    importer = importer_override or (
        "PackageManifestImporter"
        if file_name == "package.json"
        else "TextScriptImporter"
    )
    return f"""fileFormatVersion: 2
guid: {guid}
{importer}:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def generated_folder_meta_text(package_name: str, directory: str) -> str:
    guid = hashlib.sha256(
        f"unityarchitect-package:{package_name}:folder:{directory}".encode("utf-8")
    ).hexdigest()[:32]
    return f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def package_directory_meta_sources(
    content_mappings: list[dict[str, Any]],
) -> dict[str, Path | None]:
    directories: dict[str, Path | None] = {}
    for mapping in content_mappings:
        target = Path(mapping["targetDirectory"])
        parts = target.parts
        for depth in range(1, len(parts) + 1):
            if parts[depth - 1].endswith("~"):
                # Unity skips folders ending in '~' (Samples~); they carry no .meta of their own.
                continue
            directory = Path(*parts[:depth]).as_posix()
            directories.setdefault(directory, None)
        if mapping.get("files") == FILES_CONTENT:
            continue
        if target.as_posix() in directories and directories[target.as_posix()] is None:
            directories[target.as_posix()] = mapping["sourceDirectoryMeta"]
    return directories


def write_text(path: Path, content: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(content.replace("\r\n", "\n"), encoding="utf-8", newline="\n")


def text_bytes(content: str) -> bytes:
    return content.replace("\r\n", "\n").encode("utf-8")


def sha256_bytes(content: bytes) -> str:
    return hashlib.sha256(content).hexdigest()


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def atomic_write(path: Path, content: bytes) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    handle, temporary_name = tempfile.mkstemp(prefix=f".{path.name}.", dir=path.parent)
    temporary_path = Path(temporary_name)
    try:
        with open(handle, "wb", closefd=True) as stream:
            stream.write(content)
        temporary_path.replace(path)
    except Exception:
        temporary_path.unlink(missing_ok=True)
        raise


def verify_package(repository_root: Path, config_path: Path) -> dict[str, Any]:
    definition = validate_definition(
        repository_root,
        config_path,
        read_json(config_path),
    )
    output_directory: Path = definition["outputDirectory"]
    if not output_directory.is_dir():
        raise ExportError(f"Exported package does not exist: {output_directory}")

    expected_hashes = {
        "package.json": sha256_bytes(
            text_bytes(
                json.dumps(package_manifest(definition), indent=2, ensure_ascii=False)
                + "\n"
            )
        ),
        "README.md": sha256_bytes(text_bytes(readme_text(definition))),
        "CHANGELOG.md": sha256_bytes(text_bytes(changelog_text(definition))),
    }
    for generated_name in ("package.json", "README.md", "CHANGELOG.md"):
        expected_hashes[f"{generated_name}.meta"] = sha256_bytes(
            text_bytes(generated_meta_text(definition["name"], generated_name))
        )
    for directory, source_meta in package_directory_meta_sources(
        definition["contentMappings"]
    ).items():
        expected_hashes[f"{directory}.meta"] = (
            sha256_file(source_meta)
            if source_meta is not None
            else sha256_bytes(
                text_bytes(generated_folder_meta_text(definition["name"], directory))
            )
        )
    for mapping in definition["contentMappings"]:
        source_directory = mapping["sourceDirectory"]
        target_directory = mapping["targetDirectory"]
        for source_path in collect_source_files(
            source_directory,
            mapping["excludedFiles"],
            mapping["files"],
        ):
            relative = source_path.relative_to(source_directory).as_posix()
            expected_hashes[f"{target_directory}/{relative}"] = sha256_file(source_path)
    for root_file in definition["rootFiles"]:
        target = root_file["target"]
        expected_hashes[target] = sha256_file(root_file["source"])
        expected_hashes[f"{target}.meta"] = sha256_bytes(
            text_bytes(
                generated_meta_text(
                    definition["name"],
                    target,
                    root_file["importer"],
                )
            )
        )

    actual_files = sorted(
        (path for path in output_directory.rglob("*") if path.is_file()),
        key=lambda path: path.relative_to(output_directory).as_posix(),
    )
    actual_hashes = {
        path.relative_to(output_directory).as_posix(): sha256_file(path)
        for path in actual_files
    }
    missing = sorted(set(expected_hashes) - set(actual_hashes))
    unexpected = sorted(set(actual_hashes) - set(expected_hashes))
    changed = sorted(
        path
        for path in set(expected_hashes) & set(actual_hashes)
        if expected_hashes[path] != actual_hashes[path]
    )
    if missing or unexpected or changed:
        details = []
        if missing:
            details.append(f"missing={missing}")
        if unexpected:
            details.append(f"unexpected={unexpected}")
        if changed:
            details.append(f"changed={changed}")
        raise ExportError("Package verification failed: " + "; ".join(details))

    return {
        "package": definition["name"],
        "version": definition["version"],
        "output": str(output_directory),
        "verified": True,
        "files": len(actual_files),
    }


def replace_directory_transactionally(source: Path, target: Path) -> None:
    backup = target.with_name(f".{target.name}.backup")
    if backup.exists():
        shutil.rmtree(backup)
    if target.exists():
        target.replace(backup)
    try:
        source.replace(target)
    except Exception:
        if backup.exists() and not target.exists():
            backup.replace(target)
        raise
    if backup.exists():
        shutil.rmtree(backup)


def inherit_windows_output_permissions(directory: Path) -> None:
    if sys.platform != "win32":
        return

    try:
        result = subprocess.run(
            [
                "icacls",
                str(directory),
                "/inheritance:e",
                "/T",
                "/C",
            ],
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            check=False,
        )
    except OSError as error:
        raise ExportError(
            f"Could not normalize Windows package permissions for "
            f"{directory}: {error}"
        ) from error

    if result.returncode != 0:
        detail = (result.stderr or result.stdout).strip()
        raise ExportError(
            f"Could not normalize Windows package permissions for "
            f"{directory}: {detail or f'icacls exited with {result.returncode}.'}"
        )
def export_package(repository_root: Path, config_path: Path) -> dict[str, Any]:
    definition = validate_definition(
        repository_root,
        config_path,
        read_json(config_path),
    )
    output_root: Path = definition["outputRoot"]
    output_directory: Path = definition["outputDirectory"]
    output_root.mkdir(parents=True, exist_ok=True)

    temporary_directory = Path(
        tempfile.mkdtemp(prefix=f".{definition['name']}.", dir=output_root)
    )
    try:
        copied_source_files = 0
        directory_meta_sources = package_directory_meta_sources(
            definition["contentMappings"]
        )
        for directory, source_meta in sorted(
            directory_meta_sources.items(),
            key=lambda item: (len(Path(item[0]).parts), item[0]),
        ):
            (temporary_directory / directory).mkdir(parents=True, exist_ok=True)
            target_meta = temporary_directory / f"{directory}.meta"
            if source_meta is None:
                write_text(
                    target_meta,
                    generated_folder_meta_text(definition["name"], directory),
                )
            else:
                shutil.copy2(source_meta, target_meta)
                copied_source_files += 1

        for mapping in definition["contentMappings"]:
            source_directory = mapping["sourceDirectory"]
            target_name = mapping["targetDirectory"]
            target_directory = temporary_directory / target_name
            for source_path in collect_source_files(
                source_directory,
                mapping["excludedFiles"],
                mapping["files"],
            ):
                relative_path = source_path.relative_to(source_directory)
                target_path = target_directory / relative_path
                target_path.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(source_path, target_path)
                copied_source_files += 1

        for root_file in definition["rootFiles"]:
            shutil.copy2(root_file["source"], temporary_directory / root_file["target"])
            write_text(
                temporary_directory / f"{root_file['target']}.meta",
                generated_meta_text(
                    definition["name"],
                    root_file["target"],
                    root_file["importer"],
                ),
            )
            copied_source_files += 1

        write_text(
            temporary_directory / "package.json",
            json.dumps(package_manifest(definition), indent=2, ensure_ascii=False) + "\n",
        )
        write_text(temporary_directory / "README.md", readme_text(definition))
        write_text(temporary_directory / "CHANGELOG.md", changelog_text(definition))
        for generated_name in ("package.json", "README.md", "CHANGELOG.md"):
            write_text(
                temporary_directory / f"{generated_name}.meta",
                generated_meta_text(definition["name"], generated_name),
            )

        inherit_windows_output_permissions(temporary_directory)
        replace_directory_transactionally(temporary_directory, output_directory)
    except Exception:
        shutil.rmtree(temporary_directory, ignore_errors=True)
        raise

    result = {
        "package": definition["name"],
        "version": definition["version"],
        "output": str(output_directory),
        "sourceFiles": copied_source_files,
        "generatedFiles": 6 + len(definition["rootFiles"]),
    }
    result.update(verify_package(repository_root, config_path))
    return result


def bump_beta(
    repository_root: Path,
    config_path: Path,
    expected_version: str,
) -> dict[str, Any]:
    original_content = config_path.read_bytes()
    definition = read_json(config_path)
    current_version = require_text(definition, "version", config_path)
    if current_version != expected_version:
        raise ExportError(
            f"Expected version '{expected_version}', but {config_path} contains "
            f"'{current_version}'. No files were changed."
        )
    match = BETA_VERSION_PATTERN.fullmatch(current_version)
    if not match:
        raise ExportError(
            f"Version '{current_version}' is not a 0.1.0-beta.N version."
        )

    next_version = f"0.1.0-beta.{int(match.group(1)) + 1}"
    definition["version"] = next_version
    updated_content = text_bytes(
        json.dumps(definition, indent=2, ensure_ascii=False) + "\n"
    )
    atomic_write(config_path, updated_content)
    try:
        result = export_package(repository_root, config_path)
    except Exception:
        atomic_write(config_path, original_content)
        raise
    result["previousVersion"] = current_version
    result["version"] = next_version
    result["versionUpdated"] = True
    return result


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--config",
        default="packages/core.json",
        help="Configuration path relative to this script's directory.",
    )
    action = parser.add_mutually_exclusive_group()
    action.add_argument(
        "--verify-only",
        action="store_true",
        help="Verify the existing output without writing files.",
    )
    action.add_argument(
        "--bump-beta",
        action="store_true",
        help="Increment 0.1.0-beta.N and export the new version.",
    )
    parser.add_argument(
        "--expected-version",
        help="Required current version safety gate for --bump-beta.",
    )
    args = parser.parse_args()

    script_directory = Path(__file__).resolve().parent
    repository_root = script_directory.parents[1]
    config_path = (script_directory / args.config).resolve()

    try:
        config_path.relative_to(script_directory)
        if args.bump_beta:
            if not args.expected_version:
                raise ExportError("--bump-beta requires --expected-version.")
            result = bump_beta(
                repository_root,
                config_path,
                args.expected_version,
            )
        elif args.expected_version:
            raise ExportError("--expected-version is only valid with --bump-beta.")
        elif args.verify_only:
            result = verify_package(repository_root, config_path)
        else:
            result = export_package(repository_root, config_path)
    except (ExportError, OSError, ValueError) as error:
        print(f"Export failed: {error}", file=sys.stderr)
        return 2

    print(json.dumps(result, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
