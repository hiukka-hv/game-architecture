using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.RemoteConfig;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "RefreshRemoteConfigStep",
        menuName =
            "Unity Architect/Game Flow/Steps/Refresh Remote Config")]
    public sealed class RefreshRemoteConfigGameFlowStep :
        GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IRemoteConfigService remoteConfig =
                context.GetRequiredService<
                    IRemoteConfigService>();
            RemoteConfigFeatureFlagSynchronizer synchronizer =
                context.GetRequiredService<
                    RemoteConfigFeatureFlagSynchronizer>();

            context.ReportProgress(
                0f,
                "Loading Remote Config");

            Exception failure = null;

            try
            {
                await remoteConfig
                    .RefreshAsync(cancellationToken)
                    .AsUniTask();
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            cancellationToken.ThrowIfCancellationRequested();
            synchronizer.Apply(remoteConfig.Current);

            if (failure != null)
            {
                ExceptionDispatchInfo
                    .Capture(failure)
                    .Throw();
            }

            context.ReportProgress(
                1f,
                remoteConfig.Current.Origin ==
                    RemoteConfigOrigin.Remote
                    ? "Remote Config ready"
                    : "Remote Config fallback ready");
        }
    }
}
