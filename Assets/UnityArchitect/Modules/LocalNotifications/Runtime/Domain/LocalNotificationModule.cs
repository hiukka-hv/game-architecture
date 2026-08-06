using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.LocalNotifications
{
    public sealed class LocalNotificationModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[] { typeof(SaveModule) };

        private readonly string _registryKey;

        public IReadOnlyList<Type> Dependencies => ModuleDependencies;

        public LocalNotificationModule(string registryKey)
        {
            _registryKey = string.IsNullOrWhiteSpace(registryKey)
                ? throw new ArgumentException(
                    "Local notification registry key is required.",
                    nameof(registryKey))
                : registryKey.Trim();
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<LocalNotificationService>(
                provider => new LocalNotificationService(
                    provider.GetRequiredService<ILocalNotificationProvider>(),
                    provider.GetRequiredService<ISaveService>(),
                    _registryKey));
            services.AddSingleton<ILocalNotificationService>(
                provider => provider.GetRequiredService<
                    LocalNotificationService>());
        }
    }
}
