using System;

namespace UnityArchitect.Platforms.Unity.Events
{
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
}
