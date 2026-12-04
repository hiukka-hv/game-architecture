using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Marks a reference or string that must be assigned; the Inspector reports it while empty.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RequiredAttribute : PropertyAttribute
    {
        public RequiredAttribute(string message = null)
        {
            Message = message;
        }

        public string Message { get; }
    }
}
