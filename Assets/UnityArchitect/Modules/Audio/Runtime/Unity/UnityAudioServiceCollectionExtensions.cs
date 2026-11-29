using System;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Audio;

namespace UnityArchitect.Platforms.Unity.Audio
{
    public static class UnityAudioServiceCollectionExtensions
    {
        public static ServiceCollection AddUnityAudio(
            this ServiceCollection services,
            UnityAudioHost host)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            host.Initialize();

            services.AddSingleton(host);
            services.AddSingleton<UnityAudioBackend>();
            services.AddSingleton<IAudioBackend>(
                provider => provider.GetRequiredService<UnityAudioBackend>());
            services.AddSingleton<IAudioSfxBank>(
                provider => provider.GetRequiredService<UnityAudioBackend>());
            services.AddSingleton<IAudioSuspension>(
                provider => provider.GetRequiredService<UnityAudioBackend>());

            return services;
        }
    }
}
