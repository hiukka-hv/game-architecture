namespace UnityArchitect.GameFlow
{
    public readonly struct GameFlowDisplayProgressSnapshot
    {
        public float OverallProgress { get; }
        public string CurrentOperation { get; }
        public string CurrentMessage { get; }

        internal GameFlowDisplayProgressSnapshot(
            float overallProgress,
            string currentOperation,
            string currentMessage)
        {
            OverallProgress = overallProgress;
            CurrentOperation = currentOperation ?? string.Empty;
            CurrentMessage = currentMessage ?? string.Empty;
        }
    }
}
