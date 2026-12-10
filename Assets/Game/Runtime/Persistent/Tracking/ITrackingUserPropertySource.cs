using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>
    /// Adds user properties to analytics. Modules and features register one with
    /// <c>services.AddSingletonToCollection&lt;ITrackingUserPropertySource&gt;(…)</c>; properties are collected at
    /// start and after every saved progress change, and only changed values are sent.
    /// </summary>
    public interface ITrackingUserPropertySource
    {
        /// <param name="properties">Write lowercase snake_case names; a later source overwrites an earlier one.</param>
        void Collect(IDictionary<string, AnalyticsValue> properties);
    }
}
