using System;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    [Serializable]
    internal sealed class UnityAutomationPlayStep
    {
        public const string WaitFor = "waitFor";
        public const string Wait = "wait";
        public const string Click = "click";
        public const string Screenshot = "screenshot";
        public const string Measure = "measure";

        public string action;
        public string target;
        public float seconds;
        public string name;
    }
}
