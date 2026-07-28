"""Load project-specific Unity architecture validation policy."""

from __future__ import annotations

import json
from pathlib import Path, PurePosixPath
from typing import Optional


DEFAULT_PROFILE_PATH = ".agents/unity-architecture.json"
SUPPORTED_SCHEMA_VERSION = 1


def load_architecture_profile(
    project_root: Path,
    profile_arg: Optional[str],
) -> dict:
    profile_path = (
        Path(profile_arg).resolve()
        if profile_arg
        else project_root / DEFAULT_PROFILE_PATH
    )
    if not profile_path.is_file():
        return {
            "path": profile_path.as_posix(),
            "assemblyLayers": {},
            "missing": True,
        }

    with profile_path.open("r", encoding="utf-8-sig") as stream:
        profile = json.load(stream)
    if not isinstance(profile, dict):
        raise ValueError("Architecture profile root must be an object.")
    if profile.get("schemaVersion") != SUPPORTED_SCHEMA_VERSION:
        raise ValueError(
            "Architecture profile schemaVersion must be "
            f"{SUPPORTED_SCHEMA_VERSION}."
        )

    configured_layers = profile.get("assemblyLayers")
    if not isinstance(configured_layers, list) or not configured_layers:
        raise ValueError(
            "Architecture profile assemblyLayers must be a non-empty list."
        )

    layers: dict[str, int] = {}
    for index, value in enumerate(configured_layers):
        if not isinstance(value, str) or not value.strip():
            raise ValueError(
                "Architecture profile assemblyLayers entries must be names."
            )
        name = value.strip()
        if name in layers:
            raise ValueError(
                f"Architecture profile contains duplicate assembly '{name}'."
            )
        layers[name] = index

    exporter_source = str(
        profile.get("manifestExporterSource") or ""
    ).replace("\\", "/")
    exporter_method = str(
        profile.get("manifestExporterMethod") or ""
    ).strip()
    if exporter_source:
        pure = PurePosixPath(exporter_source)
        if (
            pure.is_absolute()
            or ".." in pure.parts
            or not pure.parts
            or pure.parts[0] not in {"Assets", "Packages"}
            or pure.suffix.casefold() != ".cs"
        ):
            raise ValueError(
                "manifestExporterSource must be a project-relative C# "
                "path under Assets or Packages."
            )

    return {
        "path": profile_path.as_posix(),
        "assemblyLayers": layers,
        "manifestExporterSource": exporter_source,
        "manifestExporterMethod": exporter_method,
        "missing": False,
    }
