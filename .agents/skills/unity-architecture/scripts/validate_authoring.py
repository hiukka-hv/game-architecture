from __future__ import annotations

import argparse
import json
import re
import sys
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Iterable, Sequence


sys.dont_write_bytecode = True


SCHEMA_VERSION = 1
EXIT_SUCCESS = 0
EXIT_INVALID_INPUT = 2
EXIT_VALIDATION_FAILED = 4

EXCLUDED_ROOTS = {
    ".git",
    "build",
    "builds",
    "library",
    "logs",
    "obj",
    "temp",
    "usersettings",
}
OWNED_ASSET_ROOTS = {
    ("assets", "game"),
    ("assets", "unityarchitect"),
}
TEXT_EXTENSIONS = {
    ".asmdef",
    ".asmref",
    ".compute",
    ".cs",
    ".json",
    ".md",
    ".ps1",
    ".py",
    ".shader",
    ".txt",
    ".uss",
    ".uxml",
    ".yaml",
    ".yml",
}
TECHNICAL_EXTENSIONS = {
    ".anim",
    ".asset",
    ".compute",
    ".controller",
    ".mat",
    ".mixer",
    ".overridecontroller",
    ".playable",
    ".prefab",
    ".rendertexture",
    ".shader",
    ".spriteatlas",
    ".unity",
}
BANNED_PREFIXES = ("MAT_", "PF_", "SCN_", "SO_")
PASCAL_CASE = re.compile(r"^[A-Z][A-Za-z0-9]*$")
DOTTED_PASCAL_CASE = re.compile(
    r"^[A-Z][A-Za-z0-9]*(?:\.[A-Z][A-Za-z0-9]*)*$"
)
GUID = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
TOP_LEVEL_TYPE = re.compile(
    r"^(?: {0}| {4})"
    r"(?:(?:public|internal|protected|private|static|abstract|sealed|partial|"
    r"readonly|ref|unsafe|new)\s+)*"
    r"(?P<kind>class|interface|struct|enum|record(?:\s+(?:class|struct))?)\s+"
    r"(?P<name>[A-Za-z_][A-Za-z0-9_]*)\b",
    re.MULTILINE,
)


class ValidationInputError(ValueError):
    pass


@dataclass(frozen=True)
class Issue:
    code: str
    severity: str
    path: str
    message: str
    line: int | None = None


def _display(path: Path) -> str:
    return path.as_posix()


def _relative_path(root: Path, raw_path: str) -> tuple[Path, Path]:
    candidate = Path(raw_path)
    if not candidate.is_absolute():
        candidate = root / candidate

    resolved = candidate.resolve(strict=False)
    try:
        relative = resolved.relative_to(root)
    except ValueError as error:
        raise ValidationInputError(
            f"Path is outside the repository: {raw_path}"
        ) from error
    return resolved, relative


def _normalize(
    root: Path,
    raw_paths: Iterable[str],
) -> dict[Path, Path]:
    normalized: dict[Path, Path] = {}
    for raw_path in raw_paths:
        resolved, relative = _relative_path(root, raw_path)
        if not resolved.exists():
            raise ValidationInputError(f"Path does not exist: {raw_path}")
        normalized[resolved] = relative
    return normalized


def _add(
    issues: list[Issue],
    code: str,
    severity: str,
    relative: Path,
    message: str,
    line: int | None = None,
) -> None:
    issues.append(
        Issue(
            code=code,
            severity=severity,
            path=_display(relative),
            message=message,
            line=line,
        )
    )


def _is_owned(relative: Path) -> bool:
    root = tuple(part.casefold() for part in relative.parts[:2])
    return root in OWNED_ASSET_ROOTS


def _is_under_assets(relative: Path) -> bool:
    return bool(relative.parts) and relative.parts[0].casefold() == "assets"


def _is_text(path: Path) -> bool:
    return (
        path.name == ".editorconfig"
        or path.suffix.casefold() in TEXT_EXTENSIONS
    )


def _technical_name(path: Path) -> tuple[str, str]:
    source_name = path.name[:-5] if path.name.endswith(".meta") else path.name
    source = Path(source_name)
    suffix = source.suffix.casefold()
    if suffix in TECHNICAL_EXTENSIONS or suffix in {
        ".asmdef",
        ".asmref",
        ".cs",
    }:
        return source.stem, suffix
    return source.name, suffix


