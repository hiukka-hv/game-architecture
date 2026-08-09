using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow.Scene;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.GameFlow
{
    [CreateAssetMenu(
        fileName = "PrepareSceneStep",
        menuName = "Unity Architect/Game Flow/Steps/Scene/Prepare Scene")]
    public sealed class PrepareSceneGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private GameScene scene;

        [SerializeField]
        private bool setAsActiveScene = true;

        public override void Validate()
        {
            Require(scene, nameof(scene))
                .Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            context.ReportProgress(
                0f,
                $"Preparing {scene.Id}");

            await context
                .GetRequiredService<ISceneService>()
                .PrepareAsync(
                    scene,
                    setAsActiveScene,
                    cancellationToken)
                .AsUniTask();
        }
    }
}
