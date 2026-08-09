using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow.Scene;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.GameFlow
{
    [CreateAssetMenu(
        fileName = "UnloadSceneStep",
        menuName = "Unity Architect/Game Flow/Steps/Scene/Unload Scene")]
    public sealed class UnloadSceneGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private GameScene scene;

        public override void Validate()
        {
            Require(scene, nameof(scene))
                .Validate();
        }

        public override async UniTask ExecuteAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default)
        {
            ISceneService sceneService =
                context.GetRequiredService<ISceneService>();

            if (!sceneService.IsLoaded(scene))
            {
                return;
            }

            await sceneService
                .UnloadAsync(
                    scene,
                    cancellationToken)
                .AsUniTask();
        }
    }
}
