using System;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Greys the field out unless the condition holds.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class EnableIfAttribute : ConditionalAttribute
    {
        public EnableIfAttribute(string member, object expected = null)
            : base(member, expected)
        {
        }
    }
}
