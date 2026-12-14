using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Base of the attributes that look at another member of the same object to decide how a field is drawn. The member is a field, property or parameterless method; without an expected value it must be true.</summary>
    public abstract class ConditionalAttribute : PropertyAttribute
    {
        protected ConditionalAttribute(string member, object expected)
        {
            Member = member;
            Expected = expected ?? true;
        }

        public string Member { get; }
        public object Expected { get; }
    }
}
