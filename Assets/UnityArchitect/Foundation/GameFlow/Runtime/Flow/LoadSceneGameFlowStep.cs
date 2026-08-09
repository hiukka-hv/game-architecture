using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.GameFlow.Scene;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;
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

            string progressMessage =
                $"Loading {scene.Id}";

            await sceneService
                .LoadAsync(
                    scene,
                    activateOnLoad,
                    setAsActiveScene,
                    new SceneLoadProgress(
                        context,
                        progressMessage),
                    cancellationToken)
                .AsUniTask();
        }

        private sealed class SceneLoadProgress : IProgress<float>
        {
            private readonly GameFlowContext _context;
            private readonly string _message;

            public SceneLoadProgress(
                GameFlowContext context,
                string message)
            {
                _context = context
                    ?? throw new ArgumentNullException(nameof(context));
                _message = message
                    ?? throw new ArgumentNullException(nameof(message));
            }

            public void Report(float value)
            {
                _context.ReportProgress(
                    value,
                    _message);
            }
        }
    }
}
