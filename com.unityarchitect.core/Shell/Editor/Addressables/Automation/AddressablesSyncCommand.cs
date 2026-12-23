using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEngine;

namespace Game.Editor
{
    internal sealed class AddressablesSyncCommand : IUnityAutomationCommand
    {
        public string Name => "addressables.sync";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            var output = new Output { drift = AddressablesSync.FindDrift().ToList() };
            if (!arguments.apply)
            {
                return UnityAutomationCommandResult.Pass(
                    output.drift.Count == 0
                        ? "Addressables match the manifests."
                        : $"{output.drift.Count} differences; run again with apply to sync them.",
                    JsonUtility.ToJson(output));
            }

            output.changes = AddressablesSync.Sync().ToList();
            output.drift = AddressablesSync.FindDrift().ToList();
            string json = JsonUtility.ToJson(output);
            return output.drift.Count == 0
                ? UnityAutomationCommandResult.Pass($"Synced {output.changes.Count} changes.", json)
                : UnityAutomationCommandResult.Fail("Addressables still drift after Sync.", json);
        }

        [Serializable]
        private sealed class Arguments
        {
            public bool apply;
        }

        [Serializable]
        private sealed class Output
        {
            public List<string> drift;
            public List<string> changes = new List<string>();
        }
    }
}
