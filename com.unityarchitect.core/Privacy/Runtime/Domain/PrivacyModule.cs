using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Privacy.Tests")]

namespace UnityArchitect.Systems.Privacy
{
    public sealed class PrivacyModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies => EmptyDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<PrivacyConsentService>(
                provider =>
                    new PrivacyConsentService(
                        provider.GetRequiredService<
                            IPrivacyConsentProvider>(),
                        provider.GetRequiredService<
                            IPrivacyConsentCatalog>().Purposes));

            services.AddSingleton<IPrivacyConsentService>(
                provider =>
                    provider.GetRequiredService<PrivacyConsentService>());

            services.AddSingleton<IPrivacyConsentDecisionService>(
                provider =>
                    provider.GetRequiredService<PrivacyConsentService>());
        }
    }
}
