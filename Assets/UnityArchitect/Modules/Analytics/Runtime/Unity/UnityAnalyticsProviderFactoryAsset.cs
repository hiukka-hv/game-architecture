using System;
using UnityEngine;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    public abstract class UnityAnalyticsProviderFactoryAsset :
        ScriptableObject
    {
        public abstract IAnalyticsProvider CreateProvider(
            IServiceProvider services);

        public virtual void Validate(AnalyticsConfig config)
        {
        }
    }
}
