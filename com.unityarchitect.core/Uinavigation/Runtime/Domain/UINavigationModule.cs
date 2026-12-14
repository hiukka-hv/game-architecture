using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.UINavigation
{
    /// <summary>
    /// Registers the screen navigator and popup service in the dependency container.
    /// </summary>
    public sealed class UINavigationModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly string _initialScreenRoute;
        private readonly bool _deferInitialization;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

        public UINavigationModule(string initialScreenRoute)
            : this(initialScreenRoute, false)
        {
        }

        public UINavigationModule(string initialScreenRoute, bool deferInitialization)
        {
            _initialScreenRoute =
                UINavigationRoute.Require(initialScreenRoute);
            _deferInitialization = deferInitialization;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UINavigationService>(
                provider => _deferInitialization
                    ? new UINavigationService(
                        () =>
                            provider.GetRequiredService<
                                IUINavigationTargetProvider>(),
                        _initialScreenRoute)
                    : new UINavigationService(
                        provider.GetRequiredService<
                            IUINavigationTargetProvider>(),
                        _initialScreenRoute));

            services.AddSingleton<IUIScreenNavigator>(provider => provider.GetRequiredService<UINavigationService>());

            services.AddSingleton<IUIPopupService>(provider => provider.GetRequiredService<UINavigationService>());
        }
    }
}
