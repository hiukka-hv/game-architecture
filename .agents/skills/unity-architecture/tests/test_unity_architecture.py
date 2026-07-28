from __future__ import annotations

import hashlib
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


SKILL_ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = SKILL_ROOT / "scripts"
QUERY = SCRIPTS / "query_architecture.py"
sys.path.insert(0, str(SCRIPTS))

from architecture_context import (  # noqa: E402
    build_feature_context,
    classify_intent,
    feature_terms,
    match_term,
    normalize_text,
)
from architecture_evaluation import (  # noqa: E402
    evaluate_architecture_scenarios,
)
from architecture_plan import build_feature_plan  # noqa: E402
from architecture_profile import (  # noqa: E402
    load_architecture_profile,
)
from architecture_proposal import (  # noqa: E402
    validate_mutation_proposal,
)
from architecture_review import build_source_review  # noqa: E402


ASSEMBLY_LAYERS = {
    "UnityArchitect.Core": 0,
    "UnityArchitect.Systems": 1,
    "UnityArchitect.Platforms.Unity": 2,
    "UnityArchitect.GameFlow": 3,
    "UnityArchitect.Game": 4,
}


def manifest_fixture() -> dict:
    return {
        "schemaVersion": 4,
        "generatedAtUtc": "2026-01-01T00:00:00Z",
        "projectFingerprint": "fixture",
        "assemblies": [
            {
                "name": name,
                "editorOnly": False,
                "references": [],
            }
            for name in ASSEMBLY_LAYERS
        ],
        "modules": [
            {
                "typeName": "Fixture.SaveModule",
                "displayName": "Save",
                "assembly": "UnityArchitect.Systems",
                "layer": "Systems",
                "dependencyStatus": "Valid",
            }
        ],
        "typeIndex": [
            {
                "fullName": "Fixture.Feature",
                "assembly": "UnityArchitect.Game",
                "sourcePath": "Assets/Game/Feature.cs",
                "baseType": "",
                "interfaces": [],
                "categories": [],
            }
        ],
        "sceneCatalogs": [
            {
                "scenes": [
                    {
                        "id": "menu",
                        "address": "Scenes/Menu",
                        "persistent": False,
                        "configPath": "Assets/Game/Configs/Menu.asset",
                        "sceneAsset": {
                            "assetPath": "Assets/Scenes/Menu.unity",
                        },
                        "detectedServiceScope": "None",
                        "installerTypes": [],
                    }
                ]
            }
        ],
        "gameFlowPipelines": [
            {
                "pipeline": {
                    "name": "GameFlowPipeline",
                    "assetPath": (
                        "Assets/Game/Configs/GameFlowPipeline.asset"
                    ),
                },
                "phases": [
                    {
                        "name": "Loading Work",
                        "executionMode": "Sequential",
                        "executionScope": None,
                        "steps": [
                            {
                                "index": 0,
                                "name": "LoadMenu",
                                "type": "Fixture.LoadMenuStep",
                                "assetPath": (
                                    "Assets/Game/Configs/LoadMenu.asset"
                                ),
                                "sceneIds": ["menu"],
                            }
                        ],
                    }
                ],
            }
        ],
        "validation": [],
    }


