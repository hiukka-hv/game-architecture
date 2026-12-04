using System;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Hides the field while the condition holds.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class HideIfAttribute : ConditionalAttribute
    {
        public HideIfAttribute(string member, object expected = null)
            : base(member, expected)
        {
        }
    }
}
