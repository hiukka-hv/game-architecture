using System.Threading;
using Cysharp.Threading.Tasks;
using Game.Scene;
using UnityEngine;
using UnityArchitect.Systems.Scene;

namespace Game.Flow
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