class ProjectFixture:
    def __init__(self, stale: bool = False):
        self._temporary = tempfile.TemporaryDirectory()
        self.root = Path(self._temporary.name)
        self.manifest = manifest_fixture()

        (self.root / "Assets/Game/Configs").mkdir(parents=True)
        (self.root / "Assets/Game/Editor/Architecture").mkdir(
            parents=True
        )
        (self.root / "Assets/Scenes").mkdir(parents=True)
        (self.root / "ProjectSettings").mkdir(parents=True)
        (self.root / ".agents").mkdir(parents=True)
        (self.root / "Library/UnityArchitect/Architecture").mkdir(
            parents=True
        )

        self.feature = self.root / "Assets/Game/Feature.cs"
        self.feature.write_text(
            "namespace Fixture { public sealed class Feature { } }\n",
            encoding="utf-8",
        )
        (self.root / "Assets/Game/Configs/Menu.asset").write_text(
            "menu\n",
            encoding="utf-8",
        )
        (self.root / "Assets/Game/Configs/GameFlowPipeline.asset").write_text(
            "pipeline\n",
            encoding="utf-8",
        )
        (self.root / "Assets/Game/Configs/LoadMenu.asset").write_text(
            "step\n",
            encoding="utf-8",
        )
        (self.root / "Assets/Scenes/Menu.unity").write_text(
            "scene\n",
            encoding="utf-8",
        )
        (self.root / "ProjectSettings/ProjectVersion.txt").write_text(
            "m_EditorVersion: fixture\n",
            encoding="utf-8",
        )
        (self.root / ".agents/unity-architecture.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "assemblyLayers": list(ASSEMBLY_LAYERS),
                    "manifestExporterSource": (
                        "Assets/Game/Editor/Architecture/"
                        "ArchitectureManifestExporter.cs"
                    ),
                    "manifestExporterMethod": (
                        "Fixture.ArchitectureManifestExporter."
                        "ExportForAutomation"
                    ),
                }
            ),
            encoding="utf-8",
        )
        (
            self.root
            / "Assets/Game/Editor/Architecture/"
            "ArchitectureManifestExporter.cs"
        ).write_text(
            "namespace Fixture { public static class "
            "ArchitectureManifestExporter { public static void "
            "ExportForAutomation() { } } }\n",
            encoding="utf-8",
        )

        self.manifest_path = (
            self.root
            / "Library/UnityArchitect/Architecture/manifest.json"
        )
        self.manifest_path.write_text(
            json.dumps(self.manifest),
            encoding="utf-8",
        )
        if stale:
            newer = self.manifest_path.stat().st_mtime + 2
            os.utime(self.feature, (newer, newer))

    def close(self) -> None:
        self._temporary.cleanup()

    def run_query(
        self,
        *arguments: str,
        stdin: str | None = None,
    ) -> subprocess.CompletedProcess[str]:
        return subprocess.run(
            [
                sys.executable,
                str(QUERY),
                "--project-root",
                str(self.root),
                *arguments,
            ],
            input=stdin,
            text=True,
            capture_output=True,
            check=False,
        )


