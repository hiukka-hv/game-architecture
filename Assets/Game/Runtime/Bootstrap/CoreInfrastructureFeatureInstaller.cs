using System;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Threading;

namespace Game.Bootstrap
{
    [UnityEngine.AddComponentMenu(
        "Unity Architect/Features/Core Infrastructure")]
    [UnityEngine.DisallowMultipleComponent]
    public sealed class CoreInfrastructureFeatureInstaller :
        GameFeatureInstaller
    {
        protected override void InstallFeature(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            builder.Modules.Add(
                new UnityMainThreadModule());

            builder.Modules.Add(
                new UnityLoggingModule());

            builder.Modules.Add(
                new UnityLifecycleModule(context));

            builder.Modules.Add(
                new ResourceModule());

            builder.Modules.Add(
                new UnityResourceModule());

            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                CoreInfrastructureCompositionValidator>();
        }
    }

    internal sealed class CoreInfrastructureCompositionValidator :
        IApplicationCompositionValidator
    {
        public CoreInfrastructureCompositionValidator(
            IResourceService resourceService,
            IUnityResourceService unityResourceService,
            IMainThreadDispatcher mainThreadDispatcher,
            ILogger logger,
            IUnityLifecycle lifecycle)
        {
            _ = resourceService
                ?? throw new ArgumentNullException(
                    nameof(resourceService));

            _ = unityResourceService
                ?? throw new ArgumentNullException(
                    nameof(unityResourceService));

            _ = mainThreadDispatcher
                ?? throw new ArgumentNullException(
                    nameof(mainThreadDispatcher));

            _ = logger
                ?? throw new ArgumentNullException(
                    nameof(logger));

            _ = lifecycle
                ?? throw new ArgumentNullException(
                    nameof(lifecycle));
        }

        public void Validate()
        {
        }
    }
}
