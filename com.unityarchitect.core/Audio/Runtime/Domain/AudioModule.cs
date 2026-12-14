using System;
using System.Collections.Generic;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Systems.Audio
{
    /// <summary>Registers the audio service in the application module collection.</summary>
    public sealed class AudioModule : IModule
    {
        private static readonly IReadOnlyList<Type> EmptyDependencies = Array.Empty<Type>();

        public IReadOnlyList<Type> Dependencies => EmptyDependencies;

        public void ConfigureServices(ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddAudioServices();
        }
    }
}
