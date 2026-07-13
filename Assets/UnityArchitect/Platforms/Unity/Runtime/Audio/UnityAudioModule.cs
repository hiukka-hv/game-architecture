using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Audio
{
    public sealed class UnityAudioModule : IModule
    {
        private static readonly IReadOnlyList<Type> ModuleDependencies =
            new[]
            {
                typeof(AudioModule),
                typeof(ResourceModule),
                typeof(UnityResourceModule),
                typeof(UnityMainThreadModule)
            };

        private readonly UnityApplicationContext _context;

        public IReadOnlyList<Type> Dependencies =>
            ModuleDependencies;

        public UnityAudioModule(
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

            UnityAudioHost existingHost =
                _context.Host.GetComponent<UnityAudioHost>();

            if (existingHost != null)
            {
                throw new InvalidOperationException(
                    $"GameObject '{_context.Host.name}' already contains " +
                    $"a {nameof(UnityAudioHost)}.");
            }

            UnityAudioHost host =
                _context.Host.AddComponent<UnityAudioHost>();

            host.Initialize();

            services.AddSingleton(host);
            services.AddSingleton<IAudioBackend, UnityAudioBackend>();
        }
    }
}