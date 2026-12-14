using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Threading;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Systems.Advertising.Tests")]

namespace UnityArchitect.Systems.Advertising
{
    public sealed class AdvertisingModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            Array.Empty<Type>();
        private readonly Func<IServiceProvider,
            IAdvertisingPresentationGuard> _presentationGuardFactory;
        private readonly Func<IServiceProvider,
            IAdvertisingConsentService> _consentServiceFactory;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public AdvertisingModule(
            Func<IServiceProvider, IAdvertisingPresentationGuard>
                presentationGuardFactory,
            Func<IServiceProvider, IAdvertisingConsentService>
                consentServiceFactory)
        {
            _presentationGuardFactory = presentationGuardFactory;
            _consentServiceFactory = consentServiceFactory
                ?? throw new ArgumentNullException(nameof(consentServiceFactory));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<IAdvertisingConsentService>(_consentServiceFactory);

            services.AddSingleton<AdvertisingService>(
                provider =>
                    new AdvertisingService(
                        provider.GetRequiredService<IAdvertisingGateway>(),
                        provider.GetRequiredService<IAdvertisingCatalog>()
                            .Placements,
                        provider.GetRequiredService<
                            IAdvertisingAccessPolicy>(),
                        provider.GetRequiredService<
                            IAdvertisingConsentService>(),
                        _presentationGuardFactory?.Invoke(provider) ??
                        NoOpAdvertisingPresentationGuard.Instance,
                        new SystemAdvertisingClock(),
                        provider.GetService<IMainThreadDispatcher>()));

            services.AddSingleton<IAdvertisingService>(provider => provider.GetRequiredService<AdvertisingService>());
        }
    }
}
