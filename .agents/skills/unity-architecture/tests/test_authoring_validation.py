from __future__ import annotations

import io
import sys
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path


sys.dont_write_bytecode = True

SKILL_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SKILL_ROOT / "scripts"))

from validate_authoring import (  # noqa: E402
    EXIT_INVALID_INPUT,
    ValidationInputError,
    main,
    validate_authoring,
)


VALID_GUID_A = "11111111111111111111111111111111"
VALID_GUID_B = "22222222222222222222222222222222"


class AuthoringValidationTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary_directory = tempfile.TemporaryDirectory()
        self.repository_root = Path(self.temporary_directory.name)

    def tearDown(self) -> None:
        self.temporary_directory.cleanup()

    def create_file(self, relative_path: str, content: str | bytes) -> Path:
        path = self.repository_root / relative_path
        path.parent.mkdir(parents=True, exist_ok=True)
        if isinstance(content, bytes):
            path.write_bytes(content)
        else:
            path.write_text(content, encoding="utf-8", newline="")
        return path

    def create_meta(self, owner: Path, guid: str = VALID_GUID_A) -> Path:
        relative_owner = owner.relative_to(self.repository_root)
        return self.create_file(
            f"{relative_owner.as_posix()}.meta",
            f"fileFormatVersion: 2\nguid: {guid}\n",
        )

    @staticmethod
    def issues_with_code(result: dict, code: str) -> list[dict]:
        return [
            issue
            for issue in result["issues"]
            if issue["code"] == code
        ]

    def test_valid_new_csharp_file_and_meta_pass(self):
        source = self.create_file(
            "Assets/UnityArchitect/Core/Runtime/SaveService.cs",
            (
                "namespace UnityArchitect.Core.Runtime\n"
                "{\n"
                "    public sealed class SaveService\n"
                "    {\n"
                "    }\n"
                "}\n"
            ),
        )
        self.create_meta(source)

        result = validate_authoring(
            self.repository_root,
            ["Assets/UnityArchitect/Core/Runtime/SaveService.cs"],
            ["Assets/UnityArchitect/Core/Runtime/SaveService.cs"],
        )

        self.assertEqual("passed", result["status"])
        self.assertEqual(0, result["summary"]["errors"])

    def test_filename_must_match_primary_type(self):
        source = self.create_file(
            "Assets/Game/Runtime/WrongName.cs",
            "public sealed class CorrectName\n{\n}\n",
        )
        self.create_meta(source)

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Runtime/WrongName.cs"],
            ["Assets/Game/Runtime/WrongName.cs"],
        )

        self.assertTrue(
            self.issues_with_code(result, "filename-type-mismatch")
        )

    def test_new_file_rejects_multiple_top_level_types(self):
        source = self.create_file(
            "Assets/Game/Runtime/Primary.cs",
            (
                "public sealed class Primary\n{\n}\n\n"
                "internal sealed class Secondary\n{\n}\n"
            ),
        )
        self.create_meta(source)

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Runtime/Primary.cs"],
            ["Assets/Game/Runtime/Primary.cs"],
        )

        issues = self.issues_with_code(
            result,
            "multiple-top-level-types",
        )
        self.assertEqual("error", issues[0]["severity"])

    def test_existing_multi_type_file_warns_for_manual_review(self):
        source = self.create_file(
            "Assets/Game/Runtime/Primary.cs",
            (
                "public sealed class Primary\n{\n}\n\n"
                "internal sealed class Secondary\n{\n}\n"
            ),
        )
        self.create_meta(source)

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Runtime/Primary.cs"],
        )

        issues = self.issues_with_code(
            result,
            "multiple-top-level-types",
        )
        self.assertEqual("passed", result["status"])
        self.assertEqual("warning", issues[0]["severity"])

    def test_missing_unity_meta_is_an_error(self):
        self.create_file(
            "Assets/Game/Runtime/FeatureService.cs",
            "public sealed class FeatureService\n{\n}\n",
        )

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Runtime/FeatureService.cs"],
        )

        self.assertTrue(
            self.issues_with_code(result, "missing-meta")
        )

    def test_directory_path_does_not_scan_descendants(self):
        directory = self.repository_root / "Assets/Game/Runtime"
        directory.mkdir(parents=True)
        self.create_meta(directory)
        self.create_file(
            "Assets/Game/Runtime/bad asset.asset",
            "%YAML 1.1\n",
        )

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Runtime"],
        )

        self.assertEqual("passed", result["status"])
        self.assertNotIn(
            "Assets/Game/Runtime/bad asset.asset",
            result["checkedPaths"],
        )

    def test_rejects_path_outside_repository(self):
        outside = self.repository_root.parent / (
            f"{self.repository_root.name}-Outside.cs"
        )
        outside.write_text(
            "public sealed class Outside {}\n",
            encoding="utf-8",
        )
        self.addCleanup(outside.unlink)

        with self.assertRaises(ValidationInputError):
            validate_authoring(
                self.repository_root,
                [str(outside)],
            )

    def test_invalid_technical_asset_name_is_an_error(self):
        asset = self.create_file(
            "Assets/Game/Config/SO_Save Config.asset",
            "%YAML 1.1\n",
        )
        self.create_meta(asset)

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Config/SO_Save Config.asset"],
        )

        self.assertTrue(
            self.issues_with_code(
                result,
                "invalid-technical-name",
            )
        )
        self.assertTrue(
            self.issues_with_code(result, "asset-type-prefix")
        )

    def test_new_text_file_rejects_crlf(self):
        source = self.create_file(
            "Assets/Game/Runtime/FeatureService.cs",
            b"public sealed class FeatureService\r\n{\r\n}\r\n",
        )
        self.create_meta(source)

        result = validate_authoring(
            self.repository_root,
            ["Assets/Game/Runtime/FeatureService.cs"],
            ["Assets/Game/Runtime/FeatureService.cs"],
        )

        self.assertTrue(
            self.issues_with_code(result, "new-file-crlf")
        )

    def test_control_character_is_rejected(self):
        self.create_file(
            "Docs/Invalid.md",
            "invalid\x14text\n",
        )

        result = validate_authoring(
            self.repository_root,
            ["Docs/Invalid.md"],
        )

        self.assertTrue(
            self.issues_with_code(result, "control-character")
        )

    def test_duplicate_guid_in_observed_paths_is_an_error(self):
        first = self.create_file(
            "Assets/Game/Config/FirstConfig.asset",
            "%YAML 1.1\n",
        )
        second = self.create_file(
            "Assets/Game/Config/SecondConfig.asset",
            "%YAML 1.1\n",
        )
        self.create_meta(first, VALID_GUID_B)
        self.create_meta(second, VALID_GUID_B)

        result = validate_authoring(
            self.repository_root,
            [
                "Assets/Game/Config/FirstConfig.asset",
                "Assets/Game/Config/SecondConfig.asset",
            ],
        )

        self.assertTrue(
            self.issues_with_code(
                result,
                "duplicate-observed-guid",
            )
        )

    def test_new_paths_must_also_be_checked_paths(self):
        source = self.create_file(
            "Assets/Game/Runtime/FeatureService.cs",
            "public sealed class FeatureService\n{\n}\n",
        )
        self.create_meta(source)

        with self.assertRaises(ValidationInputError):
            validate_authoring(
                self.repository_root,
                ["Assets/Game/Runtime/FeatureService.cs.meta"],
                ["Assets/Game/Runtime/FeatureService.cs"],
            )

    def test_cli_requires_explicit_paths(self):
        output = io.StringIO()
        with redirect_stdout(output):
            exit_code = main(
                [
                    "--repository-root",
                    str(self.repository_root),
                ]
            )

        self.assertEqual(EXIT_INVALID_INPUT, exit_code)
        self.assertIn(
            '"status": "invalid"',
            output.getvalue(),
        )


if __name__ == "__main__":
    unittest.main()
