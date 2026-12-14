using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Shared channel through which gameplay raises <see cref="AnalyticsEventRequest"/> values.
    /// </summary>
    [CreateAssetMenu(
        fileName = "AnalyticsEventRequestChannel",
        menuName = "Unity Architect/Analytics/Event Request Channel")]
    public sealed class AnalyticsEventRequestChannel :
        ScriptableEventChannel<AnalyticsEventRequest>
    {
    }
}
