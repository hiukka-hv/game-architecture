using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    public enum ScriptableReferenceMode
    {
        Constant = 0,
        Variable = 1
    }

    [Serializable]
    public abstract class ScriptableReferenceBase
    {
        [SerializeField]
        private ScriptableReferenceMode mode =
            ScriptableReferenceMode.Constant;

        public ScriptableReferenceMode Mode => mode;

        protected void SetMode(ScriptableReferenceMode value)
        {
            mode = value;
        }
    }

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
                    throw new InvalidOperationException(
                        "A Variable reference requires a variable asset.");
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
                    throw new InvalidOperationException(
                        "A Variable reference requires a variable asset.");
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

    [Serializable]
    public sealed class BoolReference :
        ScriptableReference<bool, BoolVariable>
    {
        public BoolReference()
        {
        }

        public BoolReference(bool value) : base(value)
        {
        }

        public BoolReference(BoolVariable value) : base(value)
        {
        }
    }

    [Serializable]
    public sealed class IntReference :
        ScriptableReference<int, IntVariable>
    {
        public IntReference()
        {
        }

        public IntReference(int value) : base(value)
        {
        }

        public IntReference(IntVariable value) : base(value)
        {
        }
    }

    [Serializable]
    public sealed class FloatReference :
        ScriptableReference<float, FloatVariable>
    {
        public FloatReference()
        {
        }

        public FloatReference(float value) : base(value)
        {
        }

        public FloatReference(FloatVariable value) : base(value)
        {
        }
    }

    [Serializable]
    public sealed class StringReference :
        ScriptableReference<string, StringVariable>
    {
        public StringReference()
        {
        }

        public StringReference(string value) : base(value)
        {
        }

        public StringReference(StringVariable value) : base(value)
        {
        }
    }
}
