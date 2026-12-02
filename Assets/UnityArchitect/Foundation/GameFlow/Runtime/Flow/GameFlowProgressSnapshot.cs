using System;
using System.Collections.Generic;

namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowProgressSnapshot
    {
        public float OverallProgress { get; }
        public string CurrentOperation { get; }
        public string CurrentMessage { get; }
        public IReadOnlyList<GameFlowProgressEntry> Entries { get; }

        internal GameFlowProgressSnapshot(
            float overallProgress,
            string currentOperation,
            string currentMessage,
            IReadOnlyList<GameFlowProgressEntry> entries)
        {
            OverallProgress = overallProgress;
            CurrentOperation = currentOperation ?? string.Empty;
            CurrentMessage = currentMessage ?? string.Empty;
            Entries = entries
                ?? throw new ArgumentNullException(nameof(entries));
        }
    }
}
