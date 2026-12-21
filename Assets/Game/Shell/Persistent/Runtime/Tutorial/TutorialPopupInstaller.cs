using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Tutorial;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// Closes the scene's popups when a tutorial step is about to show; see <see cref="TutorialPopupGate"/>. Popups
    /// belong to the scene's UI navigation installer: every scene with popups (menu, gameplay) needs its own.
    /// </summary>
    [AddComponentMenu("Game/Scene Services/Tutorial Popups")]
    [DisallowMultipleComponent]
    public sealed class TutorialPopupInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> InstallerDependencies = new[] { typeof(UnityUINavigationInstaller) };

        public override IReadOnlyList<Type> Dependencies => InstallerDependencies;

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingletonToCollection<ISceneServiceLifetime>(provider => new TutorialPopupGate(
                provider.GetService<ITutorialService>(), provider.GetRequiredService<IUIPopupService>(),
                provider.GetService<IIAPService>(), provider.GetService<IAdvertisingService>(),
                provider.GetService<ILogService>()));
        }
    }
}
