using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Save;

namespace Game.Debugging
{
    [Serializable]
    internal sealed class DebugSavePayload
    {
        public string Message;
        public long TimestampUtc;
        public int Sequence;
    }

    internal sealed class SaveDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _key = "debug_probe";
        private string _result = "Not executed";
        private int _sequence;
        private bool _migrationRegistered;

        public string Id => "save";
        public string DisplayName => "Save";
        public int Order => 20;

        public SaveDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Save Storage")
                .TextField("Key", () => _key, value => _key = NormalizeKey(value), "debug_probe")
                .Value("Result", () => _result)
                .Button("Exists", CheckExistsAsync)
                .Button("Write Test Payload", WriteAsync)
                .Button("Read Test Payload", ReadAsync)
                .Button("Write Schema 1 Payload", WriteVersionedAsync)
                .Button("Read/Migrate to Schema 1", ReadVersionedAsync)
                .Button("Delete Key", DeleteAsync, true)
                .Button("Delete All Saves", DeleteAllAsync, true)
                .Header("Settings Persistence")
                .Value("State", GetSettingsPersistenceState)
                .Value("Dirty / Writable", GetSettingsPersistenceFlags)
                .Value("Last Saved UTC", GetSettingsLastSaved)
                .Value("Last Error", GetSettingsPersistenceError)
                .Button("Save Settings Now", SaveSettingsNowAsync)
                .Button("Flush Settings", FlushSettingsAsync)
                .Build();
        }

        private async Task CheckExistsAsync(CancellationToken token)
        {
            bool exists = await SaveService().ExistsAsync(RequireKey(), token);
            _result = exists ? "Exists" : "Not found";
        }

        private async Task WriteAsync(CancellationToken token)
        {
            DebugSavePayload payload = new DebugSavePayload
            {
                Message = "Unity Architect debug payload",
                TimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Sequence = ++_sequence
            };

            await SaveService().SaveAsync(RequireKey(), payload, token);
            _result = $"Saved sequence {payload.Sequence}";
        }

        private async Task ReadAsync(CancellationToken token)
        {
            SaveLoadResult<DebugSavePayload> result =
                await SaveService().TryLoadAsync<DebugSavePayload>(
                    RequireKey(),
                    token);

            _result = result.Status == SaveLoadStatus.Succeeded
                ? $"Loaded #{result.Value.Sequence}: {result.Value.Message}"
                : FormatSaveFailure(result.Status.ToString(), result.Error);
        }

        private async Task WriteVersionedAsync(CancellationToken token)
        {
            EnsureDebugMigration();

            DebugSavePayload payload = new DebugSavePayload
            {
                Message = "Versioned debug payload",
                TimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Sequence = ++_sequence
            };

            await _services.Get<IVersionedSaveService>().SaveAsync(
                RequireKey(),
                payload,
                1,
                token);

            _result = $"Saved schema 1 sequence {payload.Sequence}";
        }

        private async Task ReadVersionedAsync(CancellationToken token)
        {
            EnsureDebugMigration();

            VersionedSaveLoadResult<DebugSavePayload> result =
                await _services.Get<IVersionedSaveService>()
                    .TryLoadAsync<DebugSavePayload>(
                        RequireKey(),
                        1,
                        token);

            _result = result.Status == VersionedSaveLoadStatus.Succeeded
                ? $"Loaded #{result.Value.Sequence}, stored schema " +
                  $"{result.StoredSchemaVersion}, migrated={result.WasMigrated}"
                : FormatSaveFailure(
                    $"{result.Status} (stored {result.StoredSchemaVersion})",
                    result.Error);
        }

        private async Task DeleteAsync(CancellationToken token)
        {
            await SaveService().DeleteAsync(RequireKey(), token);
            _result = "Deleted";
        }

        private async Task DeleteAllAsync(CancellationToken token)
        {
            await SaveService().DeleteAllAsync(token);
            _result = "All saves deleted";
        }

        private ISaveService SaveService() => _services.Get<ISaveService>();

        private string GetSettingsPersistenceState()
        {
            IGameSettingsPersistence persistence =
                _services.TryGet<IGameSettingsPersistence>();

            return persistence == null
                ? "Unavailable"
                : $"{persistence.State} / " +
                  $"{persistence.LastLoadStatus?.ToString() ?? "Not loaded"}";
        }

        private string GetSettingsPersistenceFlags()
        {
            IGameSettingsPersistence persistence =
                _services.TryGet<IGameSettingsPersistence>();

            return persistence == null
                ? "Unavailable"
                : $"{persistence.IsDirty} / {persistence.CanWrite}";
        }

        private string GetSettingsLastSaved()
        {
            DateTimeOffset? value = _services
                .TryGet<IGameSettingsPersistence>()?
                .LastSavedAtUtc;

            return value.HasValue
                ? value.Value.ToString("O")
                : "Never";
        }

        private string GetSettingsPersistenceError()
        {
            string error = _services
                .TryGet<IGameSettingsPersistence>()?
                .LastError;

            return string.IsNullOrWhiteSpace(error)
                ? "None"
                : error.Split('\n')[0].TrimEnd('\r');
        }

        private Task SaveSettingsNowAsync(CancellationToken token)
        {
            return _services.Get<IGameSettingsPersistence>()
                .SaveNowAsync(token);
        }

        private Task FlushSettingsAsync(CancellationToken token)
        {
            return _services.Get<IGameSettingsPersistence>()
                .FlushAsync(token);
        }

        private void EnsureDebugMigration()
        {
            if (_migrationRegistered)
            {
                return;
            }

            _services.Get<ISaveMigrationRegistry>()
                .Register<DebugSavePayload>(
                    0,
                    1,
                    value => value);

            _migrationRegistered = true;
        }

        private string RequireKey()
        {
            try
            {
                SaveKeyValidator.Validate(_key);
                return _key;
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException(
                    exception.Message,
                    exception);
            }
        }

        private static string FormatSaveFailure(
            string status,
            string error)
        {
            return string.IsNullOrWhiteSpace(error)
                ? status
                : status + ": " + error;
        }

        private static string NormalizeKey(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            char[] buffer = new char[value.Length];
            int count = 0;

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (char.IsLetterOrDigit(character) || character == '-' || character == '_')
                {
                    buffer[count++] = character;
                }
            }

            return new string(buffer, 0, count);
        }
    }

}
