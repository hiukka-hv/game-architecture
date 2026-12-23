using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// The default <see cref="ITutorialService"/>. A step waits its delay and the step gates, then shows until its
    /// completion condition is met by a signal or by time. Main thread only; not thread-safe.
    /// </summary>
    public sealed class TutorialService : ITutorialService
    {
        private readonly ITutorialProgressStore _store;
        private readonly List<TutorialDefinition> _definitions = new List<TutorialDefinition>();
        private readonly Queue<TutorialDefinition> _waiting = new Queue<TutorialDefinition>();
        private readonly List<ITutorialStepGate> _gates = new List<ITutorialStepGate>();
        private TutorialDefinition _running;
        private int _stepIndex;
        private double _elapsed;
        private bool _shown;
        private bool _isTargetMissing;

        public TutorialService(ITutorialProgressStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public TutorialStep CurrentStep => _running != null && _shown ? _running.Steps[_stepIndex] : null;
        public string CurrentTutorialId => _running?.Id;

        public event Action<TutorialStep> StepShown;
        public event Action<TutorialStep> StepHidden;
        public event Action<string> TutorialCompleted;

        public void Register(TutorialDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions.RemoveAll(d => d.Id == definition.Id);
            _definitions.Add(definition);
        }

        public void AddStepGate(ITutorialStepGate gate)
        {
            if (gate == null)
            {
                throw new ArgumentNullException(nameof(gate));
            }

            if (!_gates.Contains(gate))
            {
                _gates.Add(gate);
            }
        }

        public void RemoveStepGate(ITutorialStepGate gate) => _gates.Remove(gate);

        public void Raise(TutorialSignal signal)
        {
            if (signal.IsEmpty)
            {
                throw new ArgumentException("A raised signal needs a name.", nameof(signal));
            }

            if (_running != null && _shown && IsMet(_running.Steps[_stepIndex], signal))
            {
                Advance();
            }

            foreach (TutorialDefinition definition in _definitions.ToArray())
            {
                if (CanQueue(definition) && definition.Start.IsMet(new TutorialConditionContext(signal, 0.0, null)))
                {
                    _waiting.Enqueue(definition);
                }
            }

            StartNext();
        }

        public void Tick(double seconds)
        {
            if (_running == null || seconds <= 0.0)
            {
                return;
            }

            _elapsed += seconds;
            TutorialStep step = _running.Steps[_stepIndex];
            if (!_shown)
            {
                ShowWhenReady();

                return;
            }

            if (IsMet(step, default))
            {
                Advance();
                StartNext();
            }
        }

        public bool Allows(string targetId)
        {
            TutorialStep step = CurrentStep;
            if (step == null)
            {
                return true;
            }

            switch (step.Input)
            {
                case TutorialInputPolicy.TargetOnly:
                    return _isTargetMissing ||
                        (step.HasTarget && string.Equals(step.TargetId, targetId, StringComparison.Ordinal));
                case TutorialInputPolicy.BlockAll:
                    return false;
                default:
                    return true;
            }
        }

        public void SetTargetMissing(bool isMissing) => _isTargetMissing = isMissing;

        public void Skip()
        {
            if (_running != null)
            {
                Hide();
                Complete();
                StartNext();
            }
        }

        public void Stop()
        {
            Hide();
            _running = null;
            _waiting.Clear();
        }

        private bool CanQueue(TutorialDefinition definition) =>
            definition != _running && !_waiting.Contains(definition) && !_store.IsCompleted(definition.Id);

        private bool IsMet(TutorialStep step, TutorialSignal signal) =>
            step.Completion.IsMet(new TutorialConditionContext(signal, _elapsed, step.TargetId));

        private void Advance()
        {
            Hide();
            if (_stepIndex + 1 < _running.Steps.Count)
            {
                _stepIndex++;
                BeginStep();
            }
            else
            {
                Complete();
            }
        }

        private void Complete()
        {
            string id = _running.Id;
            _running = null;
            _store.MarkCompleted(id);
            TutorialCompleted?.Invoke(id);
        }

        private void StartNext()
        {
            while (_running == null && _waiting.Count > 0)
            {
                TutorialDefinition next = _waiting.Dequeue();
                if (!_store.IsCompleted(next.Id))
                {
                    _running = next;
                    _stepIndex = 0;
                    BeginStep();
                }
            }
        }

        private void BeginStep()
        {
            _elapsed = 0.0;
            _shown = false;
            ShowWhenReady();
        }

        private void ShowWhenReady()
        {
            TutorialStep step = _running.Steps[_stepIndex];
            if (_elapsed >= step.DelaySeconds && _gates.TrueForAll(gate => gate.CanShow(_running, step)))
            {
                Show();
            }
        }

        private void Show()
        {
            _shown = true;
            _isTargetMissing = false;
            _elapsed = 0.0;
            StepShown?.Invoke(_running.Steps[_stepIndex]);
        }

        private void Hide()
        {
            if (_running != null && _shown)
            {
                _shown = false;
                StepHidden?.Invoke(_running.Steps[_stepIndex]);
            }
        }
    }
}
