using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace Game.Flow
{
    /// <summary>
    /// Loads the startup loading scene: the feature set's replacement when there is one, else the shell's.
    /// </summary>
    [CreateAssetMenu(fileName = "LoadLoadingSceneGameFlowStep", menuName = "Unity Architect/Game Flow/Steps/Load Loading Scene")]
    public sealed class LoadLoadingSceneGameFlowStep : GameFlowStep
    {
        [SerializeField]
        private GameScene scene;

        public override void Validate()
        {
            Require(scene, nameof(scene)).Validate();
        }

        public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            ISceneService sceneService = context.GetRequiredService<ISceneService>();
            GameScene loadingScene = StartupLoadingSceneReplacement.Resolve(context, scene);
            var progress = new ContextProgress(context, $"Loading {loadingScene.Id}");
            await sceneService.LoadAsync(loadingScene, true, false, progress, cancellationToken).AsUniTask();
        }

        private sealed class ContextProgress : IProgress<float>
        {
            private readonly GameFlowContext _context;
            private readonly string _message;

            public ContextProgress(GameFlowContext context, string message)
            {
                _context = context;
                _message = message;
            }

            public void Report(float value) => _context.ReportProgress(value, _message);
        }
    }
}
