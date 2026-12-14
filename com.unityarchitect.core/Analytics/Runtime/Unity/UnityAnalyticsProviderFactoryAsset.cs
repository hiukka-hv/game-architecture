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

        /// <summary>Throws when the config exceeds what the provider supports.</summary>
        public virtual void Validate(AnalyticsConfig config)
        {
        }
    }
}
