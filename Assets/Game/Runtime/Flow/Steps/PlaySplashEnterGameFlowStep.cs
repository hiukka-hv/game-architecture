using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Splash;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(
        fileName = "PlaySplashEnterStep",
        menuName = "Unity Architect/Game Flow/Steps/Play Splash Enter")]
    public sealed class PlaySplashEnterGameFlowStep :
        GameFlowStep
    {
        public override UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            return context
                .GetRequiredService<ISplashFlow>()
                .PlayEnterAsync(cancellationToken);
        }
    }
}
