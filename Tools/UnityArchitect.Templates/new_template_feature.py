#!/usr/bin/env python3
"""Create the skeleton of a game template feature: assembly, installer, feature set and test.

Prints what it would write; pass --apply to write. Run it on a new template branch, then open Unity.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
import uuid
from pathlib import Path

sys.dont_write_bytecode = True
REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
FEATURES = 'Assets/Game'
SHELL = 'Shell'
FIRST_SCENE = 'Gameplay'
TEST_ASSEMBLY = 'UnityArchitect.Game.Template.Tests'
FEATURE_SET_SCRIPT = 'Assets/Game/Shell/Bootstrap/Runtime/FeatureSets/GameFeatureSet.cs.meta'
GAME_OBJECT_ID = 4527841725671393001
TRANSFORM_ID = 4527841725671393002
INSTALLER_ID = 4527841725671393003

INSTALLER = '''using System;
using System.Collections.Generic;
using Game.Bootstrap;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.@NAME@
{
    /// <summary>
    /// Registers the @NAME@ services. Installs from its prefab asset while the application is composed;
    /// main thread only.
    /// </summary>
    [AddComponentMenu("Unity Architect/Features/@NAME@")]
    [DisallowMultipleComponent]
    public sealed class @NAME@FeatureInstaller : GameFeatureInstaller
    {
        private static readonly IReadOnlyList<Type> InstallationDependencies =
            new[] { typeof(ApplicationRoutingFeatureInstaller) };

        public override IReadOnlyList<Type> InstallAfter => InstallationDependencies;

        protected override void InstallFeature(ApplicationBuilder builder, UnityApplicationContext context)
        {
            // Register this template's services, route contributors and progress definitions here.
        }
    }
}
'''

TEST = '''using Game.Bootstrap;
using Game.@NAME@;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.@NAME@
{
    public sealed class @NAME@FeatureSetTests
    {
        [Test]
        public void FeatureSet_WhenImported_SuppliesItsInstaller()
        {
            GameFeatureSet featureSet = AssetDatabase.LoadAssetAtPath<GameFeatureSet>(
                "Assets/Game/@NAME@/Gameplay/Resources/GameFeatures/@NAME@FeatureSet.asset");

            Assert.That(featureSet, Is.Not.Null);
            GameFeatureContent content = GameFeatureContent.Combine(new[] { featureSet });
            Assert.That(content.Installers, Has.Exactly(1).TypeOf<@NAME@FeatureInstaller>());
        }
    }
}
'''

PREFAB = '''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &@GAME_OBJECT@
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  serializedVersion: 6
  m_Component:
  - component: {fileID: @TRANSFORM@}
  - component: {fileID: @INSTALLER@}
  m_Layer: 0
  m_Name: @NAME@Features
  m_TagString: Untagged
  m_Icon: {fileID: 0}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &@TRANSFORM@
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: @GAME_OBJECT@}
  serializedVersion: 2
  m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}
  m_LocalPosition: {x: 0, y: 0, z: 0}
  m_LocalScale: {x: 1, y: 1, z: 1}
  m_ConstrainProportionsScale: 0
  m_Children: []
  m_Father: {fileID: 0}
  m_LocalEulerAnglesHint: {x: 0, y: 0, z: 0}
--- !u!114 &@INSTALLER@
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: @GAME_OBJECT@}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: @SCRIPT@, type: 3}
  m_Name:
  m_EditorClassIdentifier:
'''

FEATURE_SET = '''%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: @SCRIPT@, type: 3}
  m_Name: @NAME@FeatureSet
  m_EditorClassIdentifier:
  installers: {fileID: @GAME_OBJECT@, guid: @PREFAB@, type: 3}
  scenes: []
  routes: []
  routeOverrides: []
  playRoute: {fileID: 0}
  localization: []
  inputActions: []
'''

IMPORTER_TAIL = '  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'


class TemplateError(RuntimeError):
    pass


def fill(text: str, **values: object) -> str:
    for key, value in values.items():
        text = text.replace(f'@{key}@', str(value))
    return text


def meta(guid: str, kind: str) -> str:
    head = f'fileFormatVersion: 2\nguid: {guid}\n'
    if kind == 'folder':
        return head + 'folderAsset: yes\nDefaultImporter:\n' + IMPORTER_TAIL
    if kind == 'script':
        return head + ('MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n'
                       '  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n'
                       '  assetBundleVariant: \n')
    if kind == 'asmdef':
        return head + 'AssemblyDefinitionImporter:\n' + IMPORTER_TAIL
    if kind == 'prefab':
        return head + 'PrefabImporter:\n' + IMPORTER_TAIL
    return head + 'NativeFormatImporter:\n  externalObjects: {}\n  mainObjectFileID: 11400000\n' \
        '  userData: \n  assetBundleName: \n  assetBundleVariant: \n'


def assembly(name: str, root_namespace: str, references: list[str], tests: bool) -> str:
    definition = {'name': name, 'rootNamespace': root_namespace, 'references': references,
                  'includePlatforms': ['Editor'] if tests else [], 'excludePlatforms': [],
                  'allowUnsafeCode': False, 'overrideReferences': False, 'precompiledReferences': [],
                  'autoReferenced': not tests, 'defineConstraints': [], 'versionDefines': [],
                  'noEngineReferences': False}
    if tests:
        definition['optionalUnityReferences'] = ['TestAssemblies']
    return json.dumps(definition, indent=4) + '\n'


def validate(repository: Path, name: str) -> str:
    """Returns the feature set script's GUID once the template can be created here."""
    if not re.fullmatch(r'[A-Z][A-Za-z0-9]{1,39}', name):
        raise TemplateError('Name must be PascalCase letters and digits, for example PuzzleMatch.')
    if name == SHELL:
        raise TemplateError(f'{FEATURES}/{SHELL} is the shell; give the template its own name.')
    features = repository / FEATURES
    script = repository / FEATURE_SET_SCRIPT
    if not features.is_dir() or not script.is_file():
        raise TemplateError('This is not the template repository, or it has no feature set support.')
    if (features / name).exists() or (features / f'{name}.meta').exists():
        raise TemplateError(f'{FEATURES}/{name} already exists.')
    if any(features.rglob(f'{TEST_ASSEMBLY}.asmdef')):
        raise TemplateError('This branch already holds a template. Start a new template branch from main.')
    return re.search(r'^guid: (\w+)', script.read_text(encoding='utf-8'), re.MULTILINE).group(1)


