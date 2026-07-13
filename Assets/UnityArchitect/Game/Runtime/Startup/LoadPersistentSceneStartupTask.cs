using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;

namespace Game.Startup
{
    public sealed class LoadPersistentSceneStartupTask :
        IStartupTask
    {
        private readonly ISceneService _sceneService;
        private readonly string _sceneId;

        public int Order { get; }

        public LoadPersistentSceneStartupTask(
            ISceneService sceneService,
            string sceneId,
            int order)
        {
            _sceneService = sceneService
                ?? throw new ArgumentNullException(
                    nameof(sceneService));

            if (string.IsNullOrWhiteSpace(
                    sceneId))
            {
                throw new ArgumentException(
                    "Persistent scene id cannot be empty.",
                    nameof(sceneId));
            }

            _sceneId = sceneId;
            Order = order;
        }

        public async Task ExecuteAsync(
            CancellationToken cancellationToken = default)
        {
            if (_sceneService.IsLoaded(
                    _sceneId))
            {
                return;
            }

            SceneRequest request =
                new SceneRequestBuilder(
                        _sceneId)
                    .ActivateOnLoad()
                    .Build();

            await _sceneService.LoadAsync(
                request,
                cancellationToken);
        }
    }
}