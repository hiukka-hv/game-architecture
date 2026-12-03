using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    public sealed class UnityLifecycleModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(UnityLoggingModule),
                typeof(UnityMainThreadModule)
            };

        private readonly GameObject _host;
        private readonly bool _isValidation;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        /// <summary>Creates the module.</summary>
        /// <param name="host">Persistent object that receives the lifecycle driver.</param>
        /// <param name="isValidation">True when composition is only validated and nothing may be added to the host.</param>
        public UnityLifecycleModule(GameObject host, bool isValidation = false)
        {
            _host = host != null ? host : throw new ArgumentNullException(nameof(host));
            _isValidation = isValidation;
        }

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityLifecycle>(CreateLifecycle);

            services.AddSingleton<IUnityLifecycle>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityLifecycle>());

            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                UnityLifecycleCompositionValidator>();
        }

        private UnityLifecycle CreateLifecycle(IServiceProvider serviceProvider)
        {
            IMainThreadDispatcher dispatcher =
                serviceProvider
                    .GetRequiredService<IMainThreadDispatcher>();

            if (!dispatcher.IsMainThread)
            {
                throw new InvalidOperationException("Unity lifecycle must be created on the Unity main thread.");
            }

            UnityLifecycleDriver existingDriver =
                _host.GetComponent<UnityLifecycleDriver>();

            if (existingDriver != null &&
                existingDriver.IsInitialized)
            {
                throw new InvalidOperationException(
                    $"GameObject '{_host.name}' already contains a " +
                    $"{nameof(UnityLifecycleDriver)}.");
            }

            UnityLifecycle lifecycle =
                new UnityLifecycle(serviceProvider.GetRequiredService<ILogService>(), Application.isFocused);

            if (_isValidation)
            {
                return lifecycle;
            }

            UnityLifecycleDriver driver =
                existingDriver != null
                    ? existingDriver
                    : _host.AddComponent<UnityLifecycleDriver>();

            driver.Initialize(lifecycle);

            return lifecycle;
        }
    }
}
