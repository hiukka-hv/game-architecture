using Game.Bootstrap;
using System;
using System.Collections.Generic;
using Game.GameDebug;
using Game.Persistent;
using Game.Tracking;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Audio;

namespace Game.Rewards
{
    /// <summary>
    /// Adds the wallet and the reward service. Features extend it from their own installers:
    /// <c>services.AddSingletonToCollection&lt;IRewardHandler&gt;(…)</c> for new reward kinds and
    /// <c>IRewardGrantObserver</c> to hear grants.
    /// </summary>
    [AddComponentMenu("Game/Persistent Services/Rewards")]
    [DisallowMultipleComponent]
    public sealed class RewardsServiceInstaller : UnitySceneServiceInstaller
    {
        private static readonly IReadOnlyList<Type> InstallerDependencies = new[] { typeof(PlayerProgressInstaller) };

        [SerializeField]
        private RewardsConfig configuration;

        public override IReadOnlyList<Type> Dependencies => InstallerDependencies;

        protected override void PrepareConfiguration(IServiceProvider parentProvider)
        {
            GameConfigOverrides overrides = GameConfigOverrides.From(parentProvider);
            configuration = overrides.Resolve(configuration);
        }

        protected override void ValidateConfiguration()
        {
            Require(configuration, nameof(configuration)).Validate();
        }

        protected override void ConfigureServices(ServiceCollection services)
        {
            services.AddSingleton(configuration);
            services.AddSingletonToCollection<IPlayerProgressDefinitionContributor>(
                provider => new RewardsProgressContributor());
            services.AddSingletonToCollection<IRewardHandler>(
                provider => new CurrencyRewardHandler(configuration.CurrencyIds));
            services.AddSingleton(provider =>
                new RewardAnalyticsObserver(provider.GetService<IAnalyticsService>(), configuration.CurrencyIds,
                    provider.GetService<TrackingConfig>()));
            services.AddSingletonToCollection<IRewardGrantObserver>(
                provider => provider.GetRequiredService<RewardAnalyticsObserver>());
            services.AddSingleton(provider =>
            {
                var wallet = new Wallet(provider.GetRequiredService<GamePlayerProgressService>());
                wallet.Spent += provider.GetRequiredService<RewardAnalyticsObserver>().OnSpent;
                return wallet;
            });
            services.AddSingleton(provider => new RewardService(
                provider.GetRequiredService<GamePlayerProgressService>(),
                provider.GetServicesFromAllScopes<IRewardHandler>(),
                provider.GetServicesFromAllScopes<IRewardGrantObserver>()));
            services.AddSingleton(provider => new RewardIcons(configuration,
                provider.GetServicesFromAllScopes<IRewardHandler>()));
            services.AddSingletonToCollection<IRewardPresentationStyle>(provider =>
                new FlyRewardPresentationStyle(configuration, provider.GetService<IAudioService>()));
            services.AddSingleton(provider => new RewardPresentationService(configuration,
                provider.GetServicesFromAllScopes<IRewardPresentationStyle>(),
                provider.GetRequiredService<RewardIcons>()));
            services.AddSingleton<IRewardPresentationService>(provider =>
                provider.GetRequiredService<RewardPresentationService>());
            services.AddSingleton<IRewardTargetRegistry>(provider =>
                provider.GetRequiredService<RewardPresentationService>());
            services.AddSingleton(provider => new RewardBalances(provider.GetRequiredService<Wallet>(),
                provider.GetRequiredService<GamePlayerProgressService>(),
                provider.GetServicesFromAllScopes<IRewardHandler>(), configuration.CurrencyIds));
            services.AddSingleton(provider => new RewardClaims(provider.GetRequiredService<RewardService>(),
                provider.GetService<IRewardPresentationService>(), provider.GetService<GameRewardedAds>()));
            services.AddSingletonToCollection<ITrackingUserPropertySource>(provider =>
                new WalletUserPropertySource(provider.GetRequiredService<Wallet>(), configuration.CurrencyIds));
            services.AddSingletonToCollection<ITrackingUserPropertySource>(provider =>
                new RewardBalanceUserPropertySource(provider.GetRequiredService<GamePlayerProgressService>(),
                    provider.GetServicesFromAllScopes<IRewardHandler>(), provider.GetService<TrackingConfig>()));
            services.AddSingletonToCollection<IGameDebugSection>(provider => new RewardsDebugSection(
                provider.GetRequiredService<RewardService>(), provider.GetRequiredService<Wallet>(), configuration));
        }
    }
}
