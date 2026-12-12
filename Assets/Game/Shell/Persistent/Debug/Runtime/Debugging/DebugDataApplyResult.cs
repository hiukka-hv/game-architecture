using System;

namespace Game.Debugging
{
    // Null means unconfirmed, not failure. A storage exception may occur after its commit.
    internal sealed class DebugDataApplyResult
    {
        public DebugDataApplyResult(
            DebugDataSnapshot snapshot,
            bool? runtimeApplied,
            bool persistenceRequested,
            bool? persisted,
            string error = null)
        {
            if (!persistenceRequested && persisted.HasValue)
            {
                throw new ArgumentException("An unrequested save cannot have an outcome.");
            }
            Snapshot = snapshot;
            RuntimeApplied = runtimeApplied;
            PersistenceRequested = persistenceRequested;
            Persisted = persisted;
            Error = error ?? string.Empty;
        }

        public DebugDataSnapshot Snapshot { get; }
        public bool? RuntimeApplied { get; }
        public bool PersistenceRequested { get; }
        public bool? Persisted { get; }
        public string Error { get; }

        public static DebugDataApplyResult Applied(DebugDataSnapshot snapshot, bool persist)
        {
            return new DebugDataApplyResult(snapshot, true, persist, persist ? true : (bool?)null);
        }
    }
}
