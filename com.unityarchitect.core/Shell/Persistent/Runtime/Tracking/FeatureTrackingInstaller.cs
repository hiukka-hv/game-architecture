using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks the features of one scene (<c>feature_open</c>, <c>feature_close</c>): the popups the
    /// <see cref="TrackingConfig"/> lists as features. Add it next to the
    /// scene's UI navigation installer: every scene with popups (menu, gameplay) needs its own.
    /// </summary>
    [AddComponentMenu("Game/Scene Services/Feature Tracking")]
    [DisallowMultipleComponent]
    public sealed class FeatureTrackingInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> InstallerDependencies = new[] { typeof(UnityUINavigationInstaller) };

        public override IReadOnlyList<Type> Dependencies => InstallerDependencies;

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider =>
            {
                IAnalyticsService analytics = provider.GetService<IAnalyticsService>();
                return analytics == null
                    ? NoTracking.Instance
                    : (ISceneServiceLifetime)new FeatureTrackingObserver(
                        provider.GetRequiredService<IUIPopupService>(), analytics,
                        counts: provider.GetService<FeatureTracking>(), config: provider.GetService<TrackingConfig>());
            });
        }
    }
}
