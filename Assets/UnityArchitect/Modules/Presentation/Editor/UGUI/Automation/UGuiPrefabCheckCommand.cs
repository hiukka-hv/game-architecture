using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    internal sealed class UGuiPrefabCheckCommand : IUnityAutomationCommand
    {
        private static readonly string[] Checked = { "D29", "F16", "F25", "F30", "F34", "F38" };

        public string Name => "prefab.check";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(arguments.prefab) == null)
            {
                return UnityAutomationCommandResult.Fail($"No prefab at '{arguments.prefab}'.");
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(arguments.prefab);
            try
            {
                var output = new Output
                {
                    prefab = arguments.prefab,
                    checkedCodes = Checked,
                    findings = new List<UGuiRuleFinding>(UGuiPrefabRules.Check(contents))
                };
                string json = JsonUtility.ToJson(output);
                string codes = string.Join(", ", Checked);
                return output.findings.Count == 0
                    ? UnityAutomationCommandResult.Pass($"'{arguments.prefab}' passes {codes}.", json)
                    : UnityAutomationCommandResult.Fail(
                        $"'{arguments.prefab}' breaks {output.findings.Count} rules.", json);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        [Serializable]
        private sealed class Arguments
        {
            public string prefab;
        }

        [Serializable]
        private sealed class Output
        {
            public string prefab;
            public string[] checkedCodes;
            public List<UGuiRuleFinding> findings;
        }
    }
}
