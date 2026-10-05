using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// One active profile owner. Composition must ensure one writer per profile and await Close before replacement.
    /// Owns its journal; never create a second LocalSession for the same active profile.
    /// </summary>
    public sealed class PlayerProgressSession
    {
        private readonly PlayerProgressRegistry _registry;
        private readonly int _maximumEnvelopeBytes;
        private readonly PlayerProgressLocalSession _journal;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly object _identity = new object();
        private State _current;
        private int _closing;

        public PlayerProgressSession(PlayerProgressRegistry registry, IVersionedSaveService save,
            PlayerProgressProfile profile)
            : this(registry, save, profile, PlayerProgressPendingUpload.MaximumEnvelopeBytes)
        {
        }

        public PlayerProgressSession(PlayerProgressRegistry registry, IVersionedSaveService save,
            PlayerProgressProfile profile, int maximumEnvelopeBytes)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _journal = new PlayerProgressLocalSession(
                save, profile, registry.MaximumPayloadBytes, maximumEnvelopeBytes);
            _registry.Seal();
            _maximumEnvelopeBytes = maximumEnvelopeBytes;
        }

        public PlayerProgressProfile Profile => _journal.Profile;
        public long Revision => Volatile.Read(ref _current)?.Revision ?? 0;
        public long DurableRuntimeRevision => Volatile.Read(ref _current)?.DurableRevision ?? 0;
        public bool IsDirty
        {
            get
            {
                State current = Volatile.Read(ref _current);
                return current != null && current.Revision != current.DurableRevision;
            }
        }

        /// <summary>Immutable historical checkpoint, not necessarily the current runtime revision.</summary>
        public PlayerProgressCheckpoint DurableCheckpoint => _journal.Current;

        /// <summary>Defaults require explicit permission AND a genuinely missing local journal.</summary>
        public async Task<PlayerProgressCommitResult> OpenAsync(bool initializeIfMissing = false,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref _closing) != 0)
                {
                    return Result(PlayerProgressCommitStatus.Closed);
                }
                if (_current != null)
                {
                    return Result(PlayerProgressCommitStatus.Unchanged);
                }
                VersionedSaveLoadStatus loaded = await _journal.OpenAsync(cancellationToken).ConfigureAwait(false);
                bool isMissing = loaded == VersionedSaveLoadStatus.NotFound;
                if (!isMissing && loaded != VersionedSaveLoadStatus.Succeeded)
                {
                    return new PlayerProgressCommitResult(PlayerProgressCommitStatus.LoadRejected, 0,
                        loadStatus: loaded);
                }
                if (isMissing && !initializeIfMissing)
                {
                    return Result(PlayerProgressCommitStatus.NotFound);
                }
                PlayerProgressSnapshot source = isMissing ? _registry.CreateDefaults() : _journal.Current.Snapshot;
                PlayerProgressPreparationResult prepared = _registry.Prepare(source, cancellationToken);
                if (!prepared.Success)
                {
                    return new PlayerProgressCommitResult(PlayerProgressCommitStatus.InvalidData, 0, prepared);
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref _closing) != 0)
                {
                    return Result(PlayerProgressCommitStatus.Closed);
                }
                State next = new State(prepared.Snapshot, 1, 1);
                if (isMissing || prepared.WasMigrated)
                {
                    await _journal.CheckpointAsync(prepared.Snapshot, cancellationToken).ConfigureAwait(false);
                }
                // After durable commit, cancellation/close cannot abandon publication of that same candidate.
                Volatile.Write(ref _current, next);
                return Result(PlayerProgressCommitStatus.Succeeded);
            }
            finally
            {
                _gate.Release();
            }
        }

        public PlayerProgressPreparationResult PrepareImport(PlayerProgressSnapshot snapshot,
            CancellationToken cancellationToken = default) => _registry.Prepare(snapshot, cancellationToken);

        /// <summary>Apply an explicitly accepted import after preparation and durable backup by the game owner.</summary>
        public async Task<PlayerProgressCommitResult> ImportAsync(PlayerProgressSnapshot snapshot,
            PlayerProgressCloudReference reference, CancellationToken cancellationToken = default)
        {
            PlayerProgressPreparationResult prepared = _registry.Prepare(snapshot, cancellationToken);
            if (!prepared.Success)
            {
                return new PlayerProgressCommitResult(PlayerProgressCommitStatus.InvalidData, Revision, prepared);
            }
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref _closing) != 0)
                {
                    return Result(PlayerProgressCommitStatus.Closed);
                }
                VersionedSaveLoadStatus loaded = await _journal.OpenAsync(cancellationToken).ConfigureAwait(false);
                if (loaded != VersionedSaveLoadStatus.NotFound && loaded != VersionedSaveLoadStatus.Succeeded)
                {
                    return new PlayerProgressCommitResult(PlayerProgressCommitStatus.LoadRejected, Revision,
                        loadStatus: loaded);
                }
                await _journal.ImportAsync(snapshot, reference, cancellationToken).ConfigureAwait(false);
                // Complete publication after the accepted snapshot is durable, even if the caller cancels late.
                if (prepared.WasMigrated)
                {
                    await _journal.CheckpointAsync(prepared.Snapshot, CancellationToken.None).ConfigureAwait(false);
                }
                long revision = checked((_current?.Revision ?? 0) + 1);
                Volatile.Write(ref _current, new State(prepared.Snapshot, revision, revision));
                return Result(PlayerProgressCommitStatus.Succeeded);
            }
            finally
            {
                _gate.Release();
            }
        }

        public TData Read<TData>(PlayerProgressDataDefinition<TData> definition) where TData : class
        {
            return _registry.Read(RequireCurrent().Snapshot, definition);
        }

        /// <summary>Capture one coherent multi-section read/edit baseline, including the session identity.</summary>
        public PlayerProgressDraft BeginEdit()
        {
            State current = RequireCurrent();
            return new PlayerProgressDraft(_identity, current.Revision, current.Snapshot, _registry);
        }

        public async Task<PlayerProgressCommitResult> CommitAsync(PlayerProgressDraft draft,
            bool persistBeforePublish, CancellationToken cancellationToken = default)
        {
            if (draft == null)
            {
                throw new ArgumentNullException(nameof(draft));
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceEquals(draft.SessionIdentity, _identity))
            {
                return Result(PlayerProgressCommitStatus.StaleDraft);
            }
            // Capture before the first await: subsequent caller edits cannot change an in-flight commit.
            PlayerProgressSnapshot candidate = draft.Submit();
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref _closing) != 0)
                {
                    return Result(PlayerProgressCommitStatus.Closed);
                }
                State current = RequireCurrent();
                if (draft.Revision != current.Revision)
                {
                    return Result(PlayerProgressCommitStatus.StaleDraft);
                }
                PlayerProgressPreparationResult prepared = _registry.Prepare(candidate, cancellationToken);
                if (!prepared.Success)
                {
                    return new PlayerProgressCommitResult(PlayerProgressCommitStatus.InvalidData,
                        current.Revision, prepared);
                }
                bool isChanged = !current.Snapshot.ContentEquals(prepared.Snapshot);
                long revision = isChanged ? checked(current.Revision + 1) : current.Revision;
                State next = new State(isChanged ? prepared.Snapshot : current.Snapshot, revision,
                    persistBeforePublish ? revision : current.DurableRevision);
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref _closing) != 0)
                {
                    return Result(PlayerProgressCommitStatus.Closed);
                }
                if (persistBeforePublish && (isChanged || current.Revision != current.DurableRevision))
                {
                    await _journal.CheckpointAsync(next.Snapshot, cancellationToken).ConfigureAwait(false);
                }
                Volatile.Write(ref _current, next);
                return Result(isChanged ? PlayerProgressCommitStatus.Succeeded : PlayerProgressCommitStatus.Unchanged);
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<PlayerProgressCommitResult> FlushAsync(CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Volatile.Read(ref _closing) != 0)
                {
                    return Result(PlayerProgressCommitStatus.Closed);
                }
                return await FlushCoreAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>Prepare an explicitly captured durable checkpoint; newer runtime edits remain independent.</summary>
        public Task<PlayerProgressPendingUpload> PrepareUploadAsync(PlayerProgressCheckpoint captured,
            string candidateId, string operationId, byte[] envelope,
            PlayerProgressCloudReference expectedReference = null, CancellationToken cancellationToken = default)
        {
            byte[] frozenEnvelope = PlayerProgressPendingUpload.CopyEnvelope(envelope, _maximumEnvelopeBytes);
            return WithJournalAsync(() => _journal.PrepareUploadAsync(captured, candidateId, operationId,
                frozenEnvelope, expectedReference, cancellationToken), cancellationToken);
        }

        public Task CancelPreparedUploadAsync(PlayerProgressPendingUpload prepared,
            CancellationToken cancellationToken = default)
        {
            return WithJournalAsync(async () =>
            {
                await _journal.CancelPreparedUploadAsync(prepared, cancellationToken).ConfigureAwait(false);
                return true;
            }, cancellationToken);
        }

        public Task<PlayerProgressUploadSubmission> BeginUploadSubmissionAsync(PlayerProgressPendingUpload prepared,
            CancellationToken cancellationToken = default)
        {
            return WithJournalAsync(() => _journal.BeginUploadSubmissionAsync(prepared, cancellationToken),
                cancellationToken);
        }

        /// <summary>Release an unacquired live upload without replacing newer runtime or durable data.</summary>
        public Task<bool> TryCancelUnsubmittedUploadAsync(
            PlayerProgressUploadSubmission submission,
            CancellationToken cancellationToken = default)
        {
            return WithJournalAsync(
                () => _journal.TryCancelUnsubmittedUploadAsync(submission, cancellationToken),
                cancellationToken);
        }

        /// <summary>Apply provider-certified conditional evidence without replacing current gameplay data.</summary>
        public Task<PlayerProgressCheckpoint> ReconcileConditionalUploadAsync(
            PlayerProgressConditionalUpdateProof proof,
            CancellationToken cancellationToken = default)
        {
            return WithJournalAsync(
                () => _journal.ReconcileConditionalUploadAsync(proof, cancellationToken), cancellationToken);
        }

        public Task<PlayerProgressCheckpoint> ObserveUploadAsync(string operationId,
            PlayerProgressCloudReference observedReference, CancellationToken cancellationToken = default)
        {
            return WithJournalAsync(() => _journal.ObserveUploadAsync(operationId, observedReference, cancellationToken),
                cancellationToken);
        }

        /// <summary>Forward only a settled provider completion; an observed payload is not a completion.</summary>
        public Task<PlayerProgressCheckpoint> AcknowledgeUploadAsync(PlayerProgressUploadSubmission submission,
            string operationId, PlayerProgressCloudReference confirmedReference,
            CancellationToken cancellationToken = default)
        {
            return WithJournalAsync(() => _journal.AcknowledgeUploadAsync(submission, operationId,
                confirmedReference, cancellationToken), cancellationToken);
        }

        /// <summary>Drains commits and flushes dirty data. A failed flush refuses closure and permits retry.</summary>
        public async Task CloseAsync()
        {
            Interlocked.CompareExchange(ref _closing, 1, 0);
            _journal.RevokeUploadSubmission();
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Volatile.Read(ref _closing) == 2)
                {
                    return;
                }
                Volatile.Write(ref _closing, 1);
                if (_current != null)
                {
                    await FlushCoreAsync(CancellationToken.None).ConfigureAwait(false);
                }
                await _journal.CloseAsync().ConfigureAwait(false);
                Volatile.Write(ref _closing, 2);
            }
            catch
            {
                Volatile.Write(ref _closing, 0);
                throw;
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<TValue> WithJournalAsync<TValue>(Func<Task<TValue>> operation,
            CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireCurrent();
                TValue result = await operation().ConfigureAwait(false);
                if (Volatile.Read(ref _closing) != 0 && result is PlayerProgressUploadSubmission submission)
                {
                    submission.Revoke();
                }
                return result;
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<PlayerProgressCommitResult> FlushCoreAsync(CancellationToken cancellationToken)
        {
            State current = _current ?? throw new InvalidOperationException("Open progress before flushing.");
            if (current.Revision == current.DurableRevision)
            {
                return Result(PlayerProgressCommitStatus.Unchanged);
            }
            State next = new State(current.Snapshot, current.Revision, current.Revision);
            await _journal.CheckpointAsync(current.Snapshot, cancellationToken).ConfigureAwait(false);
            Volatile.Write(ref _current, next);
            return Result(PlayerProgressCommitStatus.Succeeded);
        }

        private State RequireCurrent()
        {
            if (Volatile.Read(ref _closing) != 0)
            {
                throw new ObjectDisposedException(nameof(PlayerProgressSession));
            }
            return Volatile.Read(ref _current) ?? throw new InvalidOperationException("Open valid progress first.");
        }

        private PlayerProgressCommitResult Result(PlayerProgressCommitStatus status)
        {
            return new PlayerProgressCommitResult(status, Revision);
        }

        private sealed class State
        {
            internal State(PlayerProgressSnapshot snapshot, long revision, long durableRevision)
            {
                Snapshot = snapshot;
                Revision = revision;
                DurableRevision = durableRevision;
            }

            internal PlayerProgressSnapshot Snapshot { get; }
            internal long Revision { get; }
            internal long DurableRevision { get; }
        }
    }
}
