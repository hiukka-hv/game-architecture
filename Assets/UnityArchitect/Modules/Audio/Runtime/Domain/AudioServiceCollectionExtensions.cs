using System;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Systems.Audio
{
    public static class AudioServiceCollectionExtensions
    {
        public static ServiceCollection AddAudioServices(
            this ServiceCollection services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            services.AddSingleton<IAudioService, AudioService>();

            return services;
        }
    }
}
