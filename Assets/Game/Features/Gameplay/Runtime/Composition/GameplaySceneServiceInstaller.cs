using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Save;

namespace Game.Gameplay
{
    [AddComponentMenu("Game/Gameplay/Scene Services")]
    [DisallowMultipleComponent]
    public sealed class GameplaySceneServiceInstaller :
        UnitySceneServiceInstaller
    {
        protected override void ConfigureServices(
            ServiceCollection services)
        {
            services.AddSingleton<MissionResultRepository>(
                serviceProvider => new MissionResultRepository(
                    serviceProvider.GetRequiredService<ISaveService>()));
        }
    }
}
