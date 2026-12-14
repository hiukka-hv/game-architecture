using System;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowStepException : Exception
    {
        public string PhaseName { get; }
        public string StepName { get; }

        public GameFlowStepException(string phaseName, string stepName, Exception innerException)
            : base(BuildMessage(phaseName, stepName), RequireInnerException(innerException))
        {
            PhaseName = phaseName;
            StepName = stepName;
        }

        private static string BuildMessage(string phaseName, string stepName)
        {
            if (string.IsNullOrWhiteSpace(phaseName))
            {
                throw new ArgumentException("Phase name cannot be empty.", nameof(phaseName));
            }

            if (string.IsNullOrWhiteSpace(stepName))
            {
                throw new ArgumentException("Step name cannot be empty.", nameof(stepName));
            }

            return $"Game flow step '{stepName}' failed in phase " + $"'{phaseName}'.";
        }

        private static Exception RequireInnerException(Exception innerException)
        {
            return innerException ?? throw new ArgumentNullException(nameof(innerException));
        }
    }
}
