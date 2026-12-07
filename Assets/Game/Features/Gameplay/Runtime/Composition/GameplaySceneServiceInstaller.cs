using UnityEngine;
using Game.Persistent;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;

namespace Game.Gameplay
{
    [AddComponentMenu("Game/Gameplay/Scene Services")]
    [DisallowMultipleComponent]
    public sealed class GameplaySceneServiceInstaller :
        UnitySceneServiceInstaller
    {
        [SerializeField]
        private MissionCommitRetryConfig commitRetry = new MissionCommitRetryConfig();

        protected override void ValidateConfiguration()
        {
            (commitRetry ?? new MissionCommitRetryConfig()).Validate();
        }

        protected override void ConfigureServices(
            ServiceCollection services)
        {
            // Gameplay route content, loaded before this scene initializes and released after it unloads.
            services.AddSingleton(serviceProvider => Content(serviceProvider).Require<MissionModeConfig>());
            services.AddSingleton(serviceProvider => Content(serviceProvider).Require<MissionConfig>());
            services.AddSingleton(serviceProvider => Content(serviceProvider).Require<MissionSnapshotEventChannel>());
            services.AddSingleton(serviceProvider => Content(serviceProvider).Require<MissionSessionFactory>());

            MissionCommitRetryConfig captured = new MissionCommitRetryConfig(
                (commitRetry ?? new MissionCommitRetryConfig()).MaxAttempts);
            services.AddSingleton<MissionResultRepository>(
                serviceProvider => new MissionResultRepository(
                    serviceProvider.GetRequiredService<GamePlayerProgressService>(), captured));
            services.AddSingleton<MissionRewardRepository>(
                serviceProvider => new MissionRewardRepository(
                    serviceProvider.GetRequiredService<
                        GamePlayerProgressService>(), captured));
            services.AddSingleton<MissionRewardedAdClaimService>(
                serviceProvider =>
                {
                    MissionModeConfig config = serviceProvider
                        .GetRequiredService<MissionModeConfig>();
                    return new MissionRewardedAdClaimService(
                        serviceProvider.GetRequiredService<
                            IAdvertisingService>(),
                        serviceProvider.GetRequiredService<
                            MissionRewardRepository>(),
                        config.RewardedAdPlacementId,
                        config.RewardedAdCoinAmount);
                });
        }

        private static IGameplayContent Content(System.IServiceProvider serviceProvider) =>
            serviceProvider.GetRequiredService<IGameplayContent>();
    }
}
