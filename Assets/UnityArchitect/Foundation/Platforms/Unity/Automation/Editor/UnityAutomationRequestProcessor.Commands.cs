using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static partial class UnityAutomationRequestProcessor
    {
        private static void RunCommand(UnityAutomationProtocol.ActiveState active, string[] discoveredAssemblies)
        {
            if (active.Request.CommandName == PlayCommandName)
            {
                StartPlay(active, discoveredAssemblies);
                return;
            }

            UnityAutomationCommandResult outcome;
            if (!UnityAutomationCommandRegistry.TryFind(
                    active.Request.CommandName, out IUnityAutomationCommand command, out string reason))
            {
                outcome = UnityAutomationCommandResult.Fail(reason);
            }
            else
            {
                try
                {
                    outcome = command.Execute(active.Request.CommandArguments);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    outcome = UnityAutomationCommandResult.Fail(
                        $"Command '{command.Name}' failed: {exception.Message}");
                }
            }

            CompleteCommand(active, outcome, discoveredAssemblies);
        }

        private static void CompleteCommand(UnityAutomationProtocol.ActiveState active,
            UnityAutomationCommandResult outcome, string[] discoveredAssemblies)
        {
            UnityAutomationProtocol.Result result = new UnityAutomationProtocol.Result(
                active,
                outcome.Passed ? UnityAutomationProtocol.PassedStatus : UnityAutomationProtocol.FailedStatus,
                outcome.Message,
                UnityAutomationProtocol.UtcTimestamp(DateTime.UtcNow),
                discoveredAssemblies);
            result.SetCommandOutput(outcome.OutputJson);
            Store.WriteResult(result);
            Store.DeleteActiveIfToken(active.Request.Token);
            Store.DeleteRequestIfToken(active.Request.Token);
            Debug.Log($"Unity automation command {active.Request.CommandName} ended: {outcome.Message}");
        }
    }
}
