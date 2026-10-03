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
    public sealed class PlayerProgressLocalSession
    {
        private const int JournalSchema = 1;
        private readonly IVersionedSaveService _save;
        private readonly int _maximumPayloadBytes;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly object _sessionIdentity = new object();
        private PlayerProgressCheckpoint _current;
        private bool _isOpened;
        private int _closeRequested;

        public PlayerProgressLocalSession(
            IVersionedSaveService save,
            PlayerProgressProfile profile,
            int maximumPayloadBytes)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            if (maximumPayloadBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPayloadBytes));
            }
            _maximumPayloadBytes = maximumPayloadBytes;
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
                    Profile.StorageKey, JournalSchema, cancellationToken).ConfigureAwait(false);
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
                    PlayerProgressCheckpoint restored = Restore(result.Value);
                    Volatile.Write(ref _current, restored);
                    _isOpened = true;
                    return VersionedSaveLoadStatus.Succeeded;
                }
                catch (ArgumentException)
                {
                    return VersionedSaveLoadStatus.Corrupted;
                }
                catch (FormatException)
                {
                    return VersionedSaveLoadStatus.Corrupted;
                }
                catch (InvalidOperationException)
                {
                    return VersionedSaveLoadStatus.Corrupted;
                }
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
                    (snapshot.Id == _current.Snapshot.Id || snapshot.Id == _current.CloudSnapshotId))
                {
                    throw new ArgumentException("Changed content requires a new snapshot ID.", nameof(snapshot));
                }
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(
                    _sessionIdentity,
                    checked((_current?.Revision ?? 0) + 1),
                    _current?.AcknowledgedRevision ?? 0,
                    _current?.CloudRevision,
                    _current?.CloudSnapshotId,
                    snapshot);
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
            if (string.IsNullOrWhiteSpace(cloudRevision) || cloudRevision.Length > 4096)
            {
                throw new ArgumentException("A bounded provider revision is required.", nameof(cloudRevision));
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (_current == null || uploaded.Revision > _current.Revision ||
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
            await _gate.WaitAsync().ConfigureAwait(false);
            _gate.Release();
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

        private JournalDocument Capture(PlayerProgressCheckpoint state)
        {
            SectionDocument[] sections = new SectionDocument[state.Snapshot.Sections.Count];
            for (int index = 0; index < sections.Length; index++)
            {
                PlayerProgressSection section = state.Snapshot.Sections[index];
                sections[index] = new SectionDocument
                {
                    Id = section.Id,
                    SchemaVersion = section.SchemaVersion,
                    Payload = Convert.ToBase64String(section.CopyPayload())
                };
            }
            return new JournalDocument
            {
                ProtocolVersion = JournalSchema,
                ProfileKey = Profile.StorageKey,
                Revision = state.Revision,
                AcknowledgedRevision = state.AcknowledgedRevision,
                CloudRevision = state.CloudRevision,
                CloudSnapshotId = state.CloudSnapshotId,
                SnapshotId = state.Snapshot.Id,
                Sections = sections
            };
        }

        private PlayerProgressCheckpoint Restore(JournalDocument document)
        {
            if (document == null || document.ProtocolVersion != JournalSchema ||
                document.ProfileKey != Profile.StorageKey || document.Revision < 1 ||
                document.AcknowledgedRevision < 0 || document.AcknowledgedRevision > document.Revision ||
                document.Sections == null || document.Sections.Length == 0 || document.Sections.Length > 128)
            {
                throw new InvalidOperationException("Invalid or foreign player progress journal.");
            }
            bool hasBaseline = document.AcknowledgedRevision > 0;
            if (hasBaseline)
            {
                if (string.IsNullOrWhiteSpace(document.CloudRevision) || document.CloudRevision.Length > 4096 ||
                    !Guid.TryParseExact(document.CloudSnapshotId, "N", out Guid baselineId) ||
                    baselineId == Guid.Empty ||
                    (document.AcknowledgedRevision == document.Revision &&
                        document.CloudSnapshotId != document.SnapshotId))
                {
                    throw new InvalidOperationException("Invalid cloud baseline.");
                }
            }
            else if (!string.IsNullOrEmpty(document.CloudRevision) || !string.IsNullOrEmpty(document.CloudSnapshotId))
            {
                throw new InvalidOperationException("Unacknowledged journal contains a cloud baseline.");
            }
            PlayerProgressSection[] sections = new PlayerProgressSection[document.Sections.Length];
            long bytes = 0;
            for (int index = 0; index < sections.Length; index++)
            {
                SectionDocument section = document.Sections[index];
                if (section == null || string.IsNullOrEmpty(section.Payload) ||
                    section.Payload.Length > ((_maximumPayloadBytes + 2L) / 3) * 4)
                {
                    throw new InvalidOperationException("Invalid or oversized section.");
                }
                byte[] payload = Convert.FromBase64String(section.Payload);
                bytes += payload.Length;
                if (bytes > _maximumPayloadBytes)
                {
                    throw new InvalidOperationException("Journal exceeds configured payload limit.");
                }
                sections[index] = new PlayerProgressSection(section.Id, section.SchemaVersion, payload);
            }
            PlayerProgressSnapshot snapshot = new PlayerProgressSnapshot(document.SnapshotId, sections);
            return new PlayerProgressCheckpoint(_sessionIdentity, document.Revision,
                document.AcknowledgedRevision, document.CloudRevision, document.CloudSnapshotId, snapshot);
        }

        [Serializable]
        private sealed class JournalDocument
        {
            public int ProtocolVersion;
            public string ProfileKey;
            public long Revision;
            public long AcknowledgedRevision;
            public string CloudRevision;
            public string CloudSnapshotId;
            public string SnapshotId;
            public SectionDocument[] Sections;
        }

        [Serializable]
        private sealed class SectionDocument
        {
            public string Id;
            public int SchemaVersion;
            public string Payload;
        }
    }
}
