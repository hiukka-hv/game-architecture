using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.LocalNotifications;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.LocalNotifications
{
    public sealed class UnityLocalNotificationsModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(LocalNotificationModule),
                typeof(SaveModule),
                typeof(UnityMainThreadModule)
            };

        private readonly LocalNotificationsConfig _config;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public UnityLocalNotificationsModule(
            LocalNotificationsConfig config)
        {
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            _config.Validate();
            services.AddSingleton(_config);
            services.AddSingleton<UnityLocalNotificationProvider>(
                provider => new UnityLocalNotificationProvider(
                    _config,
                    provider.GetRequiredService<IMainThreadDispatcher>()));
            services.AddSingleton<ILocalNotificationProvider>(
                provider => provider.GetRequiredService<
                    UnityLocalNotificationProvider>());

            new LocalNotificationModule(_config.RegistryKey)
                .ConfigureServices(services);
        }
    }
}
