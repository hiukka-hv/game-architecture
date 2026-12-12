using System;
using Game.Gameplay;
using Game.Persistent;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;

namespace Game.Mission
{
    /// <summary>
    /// The mission's gameplay route content: loads <see cref="MissionModeConfig"/> when gameplay opens, checks it and
    /// its input, and builds the session factory from it. Mission code reads them with <c>Require&lt;T&gt;()</c>;
    /// they are released after the gameplay scene unloads. Save-backed services are made per scene with
    /// <see cref="CreateResults"/> and <see cref="CreateRewardedAdClaims"/>, since player progress lives in the
    /// persistent scope, not the application root. Main thread only.
    /// </summary>
    public sealed class MissionContentLoader : GameplayRouteContentLoader<MissionModeConfig>
    {
        private readonly string _address;
        private readonly MissionCommitRetryConfig _retry;

        public MissionContentLoader(
            GameplayConfig gameplay,
            IServiceProvider application,
            string address,
            MissionCommitRetryConfig retry)
            : base(gameplay, application)
        {
            _address = string.IsNullOrWhiteSpace(address)
                ? throw new ArgumentException("Mission config address is required.", nameof(address))
                : address;
            // A copy, so later edits to the serialized policy do not change a loader already composed.
            _retry = new MissionCommitRetryConfig((retry ?? new MissionCommitRetryConfig()).MaxAttempts);
        }

        protected override string Address => _address;

        protected override object[] Build(MissionModeConfig config)
        {
            config.Validate();
            Resolve<IInputService>().GetMap(config.InputMapId)
                .GetValueAction<System.Numerics.Vector2>(config.MoveActionId);
            var sessions = new MissionSessionFactory(
                config.MissionConfig,
                config.MissionSnapshotChannel,
                Resolve<IUnityGameObjectPoolService>(),
                Resolve<IUnityLifecycle>(),
                Resolve<IScheduler>(),
                Resolve<IGameClock>(),
                Resolve<IMainThreadDispatcher>());
            return new object[] { config, config.MissionConfig, config.MissionSnapshotChannel, sessions };
        }

        /// <summary>The mission result store over the given player progress, with this feature's retry policy.</summary>
        internal MissionResultRepository CreateResults(GamePlayerProgressService progress) =>
            new MissionResultRepository(progress ?? throw new ArgumentNullException(nameof(progress)), _retry);

        /// <summary>The rewarded ad claim for the loaded mission settings; only while gameplay is open.</summary>
        internal MissionRewardedAdClaimService CreateRewardedAdClaims(
            GamePlayerProgressService progress, IAdvertisingService advertising)
        {
            MissionModeConfig config = Require<MissionModeConfig>();
            return new MissionRewardedAdClaimService(
                advertising ?? throw new ArgumentNullException(nameof(advertising)),
                new MissionRewardRepository(progress ?? throw new ArgumentNullException(nameof(progress)), _retry),
                config.RewardedAdPlacementId,
                config.RewardedAdCoinAmount);
        }
    }
}
