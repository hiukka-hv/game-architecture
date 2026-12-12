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
            if (profile.Kind == PlayerProgressProfileKind.QaCopy)
            {
                // A QA copy is deliberately transient across app restart; retain its local checkpoint separately.
                profile = new PlayerProgressProfile(selection.PreviousEnvironment, selection.PreviousAuthority,
                    selection.PreviousSubject, selection.PreviousKind);
                if (profile.Kind == PlayerProgressProfileKind.QaCopy ||
                    profile.StorageKey != selection.PreviousProfileKey ||
                    profile.Kind == PlayerProgressProfileKind.Guest && profile.StorageKey != guest.StorageKey)
                {
                    throw new InvalidOperationException("The QA return profile is invalid. Restore its local receipt.");
                }
            }
            return profile;
        }

        internal Task WriteAsync(PlayerProgressProfile guest, PlayerProgressProfile profile,
            CancellationToken cancellationToken = default)
        {
            string key = Key(guest);
            if (profile == null || profile.Kind == PlayerProgressProfileKind.QaCopy ||
                profile.Kind == PlayerProgressProfileKind.Guest &&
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

        internal Task WriteQaAsync(PlayerProgressProfile guest, PlayerProgressProfile copy,
            PlayerProgressProfile previous, CancellationToken cancellationToken = default)
        {
            string key = Key(guest);
            if (copy == null || copy.Kind != PlayerProgressProfileKind.QaCopy || previous == null ||
                previous.Kind == PlayerProgressProfileKind.QaCopy || copy.EnvironmentId != previous.EnvironmentId ||
                previous.Kind == PlayerProgressProfileKind.Guest && previous.StorageKey != guest.StorageKey)
            {
                throw new ArgumentException("A QA copy requires its exact prior local profile.");
            }
            return _save.SaveAsync(key, new Selection
            {
                Scope = guest.StorageKey,
                Environment = copy.EnvironmentId,
                Authority = copy.Authority,
                Subject = copy.SubjectId,
                Kind = copy.Kind,
                ProfileKey = copy.StorageKey,
                PreviousEnvironment = previous.EnvironmentId,
                PreviousAuthority = previous.Authority,
                PreviousSubject = previous.SubjectId,
                PreviousKind = previous.Kind,
                PreviousProfileKey = previous.StorageKey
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
            public string PreviousEnvironment;
            public string PreviousAuthority;
            public string PreviousSubject;
            public PlayerProgressProfileKind PreviousKind;
            public string PreviousProfileKey;
            public string Scope;
            public string Environment;
            public string Authority;
            public string Subject;
            public PlayerProgressProfileKind Kind;
            public string ProfileKey;
        }
    }
}
