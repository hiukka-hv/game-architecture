using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// One profile's versioned local journal. The coordinator must enforce one live writer per profile.
    /// Storage is borrowed; Close drains work but does not dispose storage or apply feature state.
    /// </summary>
    public sealed partial class PlayerProgressLocalSession
    {
        private const int JournalSchema = 2;
        private const int MaximumSections = 128;
        private const int MaximumCloudRevisionLength = 4096;
        private readonly IVersionedSaveService _save;
        private readonly int _maximumPayloadBytes;
        private readonly int _maximumEnvelopeBytes;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly object _sessionIdentity = new object();
        private PlayerProgressCheckpoint _current;
        private PlayerProgressPendingUpload _preparedUpload;
        private PlayerProgressUploadSubmission _submission;
        private bool _isOpened;
        private int _closeRequested;

        public PlayerProgressLocalSession(
            IVersionedSaveService save,
            PlayerProgressProfile profile,
            int maximumPayloadBytes)
            : this(save, profile, maximumPayloadBytes, PlayerProgressPendingUpload.MaximumEnvelopeBytes)
        {
        }

        public PlayerProgressLocalSession(IVersionedSaveService save, PlayerProgressProfile profile,
            int maximumPayloadBytes, int maximumEnvelopeBytes)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            if (maximumPayloadBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPayloadBytes));
            }
            if (maximumEnvelopeBytes < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumEnvelopeBytes));
            }
            _maximumPayloadBytes = maximumPayloadBytes;
            _maximumEnvelopeBytes = maximumEnvelopeBytes;
        }

        public PlayerProgressProfile Profile { get; }
        public PlayerProgressCheckpoint Current => Volatile.Read(ref _current);

        public async Task<VersionedSaveLoadStatus> OpenAsync(CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfClosing();
                cancellationToken.ThrowIfCancellationRequested();
                if (_isOpened)
                {
                    return _current == null ? VersionedSaveLoadStatus.NotFound : VersionedSaveLoadStatus.Succeeded;
                }
                VersionedSaveLoadResult<JournalDocument> result = await _save.TryLoadAsync<JournalDocument>(
                    Profile.StorageKey, 1, cancellationToken).ConfigureAwait(false);
                if (result.Status == VersionedSaveLoadStatus.NewerSchema &&
                    result.StoredSchemaVersion == JournalSchema)
                {
                    result = await _save.TryLoadAsync<JournalDocument>(
                        Profile.StorageKey, JournalSchema, cancellationToken).ConfigureAwait(false);
                    if (result.Status == VersionedSaveLoadStatus.NotFound)
                    {
                        return VersionedSaveLoadStatus.Corrupted;
                    }
                }
                cancellationToken.ThrowIfCancellationRequested();
                ThrowIfClosing();
                if (result.Status == VersionedSaveLoadStatus.NotFound)
                {
                    _isOpened = true;
                    return result.Status;
                }
                if (!result.Success)
                {
                    return result.Status;
                }
                try
                {
                    PlayerProgressCheckpoint restored = Restore(result.Value, result.StoredSchemaVersion);
                    Volatile.Write(ref _current, restored);
                    _isOpened = true;
                    return VersionedSaveLoadStatus.Succeeded;
                }
                catch (PlayerProgressCapacityExceededException)
                {
                    // A valid journal may have been written under a larger application budget.
                    // Preserve it and keep this owner unopened until configuration is corrected.
                    throw;
                }
                catch (Exception exception) when (
                    exception is ArgumentException ||
                    exception is FormatException ||
                    exception is InvalidOperationException)
                {
                    return VersionedSaveLoadStatus.Corrupted;
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Explicit accepted cloud/local import. Caller preserves the previous journal before replacement.</summary>
        public async Task<PlayerProgressCheckpoint> ImportAsync(PlayerProgressSnapshot snapshot,
            PlayerProgressCloudReference reference, CancellationToken cancellationToken = default)
        {
            ValidateSnapshot(snapshot);
            if (Profile.Kind != PlayerProgressProfileKind.Player || reference != null &&
                (reference.ProfileKey != Profile.StorageKey || reference.SnapshotId != snapshot.Id))
            {
                throw new ArgumentException("Imported progress must belong to this player profile.");
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (_current?.PendingUpload != null)
                {
                    throw new InvalidOperationException("Resolve the pending upload before replacing this journal.");
                }
                long revision = checked((_current?.Revision ?? 0) + 1);
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(_sessionIdentity, revision,
                    reference == null ? 0 : revision, reference?.WriteLock, reference?.SnapshotId,
                    snapshot, reference);
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<PlayerProgressCheckpoint> CheckpointAsync(
            PlayerProgressSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            ValidateSnapshot(snapshot);
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (_current != null && _current.Snapshot.ContentEquals(snapshot))
                {
                    return _current;
                }
                if (_current != null &&
                    (snapshot.Id == _current.Snapshot.Id || snapshot.Id == _current.CloudSnapshotId ||
                        snapshot.Id == _current.PendingUpload?.SnapshotId))
                {
                    throw new ArgumentException("Changed content requires a new snapshot ID.", nameof(snapshot));
                }
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(
                    _sessionIdentity,
                    checked((_current?.Revision ?? 0) + 1),
                    _current?.AcknowledgedRevision ?? 0,
                    _current?.CloudRevision,
                    _current?.CloudSnapshotId,
                    snapshot, _current?.CloudReference, _current?.PendingUpload);
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Records a confirmed upload of the exact captured checkpoint, not the latest runtime data.
        /// Call only after a provider confirms commit. Unknown outcomes must remain pending.
        /// </summary>
        public async Task<PlayerProgressCheckpoint> AcknowledgeAsync(
            PlayerProgressCheckpoint uploaded,
            string cloudRevision,
            CancellationToken cancellationToken = default)
        {
            if (uploaded == null || !ReferenceEquals(uploaded.SessionIdentity, _sessionIdentity))
            {
                throw new ArgumentException("Upload belongs to another local session.", nameof(uploaded));
            }
            if (string.IsNullOrWhiteSpace(cloudRevision) || cloudRevision.Length > MaximumCloudRevisionLength)
            {
                throw new ArgumentException("A bounded provider revision is required.", nameof(cloudRevision));
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (_current == null || _current.PendingUpload != null || _current.CloudReference != null ||
                    uploaded.Revision > _current.Revision ||
                    uploaded.Revision <= _current.AcknowledgedRevision ||
                    uploaded.CloudRevision != _current.CloudRevision)
                {
                    throw new InvalidOperationException(
                        "Upload acknowledgment is stale or has a different cloud base.");
                }
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(
                    _sessionIdentity, _current.Revision, uploaded.Revision, cloudRevision,
                    uploaded.Snapshot.Id, _current.Snapshot);
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task CloseAsync()
        {
            Interlocked.Exchange(ref _closeRequested, 1);
            RevokeUploadSubmission();
            await _gate.WaitAsync().ConfigureAwait(false);
            _gate.Release();
        }

        internal void RevokeUploadSubmission()
        {
            Volatile.Read(ref _submission)?.Revoke();
        }

        private static bool SameReference(PlayerProgressCloudReference left, PlayerProgressCloudReference right)
        {
            return left == null ? right == null : left.Matches(right);
        }

        private async Task PersistAsync(PlayerProgressCheckpoint next, CancellationToken cancellationToken)
        {
            JournalDocument document = Capture(next);
            await _save.SaveAsync(Profile.StorageKey, document, JournalSchema, cancellationToken)
                .ConfigureAwait(false);
            // Once storage confirms commit, publish even if caller cancellation or Close raced with it.
            Volatile.Write(ref _current, next);
        }

        private void RequireOpened()
        {
            ThrowIfClosing();
            if (!_isOpened)
            {
                throw new InvalidOperationException("Open a valid or missing journal before writing.");
            }
        }

        private void ThrowIfClosing()
        {
            if (Volatile.Read(ref _closeRequested) != 0)
            {
                throw new InvalidOperationException("The player progress local session is closing or closed.");
            }
        }

        private void ValidateSnapshot(PlayerProgressSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }
            long bytes = 0;
            foreach (PlayerProgressSection section in snapshot.Sections)
            {
                bytes += section.PayloadSize;
            }
            if (bytes > _maximumPayloadBytes)
            {
                throw new ArgumentException("Snapshot exceeds the configured payload limit.", nameof(snapshot));
            }
        }
    }
}
