using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    // Remembers local ownership only. This receipt never authorizes cloud access.
    internal sealed class GamePlayerProgressSelectionStore
    {
        private readonly IVersionedSaveService _save;

        internal GamePlayerProgressSelectionStore(IVersionedSaveService save)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
        }

        internal async Task<PlayerProgressProfile> ReadAsync(PlayerProgressProfile guest,
            CancellationToken cancellationToken = default)
        {
            string key = Key(guest);
            VersionedSaveLoadResult<Selection> loaded = await _save.TryLoadAsync<Selection>(
                key, 1, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (loaded.Status == VersionedSaveLoadStatus.NotFound)
            {
                return guest;
            }
            if (!loaded.Success || loaded.Value == null || loaded.Value.Scope != guest.StorageKey)
            {
                throw new InvalidOperationException(
                    "The selected local progress record cannot be read. Restore the local save before continuing.");
            }
            Selection selection = loaded.Value;
            PlayerProgressProfile profile = new PlayerProgressProfile(selection.Environment,
                selection.Authority, selection.Subject, selection.Kind);
            if (profile.StorageKey != selection.ProfileKey ||
                profile.Kind == PlayerProgressProfileKind.Guest && profile.StorageKey != guest.StorageKey)
            {
                throw new InvalidOperationException("The selected local progress identity is invalid.");
            }
            return profile;
        }

        internal Task WriteAsync(PlayerProgressProfile guest, PlayerProgressProfile profile,
            CancellationToken cancellationToken = default)
        {
            string key = Key(guest);
            if (profile == null || profile.Kind == PlayerProgressProfileKind.Guest &&
                profile.StorageKey != guest.StorageKey)
            {
                throw new ArgumentException("The selected profile must belong to this local context.", nameof(profile));
            }
            return _save.SaveAsync(key, new Selection
            {
                Scope = guest.StorageKey,
                Environment = profile.EnvironmentId,
                Authority = profile.Authority,
                Subject = profile.SubjectId,
                Kind = profile.Kind,
                ProfileKey = profile.StorageKey
            }, 1, cancellationToken);
        }

        private static string Key(PlayerProgressProfile guest)
        {
            if (guest == null || guest.Kind != PlayerProgressProfileKind.Guest)
            {
                throw new ArgumentException("A local guest context is required.", nameof(guest));
            }
            return guest.StorageKey + "-selected-profile";
        }

        [Serializable]
        private sealed class Selection
        {
            public string Scope;
            public string Environment;
            public string Authority;
            public string Subject;
            public PlayerProgressProfileKind Kind;
            public string ProfileKey;
        }
    }
}
