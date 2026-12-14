using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector
{
    /// <summary>Adds a type picker to a [SerializeReference] field.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SubclassSelectorAttribute : PropertyAttribute
    {
    }
}
