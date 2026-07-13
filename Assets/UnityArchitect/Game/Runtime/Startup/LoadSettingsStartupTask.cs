using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Startup;

namespace Game.Startup
{
    public sealed class LoadSettingsStartupTask :
        IStartupTask
    {
        private readonly ISaveService _saveService;
        private readonly GameSettings _settings;
        private readonly string _saveKey;

        public int Order { get; }

        public LoadSettingsStartupTask(
            ISaveService saveService,
            GameSettings settings,
            string saveKey,
            int order)
        {
            _saveService = saveService
                ?? throw new ArgumentNullException(
                    nameof(saveService));

            _settings = settings
                ?? throw new ArgumentNullException(
                    nameof(settings));

            if (string.IsNullOrWhiteSpace(
                    saveKey))
            {
                throw new ArgumentException(
                    "Settings save key cannot be empty.",
                    nameof(saveKey));
            }

            _saveKey = saveKey;
            Order = order;
        }

        public async Task ExecuteAsync(
            CancellationToken cancellationToken = default)
        {
            SaveLoadResult<GameSettingsData> result =
                await _saveService
                    .TryLoadAsync<GameSettingsData>(
                        _saveKey,
                        cancellationToken);

            if (!result.Success ||
                result.Value == null)
            {
                _settings.ApplyDefaults();

                return;
            }

            _settings.Apply(
                result.Value);
        }
    }
}