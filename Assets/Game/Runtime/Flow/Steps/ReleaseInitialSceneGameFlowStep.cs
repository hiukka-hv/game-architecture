using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace Game.Flow
{
    [CreateAssetMenu(fileName = "ReleaseInitialSceneGameFlowStep", menuName = "Unity Architect/Game Flow/Steps/Release Initial Scene")]
    public sealed class ReleaseInitialSceneGameFlowStep : GameFlowStep
    {
        /// <summary>Awaits the shared initial scene release, including committed unload settlement.</summary>
        public override UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            return context.GetRequiredService<IInitialSceneReleaseService>().ReleaseAsync(cancellationToken);
        }
    }
}
