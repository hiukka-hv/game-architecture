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

    public interface IGameFlowProgress
    {
        event Action Changed;

        GameFlowProgressSnapshot GetSnapshot();
    }

    internal sealed class GameFlowProgress : IGameFlowProgress
    {
        private readonly object _gate = new object();
        private readonly List<MutableEntry> _entries =
            new List<MutableEntry>();

        public event Action Changed;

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

        public void Begin(int id)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                entry.State = GameFlowProgressState.Running;
                entry.Message = string.Empty;
            }

            NotifyChanged();
        }

        public void Report(
            int id,
            float progress,
            string message)
        {
            lock (_gate)
            {
                MutableEntry entry = GetRequiredEntry(id);
                float normalized =
                    Math.Max(0f, Math.Min(1f, progress));
                entry.Progress =
                    Math.Max(entry.Progress, normalized);
                entry.State = GameFlowProgressState.Running;

                if (message != null)
                {
                    entry.Message = message;
                }
            }

            NotifyChanged();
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
                entry.State = GameFlowProgressState.Cancelled;
                entry.Message = message ?? string.Empty;
            }

            NotifyChanged();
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

                float overall = totalWeight <= 0d
                    ? allTerminal ? 1f : 0f
                    : (float)Math.Max(
                        0d,
                        Math.Min(1d, weightedProgress / totalWeight));

                return new GameFlowProgressSnapshot(
                    overall,
                    current == null
                        ? string.Empty
                        : current.PhaseName + " / " + current.StepName,
                    current?.Message,
                    Array.AsReadOnly(entries));
            }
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
            Action handlers = Changed;
            if (handlers == null)
            {
                return;
            }

            Delegate[] subscribers = handlers.GetInvocationList();

            for (int index = 0; index < subscribers.Length; index++)
            {
                try
                {
                    ((Action)subscribers[index])();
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
            public float Weight { get; }
            public float Progress;
            public GameFlowProgressState State;
            public string Message = string.Empty;

            public MutableEntry(
                string phaseName,
                string stepName,
                float weight)
            {
                PhaseName = phaseName;
                StepName = stepName;
                Weight = weight;
                Reset();
            }

            public void Reset()
            {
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
