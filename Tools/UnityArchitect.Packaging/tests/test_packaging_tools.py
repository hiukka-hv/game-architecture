from __future__ import annotations

import importlib.util
import json
import tempfile
import unittest
from pathlib import Path
from unittest import mock


TOOL_ROOT = Path(__file__).resolve().parents[1]


def load_module(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


exporter = load_module("export_local_packages", TOOL_ROOT / "export_local_packages.py")
inspector = load_module(
    "inspect_consumer_package", TOOL_ROOT / "inspect_consumer_package.py"
)
catalog_validator = load_module(
    "validate_package_catalog", TOOL_ROOT / "validate_package_catalog.py"
)


class PackagingToolTests(unittest.TestCase):
    def test_windows_output_permissions_enable_inheritance_recursively(self):
        directory = Path("C:/packages/com.unityarchitect.example")
        completed = mock.Mock(returncode=0, stdout="processed", stderr="")

        with mock.patch.object(exporter.sys, "platform", "win32"), \
                mock.patch.object(
                    exporter.subprocess,
                    "run",
                    return_value=completed,
                ) as run:
            exporter.inherit_windows_output_permissions(directory)

        run.assert_called_once_with(
            [
                "icacls",
                str(directory),
                "/inheritance:e",
                "/T",
                "/C",
            ],
            stdout=exporter.subprocess.PIPE,
            stderr=exporter.subprocess.PIPE,
            text=True,
            check=False,
        )

    def test_windows_output_permission_failure_blocks_publish(self):
        directory = Path("C:/packages/com.unityarchitect.example")
        completed = mock.Mock(
            returncode=5,
            stdout="",
            stderr="Access is denied.",
        )

        with mock.patch.object(exporter.sys, "platform", "win32"), \
                mock.patch.object(
                    exporter.subprocess,
                    "run",
                    return_value=completed,
                ):
            with self.assertRaisesRegex(
                    exporter.ExportError,
                    "Access is denied"):
                exporter.inherit_windows_output_permissions(directory)

    def create_repository(self, root: Path) -> Path:
        source = root / "Assets" / "UnityArchitect" / "Core" / "Runtime" / "Domain"
        source.mkdir(parents=True)
        (source.parent / "Domain.meta").write_text("folder-guid\n", encoding="utf-8")
        (source / "UnityArchitect.Core.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Core",
                    "references": [],
                    "noEngineReferences": True,
                }
            ),
            encoding="utf-8",
        )
        (source / "UnityArchitect.Core.asmdef.meta").write_text(
            "asmdef-guid\n", encoding="utf-8"
        )
        (source / "Example.cs").write_text("public sealed class Example {}\n", encoding="utf-8")
        (source / "Example.cs.meta").write_text("source-guid\n", encoding="utf-8")
        editor = root / "Assets" / "UnityArchitect" / "Core" / "Editor" / "AgentInstructions"
        editor.mkdir(parents=True)
        (editor.parent / "AgentInstructions.meta").write_text(
            "editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Core.AgentInstructions.Editor.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Core.AgentInstructions.Editor",
                    "references": [],
                    "includePlatforms": ["Editor"],
                }
            ),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Core.AgentInstructions.Editor.asmdef.meta").write_text(
            "editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "Installer.cs").write_text(
            "internal static class Installer {}\n", encoding="utf-8"
        )
        (editor / "Installer.cs.meta").write_text(
            "editor-source-guid\n", encoding="utf-8"
        )
        (editor / "Preview.uxml").write_text(
            '<ui:UXML xmlns:ui="UnityEngine.UIElements" />\n',
            encoding="utf-8",
        )
        (editor / "Preview.uxml.meta").write_text(
            "uxml-guid\n", encoding="utf-8"
        )
        (editor / "Preview.uss").write_text(
            ".preview { align-items: center; }\n",
            encoding="utf-8",
        )
        (editor / "Preview.uss.meta").write_text(
            "uss-guid\n", encoding="utf-8"
        )
        package_management = (
            root
            / "Assets"
            / "UnityArchitect"
            / "Core"
            / "Editor"
            / "PackageManagement"
        )
        package_management.mkdir(parents=True)
        (package_management.parent / "PackageManagement.meta").write_text(
            "package-management-folder-guid\n", encoding="utf-8"
        )
        (
            package_management
            / "UnityArchitect.PackageManagement.Editor.asmdef"
        ).write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.PackageManagement.Editor",
                    "references": [],
                    "includePlatforms": ["Editor"],
                }
            ),
            encoding="utf-8",
        )
        (
            package_management
            / "UnityArchitect.PackageManagement.Editor.asmdef.meta"
        ).write_text("package-management-asmdef-guid\n", encoding="utf-8")
        (package_management / "PackageSetup.cs").write_text(
            "internal static class PackageSetup {}\n", encoding="utf-8"
        )
        (package_management / "PackageSetup.cs.meta").write_text(
            "package-management-source-guid\n", encoding="utf-8"
        )
        (package_management / "LocalArchiveImporter.cs").write_text(
            "internal static class LocalArchiveImporter {}\n", encoding="utf-8"
        )
        (package_management / "LocalArchiveImporter.cs.meta").write_text(
            "local-archive-importer-guid\n", encoding="utf-8"
        )
        (package_management / "README.md").write_text(
            "# Package Setup\n", encoding="utf-8"
        )
        (package_management / "README.md.meta").write_text(
            "package-management-readme-guid\n", encoding="utf-8"
        )
        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True)
        (templates / "core-consumer-AGENTS.md").write_text(
            "# Managed consumer instructions\n", encoding="utf-8"
        )
        (templates / "core-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{DESCRIPTION}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "core-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )
        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.core",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Core",
            "description": "Fixture package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Core/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Core/Runtime/Domain.meta",
                    "targetDirectory": "Runtime",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Core/Editor/AgentInstructions",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Core/Editor/AgentInstructions.meta",
                    "targetDirectory": "Editor/AgentInstructions",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Core/Editor/PackageManagement",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Core/Editor/PackageManagement.meta",
                    "targetDirectory": "Editor/PackageManagement",
                },
            ],
            "rootFiles": [
                {
                    "source": "Tools/UnityArchitect.Packaging/templates/core-consumer-AGENTS.md",
                    "target": "AGENTS.md",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.core",
            "dependencies": {},
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/core-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/core-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "core.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_bootstrap_config(self, root: Path) -> Path:
        source = root / "Assets" / "UnityArchitect" / "Core" / "Runtime" / "Unity"
        source.mkdir(parents=True)
        (source.parent / "Unity.meta").write_text(
            "bootstrap-folder-guid\n", encoding="utf-8"
        )
        (source / "UnityArchitect.Platforms.Unity.Bootstrap.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Bootstrap",
                    "references": ["UnityArchitect.Core", "UniTask"],
                }
            ),
            encoding="utf-8",
        )
        (source / "UnityArchitect.Platforms.Unity.Bootstrap.asmdef.meta").write_text(
            "bootstrap-asmdef-guid\n", encoding="utf-8"
        )
        (source / "Bootstrap.cs").write_text(
            "public sealed class Bootstrap {}\n", encoding="utf-8"
        )
        (source / "Bootstrap.cs.meta").write_text(
            "bootstrap-source-guid\n", encoding="utf-8"
        )

        editor = root / "Assets" / "UnityArchitect" / "Core" / "Editor" / "Bootstrap"
        editor.mkdir(parents=True)
        (editor.parent / "Bootstrap.meta").write_text(
            "bootstrap-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Bootstrap.Editor.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Bootstrap.Editor",
                    "references": ["UnityArchitect.Platforms.Unity.Bootstrap"],
                    "includePlatforms": ["Editor"],
                }
            ),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Platforms.Unity.Bootstrap.Editor.asmdef.meta").write_text(
            "bootstrap-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "BootstrapEditor.cs").write_text(
            "public sealed class BootstrapEditor {}\n", encoding="utf-8"
        )
        (editor / "BootstrapEditor.cs.meta").write_text(
            "bootstrap-editor-source-guid\n", encoding="utf-8"
        )

        requirements = source / "package-requirements.json"
        requirements.write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "foundation.core.bootstrap",
                    "packages": [
                        {
                            "packageName": "com.cysharp.unitask",
                            "source": "Git",
                            "installIdentifier": "git-url",
                        }
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )
        (source / "package-requirements.json.meta").write_text(
            "bootstrap-requirements-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "bootstrap-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{PACKAGE_NAME}} {{VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "bootstrap-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )
        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.platforms.unity.bootstrap",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Unity Bootstrap",
            "description": "Fixture bootstrap package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Core/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Core/Runtime/Unity.meta",
                    "targetDirectory": "Runtime",
                    "excludedFiles": [
                        "package-requirements.json",
                        "package-requirements.json.meta",
                    ],
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Core/Editor/Bootstrap",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Core/Editor/Bootstrap.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Core/Runtime/Unity/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.platforms.unity.bootstrap",
            "dependencies": {"com.unityarchitect.core": "0.1.0-beta.1"},
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/bootstrap-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/bootstrap-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "bootstrap.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_scene_config(self, root: Path) -> Path:
        domain = (
            root
            / "Assets"
            / "UnityArchitect"
            / "Modules"
            / "Scene"
            / "Runtime"
            / "Domain"
        )
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "scene-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Scene.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Systems.Scene",
                    "references": ["UnityArchitect.Core"],
                    "noEngineReferences": True,
                }
            ),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Scene.asmdef.meta").write_text(
            "scene-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "SceneModule.cs").write_text(
            "public sealed class SceneModule {}\n", encoding="utf-8"
        )
        (domain / "SceneModule.cs.meta").write_text(
            "scene-module-guid\n", encoding="utf-8"
        )

        unity_adapter = domain.parent / "Unity"
        unity_adapter.mkdir()
        (unity_adapter.parent / "Unity.meta").write_text(
            "scene-unity-folder-guid\n", encoding="utf-8"
        )
        (unity_adapter / "UnityArchitect.Platforms.Unity.Scene.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Scene"}),
            encoding="utf-8",
        )
        (unity_adapter / "UnityArchitect.Platforms.Unity.Scene.asmdef.meta").write_text(
            "scene-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity_adapter / "UnitySceneRoot.cs").write_text(
            "public sealed class UnitySceneRoot {}\n", encoding="utf-8"
        )
        (unity_adapter / "UnitySceneRoot.cs.meta").write_text(
            "scene-root-guid\n", encoding="utf-8"
        )

        module_root = domain.parents[1]
        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "scene-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Scene.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Scene.Editor"}),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Platforms.Unity.Scene.Editor.asmdef.meta").write_text(
            "scene-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "SceneCatalogWindow.cs").write_text(
            "public sealed class SceneCatalogWindow {}\n", encoding="utf-8"
        )
        (editor / "SceneCatalogWindow.cs.meta").write_text(
            "scene-window-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.scene",
                    "packages": [{"packageName": "com.cysharp.unitask"}],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "scene-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "scene-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )
        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.scene",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Scene",
            "description": "Fixture complete scene package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Scene/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Scene/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Scene/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Scene/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Scene/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Scene/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Scene/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.scene",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unity.addressables": "2.9.1",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/scene-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/scene-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "scene.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_gameflow_config(self, root: Path) -> Path:
        module_root = (
            root / "Assets" / "UnityArchitect" / "Foundation" / "GameFlow"
        )
        runtime = module_root / "Runtime"
        runtime.mkdir(parents=True)
        (module_root / "Runtime.meta").write_text(
            "gameflow-runtime-folder-guid\n", encoding="utf-8"
        )
        (runtime / "UnityArchitect.GameFlow.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.GameFlow"}),
            encoding="utf-8",
        )
        (runtime / "UnityArchitect.GameFlow.asmdef.meta").write_text(
            "gameflow-runtime-asmdef-guid\n", encoding="utf-8"
        )
        (runtime / "UnityGameFlowInstaller.cs").write_text(
            "public sealed class UnityGameFlowInstaller {}\n",
            encoding="utf-8",
        )
        (runtime / "UnityGameFlowInstaller.cs.meta").write_text(
            "gameflow-installer-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "gameflow-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.GameFlow.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.GameFlow.Editor"}),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.GameFlow.Editor.asmdef.meta").write_text(
            "gameflow-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "GameFlowPipelineConfigEditor.cs").write_text(
            "public sealed class GameFlowPipelineConfigEditor {}\n",
            encoding="utf-8",
        )
        (editor / "GameFlowPipelineConfigEditor.cs.meta").write_text(
            "gameflow-editor-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "foundation.game-flow",
                    "packages": [{"packageName": "com.cysharp.unitask"}],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "gameflow-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "gameflow-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.gameflow",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect GameFlow",
            "description": "Fixture GameFlow package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Foundation/GameFlow/Runtime",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Foundation/GameFlow/Runtime.meta",
                    "targetDirectory": "Runtime",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Foundation/GameFlow/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Foundation/GameFlow/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Foundation/GameFlow/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.gameflow",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.platforms.unity.bootstrap": "0.1.0-beta.5",
                "com.unityarchitect.scene": "0.1.0-beta.3",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/gameflow-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/gameflow-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "gameflow.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_mvp_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "MVP"
        runtime = module_root / "Runtime" / "Unity"
        runtime.mkdir(parents=True)
        (runtime.parent / "Unity.meta").write_text(
            "mvp-runtime-folder-guid\n", encoding="utf-8"
        )
        (runtime / "UnityArchitect.Platforms.Unity.MVP.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.MVP"}),
            encoding="utf-8",
        )
        (runtime / "UnityArchitect.Platforms.Unity.MVP.asmdef.meta").write_text(
            "mvp-runtime-asmdef-guid\n", encoding="utf-8"
        )
        (runtime / "ViewRoot.cs").write_text(
            "public sealed class ViewRoot {}\n", encoding="utf-8"
        )
        (runtime / "ViewRoot.cs.meta").write_text(
            "mvp-view-root-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "mvp-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.MVP.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.MVP.Editor"}),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Platforms.Unity.MVP.Editor.asmdef.meta").write_text(
            "mvp-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "ViewRootEditor.cs").write_text(
            "public sealed class ViewRootEditor {}\n", encoding="utf-8"
        )
        (editor / "ViewRootEditor.cs.meta").write_text(
            "mvp-view-root-editor-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "mvp-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "mvp-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.mvp",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect MVP",
            "description": "Fixture MVP package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/MVP/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/MVP/Runtime/Unity.meta",
                    "targetDirectory": "Runtime",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/MVP/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/MVP/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.mvp",
            "dependencies": {"com.unityarchitect.core": "0.1.0-beta.7"},
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/mvp-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/mvp-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "mvp.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_logging_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Logging"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "logging-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Logging.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Logging"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Logging.asmdef.meta").write_text(
            "logging-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "ILogger.cs").write_text(
            "public interface ILogger {}\n", encoding="utf-8"
        )
        (domain / "ILogger.cs.meta").write_text(
            "logging-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "logging-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Logging.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Logging"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Logging.asmdef.meta").write_text(
            "logging-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityLoggingModule.cs").write_text(
            "public sealed class UnityLoggingModule {}\n", encoding="utf-8"
        )
        (unity / "UnityLoggingModule.cs.meta").write_text(
            "logging-module-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "logging-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Logging.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Logging.Editor"}),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Platforms.Unity.Logging.Editor.asmdef.meta").write_text(
            "logging-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "LogConfigEditor.cs").write_text(
            "public sealed class LogConfigEditor {}\n", encoding="utf-8"
        )
        (editor / "LogConfigEditor.cs.meta").write_text(
            "logging-config-editor-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "logging-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "logging-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.logging",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Logging",
            "description": "Fixture Logging package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Logging/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Logging/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Logging/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Logging/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Logging/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Logging/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.logging",
            "dependencies": {"com.unityarchitect.core": "0.1.0-beta.7"},
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/logging-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/logging-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "logging.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_threading_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Threading"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "threading-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Threading.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Threading"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Threading.asmdef.meta").write_text(
            "threading-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IMainThreadDispatcher.cs").write_text(
            "public interface IMainThreadDispatcher {}\n", encoding="utf-8"
        )
        (domain / "IMainThreadDispatcher.cs.meta").write_text(
            "threading-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "threading-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Threading.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Threading"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Threading.asmdef.meta").write_text(
            "threading-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityMainThreadModule.cs").write_text(
            "public sealed class UnityMainThreadModule {}\n", encoding="utf-8"
        )
        (unity / "UnityMainThreadModule.cs.meta").write_text(
            "threading-module-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.threading",
                    "packages": [{"packageName": "com.cysharp.unitask"}],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "threading-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "threading-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.threading",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Threading",
            "description": "Fixture Threading package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Threading/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Threading/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Threading/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Threading/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Threading/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.threading",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.logging": "0.1.0-beta.1",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/threading-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/threading-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "threading.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_lifecycle_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Lifecycle"
        unity = module_root / "Runtime" / "Unity"
        unity.mkdir(parents=True)
        (unity.parent / "Unity.meta").write_text(
            "lifecycle-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Lifecycle.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Lifecycle"}),
            encoding="utf-8",
        )
        (
            unity / "UnityArchitect.Platforms.Unity.Lifecycle.asmdef.meta"
        ).write_text("lifecycle-asmdef-guid\n", encoding="utf-8")
        (unity / "IUnityLifecycle.cs").write_text(
            "public interface IUnityLifecycle {}\n", encoding="utf-8"
        )
        (unity / "IUnityLifecycle.cs.meta").write_text(
            "lifecycle-interface-guid\n", encoding="utf-8"
        )
        (unity / "UnityLifecycleModule.cs").write_text(
            "public sealed class UnityLifecycleModule {}\n", encoding="utf-8"
        )
        (unity / "UnityLifecycleModule.cs.meta").write_text(
            "lifecycle-module-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "lifecycle-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "lifecycle-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.lifecycle",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Lifecycle",
            "description": "Fixture Lifecycle package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Lifecycle/Runtime/Unity.meta",
                    "targetDirectory": "Runtime",
                }
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.lifecycle",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.platforms.unity.bootstrap": "0.1.0-beta.5",
                "com.unityarchitect.logging": "0.1.0-beta.1",
                "com.unityarchitect.threading": "0.1.0-beta.1",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/lifecycle-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/lifecycle-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "lifecycle.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_time_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Time"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "time-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Time.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Time"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Time.asmdef.meta").write_text(
            "time-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IClock.cs").write_text(
            "public interface IClock {}\n", encoding="utf-8"
        )
        (domain / "IClock.cs.meta").write_text(
            "time-clock-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "time-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Time.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Time"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Time.asmdef.meta").write_text(
            "time-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityTimeModule.cs").write_text(
            "public sealed class UnityTimeModule {}\n", encoding="utf-8"
        )
        (unity / "UnityTimeModule.cs.meta").write_text(
            "time-module-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "time-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "time-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.time",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Time",
            "description": "Fixture Time package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Time/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Time/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Time/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Time/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.time",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.lifecycle": "0.1.0-beta.1",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/time-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/time-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "time.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_events_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Events"
        runtime = module_root / "Runtime" / "Unity"
        runtime.mkdir(parents=True)
        (runtime.parent / "Unity.meta").write_text(
            "events-runtime-folder-guid\n", encoding="utf-8"
        )
        (runtime / "UnityArchitect.Platforms.Unity.Events.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Events"}),
            encoding="utf-8",
        )
        (runtime / "UnityArchitect.Platforms.Unity.Events.asmdef.meta").write_text(
            "events-asmdef-guid\n", encoding="utf-8"
        )
        events = runtime / "Events"
        events.mkdir()
        (runtime / "Events.meta").write_text(
            "events-folder-guid\n", encoding="utf-8"
        )
        (events / "VoidEventChannel.cs").write_text(
            "public sealed class VoidEventChannel {}\n", encoding="utf-8"
        )
        (events / "VoidEventChannel.cs.meta").write_text(
            "events-channel-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir(parents=True)
        (module_root / "Editor.meta").write_text(
            "events-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Events.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Events.Editor"}),
            encoding="utf-8",
        )
        (
            editor / "UnityArchitect.Platforms.Unity.Events.Editor.asmdef.meta"
        ).write_text("events-editor-asmdef-guid\n", encoding="utf-8")
        (editor / "ScriptableEventChannelEditor.cs").write_text(
            "public sealed class ScriptableEventChannelEditor {}\n",
            encoding="utf-8",
        )
        (editor / "ScriptableEventChannelEditor.cs.meta").write_text(
            "events-editor-script-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "events-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "events-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.events",
            "version": "0.1.0-beta.2",
            "displayName": "Unity Architect Events & Variables",
            "description": "Fixture Events package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Events/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Events/Runtime/Unity.meta",
                    "targetDirectory": "Runtime",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Events/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Events/Editor.meta",
                    "targetDirectory": "Editor",
                }
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.events",
            "dependencies": {},
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/events-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/events-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "events.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_scheduling_config(self, root: Path) -> Path:
        module_root = (
            root / "Assets" / "UnityArchitect" / "Modules" / "Scheduling"
        )
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "scheduling-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Scheduling.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Scheduling"}),
            encoding="utf-8",
        )
        (
            domain / "UnityArchitect.Systems.Scheduling.asmdef.meta"
        ).write_text("scheduling-domain-asmdef-guid\n", encoding="utf-8")
        (domain / "IScheduler.cs").write_text(
            "public interface IScheduler {}\n", encoding="utf-8"
        )
        (domain / "IScheduler.cs.meta").write_text(
            "scheduling-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "scheduling-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Scheduling.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Scheduling"}),
            encoding="utf-8",
        )
        (
            unity / "UnityArchitect.Platforms.Unity.Scheduling.asmdef.meta"
        ).write_text("scheduling-unity-asmdef-guid\n", encoding="utf-8")
        (unity / "UnitySchedulerModule.cs").write_text(
            "public sealed class UnitySchedulerModule {}\n", encoding="utf-8"
        )
        (unity / "UnitySchedulerModule.cs.meta").write_text(
            "scheduling-module-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "scheduling-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "scheduling-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.scheduling",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Scheduling",
            "description": "Fixture Scheduling package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Scheduling/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Scheduling/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.scheduling",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.logging": "0.1.0-beta.1",
                "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                "com.unityarchitect.time": "0.1.0-beta.1",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/scheduling-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/scheduling-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "scheduling.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_resource_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Resource"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "resource-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Resource.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Resource"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Resource.asmdef.meta").write_text(
            "resource-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IResourceService.cs").write_text(
            "public interface IResourceService {}\n", encoding="utf-8"
        )
        (domain / "IResourceService.cs.meta").write_text(
            "resource-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "resource-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Resource.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Resource"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Resource.asmdef.meta").write_text(
            "resource-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityResourceModule.cs").write_text(
            "public sealed class UnityResourceModule {}\n", encoding="utf-8"
        )
        (unity / "UnityResourceModule.cs.meta").write_text(
            "resource-module-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.resource",
                    "packages": [
                        {"packageName": "com.cysharp.unitask"},
                        {"packageName": "com.unity.addressables"},
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "resource-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "resource-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.resource",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Resource",
            "description": "Fixture Resource package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Resource/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Resource/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Resource/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Resource/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Resource/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.resource",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.threading": "0.1.0-beta.1",
                "com.unity.addressables": "2.9.1",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/resource-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/resource-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "resource.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_pooling_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Pooling"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "pooling-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Pooling.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Pooling"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Pooling.asmdef.meta").write_text(
            "pooling-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IObjectPool.cs").write_text(
            "public interface IObjectPool<T> {}\n", encoding="utf-8"
        )
        (domain / "IObjectPool.cs.meta").write_text(
            "pooling-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "pooling-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Pooling.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Pooling"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Pooling.asmdef.meta").write_text(
            "pooling-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityGameObjectPoolModule.cs").write_text(
            "public sealed class UnityGameObjectPoolModule {}\n", encoding="utf-8"
        )
        (unity / "UnityGameObjectPoolModule.cs.meta").write_text(
            "pooling-module-guid\n", encoding="utf-8"
        )
        (unity / "UnityGameObjectPoolServiceCollectionExtensions.cs").write_text(
            "public static class UnityGameObjectPoolServiceCollectionExtensions {}\n",
            encoding="utf-8",
        )
        (
            unity / "UnityGameObjectPoolServiceCollectionExtensions.cs.meta"
        ).write_text("pooling-extensions-guid\n", encoding="utf-8")

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.pooling",
                    "packages": [{"packageName": "com.cysharp.unitask"}],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "pooling-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "pooling-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.pooling",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Pooling",
            "description": "Fixture Pooling package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Pooling/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Pooling/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Pooling/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Pooling/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Pooling/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.pooling",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.platforms.unity.bootstrap": "0.1.0-beta.5",
                "com.unityarchitect.threading": "0.1.0-beta.1",
                "com.unityarchitect.resource": "0.1.0-beta.1",
                "com.unityarchitect.scene": "0.1.0-beta.3",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/pooling-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/pooling-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "pooling.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_save_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Save"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "save-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Save.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Save"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Save.asmdef.meta").write_text(
            "save-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IVersionedSaveService.cs").write_text(
            "public interface IVersionedSaveService {}\n", encoding="utf-8"
        )
        (domain / "IVersionedSaveService.cs.meta").write_text(
            "save-versioned-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "save-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Save.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Save"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Save.asmdef.meta").write_text(
            "save-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnitySaveModule.cs").write_text(
            "public sealed class UnitySaveModule {}\n", encoding="utf-8"
        )
        (unity / "UnitySaveModule.cs.meta").write_text(
            "save-module-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "save-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Save.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Save.Editor"}),
            encoding="utf-8",
        )
        (
            editor / "UnityArchitect.Platforms.Unity.Save.Editor.asmdef.meta"
        ).write_text("save-editor-asmdef-guid\n", encoding="utf-8")
        (editor / "SaveManagerWindow.cs").write_text(
            "public sealed class SaveManagerWindow {}\n", encoding="utf-8"
        )
        (editor / "SaveManagerWindow.cs.meta").write_text(
            "save-manager-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "save-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "save-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.save",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Save",
            "description": "Fixture Save package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Save/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Save/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Save/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Save/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Save/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Save/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.save",
            "dependencies": {"com.unityarchitect.core": "0.1.0-beta.7"},
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/save-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/save-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "save.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_input_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Input"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "input-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Input.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Input"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Input.asmdef.meta").write_text(
            "input-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IInputService.cs").write_text(
            "public interface IInputService {}\n", encoding="utf-8"
        )
        (domain / "IInputService.cs.meta").write_text(
            "input-service-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "input-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Input.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Input"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Input.asmdef.meta").write_text(
            "input-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityInputModule.cs").write_text(
            "public sealed class UnityInputModule {}\n", encoding="utf-8"
        )
        (unity / "UnityInputModule.cs.meta").write_text(
            "input-module-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.input",
                    "packages": [
                        {
                            "packageName": "com.unity.inputsystem",
                            "recommendedVersion": "1.19.0",
                        }
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "input-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "input-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.input",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Input",
            "description": "Fixture Input package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Input/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Input/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Input/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Input/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Input/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.input",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unity.inputsystem": "1.19.0",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/input-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/input-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "input.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_haptics_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Haptics"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "haptics-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Haptics.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Haptics"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Haptics.asmdef.meta").write_text(
            "haptics-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IHapticsService.cs").write_text(
            "public interface IHapticsService {}\n", encoding="utf-8"
        )
        (domain / "IHapticsService.cs.meta").write_text(
            "haptics-service-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "haptics-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Haptics.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Haptics",
                    "includePlatforms": [],
                }
            ),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Haptics.asmdef.meta").write_text(
            "haptics-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityHapticsModule.cs").write_text(
            "public sealed class UnityHapticsModule {}\n", encoding="utf-8"
        )
        (unity / "UnityHapticsModule.cs.meta").write_text(
            "haptics-module-guid\n", encoding="utf-8"
        )
        (unity / "UnityHapticsServiceCollectionExtensions.cs").write_text(
            "public static class UnityHapticsServiceCollectionExtensions {}\n",
            encoding="utf-8",
        )
        (unity / "UnityHapticsServiceCollectionExtensions.cs.meta").write_text(
            "haptics-extensions-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.haptics",
                    "packages": [
                        {
                            "packageName": "com.cysharp.unitask",
                            "recommendedVersion": "2.5.11",
                        }
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "haptics-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "haptics-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.haptics",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Haptics",
            "description": "Fixture Haptics package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Haptics/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Haptics/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Haptics/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Haptics/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Haptics/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.haptics",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.threading": "0.1.0-beta.1",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/haptics-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/haptics-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "haptics.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_quality_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Quality"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "quality-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Quality.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Quality"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Quality.asmdef.meta").write_text(
            "quality-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IQualityService.cs").write_text(
            "public interface IQualityService {}\n", encoding="utf-8"
        )
        (domain / "IQualityService.cs.meta").write_text(
            "quality-service-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "quality-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Quality.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Quality",
                    "includePlatforms": [],
                }
            ),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Quality.asmdef.meta").write_text(
            "quality-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityQualityModule.cs").write_text(
            "public sealed class UnityQualityModule {}\n", encoding="utf-8"
        )
        (unity / "UnityQualityModule.cs.meta").write_text(
            "quality-module-guid\n", encoding="utf-8"
        )
        (unity / "UnityQualityServiceCollectionExtensions.cs").write_text(
            "public static class UnityQualityServiceCollectionExtensions {}\n",
            encoding="utf-8",
        )
        (unity / "UnityQualityServiceCollectionExtensions.cs.meta").write_text(
            "quality-extensions-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "quality-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Quality.Editor.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Quality.Editor",
                    "includePlatforms": ["Editor"],
                }
            ),
            encoding="utf-8",
        )
        (
            editor
            / "UnityArchitect.Platforms.Unity.Quality.Editor.asmdef.meta"
        ).write_text("quality-editor-asmdef-guid\n", encoding="utf-8")
        (editor / "QualityConfigEditor.cs").write_text(
            "public sealed class QualityConfigEditor {}\n", encoding="utf-8"
        )
        (editor / "QualityConfigEditor.cs.meta").write_text(
            "quality-editor-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.quality",
                    "packages": [
                        {
                            "packageName": "com.cysharp.unitask",
                            "recommendedVersion": "2.5.11",
                        }
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "quality-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "quality-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.quality",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Quality",
            "description": "Fixture Quality package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Quality/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Quality/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Quality/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Quality/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Quality/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Quality/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Quality/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.quality",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.threading": "0.1.0-beta.1",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/quality-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/quality-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "quality.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_audio_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Audio"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "audio-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Audio.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Audio"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Audio.asmdef.meta").write_text(
            "audio-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IAudioService.cs").write_text(
            "public interface IAudioService {}\n", encoding="utf-8"
        )
        (domain / "IAudioService.cs.meta").write_text(
            "audio-service-guid\n", encoding="utf-8"
        )
        (domain / "MusicPlayOptions.cs").write_text(
            "public sealed class MusicPlayOptions {}\n", encoding="utf-8"
        )
        (domain / "MusicPlayOptions.cs.meta").write_text(
            "audio-music-options-guid\n", encoding="utf-8"
        )
        (domain / "SfxPlayOptions.cs").write_text(
            "public sealed class SfxPlayOptions {}\n", encoding="utf-8"
        )
        (domain / "SfxPlayOptions.cs.meta").write_text(
            "audio-sfx-options-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "audio-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Audio.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Audio",
                    "includePlatforms": [],
                }
            ),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Audio.asmdef.meta").write_text(
            "audio-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityAudioBackend.cs").write_text(
            "public sealed class UnityAudioBackend {}\n", encoding="utf-8"
        )
        (unity / "UnityAudioBackend.cs.meta").write_text(
            "audio-backend-guid\n", encoding="utf-8"
        )
        (unity / "AudioAddressAttribute.cs").write_text(
            "public sealed class AudioAddressAttribute {}\n", encoding="utf-8"
        )
        (unity / "AudioAddressAttribute.cs.meta").write_text(
            "audio-address-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "audio-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Audio.Editor.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Audio.Editor",
                    "includePlatforms": ["Editor"],
                }
            ),
            encoding="utf-8",
        )
        (
            editor
            / "UnityArchitect.Platforms.Unity.Audio.Editor.asmdef.meta"
        ).write_text("audio-editor-asmdef-guid\n", encoding="utf-8")
        (editor / "AudioManagerWindow.cs").write_text(
            "public sealed class AudioManagerWindow {}\n", encoding="utf-8"
        )
        (editor / "AudioManagerWindow.cs.meta").write_text(
            "audio-manager-guid\n", encoding="utf-8"
        )
        (editor / "AudioAddressPropertyDrawer.cs").write_text(
            "public sealed class AudioAddressPropertyDrawer {}\n", encoding="utf-8"
        )
        (editor / "AudioAddressPropertyDrawer.cs.meta").write_text(
            "audio-drawer-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.audio",
                    "packages": [
                        {
                            "packageName": "com.cysharp.unitask",
                            "recommendedVersion": "2.5.11",
                        },
                        {
                            "packageName": "com.unity.addressables",
                            "recommendedVersion": "2.9.1",
                        },
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "audio-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "audio-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.audio",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Audio",
            "description": "Fixture Audio package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Audio/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Audio/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Audio/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Audio/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Audio/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Audio/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Audio/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.audio",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.resource": "0.1.0-beta.1",
                "com.unityarchitect.threading": "0.1.0-beta.1",
                "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                "com.unity.addressables": "2.9.1",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/audio-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/audio-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "audio.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_network_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Network"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "network-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.Network.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.Network"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.Network.asmdef.meta").write_text(
            "network-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "INetworkStatus.cs").write_text(
            "public interface INetworkStatus {}\n", encoding="utf-8"
        )
        (domain / "INetworkStatus.cs.meta").write_text(
            "network-status-guid\n", encoding="utf-8"
        )
        (domain / "IConnectivityMonitor.cs").write_text(
            "public interface IConnectivityMonitor {}\n", encoding="utf-8"
        )
        (domain / "IConnectivityMonitor.cs.meta").write_text(
            "network-monitor-contract-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "network-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.Network.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Network",
                    "includePlatforms": [],
                }
            ),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.Network.asmdef.meta").write_text(
            "network-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityWebRequestConnectivityProbe.cs").write_text(
            "public sealed class UnityWebRequestConnectivityProbe {}\n",
            encoding="utf-8",
        )
        (unity / "UnityWebRequestConnectivityProbe.cs.meta").write_text(
            "network-probe-guid\n", encoding="utf-8"
        )
        (unity / "UnityConnectivityMonitor.cs").write_text(
            "public sealed class UnityConnectivityMonitor {}\n", encoding="utf-8"
        )
        (unity / "UnityConnectivityMonitor.cs.meta").write_text(
            "network-monitor-guid\n", encoding="utf-8"
        )
        (unity / "UnityNetworkConfig.cs").write_text(
            "public sealed class UnityNetworkConfig {}\n", encoding="utf-8"
        )
        (unity / "UnityNetworkConfig.cs.meta").write_text(
            "network-config-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "network-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Network.Editor.asmdef").write_text(
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Network.Editor",
                    "includePlatforms": ["Editor"],
                }
            ),
            encoding="utf-8",
        )
        (
            editor
            / "UnityArchitect.Platforms.Unity.Network.Editor.asmdef.meta"
        ).write_text("network-editor-asmdef-guid\n", encoding="utf-8")
        (editor / "UnityNetworkConfigEditor.cs").write_text(
            "public sealed class UnityNetworkConfigEditor {}\n", encoding="utf-8"
        )
        (editor / "UnityNetworkConfigEditor.cs.meta").write_text(
            "network-config-editor-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "network-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "network-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.network",
            "version": "0.1.0-beta.2",
            "displayName": "Unity Architect Network",
            "description": "Fixture Network package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Network/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Network/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Network/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Network/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Network/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Network/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.network",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                "com.unityarchitect.threading": "0.1.0-beta.1",
                "com.unity.modules.unitywebrequest": "1.0.0",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/network-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/network-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "network.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_privacy_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Privacy"

        def write_asset(path: Path, content: str, guid: str):
            path.write_text(content, encoding="utf-8")
            path.with_name(path.name + ".meta").write_text(
                guid + "\n", encoding="utf-8"
            )

        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "privacy-domain-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            domain / "UnityArchitect.Systems.Privacy.asmdef",
            json.dumps({"name": "UnityArchitect.Systems.Privacy"}),
            "privacy-domain-asmdef-guid",
        )
        write_asset(
            domain / "IPrivacyConsentService.cs",
            "public interface IPrivacyConsentService {}\n",
            "privacy-service-guid",
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "privacy-unity-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            unity / "UnityArchitect.Platforms.Unity.Privacy.asmdef",
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Privacy",
                    "references": ["UnityArchitect.Systems.Privacy"],
                }
            ),
            "privacy-unity-asmdef-guid",
        )
        write_asset(
            unity / "PrivacyConsentCatalog.cs",
            "public sealed class PrivacyConsentCatalog {}\n",
            "privacy-catalog-guid",
        )
        write_asset(
            unity / "CompositePrivacyConsentProviderFactoryAsset.cs",
            "public sealed class CompositePrivacyConsentProviderFactoryAsset {}\n",
            "privacy-composite-factory-guid",
        )
        write_asset(
            unity / "UnityPrivacyModule.cs",
            "public sealed class UnityPrivacyModule {}\n",
            "privacy-module-guid",
        )

        provider = module_root / "Providers" / "AppOwned" / "Runtime"
        provider.mkdir(parents=True)
        write_asset(
            provider / "AppOwnedPrivacyConsentProvider.cs",
            "public sealed class AppOwnedPrivacyConsentProvider {}\n",
            "privacy-app-owned-provider-guid",
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "privacy-editor-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            editor / "UnityArchitect.Platforms.Unity.Privacy.Editor.asmdef",
            json.dumps(
                {"name": "UnityArchitect.Platforms.Unity.Privacy.Editor"}
            ),
            "privacy-editor-asmdef-guid",
        )
        write_asset(
            editor / "PrivacyManagerWindow.cs",
            "public sealed class PrivacyManagerWindow {}\n",
            "privacy-editor-guid",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "privacy-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "privacy-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.privacy",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Privacy",
            "description": "Fixture Privacy package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Privacy/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Privacy/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Privacy/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Privacy/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Privacy/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Privacy/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.privacy",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/privacy-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/privacy-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "privacy.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_advertising_config(self, root: Path) -> Path:
        module_root = (
            root / "Assets" / "UnityArchitect" / "Modules" / "Advertising"
        )

        def write_asset(path: Path, content: str, guid: str):
            path.write_text(content, encoding="utf-8")
            path.with_name(path.name + ".meta").write_text(
                guid + "\n", encoding="utf-8"
            )

        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "advertising-domain-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            domain / "UnityArchitect.Systems.Advertising.asmdef",
            json.dumps({"name": "UnityArchitect.Systems.Advertising"}),
            "advertising-domain-asmdef-guid",
        )
        write_asset(
            domain / "IAdvertisingService.cs",
            "public interface IAdvertisingService {}\n",
            "advertising-service-guid",
        )
        write_asset(
            domain / "AdvertisingFormatDescriptor.cs",
            "public sealed class AdvertisingFormatDescriptor {}\n",
            "advertising-format-descriptor-guid",
        )
        write_asset(
            domain / "AdvertisingNativeOverlay.cs",
            "public interface IAdvertisingNativeOverlayGateway {}\n",
            "advertising-native-overlay-guid",
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "advertising-unity-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            unity / "UnityArchitect.Platforms.Unity.Advertising.asmdef",
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Advertising",
                    "references": ["UnityArchitect.Systems.Advertising"],
                }
            ),
            "advertising-unity-asmdef-guid",
        )
        write_asset(
            unity / "AdvertisingCatalog.cs",
            "public sealed class AdvertisingCatalog {}\n",
            "advertising-catalog-guid",
        )
        write_asset(
            unity / "UnityAdvertisingModule.cs",
            "public sealed class UnityAdvertisingModule {}\n",
            "advertising-module-guid",
        )
        write_asset(
            unity / "SimulationAdvertisingProviderFactoryAsset.cs",
            "public sealed class SimulationAdvertisingProviderFactoryAsset {}\n",
            "advertising-simulation-provider-guid",
        )
        write_asset(
            unity / "AdvertisingAdMetadata.cs",
            "public sealed class AdvertisingProviderAdAttribute {}\n",
            "advertising-ad-metadata-guid",
        )
        write_asset(
            unity / "BannerAdAsset.cs",
            "public abstract class BannerAdAsset {}\n",
            "advertising-banner-ad-guid",
        )
        write_asset(
            unity / "SimulationBannerAdAsset.cs",
            "public sealed class SimulationBannerAdAsset {}\n",
            "advertising-simulation-banner-ad-guid",
        )
        write_asset(
            unity / "NativeAdAsset.cs",
            "public abstract class NativeAdAsset {}\n",
            "advertising-native-ad-guid",
        )
        write_asset(
            unity / "SimulationNativeAdAsset.cs",
            "public sealed class SimulationNativeAdAsset {}\n",
            "advertising-simulation-native-ad-guid",
        )
        write_asset(
            unity / "UnityAdvertisingScope.cs",
            "public sealed class UnityAdvertisingScope {}\n",
            "advertising-scope-guid",
        )
        write_asset(
            unity / "UnityAdvertisingView.cs",
            "public sealed class UnityAdvertisingView {}\n",
            "advertising-view-guid",
        )
        write_asset(
            unity / "UnityAdvertisingNativeView.cs",
            "public sealed class UnityAdvertisingNativeView {}\n",
            "advertising-native-view-guid",
        )
        write_asset(
            unity / "AdvertisingSimulationView.cs",
            "#if UNITY_EDITOR\npublic sealed class AdvertisingSimulationView {}\n#endif\n",
            "advertising-simulation-view-guid",
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "advertising-editor-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            editor / "UnityArchitect.Platforms.Unity.Advertising.Editor.asmdef",
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Advertising.Editor",
                    "references": [
                        "UnityArchitect.Systems.Advertising",
                        "UnityArchitect.Platforms.Unity.Advertising",
                    ],
                    "includePlatforms": ["Editor"],
                }
            ),
            "advertising-editor-asmdef-guid",
        )
        write_asset(
            editor / "AdvertisingCatalogEditor.cs",
            "public sealed class AdvertisingCatalogEditor {}\n",
            "advertising-catalog-editor-guid",
        )
        write_asset(
            editor / "AdvertisingManagerWindow.cs",
            "public sealed class AdvertisingManagerWindow {}\n",
            "advertising-manager-window-guid",
        )
        write_asset(
            editor / "AdvertisingPlacementAssetEditor.cs",
            "public sealed class AdvertisingPlacementAssetEditor {}\n",
            "advertising-placement-editor-guid",
        )
        write_asset(
            editor / "AdvertisingCatalogEditorUtility.cs",
            "internal static class AdvertisingCatalogEditorUtility {}\n",
            "advertising-catalog-editor-utility-guid",
        )
        simulation = editor / "Simulation"
        simulation.mkdir()
        (editor / "Simulation.meta").write_text(
            "advertising-simulation-folder-guid\n", encoding="utf-8"
        )
        prefabs = simulation / "Prefabs"
        prefabs.mkdir()
        (simulation / "Prefabs.meta").write_text(
            "advertising-simulation-prefabs-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            prefabs / "AdvertisingSimulationBanner.prefab",
            "%YAML 1.1\n--- !u!1 &1\nGameObject:\n"
            "  m_Name: AdvertisingSimulationBanner\n"
            "  m_Script: {guid: advertising-simulation-view-guid}\n",
            "advertising-simulation-banner-prefab-guid",
        )
        write_asset(
            prefabs / "AdvertisingSimulationNative.prefab",
            "%YAML 1.1\n--- !u!1 &1\nGameObject:\n"
            "  m_Name: AdvertisingSimulationNative\n"
            "  m_Script: {guid: advertising-simulation-view-guid}\n",
            "advertising-simulation-native-prefab-guid",
        )
        views = simulation / "Views"
        views.mkdir()
        (simulation / "Views.meta").write_text(
            "advertising-simulation-views-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            views / "AdvertisingSimulationNative.uxml",
            '<ui:UXML xmlns:ui="UnityEngine.UIElements" />\n',
            "advertising-simulation-native-uxml-guid",
        )

        provider = module_root / "Providers" / "MAX" / "Runtime"
        provider.mkdir(parents=True)
        write_asset(
            provider / "MaxAdvertisingGateway.cs",
            "public sealed class MaxAdvertisingGateway {}\n",
            "advertising-max-gateway-guid",
        )
        requirements = provider.parent / "package-requirements.json"
        requirements.write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.advertising.max",
                    "displayName": "Advertising / AppLovin MAX",
                    "description": "Fixture provider requirements.",
                    "packages": [],
                }
            ),
            encoding="utf-8",
        )
        requirements.with_name("package-requirements.json.meta").write_text(
            "advertising-max-requirements-guid\n", encoding="utf-8"
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "advertising-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "advertising-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.advertising",
            "version": "0.1.0-beta.6",
            "displayName": "Unity Architect Advertising",
            "description": "Fixture Advertising package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Advertising/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Advertising/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Advertising/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Advertising/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Advertising/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Advertising/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.advertising",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/advertising-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/advertising-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "advertising.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_localization_config(self, root: Path) -> Path:
        module_root = (
            root / "Assets" / "UnityArchitect" / "Modules" / "Localization"
        )

        def write_asset(path: Path, content: str, guid: str):
            path.write_text(content, encoding="utf-8")
            path.with_name(path.name + ".meta").write_text(
                guid + "\n", encoding="utf-8"
            )

        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "localization-domain-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            domain / "UnityArchitect.Systems.Localization.asmdef",
            json.dumps({"name": "UnityArchitect.Systems.Localization"}),
            "localization-domain-asmdef-guid",
        )
        write_asset(
            domain / "ILocalizationService.cs",
            "public interface ILocalizationService {}\n",
            "localization-service-guid",
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "localization-unity-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            unity / "UnityArchitect.Platforms.Unity.Localization.asmdef",
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Localization",
                    "includePlatforms": [],
                }
            ),
            "localization-unity-asmdef-guid",
        )
        write_asset(
            unity / "LocalizationConfig.cs",
            "public sealed class LocalizationConfig {}\n",
            "localization-config-guid",
        )
        write_asset(
            unity / "UnityLocalizationModule.cs",
            "public sealed class UnityLocalizationModule {}\n",
            "localization-module-guid",
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "localization-editor-folder-guid\n", encoding="utf-8"
        )
        write_asset(
            editor / "UnityArchitect.Platforms.Unity.Localization.Editor.asmdef",
            json.dumps(
                {
                    "name": "UnityArchitect.Platforms.Unity.Localization.Editor",
                    "includePlatforms": ["Editor"],
                }
            ),
            "localization-editor-asmdef-guid",
        )
        for name in (
            "LocalizationConfigEditor.cs",
            "LocalizationConfigEditorUtility.cs",
            "LocalizationCsvUtility.cs",
            "GoogleCloudTranslationClient.cs",
            "LocalizationManagerWindow.cs",
            "LocalizationFontCoverageProfile.cs",
            "LocalizationFontCoverageUtility.cs",
            "LocalizationFontCoverageBuildValidator.cs",
            "UnityLocalizedTextEditor.cs",
        ):
            write_asset(
                editor / name,
                f"public sealed class {name[:-3]} {{}}\n",
                "localization-" + name.lower().replace(".", "-") + "-guid",
            )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "localization-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "localization-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.localization",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect Localization",
            "description": "Fixture Localization package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Localization/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Localization/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Localization/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Localization/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Localization/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Localization/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.localization",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unity.modules.unitywebrequest": "1.0.0",
            },
            "consumerDependencies": {},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/localization-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/localization-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "localization.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_uinavigation_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "UINavigation"
        domain = module_root / "Runtime" / "Domain"
        domain.mkdir(parents=True)
        (domain.parent / "Domain.meta").write_text(
            "uinavigation-domain-folder-guid\n", encoding="utf-8"
        )
        (domain / "UnityArchitect.Systems.UINavigation.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Systems.UINavigation"}),
            encoding="utf-8",
        )
        (domain / "UnityArchitect.Systems.UINavigation.asmdef.meta").write_text(
            "uinavigation-domain-asmdef-guid\n", encoding="utf-8"
        )
        (domain / "IUIScreenNavigator.cs").write_text(
            "public interface IUIScreenNavigator {}\n", encoding="utf-8"
        )
        (domain / "IUIScreenNavigator.cs.meta").write_text(
            "uinavigation-interface-guid\n", encoding="utf-8"
        )

        unity = module_root / "Runtime" / "Unity"
        unity.mkdir()
        (unity.parent / "Unity.meta").write_text(
            "uinavigation-unity-folder-guid\n", encoding="utf-8"
        )
        (unity / "UnityArchitect.Platforms.Unity.UINavigation.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.UINavigation"}),
            encoding="utf-8",
        )
        (unity / "UnityArchitect.Platforms.Unity.UINavigation.asmdef.meta").write_text(
            "uinavigation-unity-asmdef-guid\n", encoding="utf-8"
        )
        (unity / "UnityUINavigationInstaller.cs").write_text(
            "public sealed class UnityUINavigationInstaller {}\n", encoding="utf-8"
        )
        (unity / "UnityUINavigationInstaller.cs.meta").write_text(
            "uinavigation-installer-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "uinavigation-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.UINavigation.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.UINavigation.Editor"}),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Platforms.Unity.UINavigation.Editor.asmdef.meta").write_text(
            "uinavigation-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "UINavigationCatalogEditor.cs").write_text(
            "public sealed class UINavigationCatalogEditor {}\n", encoding="utf-8"
        )
        (editor / "UINavigationCatalogEditor.cs.meta").write_text(
            "uinavigation-catalog-editor-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.ui-navigation",
                    "packages": [
                        {"packageName": "com.cysharp.unitask"},
                        {"packageName": "com.unity.addressables"},
                        {"packageName": "com.unity.ugui"},
                    ],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "uinavigation-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "uinavigation-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.ui-navigation",
            "version": "0.1.0-beta.1",
            "displayName": "Unity Architect UI Navigation",
            "description": "Fixture UI Navigation package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/UINavigation/Runtime/Domain",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/UINavigation/Runtime/Domain.meta",
                    "targetDirectory": "Runtime/Domain",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/UINavigation/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/UINavigation/Runtime/Unity.meta",
                    "targetDirectory": "Runtime/Unity",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/UINavigation/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/UINavigation/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/UINavigation/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.ui-navigation",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unityarchitect.scene": "0.1.0-beta.3",
                "com.unityarchitect.resource": "0.1.0-beta.1",
                "com.unity.addressables": "2.9.1",
                "com.unity.ugui": "2.0.0",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/uinavigation-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/uinavigation-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "uinavigation.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def create_transition_config(self, root: Path) -> Path:
        module_root = root / "Assets" / "UnityArchitect" / "Modules" / "Transition"
        runtime = module_root / "Runtime" / "Unity"
        runtime.mkdir(parents=True)
        (runtime.parent / "Unity.meta").write_text(
            "transition-runtime-folder-guid\n", encoding="utf-8"
        )
        (runtime / "UnityArchitect.Platforms.Unity.Transition.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Transition"}),
            encoding="utf-8",
        )
        (runtime / "UnityArchitect.Platforms.Unity.Transition.asmdef.meta").write_text(
            "transition-runtime-asmdef-guid\n", encoding="utf-8"
        )
        (runtime / "UnityTransitionSetup.cs").write_text(
            "public sealed class UnityTransitionSetup {}\n", encoding="utf-8"
        )
        (runtime / "UnityTransitionSetup.cs.meta").write_text(
            "transition-setup-guid\n", encoding="utf-8"
        )
        (runtime / "UnityTransitionVisual.cs").write_text(
            "public abstract class UnityTransitionVisual {}\n",
            encoding="utf-8",
        )
        (runtime / "UnityTransitionVisual.cs.meta").write_text(
            "transition-visual-guid\n", encoding="utf-8"
        )
        (runtime / "UnityTransitionInputBlocker.cs").write_text(
            "public sealed class UnityTransitionInputBlocker {}\n",
            encoding="utf-8",
        )
        (runtime / "UnityTransitionInputBlocker.cs.meta").write_text(
            "transition-blocker-guid\n", encoding="utf-8"
        )
        (runtime / "UnityCanvasGroupFadeTransitionVisual.cs").write_text(
            "public sealed class UnityCanvasGroupFadeTransitionVisual {}\n",
            encoding="utf-8",
        )
        (runtime / "UnityCanvasGroupFadeTransitionVisual.cs.meta").write_text(
            "transition-fade-guid\n", encoding="utf-8"
        )

        editor = module_root / "Editor"
        editor.mkdir()
        (module_root / "Editor.meta").write_text(
            "transition-editor-folder-guid\n", encoding="utf-8"
        )
        (editor / "UnityArchitect.Platforms.Unity.Transition.Editor.asmdef").write_text(
            json.dumps({"name": "UnityArchitect.Platforms.Unity.Transition.Editor"}),
            encoding="utf-8",
        )
        (editor / "UnityArchitect.Platforms.Unity.Transition.Editor.asmdef.meta").write_text(
            "transition-editor-asmdef-guid\n", encoding="utf-8"
        )
        (editor / "UnityTransitionSetupEditor.cs").write_text(
            "public sealed class UnityTransitionSetupEditor {}\n",
            encoding="utf-8",
        )
        (editor / "UnityTransitionSetupEditor.cs.meta").write_text(
            "transition-setup-editor-guid\n", encoding="utf-8"
        )

        (module_root / "package-requirements.json").write_text(
            json.dumps(
                {
                    "schemaVersion": 1,
                    "moduleId": "module.transition",
                    "packages": [{"packageName": "com.cysharp.unitask"}],
                }
            )
            + "\n",
            encoding="utf-8",
        )

        templates = root / "Tools" / "UnityArchitect.Packaging" / "templates"
        templates.mkdir(parents=True, exist_ok=True)
        (templates / "transition-package-README.md").write_text(
            "# {{DISPLAY_NAME}}\n\n{{VERSION}} / {{UNITY_VERSION}}\n",
            encoding="utf-8",
        )
        (templates / "transition-package-CHANGELOG.md").write_text(
            "# Changelog\n\n## [{{VERSION}}]\n",
            encoding="utf-8",
        )

        config_directory = root / "Tools" / "UnityArchitect.Packaging" / "packages"
        config_directory.mkdir(parents=True, exist_ok=True)
        config = {
            "schemaVersion": 3,
            "name": "com.unityarchitect.transition",
            "version": "0.1.0-beta.3",
            "displayName": "Unity Architect Transition",
            "description": "Fixture Transition package.",
            "unity": "6000.3",
            "contentMappings": [
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Transition/Runtime/Unity",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Transition/Runtime/Unity.meta",
                    "targetDirectory": "Runtime",
                },
                {
                    "sourceDirectory": "Assets/UnityArchitect/Modules/Transition/Editor",
                    "sourceDirectoryMeta": "Assets/UnityArchitect/Modules/Transition/Editor.meta",
                    "targetDirectory": "Editor",
                },
            ],
            "rootFiles": [
                {
                    "source": "Assets/UnityArchitect/Modules/Transition/package-requirements.json",
                    "target": "package-requirements.json",
                    "importer": "TextScriptImporter",
                }
            ],
            "outputDirectory": "Build/UnityArchitectPackages/com.unityarchitect.transition",
            "dependencies": {
                "com.unityarchitect.core": "0.1.0-beta.7",
                "com.unity.ugui": "2.0.0",
            },
            "consumerDependencies": {"com.cysharp.unitask": "git-url"},
            "documentation": {
                "readmeSource": "Tools/UnityArchitect.Packaging/templates/transition-package-README.md",
                "changelogSource": "Tools/UnityArchitect.Packaging/templates/transition-package-CHANGELOG.md",
            },
        }
        config_path = config_directory / "transition.json"
        config_path.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        return config_path

    def test_export_and_verify_are_deterministic(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            first = exporter.export_package(root, config)
            second = exporter.export_package(root, config)
            verified = exporter.verify_package(root, config)
            self.assertEqual(first["files"], second["files"])
            self.assertTrue(verified["verified"])
            output = root / "Build" / "UnityArchitectPackages" / "com.unityarchitect.core"
            self.assertTrue(
                (output / "Editor" / "AgentInstructions" / "Installer.cs").is_file()
            )
            self.assertTrue(
                (output / "Editor" / "AgentInstructions" / "Preview.uxml").is_file()
            )
            self.assertTrue(
                (output / "Editor" / "AgentInstructions" / "Preview.uss").is_file()
            )
            self.assertTrue(
                (output / "Editor" / "PackageManagement" / "PackageSetup.cs").is_file()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "PackageManagement"
                    / "LocalArchiveImporter.cs"
                ).is_file()
            )
            self.assertTrue(
                (output / "Editor" / "PackageManagement" / "README.md").is_file()
            )
            self.assertEqual(
                (output / "Editor" / "AgentInstructions.meta").read_text(
                    encoding="utf-8"
                ),
                "editor-folder-guid\n",
            )
            first_parent_meta = (output / "Editor.meta").read_bytes()
            exporter.export_package(root, config)
            self.assertEqual((output / "Editor.meta").read_bytes(), first_parent_meta)

    def test_export_rejects_same_target_file_collision(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            config_data = json.loads(config.read_text(encoding="utf-8"))
            config_data["contentMappings"][1]["targetDirectory"] = "Editor"
            config_data["contentMappings"][2]["targetDirectory"] = "Editor"
            config.write_text(json.dumps(config_data, indent=2) + "\n", encoding="utf-8")
            package_management = (
                root
                / "Assets"
                / "UnityArchitect"
                / "Core"
                / "Editor"
                / "PackageManagement"
            )
            (package_management / "Installer.cs").write_text(
                "internal static class ConflictingInstaller {}\n", encoding="utf-8"
            )
            (package_management / "Installer.cs.meta").write_text(
                "conflicting-source-guid\n", encoding="utf-8"
            )

            with self.assertRaisesRegex(exporter.ExportError, "content collision"):
                exporter.export_package(root, config)

    def test_export_rejects_multiple_asmdefs_in_one_target_directory(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            config_data = json.loads(config.read_text(encoding="utf-8"))
            config_data["contentMappings"][1]["targetDirectory"] = "Editor"
            config_data["contentMappings"][2]["targetDirectory"] = "Editor"
            config.write_text(json.dumps(config_data, indent=2) + "\n", encoding="utf-8")

            with self.assertRaisesRegex(
                exporter.ExportError, "contains multiple assembly definitions"
            ):
                exporter.export_package(root, config)

    def test_export_leaves_out_excluded_directories(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            source = root / "Assets" / "UnityArchitect" / "Core" / "Runtime" / "Domain"
            (source / "Tests").mkdir()
            (source / "Tests.meta").write_text("tests-folder-guid\n", encoding="utf-8")
            (source / "Tests" / "ExampleTests.cs").write_text("class ExampleTests {}\n", encoding="utf-8")
            (source / "Tests" / "ExampleTests.cs.meta").write_text("tests-source-guid\n", encoding="utf-8")
            config_data = json.loads(config.read_text(encoding="utf-8"))
            config_data["contentMappings"][0]["excludedDirectories"] = ["Tests"]
            config.write_text(json.dumps(config_data, indent=2) + "\n", encoding="utf-8")

            exporter.export_package(root, config)

            output = root / "Build" / "UnityArchitectPackages" / "com.unityarchitect.core" / "Runtime"
            self.assertTrue((output / "Example.cs").is_file())
            self.assertFalse((output / "Tests").exists())
            self.assertFalse((output / "Tests.meta").exists())

    def test_export_rejects_source_file_without_meta(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            source = root / "Assets" / "UnityArchitect" / "Core" / "Runtime" / "Domain"
            (source / "Unimported.cs").write_text("class Unimported {}\n", encoding="utf-8")

            with self.assertRaisesRegex(exporter.ExportError, "without a .meta.*Unimported.cs"):
                exporter.export_package(root, config)

    def test_definition_rejects_missing_consumer_asset_folder(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            config_data = json.loads(config.read_text(encoding="utf-8"))
            config_data["consumerAssets"] = ["Assets/TextMesh Pro"]

            with self.assertRaisesRegex(exporter.ExportError, "Consumer asset folder does not exist"):
                exporter.validate_definition(root, config, config_data)

            (root / "Assets" / "TextMesh Pro").mkdir()
            definition = exporter.validate_definition(root, config, config_data)
            self.assertEqual(definition["consumerAssets"], [(root / "Assets" / "TextMesh Pro").resolve()])

    def test_scene_export_contains_domain_unity_editor_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_scene_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.scene"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unity.addressables": "2.9.1",
                },
            )
            self.assertEqual(
                sorted(path.name for path in output.rglob("*.asmdef")),
                [
                    "UnityArchitect.Platforms.Unity.Scene.Editor.asmdef",
                    "UnityArchitect.Platforms.Unity.Scene.asmdef",
                    "UnityArchitect.Systems.Scene.asmdef",
                ],
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Scene",
                    "UnityArchitect.Platforms.Unity.Scene.Editor",
                    "UnityArchitect.Systems.Scene",
                ],
            )
            self.assertTrue((output / "package-requirements.json").exists())
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityArchitect.Platforms.Unity.Scene.asmdef"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "UnityArchitect.Platforms.Unity.Scene.Editor.asmdef"
                ).exists()
            )

    def test_gameflow_export_contains_runtime_editor_installer_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_gameflow_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.gameflow"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.platforms.unity.bootstrap": "0.1.0-beta.5",
                    "com.unityarchitect.scene": "0.1.0-beta.3",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                ["UnityArchitect.GameFlow", "UnityArchitect.GameFlow.Editor"],
            )
            self.assertTrue((output / "Runtime" / "UnityGameFlowInstaller.cs").exists())
            self.assertTrue((output / "package-requirements.json").exists())

    def test_mvp_export_contains_runtime_editor_and_no_external_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_mvp_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.mvp"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {"com.unityarchitect.core": "0.1.0-beta.7"},
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Platforms.Unity.MVP",
                    "UnityArchitect.Platforms.Unity.MVP.Editor",
                ],
            )
            self.assertTrue((output / "Runtime" / "ViewRoot.cs").exists())
            self.assertTrue((output / "Editor" / "ViewRootEditor.cs").exists())
            self.assertFalse((output / "package-requirements.json").exists())

    def test_logging_export_contains_domain_unity_editor_and_no_external_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_logging_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.logging"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {"com.unityarchitect.core": "0.1.0-beta.7"},
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Logging",
                    "UnityArchitect.Platforms.Unity.Logging",
                    "UnityArchitect.Platforms.Unity.Logging.Editor",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "ILogger.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityLoggingModule.cs").exists()
            )
            self.assertTrue((output / "Editor" / "LogConfigEditor.cs").exists())
            self.assertFalse((output / "package-requirements.json").exists())

    def test_threading_export_contains_domain_unity_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_threading_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.threading"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.logging": "0.1.0-beta.1",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Threading",
                    "UnityArchitect.Platforms.Unity.Threading",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IMainThreadDispatcher.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityMainThreadModule.cs").exists()
            )
            self.assertTrue((output / "package-requirements.json").exists())

    def test_lifecycle_export_contains_runtime_and_no_external_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_lifecycle_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.lifecycle"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(manifest["version"], "0.1.0-beta.1")
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.platforms.unity.bootstrap": "0.1.0-beta.5",
                    "com.unityarchitect.logging": "0.1.0-beta.1",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                ["UnityArchitect.Platforms.Unity.Lifecycle"],
            )
            self.assertTrue((output / "Runtime" / "IUnityLifecycle.cs").exists())
            self.assertTrue(
                (output / "Runtime" / "UnityLifecycleModule.cs").exists()
            )
            self.assertFalse((output / "Editor").exists())
            self.assertFalse((output / "package-requirements.json").exists())

    def test_time_export_contains_domain_unity_and_no_external_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_time_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.time"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(manifest["version"], "0.1.0-beta.1")
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Time",
                    "UnityArchitect.Platforms.Unity.Time",
                ],
            )
            self.assertTrue((output / "Runtime" / "Domain" / "IClock.cs").exists())
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityTimeModule.cs").exists()
            )
            self.assertFalse((output / "Editor").exists())
            self.assertFalse((output / "package-requirements.json").exists())

    def test_events_export_contains_runtime_and_no_external_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_events_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.events"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(manifest["version"], "0.1.0-beta.2")
            self.assertEqual(manifest.get("dependencies", {}), {})
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Platforms.Unity.Events",
                    "UnityArchitect.Platforms.Unity.Events.Editor",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Events" / "VoidEventChannel.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "ScriptableEventChannelEditor.cs").exists()
            )
            self.assertFalse((output / "package-requirements.json").exists())

    def test_scheduling_export_contains_domain_unity_and_no_external_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_scheduling_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.scheduling"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(manifest["version"], "0.1.0-beta.1")
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.logging": "0.1.0-beta.1",
                    "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                    "com.unityarchitect.time": "0.1.0-beta.1",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Scheduling",
                    "UnityArchitect.Platforms.Unity.Scheduling",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IScheduler.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnitySchedulerModule.cs").exists()
            )
            self.assertFalse((output / "Editor").exists())
            self.assertFalse((output / "package-requirements.json").exists())

    def test_resource_export_contains_domain_unity_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_resource_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.resource"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                    "com.unity.addressables": "2.9.1",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Resource",
                    "UnityArchitect.Platforms.Unity.Resource",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IResourceService.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityResourceModule.cs").exists()
            )
            self.assertTrue((output / "package-requirements.json").exists())

    def test_pooling_export_contains_domain_unity_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_pooling_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.pooling"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.platforms.unity.bootstrap": "0.1.0-beta.5",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                    "com.unityarchitect.resource": "0.1.0-beta.1",
                    "com.unityarchitect.scene": "0.1.0-beta.3",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Pooling",
                    "UnityArchitect.Platforms.Unity.Pooling",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IObjectPool.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityGameObjectPoolModule.cs"
                ).exists()
            )
            self.assertEqual(requirements["moduleId"], "module.pooling")
            self.assertEqual(
                requirements["packages"][0]["packageName"],
                "com.cysharp.unitask",
            )
            self.assertFalse((output / "Editor").exists())

    def test_save_export_contains_domain_unity_editor_and_no_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_save_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.save"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {"com.unityarchitect.core": "0.1.0-beta.7"},
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Save",
                    "UnityArchitect.Platforms.Unity.Save",
                    "UnityArchitect.Platforms.Unity.Save.Editor",
                ],
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Domain"
                    / "IVersionedSaveService.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnitySaveModule.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "SaveManagerWindow.cs").exists()
            )
            self.assertFalse((output / "package-requirements.json").exists())

    def test_input_export_contains_domain_unity_and_input_system_requirement(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_input_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.input"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unity.inputsystem": "1.19.0",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Input",
                    "UnityArchitect.Platforms.Unity.Input",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IInputService.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityInputModule.cs").exists()
            )
            self.assertEqual(requirements["moduleId"], "module.input")
            self.assertEqual(
                requirements["packages"][0]["packageName"],
                "com.unity.inputsystem",
            )
            self.assertEqual(
                requirements["packages"][0]["recommendedVersion"], "1.19.0"
            )
            self.assertFalse((output / "Editor").exists())

    def test_haptics_export_contains_runtime_and_unitask_requirement(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_haptics_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.haptics"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )
            unity_asmdef = json.loads(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityArchitect.Platforms.Unity.Haptics.asmdef"
                ).read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                },
            )
            self.assertEqual(
                inspector.find_assembly_names(output),
                [
                    "UnityArchitect.Systems.Haptics",
                    "UnityArchitect.Platforms.Unity.Haptics",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IHapticsService.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityHapticsServiceCollectionExtensions.cs"
                ).exists()
            )
            self.assertEqual(unity_asmdef["includePlatforms"], [])
            self.assertEqual(requirements["moduleId"], "module.haptics")
            self.assertEqual(
                requirements["packages"][0]["packageName"],
                "com.cysharp.unitask",
            )
            self.assertEqual(
                requirements["packages"][0]["recommendedVersion"], "2.5.11"
            )
            self.assertFalse((output / "Editor").exists())

    def test_quality_export_contains_runtime_editor_and_unitask_requirement(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_quality_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.quality"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )
            unity_asmdef = json.loads(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityArchitect.Platforms.Unity.Quality.asmdef"
                ).read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Quality",
                    "UnityArchitect.Platforms.Unity.Quality.Editor",
                    "UnityArchitect.Systems.Quality",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IQualityService.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityQualityServiceCollectionExtensions.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Editor" / "QualityConfigEditor.cs").exists()
            )
            self.assertEqual(unity_asmdef["includePlatforms"], [])
            self.assertEqual(requirements["moduleId"], "module.quality")
            self.assertEqual(
                requirements["packages"][0]["packageName"],
                "com.cysharp.unitask",
            )
            self.assertEqual(
                requirements["packages"][0]["recommendedVersion"], "2.5.11"
            )

    def test_audio_export_contains_split_options_editor_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_audio_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.audio"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.resource": "0.1.0-beta.1",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                    "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                    "com.unity.addressables": "2.9.1",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Audio",
                    "UnityArchitect.Platforms.Unity.Audio.Editor",
                    "UnityArchitect.Systems.Audio",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "MusicPlayOptions.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "SfxPlayOptions.cs").exists()
            )
            self.assertFalse(
                (output / "Runtime" / "Domain" / "AudioPlayOptions.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "AudioManagerWindow.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "AudioAddressPropertyDrawer.cs").exists()
            )
            self.assertEqual(requirements["moduleId"], "module.audio")
            self.assertEqual(
                sorted(item["packageName"] for item in requirements["packages"]),
                ["com.cysharp.unitask", "com.unity.addressables"],
            )

    def test_network_export_contains_config_editor_and_no_external_requirements(
        self,
    ):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_network_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.network"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                    "com.unityarchitect.threading": "0.1.0-beta.1",
                    "com.unity.modules.unitywebrequest": "1.0.0",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Network",
                    "UnityArchitect.Platforms.Unity.Network.Editor",
                    "UnityArchitect.Systems.Network",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IConnectivityMonitor.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityWebRequestConnectivityProbe.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityConnectivityMonitor.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityNetworkConfig.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "UnityNetworkConfigEditor.cs").exists()
            )
            self.assertFalse((output / "package-requirements.json").exists())

    def test_privacy_export_contains_only_base_contracts_and_no_external_requirements(
        self,
    ):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_privacy_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.privacy"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {"com.unityarchitect.core": "0.1.0-beta.7"},
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Privacy",
                    "UnityArchitect.Platforms.Unity.Privacy.Editor",
                    "UnityArchitect.Systems.Privacy",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IPrivacyConsentService.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "PrivacyConsentCatalog.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "CompositePrivacyConsentProviderFactoryAsset.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityPrivacyModule.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "PrivacyManagerWindow.cs").exists()
            )
            self.assertFalse((output / "Providers").exists())
            self.assertFalse((output / "package-requirements.json").exists())

    def test_advertising_export_contains_runtime_editor_and_no_provider_requirements(
        self,
    ):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_advertising_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.advertising"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Advertising",
                    "UnityArchitect.Platforms.Unity.Advertising.Editor",
                    "UnityArchitect.Systems.Advertising",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Domain" / "IAdvertisingService.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Domain"
                    / "AdvertisingFormatDescriptor.cs"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Domain"
                    / "AdvertisingNativeOverlay.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "AdvertisingCatalog.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityAdvertisingModule.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "SimulationAdvertisingProviderFactoryAsset.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "NativeAdAsset.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "SimulationNativeAdAsset.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "AdvertisingAdMetadata.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "BannerAdAsset.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "SimulationBannerAdAsset.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityAdvertisingScope.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityAdvertisingView.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "UnityAdvertisingNativeView.cs"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "AdvertisingSimulationView.cs"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "Prefabs"
                    / "AdvertisingSimulationNative.prefab"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "Views"
                    / "AdvertisingSimulationNative.uxml"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "AdvertisingSimulationView.cs.meta"
                ).exists()
            )
            self.assertTrue(
                (output / "Editor" / "AdvertisingCatalogEditor.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "AdvertisingManagerWindow.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "AdvertisingPlacementAssetEditor.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "AdvertisingCatalogEditorUtility.cs").exists()
            )
            self.assertFalse(
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "AdvertisingSimulationView.cs"
                ).exists()
            )
            self.assertFalse(
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "AdvertisingSimulationView.cs.meta"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "Prefabs"
                    / "AdvertisingSimulationBanner.prefab"
                ).exists()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "Prefabs"
                    / "AdvertisingSimulationBanner.prefab.meta"
                ).exists()
            )
            self.assertIn(
                "guid: advertising-simulation-view-guid",
                (
                    output
                    / "Editor"
                    / "Simulation"
                    / "Prefabs"
                    / "AdvertisingSimulationBanner.prefab"
                ).read_text(encoding="utf-8"),
            )
            self.assertFalse(
                (
                    output
                    / "Runtime"
                    / "Unity"
                    / "AdvertisingRemovalPackageAsset.cs"
                ).exists()
            )
            self.assertFalse((output / "Providers").exists())
            self.assertFalse((output / "package-requirements.json").exists())
            self.assertNotIn("com.unityarchitect.privacy", manifest["dependencies"])

    def test_localization_export_contains_manager_csv_google_and_no_external_requirements(
        self,
    ):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_localization_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.localization"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unity.modules.unitywebrequest": "1.0.0",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Localization",
                    "UnityArchitect.Platforms.Unity.Localization.Editor",
                    "UnityArchitect.Systems.Localization",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "LocalizationConfig.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityLocalizationModule.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "LocalizationManagerWindow.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "LocalizationCsvUtility.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "GoogleCloudTranslationClient.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "LocalizationFontCoverageProfile.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "LocalizationFontCoverageUtility.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Editor"
                    / "LocalizationFontCoverageBuildValidator.cs"
                ).exists()
            )
            self.assertFalse((output / "package-requirements.json").exists())

    def test_uinavigation_export_contains_runtime_editor_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_uinavigation_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.ui-navigation"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unityarchitect.scene": "0.1.0-beta.3",
                    "com.unityarchitect.resource": "0.1.0-beta.1",
                    "com.unity.addressables": "2.9.1",
                    "com.unity.ugui": "2.0.0",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.UINavigation",
                    "UnityArchitect.Platforms.Unity.UINavigation.Editor",
                    "UnityArchitect.Systems.UINavigation",
                ],
            )
            self.assertEqual(
                sorted(item["packageName"] for item in requirements["packages"]),
                [
                    "com.cysharp.unitask",
                    "com.unity.addressables",
                    "com.unity.ugui",
                ],
            )
            self.assertTrue(
                (output / "Runtime" / "Unity" / "UnityUINavigationInstaller.cs").exists()
            )
            self.assertTrue(
                (output / "Editor" / "UINavigationCatalogEditor.cs").exists()
            )

    def test_transition_export_contains_runtime_editor_and_requirements(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_transition_config(root)
            result = exporter.export_package(root, config)
            output = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.transition"
            )
            manifest = json.loads((output / "package.json").read_text(encoding="utf-8"))
            requirements = json.loads(
                (output / "package-requirements.json").read_text(encoding="utf-8")
            )

            self.assertTrue(result["verified"])
            self.assertEqual(manifest["version"], "0.1.0-beta.3")
            self.assertEqual(
                manifest["dependencies"],
                {
                    "com.unityarchitect.core": "0.1.0-beta.7",
                    "com.unity.ugui": "2.0.0",
                },
            )
            self.assertEqual(
                sorted(inspector.find_assembly_names(output)),
                [
                    "UnityArchitect.Platforms.Unity.Transition",
                    "UnityArchitect.Platforms.Unity.Transition.Editor",
                ],
            )
            self.assertEqual(
                [item["packageName"] for item in requirements["packages"]],
                ["com.cysharp.unitask"],
            )
            self.assertTrue(
                (output / "Runtime" / "UnityTransitionSetup.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "UnityTransitionVisual.cs").exists()
            )
            self.assertTrue(
                (output / "Runtime" / "UnityTransitionInputBlocker.cs").exists()
            )
            self.assertTrue(
                (
                    output
                    / "Runtime"
                    / "UnityCanvasGroupFadeTransitionVisual.cs"
                ).exists()
            )
            self.assertTrue(
                (output / "Editor" / "UnityTransitionSetupEditor.cs").exists()
            )

    def test_consumer_inspector_requires_a_runtime_assembly(self):
        with tempfile.TemporaryDirectory() as temporary:
            package_root = Path(temporary)
            editor = package_root / "Editor"
            editor.mkdir()
            (editor / "Only.Editor.asmdef").write_text(
                json.dumps({"name": "Only.Editor"}),
                encoding="utf-8",
            )

            with self.assertRaisesRegex(
                inspector.InspectionError,
                "Expected at least one runtime asmdef",
            ):
                inspector.find_assembly_names(package_root)

    def test_editor_assembly_check_accepts_runtime_only_package(self):
        with tempfile.TemporaryDirectory() as temporary:
            assembly_root = Path(temporary)
            runtime_path = assembly_root / "Runtime.dll"
            editor_path = assembly_root / "Runtime.Editor.dll"

            self.assertTrue(
                inspector.are_editor_assemblies_compiled(
                    ["Runtime"],
                    [runtime_path],
                )
            )
            self.assertFalse(
                inspector.are_editor_assemblies_compiled(
                    ["Runtime", "Runtime.Editor"],
                    [runtime_path, editor_path],
                )
            )

            editor_path.write_bytes(b"fixture")
            self.assertTrue(
                inspector.are_editor_assemblies_compiled(
                    ["Runtime", "Runtime.Editor"],
                    [runtime_path, editor_path],
                )
            )

    def test_verify_rejects_modified_output(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            exporter.export_package(root, config)
            output = root / "Build" / "UnityArchitectPackages" / "com.unityarchitect.core"
            (output / "Runtime" / "Example.cs").write_text("changed\n", encoding="utf-8")
            with self.assertRaises(exporter.ExportError):
                exporter.verify_package(root, config)

    def test_beta_bump_requires_expected_current_version(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            with self.assertRaises(exporter.ExportError):
                exporter.bump_beta(root, config, "0.1.0-beta.9")
            self.assertEqual(json.loads(config.read_text())["version"], "0.1.0-beta.1")
            result = exporter.bump_beta(root, config, "0.1.0-beta.1")
            self.assertEqual(result["version"], "0.1.0-beta.2")
            self.assertEqual(json.loads(config.read_text())["version"], "0.1.0-beta.2")

    def test_consumer_inspection_is_healthy_for_resolved_local_package(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            config = self.create_repository(root)
            exporter.export_package(root, config)
            consumer = root / "Consumer"
            (consumer / "Assets").mkdir(parents=True)
            (consumer / "Packages").mkdir()
            (consumer / "ProjectSettings").mkdir()
            (consumer / "Library" / "ScriptAssemblies").mkdir(parents=True)
            package_path = root / "Build" / "UnityArchitectPackages" / "com.unityarchitect.core"
            reference = f"file:{package_path.as_posix()}"
            (consumer / "Packages" / "manifest.json").write_text(
                json.dumps({"dependencies": {"com.unityarchitect.core": reference}}),
                encoding="utf-8",
            )
            (consumer / "Packages" / "packages-lock.json").write_text(
                json.dumps(
                    {
                        "dependencies": {
                            "com.unityarchitect.core": {
                                "version": reference,
                                "depth": 0,
                                "source": "local",
                                "dependencies": {},
                            }
                        }
                    }
                ),
                encoding="utf-8",
            )
            (consumer / "ProjectSettings" / "ProjectVersion.txt").write_text(
                "m_EditorVersion: 6000.3.10f1\n", encoding="utf-8"
            )
            (consumer / "Library" / "ScriptAssemblies" / "UnityArchitect.Core.dll").write_bytes(b"fixture")
            (
                consumer
                / "Library"
                / "ScriptAssemblies"
                / "UnityArchitect.Core.AgentInstructions.Editor.dll"
            ).write_bytes(b"fixture")
            (
                consumer
                / "Library"
                / "ScriptAssemblies"
                / "UnityArchitect.PackageManagement.Editor.dll"
            ).write_bytes(b"fixture")
            result = inspector.inspect_consumer(consumer, config)
            self.assertTrue(result["healthy"])
            self.assertTrue(result["checks"]["compiledAssembliesExist"])
            self.assertTrue(result["checks"]["compiledAssembliesFresh"])
            self.assertTrue(result["checks"]["editorAssembliesCompiled"])

            editor_source = (
                package_path / "Editor" / "AgentInstructions" / "Installer.cs"
            )
            editor_source.write_text(
                "internal static class Installer { public const int V = 2; }\n",
                encoding="utf-8",
            )
            stale_assembly_result = inspector.inspect_consumer(consumer, config)
            self.assertFalse(
                stale_assembly_result["checks"]["compiledAssembliesFresh"]
            )

    def test_consumer_dependency_matches_pinned_git_release_tag(self):
        resolved_hash = "a" * 40
        reference = (
            "https://github.com/Cysharp/UniTask.git?"
            "path=src/UniTask/Assets/Plugins/UniTask"
        )
        tagged_reference = f"{reference}#2.5.11"
        status = inspector.inspect_consumer_dependency(
            "com.cysharp.unitask",
            tagged_reference,
            {"com.cysharp.unitask": tagged_reference},
            {
                "com.cysharp.unitask": {
                    "version": reference,
                    "source": "git",
                    "hash": resolved_hash,
                }
            },
        )

        self.assertTrue(status["matches"])
        self.assertEqual(status["actual"], tagged_reference)
        self.assertEqual(status["actualHash"], resolved_hash)

        wrong_tag = inspector.inspect_consumer_dependency(
            "com.cysharp.unitask",
            tagged_reference,
            {"com.cysharp.unitask": f"{reference}#2.5.10"},
            {
                "com.cysharp.unitask": {
                    "version": reference,
                    "source": "git",
                    "hash": resolved_hash,
                }
            },
        )
        self.assertFalse(wrong_tag["matches"])

    def test_bootstrap_export_and_consumer_dependency_inspection(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            self.create_repository(root)
            config = self.create_bootstrap_config(root)
            exporter.export_package(root, config)
            package_path = (
                root
                / "Build"
                / "UnityArchitectPackages"
                / "com.unityarchitect.platforms.unity.bootstrap"
            )
            manifest = json.loads((package_path / "package.json").read_text())
            self.assertEqual(
                manifest["dependencies"],
                {"com.unityarchitect.core": "0.1.0-beta.1"},
            )
            self.assertFalse((package_path / "AGENTS.md").exists())
            self.assertEqual(
                (package_path / "package-requirements.json").read_text(encoding="utf-8"),
                (
                    root
                    / "Assets"
                    / "UnityArchitect"
                    / "Core"
                    / "Runtime"
                    / "Unity"
                    / "package-requirements.json"
                ).read_text(encoding="utf-8"),
            )
            self.assertFalse(
                (package_path / "Runtime" / "package-requirements.json").exists()
            )
            self.assertFalse(
                (package_path / "Runtime" / "package-requirements.json.meta").exists()
            )
            self.assertIn(
                "TextScriptImporter:",
                (package_path / "package-requirements.json.meta").read_text(
                    encoding="utf-8"
                ),
            )

            consumer = root / "Consumer"
            (consumer / "Assets").mkdir(parents=True)
            (consumer / "Packages").mkdir()
            (consumer / "ProjectSettings").mkdir()
            (consumer / "Library" / "ScriptAssemblies").mkdir(parents=True)
            reference = f"file:{package_path.as_posix()}"
            consumer_manifest = {
                "dependencies": {
                    "com.unityarchitect.platforms.unity.bootstrap": reference,
                    "com.unityarchitect.core": "file:core",
                    "com.cysharp.unitask": "git-url",
                }
            }
            (consumer / "Packages" / "manifest.json").write_text(
                json.dumps(consumer_manifest), encoding="utf-8"
            )
            (consumer / "Packages" / "packages-lock.json").write_text(
                json.dumps(
                    {
                        "dependencies": {
                            "com.unityarchitect.platforms.unity.bootstrap": {
                                "version": reference,
                                "depth": 0,
                                "source": "local",
                                "dependencies": {
                                    "com.unityarchitect.core": "0.1.0-beta.1"
                                },
                            }
                        }
                    }
                ),
                encoding="utf-8",
            )
            (consumer / "ProjectSettings" / "ProjectVersion.txt").write_text(
                "m_EditorVersion: 6000.3.10f1\n", encoding="utf-8"
            )
            for assembly_name in (
                "UnityArchitect.Platforms.Unity.Bootstrap",
                "UnityArchitect.Platforms.Unity.Bootstrap.Editor",
            ):
                (consumer / "Library" / "ScriptAssemblies" / f"{assembly_name}.dll").write_bytes(
                    b"fixture"
                )

            result = inspector.inspect_consumer(consumer, config)
            self.assertTrue(result["healthy"])
            self.assertTrue(result["checks"]["consumerDependenciesMatch"])

            consumer_manifest["dependencies"].pop("com.cysharp.unitask")
            (consumer / "Packages" / "manifest.json").write_text(
                json.dumps(consumer_manifest), encoding="utf-8"
            )
            missing_dependency = inspector.inspect_consumer(consumer, config)
            self.assertFalse(missing_dependency["healthy"])
            self.assertFalse(
                missing_dependency["checks"]["consumerDependenciesMatch"]
            )

    def test_advertising_provider_package_definitions_are_sdk_gated(self):
        repository_root = Path(__file__).resolve().parents[3]
        package_directory = (
            repository_root / "Tools" / "UnityArchitect.Packaging" / "packages"
        )

        expected = {
            "advertising-applovin-max.json": (
                "com.unityarchitect.advertising.applovin-max",
                "0.1.0-beta.18",
            ),
            "advertising-admob.json": (
                "com.unityarchitect.advertising.admob",
                "0.1.0-beta.11",
            ),
        }

        for file_name, identity in expected.items():
            config_path = package_directory / file_name
            definition = exporter.read_json(config_path)
            validated = exporter.validate_definition(
                repository_root,
                config_path,
                definition,
            )
            self.assertEqual(validated["name"], identity[0])
            self.assertEqual(validated["version"], identity[1])

        self.assertFalse(
            (package_directory / "integration-applovin-max.json").exists()
        )
        self.assertFalse(
            (package_directory / "edm4u-dependency.json").exists()
        )

        max_package = exporter.read_json(
            package_directory / "advertising-applovin-max.json"
        )
        self.assertEqual(
            max_package["dependencies"],
            {
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.advertising": "0.1.0-beta.25",
            },
        )
        self.assertEqual(
            [mapping["targetDirectory"] for mapping in max_package["contentMappings"]],
            [
                "Runtime/SDK",
                "Runtime/Advertising",
                "Editor/Advertising",
                "Tests/Editor",
            ],
        )

        max_requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Providers/MAX/package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(
            [registry["url"] for registry in max_requirements["scopedRegistries"]],
            [
                "https://unity.packages.applovin.com",
            ],
        )
        self.assertEqual(
            [package["packageName"] for package in max_requirements["packages"]],
            [
                "com.cysharp.unitask",
                "com.google.external-dependency-manager",
                "com.applovin.mediation.ads",
            ],
        )
        self.assertEqual(
            max_requirements["packages"][1]["installIdentifier"],
            "https://github.com/googlesamples/unity-jar-resolver.git?path=upm",
        )
        self.assertEqual(
            max_requirements["packages"][1]["recommendedVersion"],
            "1.2.188",
        )
        self.assertEqual(
            max_requirements["packages"][1]["source"],
            "Git",
        )
        self.assertEqual(
            max_requirements["packages"][2]["installIdentifier"],
            "com.applovin.mediation.ads@8.6.4",
        )

        max_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Providers/MAX/Runtime"
                / "UnityArchitect.Platforms.Unity.Advertising.MAX.asmdef"
            ).read_text(encoding="utf-8")
        )
        admob_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Providers/AdMob/Runtime"
                / "UnityArchitect.Platforms.Unity.Advertising.AdMob.asmdef"
            ).read_text(encoding="utf-8")
        )
        self.assertIn(
            "UNITYARCHITECT_APPLOVIN_MAX",
            max_asmdef["defineConstraints"],
        )
        self.assertIn(
            "UNITYARCHITECT_UNITASK",
            max_asmdef["defineConstraints"],
        )
        self.assertIn("GoogleMobileAds", admob_asmdef["references"])
        self.assertNotIn("GoogleMobileAds.Api", admob_asmdef["references"])
        max_editor_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Providers/MAX/Editor"
                / "UnityArchitect.Platforms.Unity.Advertising.MAX.Editor.asmdef"
            ).read_text(encoding="utf-8")
        )
        self.assertIn(
            "UnityArchitect.Platforms.Unity.Advertising.MAX",
            max_editor_asmdef["references"],
        )
        advertising_editor_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Editor"
                / "UnityArchitect.Platforms.Unity.Advertising.Editor.asmdef"
            ).read_text(encoding="utf-8")
        )
        self.assertNotIn(
            "UnityArchitect.Platforms.Unity.Privacy",
            advertising_editor_asmdef["references"],
        )
        self.assertEqual(
            admob_asmdef["defineConstraints"],
            ["UNITYARCHITECT_ADMOB"],
        )

        admob_package = exporter.read_json(
            package_directory / "advertising-admob.json"
        )
        self.assertEqual(
            admob_package["dependencies"],
            {
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.advertising": "0.1.0-beta.25",
            },
        )
        self.assertEqual(
            [
                mapping["targetDirectory"]
                for mapping in admob_package["contentMappings"]
            ],
            [
                "Runtime",
                "Editor",
                "Tests/Editor",
            ],
        )
        admob_editor_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Providers/AdMob/Editor"
                / "UnityArchitect.Platforms.Unity.Advertising.AdMob.Editor.asmdef"
            ).read_text(encoding="utf-8")
        )
        self.assertIn(
            "UnityArchitect.Platforms.Unity.Advertising.AdMob",
            admob_editor_asmdef["references"],
        )
        self.assertIn(
            "UnityArchitect.Platforms.Unity.Advertising.Editor",
            admob_editor_asmdef["references"],
        )

        admob_requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Advertising/Providers/AdMob/package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(
            admob_requirements["packages"][1]["recommendedVersion"],
            "11.3.0",
        )
        self.assertEqual(
            admob_requirements["packages"][1]["installIdentifier"],
            "com.google.ads.mobile@11.3.0",
        )
        self.assertEqual(
            admob_requirements["scopedRegistries"][0]["scopes"],
            ["com.google.ads.mobile"],
        )
        self.assertEqual(
            admob_requirements["packages"][0]["installIdentifier"],
            "https://github.com/googlesamples/unity-jar-resolver.git?path=upm",
        )
        self.assertEqual(
            admob_requirements["packages"][0],
            max_requirements["packages"][1],
        )

        for requirement_path in (
            repository_root
            / "Assets/UnityArchitect/Modules/Advertising/Providers/MAX/package-requirements.json",
            repository_root
            / "Assets/UnityArchitect/Modules/Advertising/Providers/AdMob/package-requirements.json",
        ):
            requirement = json.loads(requirement_path.read_text(encoding="utf-8"))
            self.assertEqual(requirement["schemaVersion"], 2)
            self.assertTrue(requirement["scopedRegistries"])

    def test_analytics_firebase_package_boundaries_and_sdk_gates(self):
        repository_root = Path(__file__).resolve().parents[3]
        package_directory = (
            repository_root / "Tools" / "UnityArchitect.Packaging" / "packages"
        )
        expected = {
            "analytics.json": (
                "com.unityarchitect.analytics",
                "0.1.0-beta.4",
            ),
            "firebase-integration.json": (
                "com.unityarchitect.integration.firebase",
                "0.1.0-beta.6",
            ),
            "analytics-firebase.json": (
                "com.unityarchitect.analytics.firebase",
                "0.1.0-beta.8",
            ),
        }

        for file_name, identity in expected.items():
            config_path = package_directory / file_name
            definition = exporter.read_json(config_path)
            validated = exporter.validate_definition(
                repository_root,
                config_path,
                definition,
            )
            self.assertEqual(validated["name"], identity[0])
            self.assertEqual(validated["version"], identity[1])

        analytics = exporter.read_json(package_directory / "analytics.json")
        self.assertEqual(
            analytics["dependencies"],
            {
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.core": "0.1.0-beta.11",
                "com.unityarchitect.lifecycle": "0.1.0-beta.1",
                "com.unityarchitect.events": "0.1.0-beta.3",
            },
        )
        self.assertEqual(
            [
                mapping["targetDirectory"]
                for mapping in analytics["contentMappings"]
            ],
            ["Runtime/Domain", "Runtime/Unity", "Tests/Editor"],
        )

        integration = exporter.read_json(
            package_directory / "firebase-integration.json"
        )
        self.assertEqual(
            integration["dependencies"],
            {"com.unityarchitect.core": "0.1.0-beta.7"},
        )
        integration_requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Providers/Firebase/package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(
            [
                package["packageName"]
                for package in integration_requirements["packages"]
            ],
            [
                "com.cysharp.unitask",
                "com.google.external-dependency-manager",
                "com.google.firebase.app",
            ],
        )
        self.assertEqual(integration_requirements["schemaVersion"], 2)
        self.assertEqual(integration_requirements["scopedRegistries"], [])
        self.assertEqual(
            integration_requirements["packages"][1]["installIdentifier"],
            "https://github.com/googlesamples/unity-jar-resolver.git?path=upm",
        )
        self.assertEqual(
            integration_requirements["packages"][1]["recommendedVersion"],
            "1.2.188",
        )
        self.assertEqual(
            integration_requirements["packages"][1]["source"],
            "Git",
        )

        remote_config_requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/RemoteConfig/Providers/Firebase"
                / "package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(
            [
                package["packageName"]
                for package in remote_config_requirements["packages"]
            ],
            ["com.google.firebase.remote-config"],
        )

        adapter = exporter.read_json(
            package_directory / "analytics-firebase.json"
        )
        self.assertEqual(
            adapter["dependencies"],
            {
                "com.unityarchitect.analytics": "0.1.0-beta.3",
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.integration.firebase": "0.1.0-beta.5",
            },
        )
        adapter_requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Analytics/Providers/Firebase"
                / "package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(
            [
                package["packageName"]
                for package in adapter_requirements["packages"]
            ],
            ["com.google.firebase.analytics"],
        )

        integration_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Providers/Firebase/Runtime"
                / "UnityArchitect.Platforms.Unity.FirebaseIntegration.asmdef"
            ).read_text(encoding="utf-8")
        )
        adapter_runtime_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Analytics/Providers/Firebase/Runtime"
                / "UnityArchitect.Platforms.Unity.Analytics.Firebase.asmdef"
            ).read_text(encoding="utf-8")
        )
        adapter_editor_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/Analytics/Providers/Firebase/Editor"
                / "UnityArchitect.Platforms.Unity.Analytics.Firebase.Editor.asmdef"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(
            integration_asmdef["defineConstraints"],
            ["UNITYARCHITECT_FIREBASE_APP", "UNITYARCHITECT_UNITASK"],
        )
        expected_adapter_constraints = [
            "UNITYARCHITECT_FIREBASE_ANALYTICS",
            "UNITYARCHITECT_FIREBASE_APP",
            "UNITYARCHITECT_UNITASK",
        ]
        self.assertEqual(
            adapter_runtime_asmdef["defineConstraints"],
            expected_adapter_constraints,
        )
        self.assertEqual(
            adapter_editor_asmdef["defineConstraints"],
            expected_adapter_constraints,
        )

        provider_source = (
            repository_root
            / "Assets/UnityArchitect/Modules/Analytics/Providers/Firebase/Runtime"
            / "FirebaseAnalyticsProvider.cs"
        ).read_text(encoding="utf-8")
        self.assertIn(
            "FirebaseAnalytics.SetAnalyticsCollectionEnabled(false)",
            provider_source,
        )
        self.assertIn(
            "FirebaseAnalytics.SetAnalyticsCollectionEnabled(enabled)",
            provider_source,
        )
        self.assertNotIn(
            "FirebaseAnalytics.SetConsent",
            provider_source,
        )

    def test_remote_config_package_boundaries_and_sdk_gates(self):
        repository_root = Path(__file__).resolve().parents[3]
        package_directory = (
            repository_root / "Tools" / "UnityArchitect.Packaging" / "packages"
        )

        base_path = package_directory / "remote-config.json"
        base = exporter.validate_definition(
            repository_root,
            base_path,
            exporter.read_json(base_path),
        )
        self.assertEqual(base["name"], "com.unityarchitect.remote-config")
        self.assertEqual(base["version"], "0.1.0-beta.3")
        self.assertEqual(
            base["dependencies"],
            {
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.core": "0.1.0-beta.14",
                "com.unityarchitect.save": "0.1.0-beta.1",
                "com.unityarchitect.threading": "0.1.0-beta.2",
                "com.unityarchitect.events": "0.1.0-beta.3",
                "com.unity.nuget.newtonsoft-json": "3.2.2",
            },
        )
        self.assertEqual(
            [
                mapping["targetDirectory"]
                for mapping in base["contentMappings"]
            ],
            ["Runtime/Domain", "Runtime/Unity", "Editor", "Tests/Editor"],
        )

        adapter_path = package_directory / "remote-config-firebase.json"
        adapter = exporter.validate_definition(
            repository_root,
            adapter_path,
            exporter.read_json(adapter_path),
        )
        self.assertEqual(
            adapter["name"],
            "com.unityarchitect.remote-config.firebase",
        )
        self.assertEqual(adapter["version"], "0.1.0-beta.3")
        self.assertEqual(
            adapter["dependencies"],
            {
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.remote-config": "0.1.0-beta.2",
                "com.unityarchitect.integration.firebase": "0.1.0-beta.5",
            },
        )
        self.assertEqual(
            [
                mapping["targetDirectory"]
                for mapping in adapter["contentMappings"]
            ],
            ["Runtime", "Editor", "Tests/Editor"],
        )

        requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/RemoteConfig/Providers/Firebase"
                / "package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(requirements["schemaVersion"], 2)
        self.assertEqual(requirements["scopedRegistries"], [])
        self.assertEqual(
            [package["packageName"] for package in requirements["packages"]],
            ["com.google.firebase.remote-config"],
        )

        expected_constraints = [
            "UNITYARCHITECT_FIREBASE_REMOTE_CONFIG",
            "UNITYARCHITECT_FIREBASE_APP",
            "UNITYARCHITECT_UNITASK",
        ]
        asmdef_paths = [
            repository_root
            / "Assets/UnityArchitect/Modules/RemoteConfig/Providers/Firebase"
            / "Runtime/UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.asmdef",
            repository_root
            / "Assets/UnityArchitect/Modules/RemoteConfig/Providers/Firebase"
            / "Editor/UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Editor.asmdef",
            repository_root
            / "Assets/UnityArchitect/Modules/RemoteConfig/Providers/Firebase"
            / "Tests/Editor/UnityArchitect.RemoteConfig.Firebase.Tests.asmdef",
        ]
        for asmdef_path in asmdef_paths:
            asmdef = json.loads(asmdef_path.read_text(encoding="utf-8"))
            self.assertEqual(asmdef["defineConstraints"], expected_constraints)
            self.assertEqual(
                [definition["name"] for definition in asmdef["versionDefines"]],
                [
                    "com.google.firebase.remote-config",
                    "com.google.firebase.app",
                    "com.cysharp.unitask",
                ],
            )

        validator_source = (
            repository_root
            / "Assets/UnityArchitect/Modules/RemoteConfig/Providers/Firebase"
            / "Editor/FirebaseRemoteConfigBuildValidator.cs"
        ).read_text(encoding="utf-8")
        self.assertIn('"t:RemoteConfigConfig"', validator_source)
        self.assertNotIn(
            '"t:FirebaseRemoteConfigSourceAsset"',
            validator_source,
        )

        manager_source = "\n".join(
            path.read_text(encoding="utf-8")
            for path in sorted(
                (
                    repository_root
                    / "Assets/UnityArchitect/Modules/RemoteConfig/Editor"
                ).glob("RemoteConfigManagerWindow*.cs")
            )
        )
        self.assertIn(
            "TypeCache.GetTypesDerivedFrom<",
            manager_source,
        )
        self.assertIn("CreateProvider(providerType)", manager_source)

    def test_iap_package_boundaries_and_requirements(self):
        repository_root = Path(__file__).resolve().parents[3]
        config_path = (
            repository_root
            / "Tools/UnityArchitect.Packaging/packages/iap.json"
        )
        package = exporter.validate_definition(
            repository_root,
            config_path,
            exporter.read_json(config_path),
        )

        self.assertEqual(package["name"], "com.unityarchitect.iap")
        self.assertEqual(package["version"], "0.1.0-beta.7")
        self.assertEqual(
            package["dependencies"],
            {
                "com.unityarchitect.core": "0.1.0-beta.14",
                "com.unityarchitect.editor-ui": "0.1.0-beta.1",
                "com.unityarchitect.threading": "0.1.0-beta.2",
                "com.unity.purchasing": "5.4.2",
            },
        )
        self.assertEqual(package["consumerDependencies"], {})
        self.assertEqual(
            [
                mapping["targetDirectory"]
                for mapping in package["contentMappings"]
            ],
            ["Runtime/Domain", "Runtime/Unity", "Editor", "Tests/Editor"],
        )

        requirements = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/IAP/package-requirements.json"
            ).read_text(encoding="utf-8")
        )
        self.assertEqual(requirements["schemaVersion"], 2)
        self.assertEqual(requirements["scopedRegistries"], [])
        self.assertEqual(
            [item["packageName"] for item in requirements["packages"]],
            ["com.unity.purchasing"],
        )

        runtime_asmdef = json.loads(
            (
                repository_root
                / "Assets/UnityArchitect/Modules/IAP/Runtime/Unity"
                / "UnityArchitect.Platforms.Unity.IAP.asmdef"
            ).read_text(encoding="utf-8")
        )
        self.assertIn(
            "UnityArchitect.Systems.Threading",
            runtime_asmdef["references"],
        )
        self.assertNotIn("UniTask", runtime_asmdef["references"])

        reference_source = (
            repository_root
            / "Assets/UnityArchitect/Modules/IAP/Runtime/Unity"
            / "IAPProductReference.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("struct IAPProductReference", reference_source)
        extensions_source = (
            repository_root
            / "Assets/UnityArchitect/Modules/IAP/Runtime/Unity"
            / "IAPServiceProductReferenceExtensions.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("this IIAPService service", extensions_source)


class PackageCatalogTests(unittest.TestCase):
    @staticmethod
    def create_package(
        name: str,
        version: str = "0.1.0-beta.2",
        dependencies: dict[str, str] | None = None,
        output: str | None = None,
    ) -> dict[str, object]:
        return {
            "name": name,
            "version": version,
            "unity": "6000.3",
            "outputDirectory": output or f"Build/UnityArchitectPackages/{name}",
            "dependencies": dependencies or {},
            "configPath": f"packages/{name}.json",
        }

    @staticmethod
    def create_policy() -> dict[str, object]:
        return {
            "packageNamePrefix": "com.unityarchitect.",
            "unity": "6000.3",
            "internalDependencyVersionPolicy": "minimum-compatible",
            "pendingPackages": [],
        }

    def test_current_repository_catalog_is_valid(self):
        repository_root = Path(__file__).resolve().parents[3]
        report = catalog_validator.validate_catalog(
            repository_root,
            repository_root / "Tools/UnityArchitect.Packaging/packages",
            repository_root / "Tools/UnityArchitect.Packaging/catalog-policy.json",
        )

        self.assertEqual(report["status"], "valid")
        packages = repository_root / "Tools/UnityArchitect.Packaging/packages"
        policy = json.loads((repository_root / "Tools/UnityArchitect.Packaging/catalog-policy.json").read_text(encoding="utf-8"))
        self.assertEqual(report["summary"]["packageDefinitions"], len(list(packages.glob("*.json"))))
        self.assertEqual(report["summary"]["dependencyCycles"], 0)
        self.assertEqual(report["summary"]["pendingPackages"], len(policy["pendingPackages"]))
        self.assertEqual(report["summary"]["errors"], 0)

    def test_duplicate_identity_and_output_are_rejected(self):
        packages = [
            self.create_package("com.unityarchitect.core"),
            self.create_package("com.unityarchitect.core"),
        ]

        report = catalog_validator.validate_catalog_relationships(
            packages,
            self.create_policy(),
        )

        self.assertEqual(report["status"], "invalid")
        self.assertTrue(
            any("Duplicate package name" in error for error in report["errors"])
        )
        self.assertTrue(
            any("Duplicate output directory" in error for error in report["errors"])
        )

    def test_unknown_internal_dependency_is_rejected(self):
        package = self.create_package(
            "com.unityarchitect.gameflow",
            dependencies={"com.unityarchitect.missing": "0.1.0-beta.1"},
        )

        report = catalog_validator.validate_catalog_relationships(
            [package],
            self.create_policy(),
        )

        self.assertEqual(report["status"], "invalid")
        self.assertTrue(
            any("unknown internal package" in error for error in report["errors"])
        )

    def test_dependency_cycle_is_rejected(self):
        packages = [
            self.create_package(
                "com.unityarchitect.core",
                dependencies={"com.unityarchitect.scene": "0.1.0-beta.2"},
            ),
            self.create_package(
                "com.unityarchitect.scene",
                dependencies={"com.unityarchitect.core": "0.1.0-beta.2"},
            ),
        ]

        report = catalog_validator.validate_catalog_relationships(
            packages,
            self.create_policy(),
        )

        self.assertEqual(report["status"], "invalid")
        self.assertEqual(report["summary"]["dependencyCycles"], 1)

    def test_minimum_version_is_allowed_but_future_version_is_rejected(self):
        core = self.create_package(
            "com.unityarchitect.core",
            version="0.1.0-beta.14",
        )
        compatible = self.create_package(
            "com.unityarchitect.scene",
            dependencies={"com.unityarchitect.core": "0.1.0-beta.7"},
        )
        future = self.create_package(
            "com.unityarchitect.gameflow",
            dependencies={"com.unityarchitect.core": "0.1.0-beta.15"},
        )

        compatible_report = catalog_validator.validate_catalog_relationships(
            [core, compatible],
            self.create_policy(),
        )
        future_report = catalog_validator.validate_catalog_relationships(
            [core, future],
            self.create_policy(),
        )

        self.assertEqual(compatible_report["status"], "valid")
        self.assertEqual(
            compatible_report["summary"]["minimumCompatibleInternalDependencies"],
            1,
        )
        self.assertEqual(future_report["status"], "invalid")
        self.assertTrue(
            any(
                "newer than catalog version" in error
                for error in future_report["errors"]
            )
        )


if __name__ == "__main__":
    unittest.main()
