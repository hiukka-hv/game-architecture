using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Configuration;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    /// <summary>
    /// Owns this installation's guest subject. It does not import legacy data or choose an account.
    /// </summary>
    internal sealed class LocalGuestProfileStore
    {
        internal const string SaveKey = "player-progress-guest-id-v1";
        private const int SchemaVersion = 1;

        private readonly IVersionedSaveService _save;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private PlayerProgressProfile _activeProfile;

        public LocalGuestProfileStore(IVersionedSaveService save)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
        }

        public PlayerProgressProfile ActiveProfile => Volatile.Read(ref _activeProfile);

        public async Task<PlayerProgressProfile> OpenAsync(
            GameRuntimeMode mode,
            CancellationToken cancellationToken = default)
        {
            string environmentId = EnvironmentId(mode);
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                PlayerProgressProfile active = _activeProfile;
                if (active != null)
                {
                    if (active.EnvironmentId != environmentId)
                    {
                        throw new InvalidOperationException(
                            "The active guest profile cannot change environment during this application session.");
                    }
                    return active;
                }

                VersionedSaveLoadResult<GuestIdentityDocument> result = await _save
                    .TryLoadAsync<GuestIdentityDocument>(SaveKey, SchemaVersion, cancellationToken)
                    .ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();

                string subjectId;
                if (result.Status == VersionedSaveLoadStatus.NotFound)
                {
                    subjectId = Guid.NewGuid().ToString("N");
                    await _save.SaveAsync(
                        SaveKey,
                        new GuestIdentityDocument { SubjectId = subjectId },
                        SchemaVersion,
                        cancellationToken).ConfigureAwait(false);
                }
                else if (result.Status == VersionedSaveLoadStatus.Succeeded)
                {
                    subjectId = ValidateSubject(result.Value);
                }
                else
                {
                    throw new InvalidOperationException(
                        $"Stored guest identity cannot be opened: {result.Status}. {result.Error}".Trim());
                }

                // A successful disk commit is authoritative even if cancellation arrives afterward.
                PlayerProgressProfile profile = new PlayerProgressProfile(
                    environmentId, "local", subjectId, PlayerProgressProfileKind.Guest);
                Volatile.Write(ref _activeProfile, profile);
                return profile;
            }
            finally
            {
                _gate.Release();
            }
        }

        private static string EnvironmentId(GameRuntimeMode mode)
        {
            switch (mode)
            {
                case GameRuntimeMode.Production:
                    return "production";
                case GameRuntimeMode.Sandbox:
                    return "sandbox";
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }

        private static string ValidateSubject(GuestIdentityDocument document)
        {
            if (document == null ||
                !Guid.TryParseExact(document.SubjectId, "N", out Guid subject) ||
                subject == Guid.Empty)
            {
                throw new InvalidOperationException(
                    "Stored guest identity is invalid; refusing to replace it with a new ID.");
            }
            return subject.ToString("N");
        }

        [Serializable]
        private sealed class GuestIdentityDocument
        {
            public string SubjectId;
        }
    }
}
