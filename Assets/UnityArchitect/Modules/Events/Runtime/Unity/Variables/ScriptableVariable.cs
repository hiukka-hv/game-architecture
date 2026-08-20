using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableVariableBase : ScriptableObject
    {
        [SerializeField]
        [TextArea]
        private string description = string.Empty;

        public string Description => description;
        public abstract string InitialValueDisplay { get; }
        public abstract string RuntimeValueDisplay { get; }
        public abstract Type ValueType { get; }
        public abstract object RuntimeValue { get; }
        public abstract int SubscriberCount { get; }

        public abstract IScriptableSubscription SubscribeChangedUntyped(
            Action<object> handler,
            int priority = 0,
            Object owner = null,
            string description = null);

        public abstract void ResetRuntimeValue();
    }

    public abstract class ScriptableVariable<T> :
        ScriptableVariableBase
    {
        [SerializeField]
        private T initialValue = default;

        [NonSerialized]
        private T _runtimeValue;

        [NonSerialized]
        private ScriptableSignal<T> _changed;

        [NonSerialized]
        private int _runtimeGeneration = int.MinValue;

        public T InitialValue => initialValue;
        public override Type ValueType => typeof(T);
        public override object RuntimeValue => Value;

        public T Value
        {
            get
            {
                EnsureRuntimeSession();
                return _runtimeValue;
            }
            set => SetValue(value);
        }

        public override string InitialValueDisplay =>
            FormatValue(initialValue);

        public override string RuntimeValueDisplay
        {
            get
            {
                EnsureRuntimeSession();
                return FormatValue(_runtimeValue);
            }
        }

        public override int SubscriberCount
        {
            get
            {
                EnsureRuntimeSession();
                return _changed.SubscriberCount;
            }
        }

        public IScriptableSubscription SubscribeChanged(
            Action<T> handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            EnsureRuntimeSession();
            return _changed.Subscribe(
                handler,
                priority,
                owner,
                description);
        }

        public override IScriptableSubscription SubscribeChangedUntyped(
            Action<object> handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            EnsureRuntimeSession();
            return _changed.Subscribe(
                value => handler(value),
                priority,
                owner,
                description,
                handler);
        }

        public bool SetValue(T value)
        {
            EnsureRuntimeSession();
            T normalized = NormalizeValue(value);

            if (EqualityComparer<T>.Default.Equals(
                    _runtimeValue,
                    normalized))
            {
                return false;
            }

            _runtimeValue = normalized;
            _changed.Raise(normalized);
            return true;
        }

        public override void ResetRuntimeValue()
        {
            SetValue(initialValue);
        }

        protected virtual T NormalizeValue(T value)
        {
            return value;
        }

        protected virtual string FormatValue(T value)
        {
            return ReferenceEquals(value, null)
                ? "null"
                : value.ToString();
        }

        protected virtual void OnValidate()
        {
            if (!Application.isPlaying)
            {
                _runtimeGeneration = int.MinValue;
            }
        }

        private void EnsureRuntimeSession()
        {
            int generation = ScriptableRuntimeSession.Generation;
            if (_changed != null && _runtimeGeneration == generation)
            {
                return;
            }

            _changed?.Clear();
            _changed = new ScriptableSignal<T>();
            _runtimeValue = initialValue;
            _runtimeGeneration = generation;
        }
    }
}
