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
        private const int JournalSchema = 2;
        private readonly IVersionedSaveService _save;
        private readonly int _maximumPayloadBytes;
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
            if (string.IsNullOrWhiteSpace(cloudRevision) || cloudRevision.Length > 4096)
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

        /// <summary>
        /// Persist the exact encoded checkpoint before submission. Caller validates envelope semantics and auth.
        /// A legacy unresolved baseline, guest or QA profile cannot prepare a cloud upload.
        /// </summary>
        public async Task<PlayerProgressPendingUpload> PrepareUploadAsync(PlayerProgressCheckpoint captured,
            string candidateId, string operationId, byte[] envelope,
            PlayerProgressCloudReference expectedReference = null, CancellationToken cancellationToken = default)
        {
            if (captured == null || !ReferenceEquals(captured.SessionIdentity, _sessionIdentity))
            {
                throw new ArgumentException("Upload checkpoint belongs to another session.", nameof(captured));
            }
            PlayerProgressPendingUpload upload = new PlayerProgressPendingUpload(Profile.StorageKey,
                candidateId, operationId, captured.Snapshot.Id, captured.Revision, envelope, expectedReference,
                PlayerProgressUploadState.Prepared);
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (Profile.Kind != PlayerProgressProfileKind.Player || _current == null ||
                    _current.PendingUpload != null || _current.IsCloudBaselineUnresolved ||
                    captured.Revision > _current.Revision || captured.Revision <= _current.AcknowledgedRevision ||
                    captured.CloudRevision != _current.CloudRevision ||
                    !SameReference(expectedReference, _current.CloudReference))
                {
                    throw new InvalidOperationException("Upload requires an eligible checkpoint and exact cloud base.");
                }
                await PersistAsync(WithUpload(upload), cancellationToken).ConfigureAwait(false);
                _preparedUpload = upload;
                return upload;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Persist submission uncertainty before returning one live send capability.</summary>
        public async Task<PlayerProgressUploadSubmission> BeginUploadSubmissionAsync(
            PlayerProgressPendingUpload prepared, CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (prepared == null || !ReferenceEquals(prepared, _preparedUpload) ||
                    !ReferenceEquals(prepared, _current?.PendingUpload) ||
                    prepared.State != PlayerProgressUploadState.Prepared)
                {
                    throw new InvalidOperationException("Only the original live preparation can start submission.");
                }
                PlayerProgressPendingUpload submitted = prepared.WithState(PlayerProgressUploadState.MayHaveSubmitted);
                await PersistAsync(WithUpload(submitted), cancellationToken).ConfigureAwait(false);
                _preparedUpload = null;
                PlayerProgressUploadSubmission submission = new PlayerProgressUploadSubmission(_sessionIdentity, submitted);
                Volatile.Write(ref _submission, submission);
                if (Volatile.Read(ref _closeRequested) != 0)
                {
                    submission.Revoke();
                }
                return submission;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Record exact payload presence only. This never clears pending state or grants another send.</summary>
        public async Task<PlayerProgressCheckpoint> ObserveUploadAsync(string operationId,
            PlayerProgressCloudReference observedReference, CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                PlayerProgressPendingUpload upload = RequirePending(operationId, observedReference);
                if (upload.State == PlayerProgressUploadState.Prepared)
                {
                    throw new InvalidOperationException("An unsubmitted intent cannot record a submitted observation.");
                }
                if (upload.State == PlayerProgressUploadState.PayloadObserved)
                {
                    return _current;
                }
                PlayerProgressCheckpoint next = WithUpload(upload.WithState(PlayerProgressUploadState.PayloadObserved));
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                return next;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>
        /// Caller must supply a settled, validated provider completion, not a read-back or timeout.
        /// A failed local commit may retry this method with the same completion, never the network send.
        /// </summary>
        public async Task<PlayerProgressCheckpoint> AcknowledgeUploadAsync(PlayerProgressUploadSubmission submission,
            string operationId, PlayerProgressCloudReference confirmedReference,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                RequireOpened();
                cancellationToken.ThrowIfCancellationRequested();
                if (submission == null || !ReferenceEquals(submission, _submission) ||
                    !ReferenceEquals(submission.SessionIdentity, _sessionIdentity) || !submission.WasAcquired)
                {
                    throw new InvalidOperationException("Acknowledgment requires this session's acquired submission.");
                }
                PlayerProgressPendingUpload upload = RequirePending(operationId, confirmedReference);
                if (submission.Upload.OperationId != operationId ||
                    !submission.Upload.MatchesPayload(confirmedReference) ||
                    !SameReference(upload.ExpectedReference, _current.CloudReference))
                {
                    throw new InvalidOperationException("Completion does not match the live operation or cloud base.");
                }
                if (submission.ConfirmedReference != null && !submission.ConfirmedReference.Matches(confirmedReference))
                {
                    throw new InvalidOperationException("Local acknowledgment retry must retain the exact completion.");
                }
                submission.ConfirmedReference = confirmedReference;
                PlayerProgressCheckpoint next = new PlayerProgressCheckpoint(_sessionIdentity,
                    _current.Revision, upload.Revision, confirmedReference.WriteLock, upload.SnapshotId,
                    _current.Snapshot, confirmedReference);
                await PersistAsync(next, cancellationToken).ConfigureAwait(false);
                _submission = null;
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

        private PlayerProgressPendingUpload RequirePending(string operationId, PlayerProgressCloudReference reference)
        {
            PlayerProgressPendingUpload upload = _current?.PendingUpload;
            if (upload == null || upload.OperationId != operationId || !upload.MatchesPayload(reference))
            {
                throw new InvalidOperationException("Observation does not match the pending upload.");
            }
            return upload;
        }

        private PlayerProgressCheckpoint WithUpload(PlayerProgressPendingUpload upload)
        {
            return new PlayerProgressCheckpoint(_sessionIdentity, _current.Revision, _current.AcknowledgedRevision,
                _current.CloudRevision, _current.CloudSnapshotId, _current.Snapshot, _current.CloudReference, upload);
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
                Sections = sections,
                CloudReference = CaptureReference(state.CloudReference),
                PendingUpload = CaptureUpload(state.PendingUpload)
            };
        }

        private PlayerProgressCheckpoint Restore(JournalDocument document, int storedSchema)
        {
            if (document == null || (storedSchema != 1 && storedSchema != JournalSchema) ||
                document.ProtocolVersion != storedSchema ||
                (storedSchema == 1 && ((document.CloudReference != null && document.CloudReference.Length != 0) ||
                    (document.PendingUpload != null && document.PendingUpload.Length != 0))) ||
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
            PlayerProgressCloudReference reference = RestoreReference(document.CloudReference);
            if (reference != null && (!hasBaseline || reference.ProfileKey != Profile.StorageKey ||
                reference.WriteLock != document.CloudRevision || reference.SnapshotId != document.CloudSnapshotId))
            {
                throw new InvalidOperationException("Cloud reference does not match the journal baseline.");
            }
            PlayerProgressPendingUpload upload = RestoreUpload(document.PendingUpload);
            if (upload != null && (Profile.Kind != PlayerProgressProfileKind.Player ||
                upload.ProfileKey != Profile.StorageKey || upload.Revision > document.Revision ||
                upload.Revision <= document.AcknowledgedRevision ||
                ((upload.Revision == document.Revision) != (upload.SnapshotId == document.SnapshotId)) ||
                (hasBaseline && reference == null) || !SameReference(upload.ExpectedReference, reference)))
            {
                throw new InvalidOperationException("Pending upload does not match the journal checkpoint or baseline.");
            }
            return new PlayerProgressCheckpoint(_sessionIdentity, document.Revision,
                document.AcknowledgedRevision, document.CloudRevision, document.CloudSnapshotId, snapshot,
                reference, upload);
        }

        private static ReferenceDocument[] CaptureReference(PlayerProgressCloudReference reference)
        {
            // Zero-or-one arrays preserve absence with Unity's inline class serializer as well as Newtonsoft.
            return reference == null ? Array.Empty<ReferenceDocument>() : new[] { new ReferenceDocument
            {
                ProfileKey = reference.ProfileKey,
                CandidateId = reference.CandidateId,
                SnapshotId = reference.SnapshotId,
                ContentHash = reference.ContentHash,
                WriteLock = reference.WriteLock
            } };
        }

        private static PlayerProgressCloudReference RestoreReference(ReferenceDocument[] documents)
        {
            if (documents == null || documents.Length == 0)
            {
                return null;
            }
            if (documents.Length != 1 || documents[0] == null)
            {
                throw new InvalidOperationException("Expected one cloud reference or none.");
            }
            ReferenceDocument document = documents[0];
            return new PlayerProgressCloudReference(document.ProfileKey, document.CandidateId,
                document.SnapshotId, document.ContentHash, document.WriteLock);
        }

        private static UploadDocument[] CaptureUpload(PlayerProgressPendingUpload upload)
        {
            return upload == null ? Array.Empty<UploadDocument>() : new[] { new UploadDocument
            {
                ProfileKey = upload.ProfileKey,
                CandidateId = upload.CandidateId,
                OperationId = upload.OperationId,
                SnapshotId = upload.SnapshotId,
                Revision = upload.Revision,
                Envelope = Convert.ToBase64String(upload.CopyEnvelope()),
                ContentHash = upload.ContentHash,
                ExpectedReference = CaptureReference(upload.ExpectedReference),
                State = (int)upload.State
            } };
        }

        private static PlayerProgressPendingUpload RestoreUpload(UploadDocument[] documents)
        {
            if (documents == null || documents.Length == 0)
            {
                return null;
            }
            if (documents.Length != 1 || documents[0] == null)
            {
                throw new InvalidOperationException("Expected one pending upload or none.");
            }
            UploadDocument document = documents[0];
            if (string.IsNullOrEmpty(document.Envelope) ||
                document.Envelope.Length > ((PlayerProgressPendingUpload.MaximumEnvelopeBytes + 2) / 3) * 4)
            {
                throw new InvalidOperationException("Invalid or oversized pending upload.");
            }
            PlayerProgressPendingUpload upload = new PlayerProgressPendingUpload(document.ProfileKey,
                document.CandidateId, document.OperationId, document.SnapshotId, document.Revision,
                Convert.FromBase64String(document.Envelope), RestoreReference(document.ExpectedReference),
                (PlayerProgressUploadState)document.State);
            if (upload.ContentHash != document.ContentHash)
            {
                throw new InvalidOperationException("Pending upload content hash does not match.");
            }
            return upload;
        }

        [Serializable]
        private sealed class ReferenceDocument
        {
            public string ProfileKey;
            public string CandidateId;
            public string SnapshotId;
            public string ContentHash;
            public string WriteLock;
        }

        [Serializable]
        private sealed class UploadDocument
        {
            public string ProfileKey;
            public string CandidateId;
            public string OperationId;
            public string SnapshotId;
            public long Revision;
            public string Envelope;
            public string ContentHash;
            public ReferenceDocument[] ExpectedReference;
            public int State;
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
            public ReferenceDocument[] CloudReference;
            public UploadDocument[] PendingUpload;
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
