using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace Game.Settings
{
    public interface IGameSettingsPersistence
    {
        event Action Changed;

        string SaveKey { get; }
        GameSettingsPersistenceState State { get; }
        VersionedSaveLoadStatus? LastLoadStatus { get; }
        bool IsDirty { get; }
        bool CanWrite { get; }
        DateTimeOffset? LastSavedAtUtc { get; }
        string LastError { get; }

        Task<VersionedSaveLoadStatus> LoadAsync(
            string key,
            CancellationToken cancellationToken = default);

        Task SaveNowAsync(
            CancellationToken cancellationToken = default);

        Task FlushAsync(
            CancellationToken cancellationToken = default);
    }

    public enum GameSettingsPersistenceState
    {
        NotLoaded = 0,
        Ready = 1,
        ReadOnlyNewerSchema = 2,
        ReadOnlyMigrationMissing = 3,
        Failed = 4
    }
}
