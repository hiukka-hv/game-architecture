using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed partial class SceneAuthoringWizard
    {
        private void ApplyNamingDefaults(string sceneName)
        {
            string normalized =
                string.IsNullOrWhiteSpace(sceneName)
                    ? "NewScene"
                    : sceneName.Trim();

            _sceneName = normalized;
            _scenePath =
                $"Assets/Game/{normalized}/Scenes/{normalized}.unity";
            _configPath =
                $"Assets/Game/{normalized}/Configs/{normalized}Scene.asset";
            _id =
                ToCamelCase(normalized);
            _address =
                ToDefaultAddress(normalized);
        }

        private void UpdateDerivedNames(string previousName, string currentName)
        {
            string previous =
                string.IsNullOrWhiteSpace(previousName)
                    ? "NewScene"
                    : previousName.Trim();
            string current =
                string.IsNullOrWhiteSpace(currentName)
                    ? currentName
                    : currentName.Trim();

            if (string.Equals(
                    _scenePath,
                    $"Assets/Game/{previous}/Scenes/{previous}.unity",
                    StringComparison.Ordinal))
            {
                _scenePath =
                    $"Assets/Game/{current}/Scenes/{current}.unity";
            }

            if (string.Equals(
                    _configPath,
                    $"Assets/Game/{previous}/Configs/{previous}Scene.asset",
                    StringComparison.Ordinal))
            {
                _configPath =
                    $"Assets/Game/{current}/Configs/{current}Scene.asset";
            }

            if (string.Equals(_id, ToCamelCase(previous), StringComparison.Ordinal))
            {
                _id =
                    ToCamelCase(current);
            }

            if (string.Equals(_address, ToDefaultAddress(previous), StringComparison.Ordinal))
            {
                _address =
                    ToDefaultAddress(current);
            }
        }

        // Addressable addresses are file names (see AddressNaming), so a
        // scene's default address is its scene name.
        private static string ToDefaultAddress(string sceneName)
        {
            return sceneName ?? string.Empty;
        }

        private string GetTitle()
        {
            switch (_mode)
            {
                case AuthoringMode.Register:
                    return "Register Scene";

                case AuthoringMode.Repair:
                    return "Repair Scene Setup";

                default:
                    return "Create Scene";
            }
        }

        private string GetDescription()
        {
            switch (_mode)
            {
                case AuthoringMode.Register:
                    return "Register an existing SceneAsset with a valid " +
                           "UnitySceneRoot, Addressables, GameScene config, " +
                           "and the selected catalog.";

                case AuthoringMode.Repair:
                    return "Select the SceneAsset that belongs to this " +
                           "GameScene config. Identity values remain fixed " +
                           "while structure and Addressables registration are repaired.";

                default:
                    return "Create a scene and connect every required runtime " +
                           "asset in one validated operation.";
            }
        }

        private string GetActionLabel()
        {
            switch (_mode)
            {
                case AuthoringMode.Register:
                    return "Register Scene";

                case AuthoringMode.Repair:
                    return "Repair Scene Setup";

                default:
                    return "Create Scene Setup";
            }
        }

        private static string GetScopeLabel(SceneAuthoringTemplate template)
        {
            switch (template)
            {
                case SceneAuthoringTemplate.LocalServices:
                    return nameof(UnityArchitect.Platforms.Unity.Scene .UnityLocalSceneServiceScope);

                case SceneAuthoringTemplate.SharedPersistent:
                    return nameof(UnityArchitect.Platforms.Unity.Scene .UnitySharedSceneServiceScope);

                default:
                    return "None";
            }
        }

        private static string GetConfigBaseName(GameScene config)
        {
            const string suffix = "Scene";
            string configName = config.name;

            return configName.EndsWith(
                    suffix,
                    StringComparison.Ordinal) &&
                   configName.Length > suffix.Length
                ? configName.Substring(0, configName.Length - suffix.Length)
                : configName;
        }

        private static string ToCamelCase(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            if (value.Length == 1)
            {
                return value.ToLowerInvariant();
            }

            return char.ToLowerInvariant(value[0]) +
                   value.Substring(1);
        }
    }
}
