using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
    public enum GameFlowProgressState
    {
        Pending = 0,
        Running = 1,
        Completed = 2,
        Skipped = 3,
        Failed = 4,
        Cancelled = 5
    }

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

    public interface IGameFlowProgress
    {
        event Action Changed;

        GameFlowDisplayProgressSnapshot GetDisplaySnapshot();

        GameFlowProgressSnapshot GetSnapshot();
    }

    internal sealed class GameFlowProgress : IGameFlowProgress
    {
        private readonly object _gate = new object();
        private readonly List<MutableEntry> _entries =
            new List<MutableEntry>();
        private Action[] _changedHandlers = Array.Empty<Action>();

        public event Action Changed
        {
            add
            {
                if (value == null)
                {
                    return;
                }

                lock (_gate)
                {
                    int count = _changedHandlers.Length;
                    Action[] handlers = new Action[count + 1];
                    Array.Copy(_changedHandlers, handlers, count);
                    handlers[count] = value;
                    _changedHandlers = handlers;
                }
            }
            remove
            {
                if (value == null)
                {
                    return;
                }

                lock (_gate)
                {
                    for (int index = _changedHandlers.Length - 1;
                         index >= 0;
                         index--)
                    {
                        if (!_changedHandlers[index].Equals(value))
                        {
                            continue;
                        }

                        if (_changedHandlers.Length == 1)
                        {
                            _changedHandlers = Array.Empty<Action>();
                            return;
                        }

                        Action[] handlers =
                            new Action[_changedHandlers.Length - 1];

                        if (index > 0)
                        {
                            Array.Copy(
                                _changedHandlers,
                                0,
                                handlers,
                                0,
                                index);
                        }

                        if (index < handlers.Length)
                        {
                            Array.Copy(
                                _changedHandlers,
                                index + 1,
                                handlers,
                                index,
                                handlers.Length - index);
                        }

                        _changedHandlers = handlers;
                        return;
                    }
                }
            }
        }

        public int Register(
            string phaseName,
            string stepName,
            float weight)
        {
            lock (_gate)
            {
                int id = _entries.Count;
                _entries.Add(
                    new MutableEntry(
                        phaseName,
                        stepName,
                        weight));
                return id;
            }
        }

        public void BeginRun()
        {
            lock (_gate)
            {
                for (int index = 0; index < _entries.Count; index++)
                {
                    _entries[index].Reset();
                }
            }

            NotifyChanged();
        }

        public void Begin(int id, int attempt)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                entry.ActiveAttempt = attempt;
                entry.Progress = 0f;
                entry.State = GameFlowProgressState.Running;
                entry.Message = string.Empty;
            }

            NotifyChanged();
        }

        public void EndAttempt(int id, int attempt)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                if (entry.ActiveAttempt == attempt)
                {
                    entry.ActiveAttempt = 0;
                }
            }
        }

        public void Report(int id, int attempt, float progress, string message)
        {
            bool changed = false;

            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                // Identity validation and mutation share the same lock.
                if (entry.ActiveAttempt == 0 || entry.ActiveAttempt != attempt || entry.State != GameFlowProgressState.Running)
                {
                    return;
                }

                float normalized =
                    Math.Max(0f, Math.Min(1f, progress));

                float nextProgress =
                    Math.Max(entry.Progress, normalized);

                if (!entry.Progress.Equals(nextProgress))
                {
                    entry.Progress = nextProgress;
                    changed = true;
                }

                if (message != null &&
                    !string.Equals(
                        entry.Message,
                        message,
                        StringComparison.Ordinal))
                {
                    entry.Message = message;
                    changed = true;
                }
            }

            if (changed)
            {
                NotifyChanged();
            }
        }

        public void Complete(int id)
        {
            Update(
                id,
                1f,
                GameFlowProgressState.Completed,
                null);
        }

        public void Skip(int id)
        {
            Update(
                id,
                1f,
                GameFlowProgressState.Skipped,
                null);
        }

        public void Fail(int id, string message)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                entry.ActiveAttempt = 0;
                entry.State = GameFlowProgressState.Failed;
                entry.Message = message ?? string.Empty;
            }

            NotifyChanged();
        }

        public void Cancel(int id, string message)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                entry.ActiveAttempt = 0;
                entry.State = GameFlowProgressState.Cancelled;
                entry.Message = message ?? string.Empty;
            }

            NotifyChanged();
        }

        public GameFlowDisplayProgressSnapshot GetDisplaySnapshot()
        {
            lock (_gate)
            {
                double weightedProgress = 0d;
                double totalWeight = 0d;
                MutableEntry current = null;
                bool allTerminal = _entries.Count > 0;

                for (int index = 0; index < _entries.Count; index++)
                {
                    MutableEntry entry = _entries[index];
                    weightedProgress += entry.Progress * entry.Weight;
                    totalWeight += entry.Weight;

                    if (entry.State == GameFlowProgressState.Running)
                    {
                        current = entry;
                    }

                    if (entry.State == GameFlowProgressState.Pending ||
                        entry.State == GameFlowProgressState.Running)
                    {
                        allTerminal = false;
                    }
                }

                float overall = CalculateOverallProgress(
                    weightedProgress,
                    totalWeight,
                    allTerminal);

                return new GameFlowDisplayProgressSnapshot(
                    overall,
                    current?.OperationName,
                    current?.Message);
            }
        }

        public GameFlowProgressSnapshot GetSnapshot()
        {
            lock (_gate)
            {
                GameFlowProgressEntry[] entries =
                    new GameFlowProgressEntry[_entries.Count];
                double weightedProgress = 0d;
                double totalWeight = 0d;
                MutableEntry current = null;
                bool allTerminal = _entries.Count > 0;

                for (int index = 0; index < _entries.Count; index++)
                {
                    MutableEntry entry = _entries[index];
                    entries[index] = entry.Snapshot();
                    weightedProgress += entry.Progress * entry.Weight;
                    totalWeight += entry.Weight;

                    if (entry.State == GameFlowProgressState.Running)
                    {
                        current = entry;
                    }

                    if (entry.State == GameFlowProgressState.Pending ||
                        entry.State == GameFlowProgressState.Running)
                    {
                        allTerminal = false;
                    }
                }

                float overall = CalculateOverallProgress(
                    weightedProgress,
                    totalWeight,
                    allTerminal);

                return new GameFlowProgressSnapshot(
                    overall,
                    current?.OperationName,
                    current?.Message,
                    Array.AsReadOnly(entries));
            }
        }

        private static float CalculateOverallProgress(
            double weightedProgress,
            double totalWeight,
            bool allTerminal)
        {
            return totalWeight <= 0d
                ? allTerminal ? 1f : 0f
                : (float)Math.Max(
                    0d,
                    Math.Min(1d, weightedProgress / totalWeight));
        }

        private void Update(
            int id,
            float progress,
            GameFlowProgressState state,
            string message)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                entry.Progress = Math.Max(0f, Math.Min(1f, progress));
                entry.ActiveAttempt = 0;
                entry.State = state;

                if (message != null)
                {
                    entry.Message = message;
                }
            }

            NotifyChanged();
        }

        private MutableEntry GetRequiredEntry(int id)
        {
            if (id < 0 || id >= _entries.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            return _entries[id];
        }

        private void NotifyChanged()
        {
            Action[] handlers;

            lock (_gate)
            {
                handlers = _changedHandlers;
            }

            for (int index = 0; index < handlers.Length; index++)
            {
                try
                {
                    handlers[index]();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private sealed class MutableEntry
        {
            public string PhaseName { get; }
            public string StepName { get; }
            public string OperationName { get; }
            public float Weight { get; }
            public float Progress;
            public int ActiveAttempt;
            public GameFlowProgressState State;
            public string Message = string.Empty;

            public MutableEntry(
                string phaseName,
                string stepName,
                float weight)
            {
                PhaseName = phaseName;
                StepName = stepName;
                OperationName = phaseName + " / " + stepName;
                Weight = weight;
                Reset();
            }

            public void Reset()
            {
                ActiveAttempt = 0;
                Progress = 0f;
                State = GameFlowProgressState.Pending;
                Message = string.Empty;
            }

            public GameFlowProgressEntry Snapshot()
            {
                return new GameFlowProgressEntry(
                    PhaseName,
                    StepName,
                    Weight,
                    Progress,
                    State,
                    Message);
            }
        }
    }
}