def plan(repository: Path, name: str) -> dict[str, str]:
    """Every file to write, keyed by repository-relative path, including the Unity .meta files."""
    set_script = validate(repository, name)
    root = f'{FEATURES}/{name}'
    scene = f'{root}/{FIRST_SCENE}'
    files: dict[str, str] = {}

    def add(path: str, content: str | None, kind: str) -> str:
        guid = uuid.uuid4().hex
        if content is not None:
            files[path] = content
        files[f'{path}.meta'] = meta(guid, kind)
        return guid

    # Project, then scene, then function: the first scene holds the assembly, installer, prefab and feature set.
    for folder in ('', f'/{FIRST_SCENE}', f'/{FIRST_SCENE}/Runtime', f'/{FIRST_SCENE}/Prefabs',
                   f'/{FIRST_SCENE}/Resources', f'/{FIRST_SCENE}/Resources/GameFeatures', '/Tests', '/Tests/Editor'):
        add(root + folder, None, 'folder')

    runtime = f'UnityArchitect.Game.{name}'
    add(f'{scene}/{runtime}.asmdef', assembly(runtime, f'Game.{name}', [
        'UnityArchitect.Game', 'UnityArchitect.Core', 'UnityArchitect.Platforms.Unity.Bootstrap'], False), 'asmdef')
    installer = add(f'{scene}/Runtime/{name}FeatureInstaller.cs', fill(INSTALLER, NAME=name), 'script')
    prefab = add(f'{scene}/Prefabs/{name}Features.prefab', fill(
        PREFAB, NAME=name, SCRIPT=installer, GAME_OBJECT=GAME_OBJECT_ID, TRANSFORM=TRANSFORM_ID,
        INSTALLER=INSTALLER_ID), 'prefab')
    add(f'{scene}/Resources/GameFeatures/{name}FeatureSet.asset', fill(
        FEATURE_SET, NAME=name, SCRIPT=set_script, PREFAB=prefab, GAME_OBJECT=GAME_OBJECT_ID), 'asset')
    add(f'{root}/Tests/Editor/{TEST_ASSEMBLY}.asmdef', assembly(TEST_ASSEMBLY, 'Game.Tests', [
        'UnityArchitect.Core', 'UnityArchitect.Game', 'UnityArchitect.Game.Tests', runtime,
        'UnityArchitect.Platforms.Unity.Bootstrap'], True), 'asmdef')
    add(f'{root}/Tests/Editor/{name}FeatureSetTests.cs', fill(TEST, NAME=name), 'script')
    return files


def write(repository: Path, files: dict[str, str]) -> None:
    for relative, content in files.items():
        path = repository / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open('x', encoding='utf-8', newline='\n') as stream:
            stream.write(content)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('name', help='PascalCase genre name, for example PuzzleMatch.')
    parser.add_argument('--repository', type=Path, default=REPOSITORY_ROOT)
    parser.add_argument('--apply', action='store_true', help='Write the files.')
    arguments = parser.parse_args(argv)
    repository = arguments.repository.resolve()
    try:
        files = plan(repository, arguments.name)
        if arguments.apply:
            write(repository, files)
    except (TemplateError, OSError) as error:
        print(json.dumps({'passed': False, 'error': str(error)}, indent=2))
        return 1
    print(json.dumps({'passed': True, 'applied': arguments.apply, 'files': sorted(files)}, indent=2))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
