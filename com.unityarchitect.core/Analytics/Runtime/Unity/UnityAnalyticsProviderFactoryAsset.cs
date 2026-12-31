using System;
using UnityEngine;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>
    /// Asset that creates and validates the analytics provider for a project.
    /// </summary>
    public abstract class UnityAnalyticsProviderFactoryAsset :
        ScriptableObject
    {
        /// <summary>Creates the provider used by the analytics service.</summary>
        public abstract IAnalyticsProvider CreateProvider(IServiceProvider services);

        /// <summary>
        /// The permission to track the app asks for before analytics and ads start; null, the default, asks nothing.
        /// </summary>
        public virtual ITrackingPermission CreateTrackingPermission() => null;

        /// <summary>Throws when the config exceeds what the provider supports.</summary>
        public virtual void Validate(AnalyticsConfig config)
        {
        }
    }
}
