using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Analytics;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "InitializeAnalyticsGameFlowStep",
        menuName =
            "Unity Architect/Game Flow/Steps/Initialize Analytics")]
    public sealed class InitializeAnalyticsGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IAnalyticsService service =
                context.GetRequiredSharedService<IAnalyticsService>();

            context.ReportProgress(0f, "Initializing Analytics");
            await service.InitializeAsync(cancellationToken).AsUniTask();

            AnalyticsServiceSnapshot snapshot = service.Current;
            context.ReportProgress(
                1f,
                snapshot.State == AnalyticsServiceState.Ready
                    ? snapshot.CollectionEnabled
                        ? "Analytics ready"
                        : "Analytics collection disabled"
                    : $"Analytics {snapshot.State.ToString().ToLowerInvariant()}");
        }
    }
}
