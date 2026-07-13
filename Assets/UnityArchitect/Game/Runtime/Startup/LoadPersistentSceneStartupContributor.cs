using System;
using Game.Flow;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Startup;

namespace Game.Startup
{
    public sealed class LoadPersistentSceneStartupContributor :
        ICoreStartupTaskContributor
    {
        private readonly ISceneService _sceneService;
        private readonly GameSceneMap _sceneMap;
        private readonly GameStartupConfig _startupConfig;

        public LoadPersistentSceneStartupContributor(
            ISceneService sceneService,
            GameSceneMap sceneMap,
            GameStartupConfig startupConfig)
        {
            _sceneService = sceneService
                ?? throw new ArgumentNullException(nameof(sceneService));

            _sceneMap = sceneMap
                ?? throw new ArgumentNullException(nameof(sceneMap));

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

            tasks.Add(
                new LoadPersistentSceneStartupTask(
                    _sceneService,
                    _sceneMap.PersistentSceneId,
                    _startupConfig.LoadPersistentSceneOrder));
        }
    }
}
