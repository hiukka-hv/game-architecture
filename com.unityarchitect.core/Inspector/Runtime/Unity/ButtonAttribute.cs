using System;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Shows a parameterless method as an Inspector button.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ButtonAttribute : Attribute
    {
        public ButtonAttribute(string label = null, bool playModeOnly = false)
        {
            Label = label;
            PlayModeOnly = playModeOnly;
        }

        public string Label { get; }
        public bool PlayModeOnly { get; }
    }
}
