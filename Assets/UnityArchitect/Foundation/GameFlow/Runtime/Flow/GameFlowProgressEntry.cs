namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowProgressEntry
    {
        public string PhaseName { get; }
        public string StepName { get; }
        public float Weight { get; }
        public float Progress { get; }
        public GameFlowProgressState State { get; }
        public string Message { get; }

        internal GameFlowProgressEntry(
            string phaseName,
            string stepName,
            float weight,
            float progress,
            GameFlowProgressState state,
            string message)
        {
            PhaseName = phaseName;
            StepName = stepName;
            Weight = weight;
            Progress = progress;
            State = state;
            Message = message ?? string.Empty;
        }
    }
}
