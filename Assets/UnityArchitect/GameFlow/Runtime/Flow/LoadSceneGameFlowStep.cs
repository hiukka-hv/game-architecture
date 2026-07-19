using System;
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
                    new SceneLoadProgress(
                        value => context.ReportProgress(
                            value,
                            $"Loading {scene.Id}")),
                    cancellationToken)
                .AsUniTask();
        }

        private sealed class SceneLoadProgress : IProgress<float>
        {
            private readonly Action<float> _report;

            public SceneLoadProgress(Action<float> report)
            {
                _report = report
                    ?? throw new ArgumentNullException(nameof(report));
            }

            public void Report(float value)
            {
                _report(value);
            }
        }
    }
}