class ContextTests(unittest.TestCase):
    def test_short_stop_words_do_not_pollute_matches(self) -> None:
        self.assertEqual(feature_terms("add or audio"), ["audio"])

    def test_local_does_not_match_localization_identifier(self) -> None:
        normalized = normalize_text("LocalizationDebugPageProvider")

        self.assertEqual(
            normalized,
            "localization debug page provider",
        )
        self.assertEqual(match_term("local", normalized), 0)

    def test_context_returns_bounded_verified_relationships(self) -> None:
        result = build_feature_context(
            manifest_fixture(),
            "add Remote Config before Menu",
            8,
        )

        scenes = result["verifiedFacts"]["scenes"]
        self.assertEqual([scene["id"] for scene in scenes], ["menu"])
        self.assertLessEqual(
            len(result["candidateContext"]["readFirst"]),
            12,
        )

    def test_editor_intent_honors_runtime_debug_exclusion(self) -> None:
        manifest = manifest_fixture()
        manifest["assemblies"].append(
            {
                "name": "UnityArchitect.Game.Editor",
                "editorOnly": True,
                "references": ["UnityArchitect.Game"],
            }
        )
        manifest["typeIndex"].extend(
            [
                {
                    "fullName": "Fixture.RemoteConfigDefaults",
                    "assembly": "UnityArchitect.Game",
                    "sourcePath": (
                        "Assets/Game/Runtime/RemoteConfig/"
                        "RemoteConfigDefaults.cs"
                    ),
                    "baseType": "ScriptableObject",
                    "interfaces": [],
                    "categories": ["ScriptableObject"],
                },
                {
                    "fullName": "Fixture.FeatureFlagConfigEditor",
                    "assembly": "UnityArchitect.Game.Editor",
                    "sourcePath": (
                        "Assets/Game/Editor/FeatureFlagConfigEditor.cs"
                    ),
                    "baseType": "UnityEditor.Editor",
                    "interfaces": [],
                    "categories": ["ScriptableObject"],
                },
                {
                    "fullName": "Fixture.RemoteConfigDebugPageProvider",
                    "assembly": "UnityArchitect.Game",
                    "sourcePath": (
                        "Assets/Game/Runtime/Debugging/Pages/"
                        "RemoteConfigDebugPageProvider.cs"
                    ),
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
            ]
        )

        result = build_feature_plan(
            manifest,
            (
                "Add an Editor authoring workflow for RemoteConfigDefaults "
                "with duplicate key validation and no Runtime Debug page"
            ),
            8,
        )

        areas = {entry["area"] for entry in result["workstreams"]}
        paths = {
            entry["path"]
            for entry in result["filePlan"]["inspectFirst"]
        }
        self.assertTrue(result["intent"]["editorFocused"])
        self.assertIn("Runtime Debug", result["intent"]["excludedAreas"])
        self.assertIn("Editor authoring", areas)
        self.assertNotIn("Runtime Debug", areas)
        self.assertNotIn("Module composition", areas)
        self.assertIn(
            "Assets/Game/Editor/FeatureFlagConfigEditor.cs",
            paths,
        )
        self.assertNotIn(
            "Assets/Game/Runtime/Debugging/Pages/"
            "RemoteConfigDebugPageProvider.cs",
            paths,
        )
        self.assertNotIn("duplicate", result["evidenceDigest"]["unmatchedTerms"])

    def test_negative_scope_supports_vietnamese_request(self) -> None:
        intent = classify_intent(
            "thêm editor workflow, không thêm runtime debug page"
        )

        self.assertTrue(intent["editorRequested"])
        self.assertFalse(intent["runtimeDebugRequested"])
        self.assertIn("Runtime Debug", intent["excludedAreas"])

    def test_plan_never_authorizes_mutation(self) -> None:
        result = build_feature_plan(
            manifest_fixture(),
            "add Remote Config before Menu",
            8,
        )

        self.assertFalse(result["mutationAuthorized"])
        self.assertTrue(result["decisionGates"])

    def test_editor_types_create_editor_authoring_workstream(self) -> None:
        manifest = manifest_fixture()
        manifest["assemblies"].append(
            {
                "name": "UnityArchitect.Game.Editor",
                "editorOnly": True,
                "references": ["UnityArchitect.Game"],
            }
        )
        manifest["typeIndex"].append(
            {
                "fullName": "Fixture.SceneCatalogWindow",
                "assembly": "UnityArchitect.Game.Editor",
                "sourcePath": (
                    "Assets/Game/Editor/SceneCatalogWindow.cs"
                ),
                "baseType": "EditorWindow",
                "interfaces": [],
                "categories": [],
            }
        )

        result = build_feature_plan(
            manifest,
            "Create a Scene Catalog authoring workflow",
            8,
        )

        areas = {
            entry["area"] for entry in result["workstreams"]
        }
        owners = {
            entry["owner"] for entry in result["ownershipCandidates"]
        }
        validation_stages = {
            entry["stage"] for entry in result["validationPlan"]
        }
        self.assertIn("Editor authoring", areas)
        self.assertIn("Fixture.SceneCatalogWindow", owners)
        self.assertIn("Editor authoring", validation_stages)

    def test_scene_catalog_phrase_outranks_unrelated_catalog_type(
        self,
    ) -> None:
        manifest = manifest_fixture()
        manifest["typeIndex"] = [
            {
                "fullName": f"Fixture.{name}",
                "assembly": "UnityArchitect.Game",
                "sourcePath": f"Assets/Game/Editor/{name}.cs",
                "baseType": "",
                "interfaces": [],
                "categories": [],
            }
            for name in (
                "SceneCatalogWindow",
                "SceneCatalogEditorUtility",
                "SceneAuthoringService",
                "IModuleCatalog",
            )
        ]

        result = build_feature_context(
            manifest,
            "Create a Scene Catalog authoring workflow",
            6,
        )
        selected = [
            entry["fullName"]
            for entry in result["verifiedFacts"]["types"]
        ]

        self.assertIn("Fixture.SceneCatalogWindow", selected[:3])
        self.assertIn("Fixture.SceneCatalogEditorUtility", selected)
        self.assertIn("Fixture.SceneAuthoringService", selected[:3])
        self.assertNotIn("Fixture.IModuleCatalog", selected[:3])

    def test_debug_request_excludes_unrelated_debug_pages(self) -> None:
        manifest = manifest_fixture()
        manifest["typeIndex"].extend(
            [
                {
                    "fullName": f"Fixture.{name}DebugPageProvider",
                    "assembly": "UnityArchitect.Game",
                    "sourcePath": (
                        f"Assets/Game/Runtime/Debugging/{name}"
                        "DebugPageProvider.cs"
                    ),
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                }
                for name in ("Save", "ServiceHealth", "Audio", "Application")
            ]
        )

        result = build_feature_context(
            manifest,
            (
                "Add mobile Runtime Debug controls to inspect save health "
                "and recover corrupted slots without growing a god page"
            ),
            8,
        )
        selected = {
            entry["fullName"]
            for entry in result["verifiedFacts"]["types"]
        }

        self.assertIn("Fixture.SaveDebugPageProvider", selected)
        self.assertIn("Fixture.ServiceHealthDebugPageProvider", selected)
        self.assertNotIn("Fixture.AudioDebugPageProvider", selected)
        self.assertNotIn("Fixture.ApplicationDebugPageProvider", selected)
        areas = {
            entry["area"]
            for entry in result["candidateContext"]["areas"]
        }
        self.assertIn("Runtime Debug", areas)
        self.assertNotIn("GameFlow", areas)
        self.assertNotIn("Scene composition", areas)
        self.assertNotIn("controls", result["unmatchedTerms"])

    def test_runtime_feature_does_not_expand_to_editor_or_debug(
        self,
    ) -> None:
        manifest = manifest_fixture()
        manifest["typeIndex"].extend(
            [
                {
                    "fullName": "Fixture.SaveService",
                    "assembly": "UnityArchitect.Systems",
                    "sourcePath": (
                        "Assets/UnityArchitect/Systems/SaveService.cs"
                    ),
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
                {
                    "fullName": "Fixture.SaveManagerWindow",
                    "assembly": "UnityArchitect.Game.Editor",
                    "sourcePath": "Assets/Game/Editor/SaveManagerWindow.cs",
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
                {
                    "fullName": "Fixture.SaveDebugPageProvider",
                    "assembly": "UnityArchitect.Game",
                    "sourcePath": (
                        "Assets/Game/Runtime/Debugging/"
                        "SaveDebugPageProvider.cs"
                    ),
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
            ]
        )

        result = build_feature_context(
            manifest,
            "Add a cloud save provider with local fallback",
            8,
        )
        selected = {
            entry["fullName"]
            for entry in result["verifiedFacts"]["types"]
        }
        areas = {
            entry["area"]
            for entry in result["candidateContext"]["areas"]
        }

        self.assertIn("Fixture.SaveService", selected)
        self.assertNotIn("Fixture.SaveManagerWindow", selected)
        self.assertNotIn("Fixture.SaveDebugPageProvider", selected)
        self.assertNotIn("Editor authoring", areas)
        self.assertNotIn("Runtime Debug", areas)

    def test_module_type_is_not_duplicated_as_owner(self) -> None:
        manifest = manifest_fixture()
        manifest["typeIndex"].append(
            {
                "fullName": "Fixture.SaveModule",
                "assembly": "UnityArchitect.Systems",
                "sourcePath": "Assets/Game/SaveModule.cs",
                "baseType": "",
                "interfaces": [],
                "categories": [],
            }
        )

        result = build_feature_plan(
            manifest,
            "Update Save Module",
            8,
        )
        owners = [
            entry["owner"]
            for entry in result["ownershipCandidates"]
            if entry["owner"] == "Fixture.SaveModule"
        ]

        self.assertEqual(owners, ["Fixture.SaveModule"])

    def test_dependency_name_does_not_outrank_direct_module_owner(
        self,
    ) -> None:
        manifest = manifest_fixture()
        manifest["modules"].append(
            {
                "typeName": "Fixture.RemoteConfigModule",
                "displayName": "Remote Config",
                "assembly": "UnityArchitect.Systems",
                "layer": "Systems",
                "dependencyStatus": "Valid",
                "dependencies": ["Fixture.SaveModule"],
            }
        )
        manifest["typeIndex"].extend(
            [
                {
                    "fullName": "Fixture.SaveModule",
                    "assembly": "UnityArchitect.Systems",
                    "sourcePath": "Assets/Game/SaveModule.cs",
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
                {
                    "fullName": "Fixture.RemoteConfigModule",
                    "assembly": "UnityArchitect.Systems",
                    "sourcePath": "Assets/Game/RemoteConfigModule.cs",
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
            ]
        )

        result = build_feature_context(
            manifest,
            "Update Save Module",
            8,
        )
        modules = [
            entry["typeName"]
            for entry in result["verifiedFacts"]["modules"]
        ]

        self.assertEqual(modules, ["Fixture.SaveModule"])


class ReviewTests(unittest.TestCase):
    def setUp(self) -> None:
        self.project = ProjectFixture()

    def tearDown(self) -> None:
        self.project.close()

    def test_review_is_bounded_and_redacts_sensitive_lines(self) -> None:
        self.project.feature.write_text(
            "namespace Fixture\n"
            "{\n"
            "    public sealed class Feature\n"
            "    {\n"
            '        private const string apiKey = "do-not-expose";\n'
            "        public void LoadMenu() { }\n"
            "    }\n"
            "}\n",
            encoding="utf-8",
        )
        result = build_source_review(
            self.project.root,
            self.project.manifest,
            "update Feature LoadMenu",
            8,
        )
        serialized = json.dumps(result)

        self.assertNotIn("do-not-expose", serialized)
        self.assertLessEqual(
            len(result["sourceEvidence"]),
            8,
        )
        self.assertFalse(result["mutationAuthorized"])


class ProfileTests(unittest.TestCase):
    def setUp(self) -> None:
        self.project = ProjectFixture()

    def tearDown(self) -> None:
        self.project.close()

    def test_profile_loads_ordered_layers(self) -> None:
        profile = load_architecture_profile(
            self.project.root,
            None,
        )

        self.assertFalse(profile["missing"])
        self.assertEqual(
            profile["assemblyLayers"]["UnityArchitect.Game"],
            4,
        )

    def test_duplicate_layer_is_rejected(self) -> None:
        profile_path = (
            self.project.root / ".agents/unity-architecture.json"
        )
        profile_path.write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "assemblyLayers": ["Core", "Core"],
                }
            ),
            encoding="utf-8",
        )

        with self.assertRaisesRegex(ValueError, "duplicate assembly"):
            load_architecture_profile(self.project.root, None)


class ProposalTests(unittest.TestCase):
    def setUp(self) -> None:
        self.project = ProjectFixture()

    def tearDown(self) -> None:
        self.project.close()

    def proposal(self, source: str, target: str) -> dict:
        digest = hashlib.sha256(
            self.project.feature.read_bytes()
        ).hexdigest()
        return {
            "request": "Update the fixture feature safely",
            "basedOn": [
                {
                    "path": "Assets/Game/Feature.cs",
                    "sha256": digest,
                }
            ],
            "operations": [
                {
                    "operation": "edit",
                    "path": "Assets/Game/Feature.cs",
                    "rationale": (
                        "Update the fixture through reviewed evidence."
                    ),
                    "evidence": [
                        {
                            "path": "Assets/Game/Feature.cs",
                            "line": 1,
                        }
                    ],
                    "validation": ["Compile UnityArchitect.Game."],
                }
            ],
            "affectedAssemblies": ["UnityArchitect.Game"],
            "assemblyReferencesAdded": [
                {
                    "from": source,
                    "to": target,
                }
            ],
        }

    def codes(self, result: dict) -> set[str]:
        return {entry["code"] for entry in result["messages"]}

    def test_valid_downward_reference_passes(self) -> None:
        result = validate_mutation_proposal(
            self.project.root,
            self.project.manifest,
            self.proposal(
                "UnityArchitect.Game",
                "UnityArchitect.Core",
            ),
            ASSEMBLY_LAYERS,
        )

        self.assertTrue(result["valid"], result["messages"])

    def test_upward_reference_is_rejected(self) -> None:
        result = validate_mutation_proposal(
            self.project.root,
            self.project.manifest,
            self.proposal(
                "UnityArchitect.Core",
                "UnityArchitect.Game",
            ),
            ASSEMBLY_LAYERS,
        )

        self.assertIn("DEPENDENCY_DIRECTION", self.codes(result))

    def test_unknown_layer_fails_closed(self) -> None:
        self.project.manifest["assemblies"].append(
            {
                "name": "Custom.Runtime",
                "editorOnly": False,
                "references": [],
            }
        )
        result = validate_mutation_proposal(
            self.project.root,
            self.project.manifest,
            self.proposal(
                "Custom.Runtime",
                "UnityArchitect.Core",
            ),
            ASSEMBLY_LAYERS,
        )

        self.assertIn("ASSEMBLY_LAYER_UNKNOWN", self.codes(result))

    def test_proposal_cannot_self_authorize(self) -> None:
        proposal = self.proposal(
            "UnityArchitect.Game",
            "UnityArchitect.Core",
        )
        proposal["mutationAuthorized"] = True
        result = validate_mutation_proposal(
            self.project.root,
            self.project.manifest,
            proposal,
            ASSEMBLY_LAYERS,
        )

        self.assertIn("SELF_AUTHORIZATION", self.codes(result))


class CliTests(unittest.TestCase):
    def test_fresh_summary_returns_zero(self) -> None:
        project = ProjectFixture()
        try:
            completed = project.run_query("summary")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)

    def test_stale_summary_returns_three(self) -> None:
        project = ProjectFixture(stale=True)
        try:
            completed = project.run_query("summary")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 3, completed.stderr)

    def test_invalid_proposal_takes_precedence_over_stale(self) -> None:
        project = ProjectFixture(stale=True)
        try:
            completed = project.run_query(
                "validate-proposal",
                "-",
                stdin="{}",
            )
        finally:
            project.close()

        self.assertEqual(completed.returncode, 4, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertFalse(result["valid"])

    def test_doctor_reports_ready_project(self) -> None:
        project = ProjectFixture()
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertTrue(result["ready"])

    def test_doctor_reports_stale_manifest(self) -> None:
        project = ProjectFixture(stale=True)
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 3, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertFalse(result["ready"])
        self.assertIn(
            "Export the architecture manifest again before planning.",
            result["suggestedActions"],
        )

    def test_doctor_reports_missing_manifest(self) -> None:
        project = ProjectFixture()
        project.manifest_path.unlink()
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 2, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertFalse(result["ready"])

    def test_scaffold_proposal_never_invents_operations(self) -> None:
        project = ProjectFixture()
        try:
            completed = project.run_query(
                "scaffold-proposal",
                "Update Fixture Feature",
            )
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertTrue(result["readyForOperationDesign"])
        self.assertFalse(result["mutationAuthorized"])
        self.assertEqual(result["proposal"]["operations"], [])
        self.assertEqual(
            result["proposal"]["affectedAssemblies"],
            ["UnityArchitect.Game"],
        )
        self.assertTrue(result["proposal"]["basedOn"])

    def test_design_proposal_routes_editor_only_operation(self) -> None:
        project = ProjectFixture()
        try:
            editor_assembly = "UnityArchitect.Game.Editor"
            project.manifest["assemblies"].append(
                {
                    "name": editor_assembly,
                    "editorOnly": True,
                    "references": ["UnityArchitect.Game"],
                }
            )
            project.manifest["typeIndex"].extend(
                [
                    {
                        "fullName": "Fixture.RemoteConfigDefaults",
                        "assembly": "UnityArchitect.Game",
                        "sourcePath": (
                            "Assets/Game/Runtime/RemoteConfig/"
                            "RemoteConfigDefaults.cs"
                        ),
                        "baseType": "ScriptableObject",
                        "interfaces": [],
                        "categories": ["ScriptableObject"],
                    },
                    {
                        "fullName": "Fixture.FeatureFlagConfigEditor",
                        "assembly": editor_assembly,
                        "sourcePath": (
                            "Assets/Game/Editor/"
                            "FeatureFlagConfigEditor.cs"
                        ),
                        "baseType": "UnityEditor.Editor",
                        "interfaces": [],
                        "categories": ["ScriptableObject"],
                    },
                ]
            )
            runtime_directory = (
                project.root / "Assets/Game/Runtime/RemoteConfig"
            )
            runtime_directory.mkdir(parents=True)
            (runtime_directory / "RemoteConfigDefaults.cs").write_text(
                "namespace Fixture { public sealed class "
                "RemoteConfigDefaults { public void Validate() { } } }\n",
                encoding="utf-8",
            )
            editor_directory = project.root / "Assets/Game/Editor"
            (editor_directory / "FeatureFlagConfigEditor.cs").write_text(
                "namespace Fixture { public sealed class "
                "FeatureFlagConfigEditor { } }\n",
                encoding="utf-8",
            )
            (editor_directory / "UnityArchitect.Game.Editor.asmdef").write_text(
                json.dumps({"name": editor_assembly}),
                encoding="utf-8",
            )
            project.manifest_path.write_text(
                json.dumps(project.manifest),
                encoding="utf-8",
            )

            completed = project.run_query(
                "design-proposal",
                (
                    "Add an Editor authoring workflow for "
                    "RemoteConfigDefaults with duplicate key validation "
                    "and no Runtime Debug page"
                ),
            )
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        proposal = result["proposal"]
        self.assertTrue(result["designReady"])
        self.assertFalse(result["mutationAuthorized"])
        self.assertTrue(result["proposalValidation"]["valid"])
        self.assertEqual(
            proposal["affectedAssemblies"],
            ["UnityArchitect.Game.Editor"],
        )
        self.assertEqual(
            [
                operation["path"]
                for operation in proposal["operations"]
            ],
            [
                "Assets/Game/Editor/RemoteConfigDefaultsEditor.cs",
                "Assets/Game/Editor/RemoteConfigDefaultsEditor.cs.meta",
            ],
        )


class EvaluationTests(unittest.TestCase):
    def setUp(self) -> None:
        self.project = ProjectFixture()

    def tearDown(self) -> None:
        self.project.close()

    def test_evaluation_passes_expected_feature_context(self) -> None:
        result = evaluate_architecture_scenarios(
            self.project.root,
            self.project.manifest,
            [
                {
                    "id": "fixture-feature",
                    "request": "Update Fixture Feature",
                    "requiredPaths": ["Assets/Game/Feature.cs"],
                    "forbiddenPaths": [
                        "Assets/Game/Editor/Unrelated.cs"
                    ],
                    "requiredWorkstreams": [
                        "Assembly boundaries"
                    ],
                    "maxInspectFirst": 4,
                }
            ],
            8,
        )

        self.assertTrue(result["passed"], result)

    def test_evaluation_reports_forbidden_selection(self) -> None:
        result = evaluate_architecture_scenarios(
            self.project.root,
            self.project.manifest,
            [
                {
                    "id": "fixture-feature",
                    "request": "Update Fixture Feature",
                    "forbiddenPaths": ["Assets/Game/Feature.cs"],
                }
            ],
            8,
        )

        self.assertFalse(result["passed"])
        self.assertEqual(
            result["scenarios"][0]["failures"][0]["code"],
            "FORBIDDEN_PATH_SELECTED",
        )


class SkillMetadataTests(unittest.TestCase):
    def test_skill_frontmatter_contains_only_required_fields(self) -> None:
        skill = (SKILL_ROOT / "SKILL.md").read_text(encoding="utf-8")
        match = re.match(r"^---\n(.*?)\n---\n", skill, re.DOTALL)

        self.assertIsNotNone(match)
        fields = [
            line.split(":", 1)[0]
            for line in match.group(1).splitlines()
            if ":" in line
        ]
        self.assertEqual(fields, ["name", "description"])
        self.assertIn("name: unity-architecture", match.group(1))

    def test_openai_metadata_matches_skill(self) -> None:
        metadata = (
            SKILL_ROOT / "agents/openai.yaml"
        ).read_text(encoding="utf-8")
        description = re.search(
            r'^\s*short_description:\s*"([^"]+)"\s*$',
            metadata,
            re.MULTILINE,
        )
        prompt = re.search(
            r'^\s*default_prompt:\s*"([^"]+)"\s*$',
            metadata,
            re.MULTILINE,
        )

        self.assertIsNotNone(description)
        self.assertGreaterEqual(len(description.group(1)), 25)
        self.assertLessEqual(len(description.group(1)), 64)
        self.assertIsNotNone(prompt)
        self.assertIn("$unity-architecture", prompt.group(1))


if __name__ == "__main__":
    unittest.main()
