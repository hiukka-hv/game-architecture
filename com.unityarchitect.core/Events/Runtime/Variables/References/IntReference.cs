using System;

namespace UnityArchitect.Platforms.Unity.Events
{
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
}
