using UnityEngine;
using Game.Debugging;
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
            services.AddSingletonToCollection<ISceneServiceLifetime>(
                serviceProvider => new DebugDataEditorRegistration(
                    serviceProvider.GetService(typeof(DebugDataEditorRegistry)) as DebugDataEditorRegistry,
                    () => new IDebugDataEditor[]
                    {
                        new RuntimeDebugDataEditor<MissionRewardData>(
                            "gameplay_mission_rewards",
                            serviceProvider.GetRequiredService<MissionRewardRepository>().ReadDebugDataAsync,
                            serviceProvider.GetRequiredService<MissionRewardRepository>().WriteDebugDataAsync,
                            () => DebugDataCapabilities.Apply | DebugDataCapabilities.Save),
                        new RuntimeDebugDataEditor<MissionResultData>(
                            "gameplay_mission_best",
                            serviceProvider.GetRequiredService<MissionResultRepository>().ReadDebugDataAsync,
                            serviceProvider.GetRequiredService<MissionResultRepository>().WriteDebugDataAsync,
                            () => DebugDataCapabilities.Apply | DebugDataCapabilities.Save)
                    }));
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
