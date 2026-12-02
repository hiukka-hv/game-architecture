using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Bootstrap;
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

        private readonly UnityApplicationContext _context;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnityLifecycleModule(
            UnityApplicationContext context)
        {
            _context = context
                ?? throw new ArgumentNullException(nameof(context));
        }

        public void ConfigureServices(
            ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<UnityLifecycle>(
                CreateLifecycle);

            services.AddSingleton<IUnityLifecycle>(
                serviceProvider =>
                    serviceProvider
                        .GetRequiredService<UnityLifecycle>());

            services.AddSingletonToCollection<
                IApplicationCompositionValidator,
                UnityLifecycleCompositionValidator>();
        }

        private UnityLifecycle CreateLifecycle(
            IServiceProvider serviceProvider)
        {
            IMainThreadDispatcher dispatcher =
                serviceProvider
                    .GetRequiredService<IMainThreadDispatcher>();

            if (!dispatcher.IsMainThread)
            {
                throw new InvalidOperationException(
                    "Unity lifecycle must be created on the Unity main thread.");
            }

            UnityLifecycleDriver existingDriver =
                _context.Host.GetComponent<UnityLifecycleDriver>();

            if (existingDriver != null &&
                existingDriver.IsInitialized)
            {
                throw new InvalidOperationException(
                    $"GameObject '{_context.Host.name}' already contains a " +
                    $"{nameof(UnityLifecycleDriver)}.");
            }

            UnityLifecycle lifecycle =
                new UnityLifecycle(
                    serviceProvider.GetRequiredService<ILogService>(),
                    Application.isFocused);

            if (_context.IsValidation)
            {
                return lifecycle;
            }

            UnityLifecycleDriver driver =
                existingDriver != null
                    ? existingDriver
                    : _context.Host.AddComponent<UnityLifecycleDriver>();

            driver.Initialize(lifecycle);

            return lifecycle;
        }
    }

    internal sealed class UnityLifecycleCompositionValidator :
        IApplicationCompositionValidator
    {
        // Resolving the lifecycle here creates it on the main thread during
        // application construction and attaches its driver to the host, so
        // pause and focus changes are observed from startup.
        public UnityLifecycleCompositionValidator(
            IUnityLifecycle lifecycle)
        {
            _ = lifecycle
                ?? throw new ArgumentNullException(
                    nameof(lifecycle));
        }

        public void Validate()
        {
        }
    }
}
