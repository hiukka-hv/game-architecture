using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.Platforms.Unity.Lifecycle
{
    public sealed class UnityLifecycleModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies =
            Array.Empty<Type>();

        private readonly UnityApplicationContext _context;

        public IReadOnlyList<Type> Dependencies =>
            EmptyDependencies;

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

            UnityLifecycleDriver existingDriver =
                _context.Host.GetComponent<UnityLifecycleDriver>();

            if (existingDriver != null)
            {
                throw new InvalidOperationException(
                    $"GameObject '{_context.Host.name}' already contains a " +
                    $"{nameof(UnityLifecycleDriver)}.");
            }

            UnityLifecycle lifecycle =
                new UnityLifecycle();

            UnityLifecycleDriver driver =
                _context.Host.AddComponent<UnityLifecycleDriver>();

            driver.Initialize(lifecycle);

            services.AddSingleton<IUnityLifecycle>(
                lifecycle);
        }
    }
}