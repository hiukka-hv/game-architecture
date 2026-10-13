using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Flow
{
    public sealed class RevealEntryGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            // Earlier pipeline steps own loading/preparation. Keep coverage until they commit.
            await context.GetRequiredService<ITransitionService>().RevealAsync(cancellationToken);
            await context.GetRequiredService<IInitialSceneReleaseService>().ReleaseAsync(cancellationToken);
        }
    }
}
