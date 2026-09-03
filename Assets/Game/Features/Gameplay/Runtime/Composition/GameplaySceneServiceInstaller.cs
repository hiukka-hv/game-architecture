using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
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
            services.AddSingleton<MissionRewardRepository>(
                serviceProvider => new MissionRewardRepository(
                    serviceProvider.GetRequiredService<
                        IVersionedSaveService>()));
            services.AddSingleton<MissionRewardedAdClaimService>(
                serviceProvider =>
                {
                    GameplayConfig config = serviceProvider
                        .GetRequiredService<GameplayConfig>();
                    return new MissionRewardedAdClaimService(
                        serviceProvider.GetRequiredService<
                            IAdvertisingService>(),
                        serviceProvider.GetRequiredService<
                            MissionRewardRepository>(),
                        config.RewardedAdPlacementId,
                        config.RewardedAdCoinAmount);
                });
        }
    }
}
