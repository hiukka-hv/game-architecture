using System.Collections.Generic;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// Remembers which tutorials are done so they never start again. The game decides where (player progress, a
    /// local save); saving may finish later and reports its own failures. Main thread only.
    /// </summary>
    public interface ITutorialProgressStore
    {
        bool IsCompleted(string tutorialId);
        void MarkCompleted(string tutorialId);
    }

    /// <summary>Remembers nothing: every tutorial can start again. For tests and games without saving.</summary>
    public sealed class TransientTutorialProgressStore : ITutorialProgressStore
    {
        private readonly HashSet<string> _completed = new HashSet<string>();

        public bool IsCompleted(string tutorialId) => _completed.Contains(tutorialId);
        public void MarkCompleted(string tutorialId) => _completed.Add(tutorialId);
    }
}
