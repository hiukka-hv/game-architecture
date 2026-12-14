using System;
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
}
