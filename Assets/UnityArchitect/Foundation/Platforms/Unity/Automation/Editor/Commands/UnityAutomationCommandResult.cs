using System;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    public sealed class UnityAutomationCommandResult
    {
        private UnityAutomationCommandResult(bool passed, string message, string outputJson)
        {
            Passed = passed;
            Message = string.IsNullOrWhiteSpace(message)
                ? throw new ArgumentException("A command result needs a message.", nameof(message))
                : message;
            OutputJson = string.IsNullOrWhiteSpace(outputJson) ? "{}" : outputJson;
        }

        public bool Passed { get; }

        public string Message { get; }

        public string OutputJson { get; }

        public static UnityAutomationCommandResult Pass(string message, string outputJson = null) =>
            new UnityAutomationCommandResult(true, message, outputJson);

        public static UnityAutomationCommandResult Fail(string message, string outputJson = null) =>
            new UnityAutomationCommandResult(false, message, outputJson);
    }
}
