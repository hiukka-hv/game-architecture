using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow.Scene;
using UnityEngine;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.GameFlow
{
    [CreateAssetMenu(
        fileName = "LoadSceneStep",
        menuName = "Unity Architect/Game Flow/Steps/Scene/Load Scene")]
    public sealed class LoadSceneGameFlowStep :
        GameFlowStep
    {
        [SerializeField]
        private GameScene scene;

        [SerializeField]
        private bool activateOnLoad;

        [SerializeField]
        private bool setAsActiveScene;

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

            if (sceneService.IsLoaded(scene))
            {
                return;
            }

            await sceneService
                .LoadAsync(
                    scene,
                    activateOnLoad,
                    setAsActiveScene,
                    cancellationToken)
                .AsUniTask();
        }
    }
}
