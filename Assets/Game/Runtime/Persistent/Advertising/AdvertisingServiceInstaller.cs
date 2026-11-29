using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Persistent
{
    [AddComponentMenu("Game/Persistent Services/Advertising")]
    [DisallowMultipleComponent]
    public sealed class AdvertisingServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private AdvertisingConfiguration configuration;

        protected override void ValidateConfiguration()
        {
            Require(configuration, nameof(configuration)).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            var module = new UnityAdvertisingModule(
                configuration,
                presentationGuardFactory: provider =>
                    new GameAdvertisingPresentationGuard(
                        provider.GetRequiredService<
                            IMainThreadDispatcher>(),
                        provider.GetRequiredService<IGameClock>(),
                        provider.GetService<IInputService>(),
                        provider.GetService<IAudioSuspension>()));

            module.ConfigureServices(services);
        }

    }
}
