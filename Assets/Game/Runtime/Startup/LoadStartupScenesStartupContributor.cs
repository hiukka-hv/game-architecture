using System;
using Game.Bootstrap;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;

namespace Game.Startup
{
    public sealed class LoadStartupScenesStartupContributor :
        ICoreStartupTaskContributor
    {
        private readonly ISceneService _sceneService;
        private readonly SceneCatalog _sceneCatalog;
        private readonly GameStartupConfig _startupConfig;

        public LoadStartupScenesStartupContributor(
            ISceneService sceneService,
            SceneCatalog sceneCatalog,
            GameStartupConfig startupConfig)
        {
            _sceneService = sceneService
                ?? throw new ArgumentNullException(nameof(sceneService));

            _sceneCatalog = sceneCatalog
                ?? throw new ArgumentNullException(nameof(sceneCatalog));

            _startupConfig = startupConfig
                ?? throw new ArgumentNullException(nameof(startupConfig));
        }

        public void AddTasks(
            StartupTaskCollection tasks)
        {
            if (tasks == null)
            {
                throw new ArgumentNullException(nameof(tasks));
            }

            for (int index = 0;
                 index < _sceneCatalog.Scenes.Count;
                 index++)
            {
                GameScene scene = _sceneCatalog.Scenes[index];

                if (!scene.LoadAtStartup)
                {
                    continue;
                }

                tasks.Add(
                    new LoadStartupSceneStartupTask(
                        _sceneService,
                        scene,
                        _startupConfig.LoadStartupScenesOrder));
            }
        }
    }
}
