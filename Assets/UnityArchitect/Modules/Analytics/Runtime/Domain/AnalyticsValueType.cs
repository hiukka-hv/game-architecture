using System;

namespace UnityArchitect.Systems.Analytics
{
    /// <summary>
    /// Kind of value held by an <see cref="AnalyticsValue"/>.
    /// </summary>
    public enum AnalyticsValueType
    {
        /// <summary>Text.</summary>
        String = 0,
        /// <summary>True or false.</summary>
        Boolean = 1,
        /// <summary>Whole number.</summary>
        Integer = 2,
        /// <summary>Floating-point number.</summary>
        Number = 3
    }
}
