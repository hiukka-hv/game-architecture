using System;
using Game.Settings;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Startup;

namespace Game.Startup
{
    public sealed class LoadSettingsStartupContributor :
        ICoreStartupTaskContributor
    {
        private readonly ISaveService _saveService;
        private readonly GameSettings _settings;
        private readonly GameStartupConfig _config;

        public LoadSettingsStartupContributor(
            ISaveService saveService,
            GameSettings settings,
            GameStartupConfig config)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(nameof(saveService));

            _settings = settings
                ?? throw new ArgumentNullException(nameof(settings));

            _config = config
                ?? throw new ArgumentNullException(nameof(config));
        }

        public void AddTasks(
            StartupTaskCollection tasks)
        {
            if (tasks == null)
            {
                throw new ArgumentNullException(nameof(tasks));
            }

            tasks.Add(
                new LoadSettingsStartupTask(
                    _saveService,
                    _settings,
                    _config.SettingsSaveKey,
                    _config.LoadSettingsOrder));
        }
    }
}