def _validate_name(path: Path, relative: Path, issues: list[Issue]) -> None:
    if not _is_owned(relative):
        return

    for index, segment in enumerate(relative.parts[2:-1], start=2):
        if not PASCAL_CASE.fullmatch(segment):
            _add(
                issues,
                "invalid-folder-name",
                "error",
                Path(*relative.parts[: index + 1]),
                "Project-owned technical folders must use PascalCase with no spaces.",
            )

    name, suffix = _technical_name(path)
    should_check = (
        path.is_dir()
        or suffix in TECHNICAL_EXTENSIONS
        or suffix in {".asmdef", ".asmref", ".cs"}
    )
    pattern = (
        DOTTED_PASCAL_CASE
        if suffix in {".asmdef", ".asmref"}
        else PASCAL_CASE
    )
    if should_check and not pattern.fullmatch(name):
        _add(
            issues,
            "invalid-technical-name",
            "error",
            relative,
            "Project-owned technical names must use PascalCase with no spaces.",
        )

    if name.startswith(BANNED_PREFIXES):
        _add(
            issues,
            "asset-type-prefix",
            "error",
            relative,
            "Use a responsibility suffix; asset-type prefixes are not allowed.",
        )


def _read_text(
    path: Path,
    relative: Path,
    issues: list[Issue],
) -> str | None:
    data = path.read_bytes()
    if data.startswith(b"\xef\xbb\xbf"):
        _add(
            issues,
            "utf8-bom",
            "error",
            relative,
            "Project-authored text must use UTF-8 without BOM.",
        )

    try:
        return data.decode("utf-8")
    except UnicodeDecodeError as error:
        _add(
            issues,
            "invalid-utf8",
            "error",
            relative,
            f"File is not valid UTF-8: {error}",
        )
        return None


def _validate_text(
    relative: Path,
    text: str,
    is_new: bool,
    issues: list[Issue],
) -> None:
    if text and not text.endswith(("\n", "\r")):
        _add(
            issues,
            "missing-final-newline",
            "error",
            relative,
            "Text files must end with one newline.",
        )

    if is_new and "\r\n" in text:
        _add(
            issues,
            "new-file-crlf",
            "error",
            relative,
            "New non-generated text files must use LF line endings.",
        )
    for index, character in enumerate(text):
        if ord(character) < 32 and character not in "\n\r\t":
            line_number = text.count("\n", 0, index) + 1
            _add(
                issues,
                "control-character",
                "error",
                relative,
                "Unexpected control character is not allowed in authored text.",
                line_number,
            )


    for line_number, line in enumerate(text.splitlines(), start=1):
        if line.rstrip(" \t") != line:
            _add(
                issues,
                "trailing-whitespace",
                "error",
                relative,
                "Trailing whitespace is not allowed.",
                line_number,
            )

        indent = re.match(r"^[ \t]*", line)
        if indent is not None and "\t" in indent.group(0):
            _add(
                issues,
                "tab-indentation",
                "error",
                relative,
                "Use four spaces, not tabs, for indentation.",
                line_number,
            )

        if is_new and len(line) > 120:
            _add(
                issues,
                "line-over-120",
                "warning",
                relative,
                "Line exceeds the normal 120-column maximum.",
                line_number,
            )


def _validate_csharp(
    relative: Path,
    text: str,
    is_new: bool,
    issues: list[Issue],
) -> None:
    declarations = list(TOP_LEVEL_TYPE.finditer(text))
    if not declarations:
        _add(
            issues,
            "primary-type-not-found",
            "warning",
            relative,
            "Primary top-level type could not be established mechanically.",
        )
        return

    primary = declarations[0]
    primary_name = primary.group("name")
    if primary_name != relative.stem:
        _add(
            issues,
            "filename-type-mismatch",
            "error",
            relative,
            (
                f"Filename '{relative.name}' must match primary type "
                f"'{primary_name}'."
            ),
        )

    if (
        primary.group("kind") == "interface"
        and not re.fullmatch(r"I[A-Z][A-Za-z0-9]*", primary_name)
    ):
        _add(
            issues,
            "interface-name",
            "error" if is_new else "warning",
            relative,
            "Interfaces must use an I-prefixed PascalCase name.",
        )

    if len(declarations) > 1:
        _add(
            issues,
            "multiple-top-level-types",
            "error" if is_new else "warning",
            relative,
            "Use one primary top-level type per file.",
        )


def _meta_path(path: Path) -> Path:
    return Path(f"{path}.meta")


def _owner_path(meta_path: Path) -> Path:
    return Path(str(meta_path)[:-5])


