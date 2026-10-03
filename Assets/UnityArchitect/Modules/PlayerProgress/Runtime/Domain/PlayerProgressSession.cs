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
        private readonly PlayerProgressLocalSession _journal;
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly object _identity = new object();
        private State _current;
        private int _closing;

        public PlayerProgressSession(PlayerProgressRegistry registry, IVersionedSaveService save,
            PlayerProgressProfile profile)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _registry.Seal();
            _journal = new PlayerProgressLocalSession(save, profile, registry.MaximumPayloadBytes);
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

        /// <summary>Drains commits and flushes dirty data. A failed flush refuses closure and permits retry.</summary>
        public async Task CloseAsync()
        {
            Interlocked.CompareExchange(ref _closing, 1, 0);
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
