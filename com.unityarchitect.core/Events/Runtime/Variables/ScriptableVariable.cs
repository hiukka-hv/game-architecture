using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events
{
    public abstract class ScriptableVariable<T> :
        ScriptableVariableBase
    {
        [SerializeField]
        private T initialValue = default;

        [NonSerialized]
        private T _runtimeValue;

        [NonSerialized]
        private ScriptableSignalSession<T> _session;

        [NonSerialized]
        private int _changeVersion;

        [NonSerialized]
        private Func<int, bool> _isCurrentChange;

        public T InitialValue => initialValue;
        public override Type ValueType => typeof(T);
        public override object RuntimeValue => Value;

        public T Value
        {
            get
            {
                GetChangedSignal();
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
                GetChangedSignal();
                return FormatValue(_runtimeValue);
            }
        }

        public override int SubscriberCount
        {
            get
            {
                return GetChangedSignal().SubscriberCount;
            }
        }

        public IScriptableSubscription SubscribeChanged(
            Action<T> handler,
            int priority = 0,
            Object owner = null,
            string description = null)
        {
            return GetChangedSignal().Subscribe(handler, priority, owner, description);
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

            return GetChangedSignal().Subscribe(value => handler(value), priority, owner, description, handler);
        }

        public bool SetValue(T value)
        {
            ScriptableSignal<T> changed = GetChangedSignal();
            T normalized = NormalizeValue(value);

            if (EqualityComparer<T>.Default.Equals(_runtimeValue, normalized))
            {
                return false;
            }

            _runtimeValue = normalized;
            int version = ++_changeVersion;
            _isCurrentChange ??= candidate => candidate == _changeVersion;
            changed.Raise(normalized, _isCurrentChange, version);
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
                _session?.Invalidate();
            }
        }

        // Starting a new runtime session also resets the runtime value to the initial value.
        private ScriptableSignal<T> GetChangedSignal()
        {
            _session ??= new ScriptableSignalSession<T>();
            ScriptableSignal<T> signal = _session.GetSignal(out bool isNewSession);
            if (isNewSession)
            {
                _runtimeValue = initialValue;
            }

            return signal;
        }
    }
}