def _validate_meta(
    normalized: dict[Path, Path],
    issues: list[Issue],
) -> None:
    observed: dict[Path, Path] = {}
    for path, relative in normalized.items():
        if not _is_under_assets(relative):
            continue

        if path.name.endswith(".meta"):
            if not _owner_path(path).exists():
                _add(
                    issues,
                    "orphan-meta",
                    "error",
                    relative,
                    "Unity .meta file has no matching asset or folder.",
                )
            observed[path] = relative
            continue

        meta_path = _meta_path(path)
        meta_relative = Path(f"{_display(relative)}.meta")
        if not meta_path.is_file():
            _add(
                issues,
                "missing-meta",
                "error",
                relative,
                "Unity asset or folder is missing its paired .meta file.",
            )
            continue
        observed[meta_path] = meta_relative

    guid_owners: dict[str, Path] = {}
    for meta_path, relative in sorted(
        observed.items(),
        key=lambda item: _display(item[1]),
    ):
        try:
            meta_text = meta_path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            _add(
                issues,
                "invalid-meta-utf8",
                "error",
                relative,
                "Unity .meta file is not valid UTF-8.",
            )
            continue

        match = GUID.search(meta_text)
        if match is None:
            _add(
                issues,
                "missing-meta-guid",
                "error",
                relative,
                "Unity .meta file has no valid lowercase GUID.",
            )
            continue

        guid = match.group(1)
        previous = guid_owners.get(guid)
        if previous is not None and previous != relative:
            _add(
                issues,
                "duplicate-observed-guid",
                "error",
                relative,
                (
                    f"GUID duplicates {_display(previous)} "
                    "in the observed exact paths."
                ),
            )
        else:
            guid_owners[guid] = relative


def validate_authoring(
    repository_root: Path,
    paths: Sequence[str],
    new_paths: Sequence[str] = (),
) -> dict:
    repository_root = repository_root.resolve(strict=True)
    if not paths:
        raise ValidationInputError(
            "At least one explicit --paths value is required."
        )

    normalized = _normalize(repository_root, paths)
    normalized_new = _normalize(repository_root, new_paths)
    unknown_new = set(normalized_new) - set(normalized)
    if unknown_new:
        display_paths = sorted(
            _display(normalized_new[path])
            for path in unknown_new
        )
        raise ValidationInputError(
            "Every --new-paths value must also appear in --paths: "
            + ", ".join(display_paths)
        )

    issues: list[Issue] = []
    for path, relative in sorted(
        normalized.items(),
        key=lambda item: _display(item[1]),
    ):
        if (
            relative.parts
            and relative.parts[0].casefold() in EXCLUDED_ROOTS
        ):
            _add(
                issues,
                "excluded-path",
                "error",
                relative,
                "Generated, transient, or repository-control paths are not authoring targets.",
            )

        _validate_name(path, relative, issues)
        if path.is_file() and _is_text(path):
            text = _read_text(path, relative, issues)
            if text is not None:
                is_new = path in normalized_new
                _validate_text(relative, text, is_new, issues)
                if path.suffix.casefold() == ".cs":
                    _validate_csharp(
                        relative,
                        text,
                        is_new,
                        issues,
                    )

    _validate_meta(normalized, issues)

    order = {"error": 0, "warning": 1}
    issues.sort(
        key=lambda issue: (
            order[issue.severity],
            issue.path,
            issue.line or 0,
            issue.code,
        )
    )
    errors = sum(issue.severity == "error" for issue in issues)
    warnings = sum(issue.severity == "warning" for issue in issues)
    return {
        "schemaVersion": SCHEMA_VERSION,
        "status": "failed" if errors else "passed",
        "checkedPaths": [
            _display(relative)
            for relative in sorted(
                normalized.values(),
                key=_display,
            )
        ],
        "newPaths": [
            _display(relative)
            for relative in sorted(
                normalized_new.values(),
                key=_display,
            )
        ],
        "summary": {
            "errors": errors,
            "warnings": warnings,
        },
        "issues": [asdict(issue) for issue in issues],
    }


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description=(
            "Read-only mechanical checks for explicit authoring paths."
        )
    )
    parser.add_argument(
        "--repository-root",
        type=Path,
        default=Path(__file__).resolve().parents[4],
    )
    parser.add_argument("--paths", nargs="*", default=[])
    parser.add_argument("--new-paths", nargs="*", default=[])
    return parser


def main(argv: Sequence[str] | None = None) -> int:
    arguments = build_parser().parse_args(argv)
    try:
        result = validate_authoring(
            arguments.repository_root,
            arguments.paths,
            arguments.new_paths,
        )
    except (OSError, ValidationInputError) as error:
        result = {
            "schemaVersion": SCHEMA_VERSION,
            "status": "invalid",
            "message": str(error),
        }
        print(json.dumps(result, indent=2, sort_keys=True))
        return EXIT_INVALID_INPUT

    print(json.dumps(result, indent=2, sort_keys=True))
    if result["summary"]["errors"]:
        return EXIT_VALIDATION_FAILED
    return EXIT_SUCCESS


if __name__ == "__main__":
    sys.exit(main())
