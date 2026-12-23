using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "RefreshRemoteConfigGameFlowStep",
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
                context.GetRequiredSharedService<
                    IRemoteConfigService>();
            context.ReportProgress(
                0f,
                "Loading Remote Config");

            await remoteConfig
                .RefreshAsync(cancellationToken)
                .AsUniTask();

            if (!string.IsNullOrEmpty(remoteConfig.LastError))
            {
                Debug.LogWarning(remoteConfig.LastError);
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
