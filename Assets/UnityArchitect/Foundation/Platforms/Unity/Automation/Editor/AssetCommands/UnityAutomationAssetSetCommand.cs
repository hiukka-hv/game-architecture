using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationAssetSetCommand : IUnityAutomationCommand
    {
        public string Name => "asset.set";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            string problem = Load(arguments.asset, out Object asset);
            if (problem == null && (arguments.values == null || arguments.values.Length == 0))
            {
                problem = "Give at least one value.";
            }

            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem);
            }

            var output = new Output { asset = arguments.asset };
            using (var serialized = new SerializedObject(asset))
            {
                List<string> before = arguments.values.Select(value => Describe(serialized, value)).ToList();
                problem = UnityAutomationPropertyWriter.Write(serialized, arguments.values);
                if (problem != null)
                {
                    return UnityAutomationCommandResult.Fail(problem + " Nothing was written.");
                }

                for (int index = 0; index < arguments.values.Length; index++)
                {
                    output.changes.Add(new Change
                    {
                        property = arguments.values[index].property,
                        before = before[index],
                        after = Describe(serialized, arguments.values[index])
                    });
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
            return UnityAutomationCommandResult.Pass(
                $"Set {output.changes.Count} values on '{arguments.asset}'.", JsonUtility.ToJson(output));
        }

        internal static string Load(string path, out Object asset)
        {
            asset = null;
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return $"'{path}' is not under Assets; a package asset is replaced in the game, never edited (C12).";
            }

            asset = AssetDatabase.LoadMainAssetAtPath(path);
            return asset == null ? $"No asset at '{path}'."
                : asset is GameObject ? $"'{path}' is a prefab; change it with prefab.apply."
                : asset is SceneAsset ? $"'{path}' is a scene; change it in the Editor (B5)."
                : null;
        }

        private static string Describe(SerializedObject serialized, UnityAutomationPropertyValue value)
        {
            SerializedProperty property = string.IsNullOrEmpty(value?.property)
                ? null
                : serialized.FindProperty(value.property);
            return property == null ? "missing" : UnityAutomationPropertyWriter.Describe(property);
        }

        [Serializable]
        private sealed class Arguments
        {
            public string asset;
            public UnityAutomationPropertyValue[] values;
        }

        [Serializable]
        private sealed class Output
        {
            public string asset;
            public List<Change> changes = new List<Change>();
        }

        [Serializable]
        private sealed class Change
        {
            public string property;
            public string before;
            public string after;
        }
    }
}
