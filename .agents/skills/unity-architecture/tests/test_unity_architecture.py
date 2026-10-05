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


sys.dont_write_bytecode = True

SKILL_ROOT = Path(__file__).resolve().parents[1]
SCRIPTS = SKILL_ROOT / "scripts"
QUERY = SCRIPTS / "query_architecture.py"
sys.path.insert(0, str(SCRIPTS))

import architecture_compile  # noqa: E402
from architecture_application import (  # noqa: E402
    build_application_receipt,
    build_application_report,
    load_application_receipt,
    save_application_receipt,
    validate_application_receipt,
)
from architecture_compile import (  # noqa: E402
    inspect_project_readiness,
    verify_agent_compilation,
    wait_for_project_readiness,
)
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
from architecture_manifest_refresh import (  # noqa: E402
    REFRESH_REQUEST_RELATIVE_PATH,
    request_manifest_refresh,
    write_refresh_request,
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

        for name in ASSEMBLY_LAYERS:
            self.write_assembly(name)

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

    def write_assembly(
        self,
        name: str,
        references: list[str] | None = None,
        relative_path: str | None = None,
        **settings: object,
    ) -> Path:
        path = self.root / (relative_path or f"Assets/Assemblies/{name}.asmdef")
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(
            json.dumps({"name": name, "references": references or [], **settings}),
            encoding="utf-8",
        )
        guid = hashlib.sha256(name.encode("utf-8")).hexdigest()[:32]
        path.with_suffix(".asmdef.meta").write_text(f"guid: {guid}\n", encoding="utf-8")
        return path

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


def configure_remote_editor_feature(project: ProjectFixture) -> str:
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
                    "Assets/Game/Editor/FeatureFlagConfigEditor.cs"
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
    return (
        "Add an Editor authoring workflow for RemoteConfigDefaults "
        "with duplicate key validation and no Runtime Debug page"
    )


def configure_startup_window_feature(project: ProjectFixture) -> str:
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
                "fullName": "Fixture.SplashConfig",
                "assembly": "UnityArchitect.Game",
                "sourcePath": "Assets/Game/Runtime/Splash/SplashConfig.cs",
                "baseType": "ScriptableObject",
                "interfaces": [],
                "categories": ["ScriptableObject"],
            },
            {
                "fullName": "Fixture.LoadingConfig",
                "assembly": "UnityArchitect.Game",
                "sourcePath": (
                    "Assets/Game/Runtime/Loading/LoadingConfig.cs"
                ),
                "baseType": "ScriptableObject",
                "interfaces": [],
                "categories": ["ScriptableObject"],
            },
            {
                "fullName": "Fixture.SettingsManagerWindow",
                "assembly": editor_assembly,
                "sourcePath": (
                    "Assets/Game/Editor/SettingsManagerWindow.cs"
                ),
                "baseType": "UnityEditor.EditorWindow",
                "interfaces": [],
                "categories": [],
            },
        ]
    )
    for directory, type_name in (
        ("Splash", "SplashConfig"),
        ("Loading", "LoadingConfig"),
    ):
        path = project.root / f"Assets/Game/Runtime/{directory}"
        path.mkdir(parents=True)
        (path / f"{type_name}.cs").write_text(
            "namespace Fixture { public sealed class "
            f"{type_name} {{ public void Validate() {{ }} }} }}\n",
            encoding="utf-8",
        )
    editor_directory = project.root / "Assets/Game/Editor"
    (editor_directory / "SettingsManagerWindow.cs").write_text(
        "namespace Fixture { public sealed class "
        "SettingsManagerWindow { } }\n",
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
    return (
        "Add a focused Startup Settings Editor window that edits "
        "SplashConfig and LoadingConfig together, validates both assets, "
        "shows total minimum startup hold, and adds no Runtime Debug page"
    )


class ContextTests(unittest.TestCase):
    def test_short_stop_words_do_not_pollute_matches(self) -> None:
        self.assertEqual(feature_terms("add or audio"), ["audio"])

    def test_vietnamese_menu_button_routes_to_runtime_navigation(self) -> None:
        manifest = manifest_fixture()
        manifest["typeIndex"].extend(
            [
                {
                    "fullName": "Fixture.MenuPresenter",
                    "assembly": "UnityArchitect.Game",
                    "sourcePath": "Assets/Game/Runtime/Menu/MenuPresenter.cs",
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
                {
                    "fullName": "Fixture.ITransitionService",
                    "assembly": "UnityArchitect.Platforms.Unity",
                    "sourcePath": (
                        "Assets/UnityArchitect/Platforms/Unity/Runtime/"
                        "Transition/ITransitionService.cs"
                    ),
                    "baseType": "",
                    "interfaces": [],
                    "categories": [],
                },
            ]
        )

        result = build_feature_context(
            manifest,
            "tạo button start game ở menu scene, nó sẽ vào gameplay scene",
            8,
        )

        self.assertEqual(
            result["searchTerms"],
            ["button", "start", "game", "menu", "scene", "gameplay"],
        )
        self.assertTrue(result["intent"]["uiInteractionRequested"])
        self.assertTrue(result["intent"]["sceneNavigationRequested"])
        self.assertFalse(result["intent"]["startupFlowRequested"])
        self.assertEqual(result["unmatchedTerms"], ["gameplay"])
        self.assertEqual(
            result["requestedCapabilities"],
            ["UI interaction", "Scene navigation"],
        )
        areas = {
            entry["area"]
            for entry in result["candidateContext"]["areas"]
        }
        self.assertIn("UI interaction", areas)
        self.assertIn("Scene navigation", areas)
        self.assertNotIn("GameFlow", areas)

    def test_local_does_not_match_localization_identifier(self) -> None:
        normalized = normalize_text("LocalizationDebugPageProvider")

        self.assertEqual(
            normalized,
            "localization debug page provider",
        )
        self.assertEqual(match_term("local", normalized), 0)

    def test_editor_window_is_focused_despite_startup_terms(self) -> None:
        intent = classify_intent(
            "Add a Startup Settings Editor window for loading"
        )

        self.assertTrue(intent["editorFocused"])
        self.assertEqual(intent["editorSurface"], "window")

    def test_explicit_config_types_outrank_settings_window(self) -> None:
        project = ProjectFixture()
        try:
            request = configure_startup_window_feature(project)
            result = build_feature_context(
                project.manifest,
                request,
                8,
            )
        finally:
            project.close()

        selected = [
            entry["fullName"]
            for entry in result["verifiedFacts"]["types"]
        ]
        read_first = [
            entry["path"]
            for entry in result["candidateContext"]["readFirst"]
        ]
        self.assertEqual(
            selected[:2],
            ["Fixture.SplashConfig", "Fixture.LoadingConfig"],
        )
        self.assertEqual(
            read_first[:2],
            [
                "Assets/Game/Runtime/Splash/SplashConfig.cs",
                "Assets/Game/Runtime/Loading/LoadingConfig.cs",
            ],
        )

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

    def test_implementation_type_wins_equal_score_over_test_type(
        self,
    ) -> None:
        manifest = manifest_fixture()
        manifest["typeIndex"] = [
            {
                "fullName": f"Fixture.{name}",
                "assembly": assembly,
                "sourcePath": path,
                "baseType": "",
                "interfaces": [],
                "categories": [],
            }
            for name, assembly, path in (
                (
                    "SceneCatalog",
                    "UnityArchitect.Platforms.Unity.Scene",
                    "Assets/UnityArchitect/Modules/Scene/Runtime/Unity/"
                    "SceneCatalog.cs",
                ),
                (
                    "SceneCatalogEditorUtility",
                    "UnityArchitect.Platforms.Unity.Scene.Editor",
                    "Assets/UnityArchitect/Modules/Scene/Editor/"
                    "SceneCatalogEditorUtility.cs",
                ),
                (
                    "SceneCatalogWindow",
                    "UnityArchitect.Platforms.Unity.Scene.Editor",
                    "Assets/UnityArchitect/Modules/Scene/Editor/"
                    "SceneCatalogWindow.cs",
                ),
                (
                    "SceneAuthoringService",
                    "UnityArchitect.Platforms.Unity.Scene.Editor",
                    "Assets/UnityArchitect/Modules/Scene/Editor/"
                    "SceneAuthoringService.cs",
                ),
                (
                    "GameplayConfigAuthoringTests",
                    "UnityArchitect.Game.Tests",
                    "Assets/Game/Tests/Editor/Gameplay/"
                    "GameplayConfigAuthoringTests.cs",
                ),
            )
        ]

        result = build_feature_context(
            manifest,
            (
                "Create a Scene Catalog authoring workflow that atomically "
                "creates a scene, Addressable entry, SceneConfig and "
                "catalog registration"
            ),
            8,
        )
        selected = [
            entry["fullName"]
            for entry in result["verifiedFacts"]["types"]
        ]

        self.assertIn("Fixture.SceneAuthoringService", selected[:4])
        self.assertNotIn(
            "Fixture.GameplayConfigAuthoringTests",
            selected[:4],
        )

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

    def test_compact_baseline_queries_omit_repeated_context(self) -> None:
        project = ProjectFixture()
        try:
            for command in ("doctor", "summary"):
                with self.subTest(command=command):
                    completed = project.run_query(command, "--compact")
                    self.assertEqual(
                        completed.returncode,
                        0,
                        completed.stderr,
                    )
                    envelope = json.loads(completed.stdout)
                    self.assertEqual(envelope["schemaVersion"], 4)
                    self.assertFalse(envelope["stale"])
                    self.assertIn("result", envelope)
                    self.assertNotIn("manifest", envelope)
                    self.assertNotIn("newerInputs", envelope)
                    self.assertNotIn("architectureProfile", envelope)
        finally:
            project.close()

    def test_compact_doctor_preserves_failure_state(self) -> None:
        stale_project = ProjectFixture(stale=True)
        try:
            stale = stale_project.run_query("doctor", "--compact")
        finally:
            stale_project.close()

        self.assertEqual(stale.returncode, 3, stale.stderr)
        stale_envelope = json.loads(stale.stdout)
        self.assertTrue(stale_envelope["stale"])
        self.assertFalse(stale_envelope["result"]["ready"])
        self.assertTrue(stale_envelope["result"]["suggestedActions"])

        missing_project = ProjectFixture()
        missing_project.manifest_path.unlink()
        try:
            missing = missing_project.run_query("doctor", "--compact")
        finally:
            missing_project.close()

        self.assertEqual(missing.returncode, 2, missing.stderr)
        missing_envelope = json.loads(missing.stdout)
        self.assertIsNone(missing_envelope["schemaVersion"])
        self.assertFalse(missing_envelope["stale"])
        self.assertFalse(missing_envelope["result"]["ready"])

    def test_compact_summary_preserves_stale_exit_code(self) -> None:
        project = ProjectFixture(stale=True)
        try:
            completed = project.run_query("summary", "--compact")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 3, completed.stderr)
        envelope = json.loads(completed.stdout)
        self.assertTrue(envelope["stale"])
        self.assertIn("result", envelope)

    def test_source_graph_success_does_not_bypass_missing_manifest(self) -> None:
        from architecture_doctor import architecture_doctor, validate_assembly_graph

        project = ProjectFixture()
        try:
            profile = load_architecture_profile(project.root, None)
            graph = validate_assembly_graph(project.root, profile)
            self.assertEqual(graph["coverageErrors"], [])
            self.assertEqual(graph["referenceErrors"], [])
            self.assertEqual(graph["dependencyOrderViolations"], [])
            self.assertIsNone(graph["assemblyInventory"]["compiledCount"])
            doctor = architecture_doctor(project.root, project.manifest_path, None, profile, [])
            self.assertFalse(doctor["ready"])
            failed = {entry["id"] for entry in doctor["checks"] if entry["status"] == "error"}
            self.assertTrue({"manifest", "manifest-freshness", "assembly-layer-coverage",
                             "assembly-reference-integrity", "assembly-dependency-order"} <= failed)
        finally:
            project.close()

    def test_doctor_reports_missing_editor_assembly_layer(self) -> None:
        project = ProjectFixture()
        project.manifest["assemblies"].append(
            {
                "name": "UnityArchitect.Game.Editor",
                "editorOnly": True,
                "references": ["UnityArchitect.Game"],
            }
        )
        project.manifest_path.write_text(
            json.dumps(project.manifest),
            encoding="utf-8",
        )
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 2, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        coverage = next(
            check
            for check in result["checks"]
            if check["id"] == "assembly-layer-coverage"
        )
        self.assertEqual(coverage["status"], "error")
        self.assertIn("UnityArchitect.Game.Editor", coverage["message"])

    def test_doctor_reports_unknown_profile_assembly(self) -> None:
        project = ProjectFixture()
        profile_path = project.root / ".agents/unity-architecture.json"
        profile = json.loads(profile_path.read_text(encoding="utf-8"))
        profile["assemblyLayers"].append("UnityArchitect.Removed")
        profile_path.write_text(json.dumps(profile), encoding="utf-8")
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 2, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        coverage = next(
            check
            for check in result["checks"]
            if check["id"] == "assembly-layer-coverage"
        )
        self.assertEqual(coverage["status"], "error")
        self.assertIn("UnityArchitect.Removed", coverage["message"])

    def test_doctor_reports_dangling_internal_assembly_reference(self) -> None:
        project = ProjectFixture()
        game_assembly = next(
            assembly
            for assembly in project.manifest["assemblies"]
            if assembly["name"] == "UnityArchitect.Game"
        )
        game_assembly["references"] = ["UnityArchitect.Removed"]
        project.manifest_path.write_text(
            json.dumps(project.manifest),
            encoding="utf-8",
        )
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 2, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        integrity = next(
            check
            for check in result["checks"]
            if check["id"] == "assembly-reference-integrity"
        )
        self.assertEqual(integrity["status"], "error")
        self.assertIn(
            "UnityArchitect.Game -> UnityArchitect.Removed",
            integrity["message"],
        )

    def test_doctor_reports_dependency_order_violation(self) -> None:
        project = ProjectFixture()
        game_assembly = next(
            assembly
            for assembly in project.manifest["assemblies"]
            if assembly["name"] == "UnityArchitect.Game"
        )
        game_assembly["references"] = ["UnityArchitect.Core"]
        project.manifest_path.write_text(
            json.dumps(project.manifest),
            encoding="utf-8",
        )
        profile_path = project.root / ".agents/unity-architecture.json"
        profile = json.loads(profile_path.read_text(encoding="utf-8"))
        profile["assemblyLayers"].remove("UnityArchitect.Core")
        profile["assemblyLayers"].append("UnityArchitect.Core")
        profile_path.write_text(json.dumps(profile), encoding="utf-8")
        try:
            completed = project.run_query("doctor")
        finally:
            project.close()

        self.assertEqual(completed.returncode, 2, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        dependency_order = next(
            check
            for check in result["checks"]
            if check["id"] == "assembly-dependency-order"
        )
        self.assertEqual(dependency_order["status"], "error")
        self.assertIn(
            "UnityArchitect.Game -> UnityArchitect.Core",
            dependency_order["message"],
        )

    def _doctor_with_fresh_export(self, project: ProjectFixture, compact: bool = False) -> dict:
        project.manifest_path.write_text(json.dumps(project.manifest), encoding="utf-8")
        arguments = ("doctor", "--compact") if compact else ("doctor",)
        completed = project.run_query(*arguments)
        self.assertIn(completed.returncode, (0, 2), completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertEqual(completed.returncode == 0, result["ready"])
        return result

    def _add_optional_assembly(self, project: ProjectFixture, **settings: object) -> Path:
        name = "UnityArchitect.Optional.Adapter"
        profile_path = project.root / ".agents/unity-architecture.json"
        profile = json.loads(profile_path.read_text(encoding="utf-8"))
        profile["assemblyLayers"].append(name)
        profile_path.write_text(json.dumps(profile), encoding="utf-8")
        return project.write_assembly(name, defineConstraints=["FIXTURE_OPTIONAL_SDK"], **settings)

    def _assert_doctor_error(self, result: dict, identifier: str, text: str) -> None:
        self.assertFalse(result["ready"])
        check = next(entry for entry in result["checks"] if entry["id"] == identifier)
        self.assertEqual(check["status"], "error")
        self.assertIn(text, check["message"])

    def test_doctor_covers_uncompiled_source_without_claiming_compilation(self) -> None:
        for compact in (False, True):
            for root in ("Assets", "Packages/fixture"):
                with self.subTest(compact=compact, root=root):
                    project = ProjectFixture()
                    self.addCleanup(project.close)
                    self._add_optional_assembly(
                        project,
                        references=["UnityArchitect.Core"],
                        relative_path=f"{root}/Optional.asmdef",
                    )
                    result = self._doctor_with_fresh_export(project, compact)
                    self.assertTrue(result["ready"])
                    self.assertEqual(result["assemblyInventory"], {
                        "declaredCount": 6,
                        "compiledCount": 5,
                        "declaredNotCompiled": ["UnityArchitect.Optional.Adapter"],
                        "compiledWithoutDeclaration": [],
                    })

    def test_doctor_rejects_unmapped_uncompiled_assembly(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        project.write_assembly("UnityArchitect.Optional.Unmapped", defineConstraints=["OPTIONAL"])
        result = self._doctor_with_fresh_export(project, compact=True)
        self._assert_doctor_error(result, "assembly-layer-coverage", "UnityArchitect.Optional.Unmapped")

    def test_doctor_rejects_removed_declaration_even_when_old_export_contains_it(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        (project.root / "Assets/Assemblies/UnityArchitect.Core.asmdef").unlink()
        result = self._doctor_with_fresh_export(project)
        self._assert_doctor_error(result, "assembly-layer-coverage", "UnityArchitect.Core")
        self.assertEqual(result["assemblyInventory"]["compiledWithoutDeclaration"], ["UnityArchitect.Core"])

    def test_doctor_rejects_uncompiled_provider_reverse_dependency(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        self._add_optional_assembly(project)
        project.write_assembly("UnityArchitect.Core", ["UnityArchitect.Optional.Adapter"])
        result = self._doctor_with_fresh_export(project, compact=True)
        self._assert_doctor_error(
            result, "assembly-dependency-order", "UnityArchitect.Core -> UnityArchitect.Optional.Adapter"
        )

    def test_doctor_rejects_uncompiled_provider_missing_reference(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        self._add_optional_assembly(project, references=["UnityArchitect.Removed"])
        result = self._doctor_with_fresh_export(project)
        self._assert_doctor_error(
            result, "assembly-reference-integrity", "UnityArchitect.Optional.Adapter -> UnityArchitect.Removed"
        )

    def test_doctor_resolves_owned_and_external_guid_references(self) -> None:
        for name in ("UnityArchitect.Core", "External.Adapter"):
            with self.subTest(name=name):
                project = ProjectFixture()
                self.addCleanup(project.close)
                project.write_assembly(name)
                guid = hashlib.sha256(name.encode("utf-8")).hexdigest()[:32]
                self._add_optional_assembly(project, references=[f"GUID:{guid}"])
                result = self._doctor_with_fresh_export(project)
                self.assertTrue(result["ready"])
                self.assertEqual(result["assemblyInventory"]["declaredCount"], 6)

    def test_doctor_rejects_reverse_dependency_expressed_as_guid(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        self._add_optional_assembly(project)
        guid = hashlib.sha256(b"UnityArchitect.Optional.Adapter").hexdigest()[:32]
        project.write_assembly("UnityArchitect.Core", [f"GUID:{guid}"])
        result = self._doctor_with_fresh_export(project)
        self._assert_doctor_error(
            result, "assembly-dependency-order", "UnityArchitect.Core -> UnityArchitect.Optional.Adapter"
        )

    def test_doctor_rejects_unknown_guid_reference(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        self._add_optional_assembly(project, references=["GUID:" + "0" * 32])
        result = self._doctor_with_fresh_export(project, compact=True)
        self._assert_doctor_error(result, "assembly-reference-integrity", "unresolved assembly reference")

    def test_doctor_rejects_malformed_source_declarations(self) -> None:
        definitions = (
            "{broken",
            "[]",
            '{}',
            '{"name": "UnityArchitect.Optional.Adapter", "references": "invalid"}',
            '{"name": "UnityArchitect.Optional.Adapter", "references": [null]}',
            '{"name": " UnityArchitect.Optional.Adapter"}',
            '{"name": "UnityArchitect.Optional.Adapter", "references": [" UnityArchitect.Core"]}',
        )
        for definition in definitions:
            with self.subTest(definition=definition):
                project = ProjectFixture()
                self.addCleanup(project.close)
                path = self._add_optional_assembly(project)
                path.write_text(definition, encoding="utf-8")
                result = self._doctor_with_fresh_export(project)
                self._assert_doctor_error(result, "assembly-layer-coverage", path.name)

    def test_doctor_rejects_duplicate_source_declarations(self) -> None:
        project = ProjectFixture()
        self.addCleanup(project.close)
        self._add_optional_assembly(project)
        project.write_assembly("UnityArchitect.Optional.Adapter", relative_path="Assets/Duplicate.asmdef")
        result = self._doctor_with_fresh_export(project)
        self._assert_doctor_error(result, "assembly-layer-coverage", "Duplicate assembly '")

    def test_doctor_rejects_ambiguous_or_corrupt_assembly_metadata(self) -> None:
        for meta in ("guid: invalid", "guid: " + hashlib.sha256(b"UnityArchitect.Core").hexdigest()[:32]):
            with self.subTest(meta=meta):
                project = ProjectFixture()
                self.addCleanup(project.close)
                path = self._add_optional_assembly(project)
                path.with_suffix(".asmdef.meta").write_text(meta, encoding="utf-8")
                result = self._doctor_with_fresh_export(project)
                self._assert_doctor_error(result, "assembly-layer-coverage", path.name)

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
        self.assertIsNone(result["assemblyInventory"]["compiledCount"])
        self.assertIsNone(result["assemblyInventory"]["declaredNotCompiled"])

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
            request = configure_remote_editor_feature(project)
            completed = project.run_query(
                "design-proposal",
                request,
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

    def test_design_proposal_routes_multi_owner_editor_window(
        self,
    ) -> None:
        project = ProjectFixture()
        try:
            request = configure_startup_window_feature(project)
            completed = project.run_query(
                "design-proposal",
                request,
            )
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        proposal = result["proposal"]
        self.assertTrue(result["designReady"], result)
        self.assertEqual(result["intent"]["editorSurface"], "window")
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
                "Assets/Game/Editor/StartupSettingsWindow.cs",
                "Assets/Game/Editor/StartupSettingsWindow.cs.meta",
            ],
        )
        based_paths = {
            entry["path"] for entry in proposal["basedOn"]
        }
        self.assertIn(
            "Assets/Game/Runtime/Splash/SplashConfig.cs",
            based_paths,
        )
        self.assertIn(
            "Assets/Game/Runtime/Loading/LoadingConfig.cs",
            based_paths,
        )
        self.assertLessEqual(len(proposal["basedOn"]), 4)
        self.assertNotIn(
            "Assets/Game/Runtime/Flow/Steps/LoadSettingsGameFlowStep.cs",
            based_paths,
        )

    def test_prepare_run_contains_bounded_source_and_prompt(self) -> None:
        project = ProjectFixture()
        try:
            request = configure_remote_editor_feature(project)
            completed = project.run_query("prepare-run", request)
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertFalse(result["mutationAuthorized"])
        self.assertLessEqual(len(result["sourceFiles"]), 4)
        self.assertTrue(result["sourceFiles"])
        self.assertIn(
            "Assets/Game/Editor/RemoteConfigDefaultsEditor.cs",
            result["prompt"],
        )

    def test_prepare_run_accepts_validated_project_proposal(self) -> None:
        project = ProjectFixture()
        try:
            request = configure_remote_editor_feature(project)
            designed = project.run_query("design-proposal", request)
            proposal = json.loads(designed.stdout)["result"]["proposal"]
            proposal_directory = project.root / ".agents/proposals"
            proposal_directory.mkdir(parents=True)
            proposal_path = proposal_directory / "custom.json"
            proposal_path.write_text(
                json.dumps(proposal),
                encoding="utf-8",
            )

            completed = project.run_query(
                "prepare-run",
                request,
                "--proposal",
                ".agents/proposals/custom.json",
            )
        finally:
            project.close()

        self.assertEqual(completed.returncode, 0, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertEqual(result["proposal"], proposal)
        self.assertTrue(result["sourceFiles"])
        self.assertFalse(result["mutationAuthorized"])

    def test_prepare_run_rejects_stale_or_mismatched_proposal(self) -> None:
        project = ProjectFixture()
        try:
            request = configure_remote_editor_feature(project)
            designed = project.run_query("design-proposal", request)
            proposal = json.loads(designed.stdout)["result"]["proposal"]
            proposal_directory = project.root / ".agents/proposals"
            proposal_directory.mkdir(parents=True)
            proposal_path = proposal_directory / "custom.json"

            proposal_path.write_text(
                json.dumps(proposal),
                encoding="utf-8",
            )
            mismatched = project.run_query(
                "prepare-run",
                request + " changed",
                "--proposal",
                ".agents/proposals/custom.json",
            )

            proposal["basedOn"][0]["sha256"] = "0" * 64
            proposal_path.write_text(
                json.dumps(proposal),
                encoding="utf-8",
            )
            stale = project.run_query(
                "prepare-run",
                request,
                "--proposal",
                ".agents/proposals/custom.json",
            )
        finally:
            project.close()

        self.assertEqual(mismatched.returncode, 2)
        self.assertIn(
            "request does not match",
            mismatched.stderr,
        )
        self.assertEqual(stale.returncode, 2)
        self.assertIn("no longer valid", stale.stderr)

    def test_runner_validates_and_applies_exact_mock_response(self) -> None:
        project = ProjectFixture()
        try:
            request = configure_remote_editor_feature(project)
            designed = project.run_query("design-proposal", request)
            proposal = json.loads(designed.stdout)["result"]["proposal"]
            proposal_directory = project.root / ".agents/proposals"
            proposal_directory.mkdir(parents=True)
            proposal_path = proposal_directory / "approved.json"
            proposal_path.write_text(
                json.dumps(proposal),
                encoding="utf-8",
            )
            proposal_argument = ".agents/proposals/approved.json"
            provider_script = project.root / ".agents/mock_provider.py"
            provider_script.write_text(
                "import json, sys\n"
                "prompt = json.load(sys.stdin)\n"
                "package = prompt['runPackage']\n"
                "operation = next(\n"
                "    item for item in package['proposal']['operations']\n"
                "    if not item['path'].endswith('.meta')\n"
                ")\n"
                "response = {\n"
                "    'schemaVersion': 1,\n"
                "    'request': package['request'],\n"
                "    'proposalFingerprint': "
                "package['proposalFingerprint'],\n"
                "    'files': [{\n"
                "        'path': operation['path'],\n"
                "        'content': 'namespace Fixture { public sealed "
                "class RemoteConfigDefaultsEditor { } }\\n'\n"
                "    }],\n"
                "    'summary': 'fixture implementation'\n"
                "}\n"
                "json.dump(response, sys.stdout)\n",
                encoding="utf-8",
            )
            (
                project.root / ".agents/agent-runner.local.json"
            ).write_text(
                json.dumps(
                    {
                        "schemaVersion": 1,
                        "command": [
                            sys.executable,
                            str(provider_script),
                        ],
                        "timeoutSeconds": 30,
                    }
                ),
                encoding="utf-8",
            )

            generated = project.run_query(
                "run-agent",
                request,
                "--proposal",
                proposal_argument,
            )
            self.assertEqual(
                generated.returncode,
                0,
                generated.stderr,
            )
            validation = json.loads(generated.stdout)["result"]
            self.assertTrue(validation["valid"])
            response_json = json.dumps(validation["response"])

            rejected = project.run_query(
                "apply-agent-response",
                request,
                "-",
                "--proposal",
                proposal_argument,
                "--approval-code",
                "WRONG",
                stdin=response_json,
            )
            self.assertEqual(rejected.returncode, 2)
            target = (
                project.root
                / "Assets/Game/Editor/RemoteConfigDefaultsEditor.cs"
            )
            self.assertFalse(target.exists())

            applied = project.run_query(
                "apply-agent-response",
                request,
                "-",
                "--proposal",
                proposal_argument,
                "--approval-code",
                validation["approvalCode"],
                "--verify",
                "--verify-wait-seconds",
                "0",
                stdin=response_json,
            )
            self.assertEqual(applied.returncode, 9, applied.stderr)
            applied_result = json.loads(applied.stdout)["result"]
            self.assertTrue(applied_result["applied"])
            self.assertFalse(
                applied_result["verification"]["passed"]
            )
            self.assertTrue(
                applied_result["verification"]["pending"]
            )
            self.assertEqual(
                applied_result["verification"]["status"],
                "pending",
            )
            self.assertEqual(
                applied_result["verification"]["compilation"]["status"],
                "waitingForUnityRefresh",
            )
            self.assertEqual(
                applied_result["verification"]["manifest"]["status"],
                "waitingForUnityImport",
            )
            self.assertTrue(
                applied_result["manifestRefreshRequired"]
            )
            self.assertTrue(applied_result["receipt"]["saved"])
            receipt_path = applied_result["receipt"]["path"]
            retried = project.run_query(
                "verify-agent-application",
                receipt_path,
                "--verify-wait-seconds",
                "0",
                "--manifest-wait-seconds",
                "0",
                "--compact",
            )
            self.assertEqual(retried.returncode, 9, retried.stderr)
            retry_result = json.loads(retried.stdout)["result"]
            self.assertEqual(
                retry_result["outcome"],
                "verificationPending",
            )
            self.assertTrue(retry_result["verificationPending"])
            self.assertTrue(retry_result["applied"])
            self.assertFalse(retry_result["appliedThisRun"])
            self.assertIn(
                "Open or focus the owning Unity Editor",
                retry_result["nextActions"][0],
            )
            self.assertTrue(target.is_file())
            self.assertTrue(Path(str(target) + ".meta").is_file())

            target.write_text(
                target.read_text(encoding="utf-8") + "// tampered\n",
                encoding="utf-8",
            )
            rejected_retry = project.run_query(
                "verify-agent-application",
                receipt_path,
                "--verify-wait-seconds",
                "0",
                "--manifest-wait-seconds",
                "0",
                "--compact",
            )
            self.assertEqual(
                rejected_retry.returncode,
                8,
                rejected_retry.stderr,
            )
            rejected_result = json.loads(
                rejected_retry.stdout
            )["result"]
            self.assertEqual(
                rejected_result["outcome"],
                "verificationFailed",
            )
            self.assertFalse(
                rejected_result["verificationPending"]
            )
        finally:
            project.close()

    def test_runner_rejects_unapproved_response_path(self) -> None:
        project = ProjectFixture()
        try:
            request = configure_remote_editor_feature(project)
            prepared = project.run_query("prepare-run", request)
            package = json.loads(prepared.stdout)["result"]
            response = {
                "schemaVersion": 1,
                "request": request,
                "proposalFingerprint": package["proposalFingerprint"],
                "files": [
                    {
                        "path": "Assets/Game/Editor/Unapproved.cs",
                        "content": "public sealed class Unapproved { }\n",
                    }
                ],
            }
            completed = project.run_query(
                "validate-agent-response",
                request,
                "-",
                stdin=json.dumps(response),
            )
        finally:
            project.close()

        self.assertEqual(completed.returncode, 7, completed.stderr)
        result = json.loads(completed.stdout)["result"]
        self.assertFalse(result["valid"])
        self.assertTrue(
            any("unapproved path" in value for value in result["messages"])
        )


class ApplicationReceiptTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.path = "Assets/Game/Editor/Applied.cs"
        self.source = self.root / self.path
        self.source.parent.mkdir(parents=True)
        self.source.write_text(
            "namespace Fixture { public sealed class Applied { } }\n",
            encoding="utf-8",
        )
        self.application = {
            "files": [
                {
                    "path": self.path,
                    "sha256": hashlib.sha256(
                        self.source.read_bytes()
                    ).hexdigest(),
                }
            ],
            "affectedAssemblies": ["Fixture.Game.Editor"],
        }
        self.proposal = {
            "operations": [
                {
                    "operation": "create",
                    "path": self.path,
                }
            ],
        }
        self.receipt = build_application_receipt(
            "Add fixture editor",
            "proposal-fingerprint",
            "ABCDEF123456",
            self.proposal,
            self.application,
        )

    def tearDown(self) -> None:
        self.temporary.cleanup()

    def test_receipt_round_trip_preserves_hash_lock(self) -> None:
        relative = save_application_receipt(
            self.root,
            self.receipt,
        )
        loaded = load_application_receipt(
            self.root,
            relative,
        )
        validation = validate_application_receipt(
            self.root,
            loaded,
        )

        self.assertTrue(validation["valid"], validation)
        self.assertEqual(relative, ".agents/runs/apply-abcdef123456.json")

    def test_receipt_rejects_changed_applied_file(self) -> None:
        self.source.write_text(
            "namespace Fixture { public sealed class Changed { } }\n",
            encoding="utf-8",
        )

        validation = validate_application_receipt(
            self.root,
            self.receipt,
        )

        self.assertFalse(validation["valid"])
        self.assertTrue(
            any("hash changed" in value for value in validation["messages"])
        )

    def test_receipt_rejects_tampered_fingerprint(self) -> None:
        self.receipt["request"] = "tampered"

        validation = validate_application_receipt(
            self.root,
            self.receipt,
        )

        self.assertFalse(validation["valid"])
        self.assertIn(
            "Application receipt fingerprint is invalid.",
            validation["messages"],
        )

    def test_compact_report_omits_success_build_output(self) -> None:
        verification = {
            "passed": True,
            "receipt": {"valid": True},
            "compilation": {
                "builds": [
                    {
                        "assembly": "Fixture.Game.Editor",
                        "passed": True,
                        "warnings": 0,
                        "errors": 0,
                        "elapsedMilliseconds": 12,
                        "output": "large successful build output",
                    }
                ]
            },
            "manifest": {"status": "refreshed"},
        }

        report = build_application_report(
            self.receipt,
            ".agents/runs/apply-abcdef123456.json",
            verification,
            manifest_refresh_required=False,
            applied=True,
        )

        self.assertEqual(report["outcome"], "verified")
        self.assertEqual(report["diagnostics"], [])
        self.assertNotIn(
            "large successful build output",
            json.dumps(report),
        )

    def test_compact_report_distinguishes_pending_unity_import(self) -> None:
        verification = {
            "passed": False,
            "receipt": {"valid": True},
            "compilation": {
                "passed": False,
                "status": "waitingForUnityRefresh",
                "builds": [],
            },
            "manifest": {
                "passed": False,
                "status": "waitingForUnityImport",
            },
        }

        report = build_application_report(
            self.receipt,
            ".agents/runs/apply-abcdef123456.json",
            verification,
            manifest_refresh_required=True,
            applied=True,
        )

        self.assertEqual(
            report["outcome"],
            "appliedVerificationPending",
        )
        self.assertTrue(report["verificationPending"])
        self.assertFalse(report["verified"])
        self.assertIn(
            "Open or focus the owning Unity Editor",
            report["nextActions"][0],
        )
        self.assertIn(
            "verify-agent-application",
            report["nextActions"][1],
        )

    def test_compact_report_keeps_compile_failure_terminal(self) -> None:
        verification = {
            "passed": False,
            "receipt": {"valid": True},
            "compilation": {
                "passed": False,
                "status": "compileFailed",
                "builds": [
                    {
                        "assembly": "Fixture.Game.Editor",
                        "passed": False,
                        "warnings": 0,
                        "errors": 1,
                        "elapsedMilliseconds": 10,
                        "output": "FixtureEditor.cs(1,1): error CS1002",
                    }
                ],
            },
            "manifest": {
                "passed": False,
                "status": "blockedByCompilation",
            },
        }

        report = build_application_report(
            self.receipt,
            ".agents/runs/apply-abcdef123456.json",
            verification,
            manifest_refresh_required=True,
            applied=True,
        )

        self.assertEqual(
            report["outcome"],
            "appliedVerificationFailed",
        )
        self.assertFalse(report["verificationPending"])
        self.assertEqual(len(report["diagnostics"]), 1)


class CompilationVerificationTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.source_path = "Assets/Game/Editor/FixtureEditor.cs"
        source = self.root / self.source_path
        source.parent.mkdir(parents=True)
        source.write_text(
            "namespace Fixture { public sealed class FixtureEditor { } }\n",
            encoding="utf-8",
        )
        self.proposal = {
            "operations": [
                {
                    "operation": "create",
                    "path": self.source_path,
                }
            ],
            "affectedAssemblies": ["Fixture.Game.Editor"],
        }

    def tearDown(self) -> None:
        self.temporary.cleanup()

    def write_project(self, include_source: bool = True) -> None:
        include = (
            '<Compile Include="Assets\\Game\\Editor\\FixtureEditor.cs" />'
            if include_source
            else ""
        )
        (self.root / "Fixture.Game.Editor.csproj").write_text(
            f"<Project><ItemGroup>{include}</ItemGroup></Project>",
            encoding="utf-8",
        )

    def test_readiness_rejects_csproj_without_applied_source(self) -> None:
        self.write_project(include_source=False)

        readiness = inspect_project_readiness(
            self.root,
            self.proposal,
        )

        self.assertFalse(readiness["ready"])
        self.assertEqual(
            readiness["missingCsharpPaths"],
            [self.source_path],
        )

    def test_wait_observes_unity_csproj_refresh(self) -> None:
        self.write_project(include_source=False)
        clock = [0.0]

        def refresh_project(delay: float) -> None:
            clock[0] += delay
            self.write_project(include_source=True)

        readiness = wait_for_project_readiness(
            self.root,
            self.proposal,
            wait_seconds=1,
            monotonic=lambda: clock[0],
            sleep=refresh_project,
        )

        self.assertTrue(readiness["ready"])
        self.assertGreater(readiness["waitedMilliseconds"], 0)

    def test_compile_reports_success_without_shell(self) -> None:
        self.write_project()
        invocations = []

        def run(command, **options):
            invocations.append((command, options))
            return subprocess.CompletedProcess(
                command,
                0,
                stdout="Build succeeded.\n    0 Warning(s)\n    0 Error(s)\n",
                stderr="",
            )

        verification = verify_agent_compilation(
            self.root,
            self.proposal,
            wait_seconds=0,
            dotnet_path="fixture-dotnet",
            command_runner=run,
        )

        self.assertTrue(verification["passed"])
        self.assertEqual(verification["status"], "passed")
        self.assertEqual(len(invocations), 1)
        self.assertFalse(invocations[0][1]["shell"])
        self.assertNotIn("--no-restore", invocations[0][0])

    def test_compile_failure_remains_distinct_from_apply(self) -> None:
        self.write_project()

        def run(command, **options):
            return subprocess.CompletedProcess(
                command,
                1,
                stdout="Build FAILED.\n    0 Warning(s)\n    2 Error(s)\n",
                stderr="",
            )

        verification = verify_agent_compilation(
            self.root,
            self.proposal,
            wait_seconds=0,
            dotnet_path="fixture-dotnet",
            command_runner=run,
        )

        self.assertFalse(verification["passed"])
        self.assertEqual(verification["status"], "compileFailed")
        self.assertEqual(verification["builds"][0]["errors"], 2)

    def test_compile_reports_missing_dotnet(self) -> None:
        self.write_project()
        original = architecture_compile.shutil.which
        try:
            architecture_compile.shutil.which = lambda _: None
            verification = verify_agent_compilation(
                self.root,
                self.proposal,
                wait_seconds=0,
            )
        finally:
            architecture_compile.shutil.which = original

        self.assertFalse(verification["passed"])
        self.assertEqual(
            verification["status"],
            "compileUnavailable",
        )


class ManifestRefreshTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        self.manifest = (
            self.root
            / "Library/UnityArchitect/Architecture/manifest.json"
        )
        self.manifest.parent.mkdir(parents=True)
        self.manifest.write_text(
            json.dumps(
                {
                    "schemaVersion": 4,
                    "generatedAtUtc": "before",
                }
            ),
            encoding="utf-8",
        )
        self.request = self.root / REFRESH_REQUEST_RELATIVE_PATH

    def tearDown(self) -> None:
        self.temporary.cleanup()

    def test_refresh_request_write_replaces_token_atomically(self) -> None:
        write_refresh_request(self.request, "first")
        write_refresh_request(self.request, "second")

        self.assertEqual(
            self.request.read_text(encoding="utf-8"),
            "second",
        )
        self.assertEqual(
            list(self.request.parent.glob("*.tmp")),
            [],
        )

    def test_refresh_completes_after_editor_consumes_request(self) -> None:
        clock = [0.0]

        def export_manifest(delay: float) -> None:
            clock[0] += delay
            self.manifest.write_text(
                json.dumps(
                    {
                        "schemaVersion": 4,
                        "generatedAtUtc": "after",
                    }
                ),
                encoding="utf-8",
            )
            self.request.unlink()

        result = request_manifest_refresh(
            self.root,
            self.manifest,
            wait_seconds=1,
            monotonic=lambda: clock[0],
            sleep=export_manifest,
        )

        self.assertTrue(result["passed"])
        self.assertEqual(result["status"], "refreshed")
        self.assertFalse(self.request.exists())

    def test_refresh_remains_pending_without_owning_editor(self) -> None:
        result = request_manifest_refresh(
            self.root,
            self.manifest,
            wait_seconds=0,
        )

        self.assertFalse(result["passed"])
        self.assertEqual(result["status"], "pending")
        self.assertTrue(result["requestPending"])
        self.assertTrue(self.request.is_file())

    def test_invalid_manifest_does_not_complete_refresh(self) -> None:
        clock = [0.0]

        def write_invalid_manifest(delay: float) -> None:
            clock[0] += delay
            self.manifest.write_text("{invalid", encoding="utf-8")
            self.request.unlink(missing_ok=True)

        result = request_manifest_refresh(
            self.root,
            self.manifest,
            wait_seconds=0.25,
            monotonic=lambda: clock[0],
            sleep=write_invalid_manifest,
        )

        self.assertFalse(result["passed"])
        self.assertEqual(result["status"], "pending")
        self.assertFalse(result["manifestChanged"])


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
