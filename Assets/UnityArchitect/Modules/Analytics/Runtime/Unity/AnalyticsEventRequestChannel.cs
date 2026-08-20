using UnityEngine;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    [CreateAssetMenu(
        fileName = "AnalyticsEventRequestChannel",
        menuName = "Unity Architect/Analytics/Event Request Channel")]
    public sealed class AnalyticsEventRequestChannel :
        ScriptableEventChannel<AnalyticsEventRequest>
    {
    }
}
