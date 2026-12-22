using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizedFontApplyCommand : IUnityAutomationCommand
    {
        public string Name => "font.apply";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            var profile = AssetDatabase.LoadAssetAtPath<LocalizedFontProfile>(arguments.profile);
            if (profile == null)
            {
                return UnityAutomationCommandResult.Fail($"No LocalizedFontProfile at '{arguments.profile}'.");
            }

            string folder = LocalizedFontPrefabs.ProjectFolder(profile);
            var only = new HashSet<string>(arguments.prefabs ?? Array.Empty<string>());
            foreach (string prefab in only)
            {
                if (!prefab.StartsWith(folder + "/", StringComparison.Ordinal) ||
                    AssetDatabase.LoadAssetAtPath<GameObject>(prefab) == null)
                {
                    return UnityAutomationCommandResult.Fail(
                        $"'{prefab}' is not a prefab of '{folder}', the project that owns the profile.");
                }
            }

            List<string> texts;
            try
            {
                texts = arguments.apply ? LocalizedFontPrefabs.Apply(profile, only)
                    : LocalizedFontPrefabs.FindMismatches(profile, only);
            }
            catch (InvalidOperationException exception)
            {
                return UnityAutomationCommandResult.Fail(exception.Message);
            }

            var output = new Output
            {
                profile = arguments.profile, folder = folder, applied = arguments.apply, texts = texts
            };
            string json = JsonUtility.ToJson(output);
            if (arguments.apply)
            {
                return UnityAutomationCommandResult.Pass($"Gave {texts.Count} texts the default font (F28).", json);
            }

            return texts.Count == 0
                ? UnityAutomationCommandResult.Pass($"Every text under '{folder}' uses the default font (F28).", json)
                : UnityAutomationCommandResult.Fail(
                    $"{texts.Count} texts do not use the default font (F28); run again with apply.", json);
        }

        [Serializable]
        private sealed class Arguments
        {
            public string profile;
            public string[] prefabs;
            public bool apply;
        }

        [Serializable]
        private sealed class Output
        {
            public string profile;
            public string folder;
            public bool applied;
            public List<string> texts;
        }
    }
}
