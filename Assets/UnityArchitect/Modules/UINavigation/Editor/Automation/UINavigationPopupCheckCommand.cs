using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupCheckCommand : IUnityAutomationCommand
    {
        public string Name => "popup.check";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            var output = new Output
            {
                prefab = arguments.prefab,
                checkedCodes = new[] { "D10", "F39" },
                findings = UINavigationPopupStandard.Check(arguments.prefab)
            };
            string json = JsonUtility.ToJson(output);
            return output.findings.Count == 0
                ? UnityAutomationCommandResult.Pass($"'{arguments.prefab}' keeps the popup standard.", json)
                : UnityAutomationCommandResult.Fail(
                    $"'{arguments.prefab}' breaks {output.findings.Count} rules.", json);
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
            public List<string> findings;
        }
    }
}
