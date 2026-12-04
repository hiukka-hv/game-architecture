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
    }
}
