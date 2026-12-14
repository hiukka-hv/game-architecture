using System;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Analytics;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics.Firebase
{
    /// <summary>
    /// Creates the Firebase Analytics provider.
    /// </summary>
    [CreateAssetMenu(
        fileName = "FirebaseAnalyticsProvider",
        menuName = "Unity Architect/Analytics/Providers/Firebase")]
    public sealed class FirebaseAnalyticsProviderFactoryAsset :
        UnityAnalyticsProviderFactoryAsset
    {
        public override IAnalyticsProvider CreateProvider(IServiceProvider services)
        {
            return new FirebaseAnalyticsProvider();
        }

        public override void Validate(AnalyticsConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            config.Validate();

            if (config.MaximumPropertiesPerEvent >
                FirebaseAnalyticsProvider.MaximumParameterCount)
            {
                throw new InvalidOperationException(
                    $"Firebase Analytics supports at most " +
                    $"{FirebaseAnalyticsProvider.MaximumParameterCount} " +
                    "parameters per event. Reduce AnalyticsConfig's " +
                    "maximum properties value.");
            }

            if (config.MaximumStringLength >
                FirebaseAnalyticsProvider.MaximumStringValueLength)
            {
                throw new InvalidOperationException(
                    $"Firebase Analytics string values support at most " +
                    $"{FirebaseAnalyticsProvider.MaximumStringValueLength} " +
                    "characters. Reduce AnalyticsConfig's maximum string " +
                    "length value.");
            }

            if (config.UserProperties.Count >
                FirebaseAnalyticsProvider.MaximumUserPropertyCount)
            {
                throw new InvalidOperationException(
                    $"Firebase Analytics supports at most " +
                    $"{FirebaseAnalyticsProvider.MaximumUserPropertyCount} " +
                    "active User Properties.");
            }

            for (int index = 0;
                 index < config.UserProperties.Count;
                 index++)
            {
                FirebaseAnalyticsProvider.ValidateUserPropertyDefinition(config.UserProperties[index].ReadCurrent());
            }

            for (int index = 0;
                 index < config.RetiredUserPropertyNames.Count;
                 index++)
            {
                FirebaseAnalyticsProvider.ValidateUserPropertyName(config.RetiredUserPropertyNames[index].Trim());
            }
        }
    }
}
