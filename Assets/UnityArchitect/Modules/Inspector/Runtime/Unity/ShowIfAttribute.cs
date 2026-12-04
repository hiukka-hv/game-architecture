using System;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Draws the field only while the condition holds.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ShowIfAttribute : ConditionalAttribute
    {
        public ShowIfAttribute(string member, object expected = null)
            : base(member, expected)
        {
        }
    }
}
