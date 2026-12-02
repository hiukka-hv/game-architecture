using System;

namespace UnityArchitect.Platforms.Unity.Events
{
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
