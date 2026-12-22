using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationAssetCreateCommand : IUnityAutomationCommand
    {
        public string Name => "asset.create";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            Type type = null;
            string problem = ValidatePath(arguments.path, arguments.createFolders) ??
                             FindType(arguments.type, out type);
            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem);
            }

            ScriptableObject asset = ScriptableObject.CreateInstance(type);
            using (var serialized = new SerializedObject(asset))
            {
                problem = UnityAutomationPropertyWriter.Write(serialized, arguments.values);
                if (problem != null)
                {
                    Object.DestroyImmediate(asset);
                    return UnityAutomationCommandResult.Fail(problem);
                }

                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            UnityAutomationAssetPaths.CreateFolders(UnityAutomationAssetPaths.FolderOf(arguments.path));
            AssetDatabase.CreateAsset(asset, arguments.path);
            AssetDatabase.SaveAssets();
            var output = new Output
            {
                asset = arguments.path,
                guid = AssetDatabase.AssetPathToGUID(arguments.path),
                type = type.FullName,
                values = arguments.values?.Select(value => value.property).ToList() ?? new List<string>()
            };
            return UnityAutomationCommandResult.Pass(
                $"Created '{arguments.path}' ({type.Name}) with {output.values.Count} values.",
                JsonUtility.ToJson(output));
        }

        internal static string ValidatePath(string path, bool createFolders) =>
            UnityAutomationAssetPaths.ValidateNew(path, ".asset", createFolders);

        internal static string FindType(string fullName, out Type type)
        {
            List<Type> matches = TypeCache.GetTypesDerivedFrom<ScriptableObject>()
                .Where(candidate => candidate.FullName == fullName)
                .ToList();
            type = matches.Count == 1 ? matches[0] : null;
            if (type == null)
            {
                return matches.Count == 0
                    ? $"No compiled ScriptableObject named '{fullName}'; write and compile it first."
                    : $"Several types are named '{fullName}'.";
            }

            if (type.IsAbstract || type.IsGenericTypeDefinition || typeof(EditorWindow).IsAssignableFrom(type) ||
                typeof(UnityEditor.Editor).IsAssignableFrom(type))
            {
                return $"'{fullName}' cannot be saved as an asset.";
            }

            ScriptableObject probe = ScriptableObject.CreateInstance(type);
            bool hasScript = MonoScript.FromScriptableObject(probe) != null;
            Object.DestroyImmediate(probe);
            return hasScript ? null : $"'{fullName}' must live in a file named {type.Name}.cs to be saved.";
        }

        [Serializable]
        private sealed class Arguments
        {
            public string type;
            public string path;
            public bool createFolders;
            public UnityAutomationPropertyValue[] values;
        }

        [Serializable]
        private sealed class Output
        {
            public string asset;
            public string guid;
            public string type;
            public List<string> values;
        }
    }
}
