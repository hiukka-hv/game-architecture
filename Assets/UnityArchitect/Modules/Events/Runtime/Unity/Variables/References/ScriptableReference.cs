using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    [Serializable]
    public abstract class ScriptableReference<T, TVariable> :
        ScriptableReferenceBase
        where TVariable : ScriptableVariable<T>
    {
        [SerializeField]
        private T constantValue;

        [SerializeField]
        private TVariable variable;

        protected ScriptableReference()
        {
        }

        protected ScriptableReference(T value)
        {
            constantValue = value;
            SetMode(ScriptableReferenceMode.Constant);
        }

        protected ScriptableReference(TVariable value)
        {
            variable = value;
            SetMode(ScriptableReferenceMode.Variable);
        }

        public TVariable Variable => variable;

        public bool IsValid =>
            Mode == ScriptableReferenceMode.Constant ||
            variable != null;

        public T Value
        {
            get
            {
                if (Mode == ScriptableReferenceMode.Constant)
                {
                    return constantValue;
                }

                if (variable == null)
                {
                    throw new InvalidOperationException("A Variable reference requires a variable asset.");
                }

                return variable.Value;
            }
            set
            {
                if (Mode == ScriptableReferenceMode.Constant)
                {
                    constantValue = value;
                    return;
                }

                if (variable == null)
                {
                    throw new InvalidOperationException("A Variable reference requires a variable asset.");
                }

                variable.Value = value;
            }
        }

        public bool TryGetValue(out T value)
        {
            if (Mode == ScriptableReferenceMode.Variable &&
                variable == null)
            {
                value = default;
                return false;
            }

            value = Value;
            return true;
        }
    }
}
