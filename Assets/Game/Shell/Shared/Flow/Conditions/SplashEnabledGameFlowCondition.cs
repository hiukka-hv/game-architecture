using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Splash;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "SplashEnabledGameFlowCondition",
        menuName = "Unity Architect/Game Flow/Conditions/Splash Enabled")]
    public sealed class SplashEnabledGameFlowCondition :
        GameFlowCondition
    {
        public override UniTask<bool> EvaluateAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            SplashConfig splashConfig =
                context.GetRequiredService<SplashConfig>();

            return UniTask.FromResult(
                splashConfig.Enabled);
        }
    }
}
