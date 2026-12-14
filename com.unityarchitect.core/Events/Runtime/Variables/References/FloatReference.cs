using System;

namespace UnityArchitect.Platforms.Unity.Events
{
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
}
