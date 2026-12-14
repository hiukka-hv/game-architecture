using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Persistent.Analytics.Consent;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "ResolveAnalyticsConsentGameFlowStep",
        menuName =
            "Unity Architect/Game Flow/Steps/Resolve Analytics Consent")]
    public sealed class ResolveAnalyticsConsentGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            IAnalyticsConsentRequirement requirement =
                context.GetRequiredSharedService<
                    IAnalyticsConsentRequirement>();

            if (!requirement.IsEnabled)
            {
                context.ReportProgress(
                    1f,
                    "Analytics consent not configured");
                return;
            }

            context.ReportProgress(0f, "Waiting for Analytics consent");
            await requirement.EnsureDecisionAsync(cancellationToken);
            context.ReportProgress(1f, "Analytics consent resolved");
        }
    }
}
