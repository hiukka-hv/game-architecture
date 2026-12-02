namespace UnityArchitect.Platforms.Unity.Events
{
    /// <summary>
    /// Owns the runtime-only signal of a ScriptableObject. The signal is recreated, dropping every
    /// subscriber, when a new runtime session starts (see <see cref="ScriptableRuntimeSession"/>).
    /// </summary>
    internal sealed class ScriptableSignalSession<T>
    {
        private ScriptableSignal<T> _signal;
        private int _generation = int.MinValue;

        public ScriptableSignal<T> Signal =>
            GetSignal(out _);

        /// <summary>
        /// Returns the signal for the current runtime session. <paramref name="isNewSession"/> is true
        /// when the signal was just created, so the owner can reset its own runtime state.
        /// </summary>
        public ScriptableSignal<T> GetSignal(out bool isNewSession)
        {
            int generation = ScriptableRuntimeSession.Generation;
            if (_signal != null && _generation == generation)
            {
                isNewSession = false;
                return _signal;
            }

            _signal?.Clear();
            _signal = new ScriptableSignal<T>();
            _generation = generation;
            isNewSession = true;
            return _signal;
        }

        /// <summary>Gets a value that changes whenever the subscriber set or the session changes.</summary>
        public int GetSubscriptionVersion()
        {
            ScriptableSignal<T> signal = Signal;
            return unchecked((_generation * 397) ^ signal.Version);
        }

        /// <summary>Forces the next access to start a fresh session.</summary>
        public void Invalidate()
        {
            _generation = int.MinValue;
        }
    }
}
