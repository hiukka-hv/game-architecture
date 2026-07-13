using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;
using UnityArchitect.GameFlow.Scene;

namespace Game.Startup
{
    public sealed class LoadStartupSceneStartupTask :
        IStartupTask
    {
        private readonly ISceneService _sceneService;
        private readonly GameScene _scene;

        public int Order { get; }

        public LoadStartupSceneStartupTask(
            ISceneService sceneService,
            GameScene scene,
            int order)
        {
            _sceneService = sceneService
                ?? throw new ArgumentNullException(nameof(sceneService));

            _scene = scene != null
                ? scene
                : throw new ArgumentNullException(nameof(scene));

            _scene.Validate();
            Order = order;
        }

        public async Task ExecuteAsync(
            CancellationToken cancellationToken = default)
        {
            if (_sceneService.IsLoaded(_scene))
            {
                return;
            }

            await _sceneService.LoadAsync(
                _scene,
                activateOnLoad: true,
                cancellationToken: cancellationToken);
        }
    }
}
