using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.IAP;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "StartOptionalServicesGameFlowStep",
        menuName = "Unity Architect/Game Flow/Steps/Start Optional Services")]
    public sealed class StartOptionalServicesGameFlowStep : GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();

            IAnalyticsService analytics =
                context.GetRequiredService<IAnalyticsService>();
            IAdvertisingService advertising =
                context.GetRequiredService<IAdvertisingService>();
            IIAPService iap = context.GetRequiredService<IIAPService>();
            OptionalServicesStartup startup =
                context.GetRequiredService<OptionalServicesStartup>();

            startup.Start(
                analytics,
                advertising,
                iap,
                cancellationToken);

            return UniTask.CompletedTask;
        }
    }
}
