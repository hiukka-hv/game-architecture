using System;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    [Serializable]
    public sealed class UnityAutomationPropertyValue
    {
        public string property;
        public string value;
        public string reference;
        public bool append;
    }
}
