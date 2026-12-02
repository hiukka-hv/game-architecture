using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Debugging;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Save;

namespace Game.Persistent
{
    public sealed partial class GamePlayerProgressService
    {
        internal Task<Reload> PrepareReloadAsync(CancellationToken cancellationToken)
        {
            return PrepareReloadAsync(null, cancellationToken);
        }

        internal async Task<Reload> PrepareReloadAsync(
            PlayerProgressProfile targetProfile, CancellationToken cancellationToken)
        {
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                PlayerProgressSession session = Session;
                RequireReloadAllowed(session, targetProfile);
                Reload reload = new Reload(session);
                _reload = reload;
                try
                {
                    if (_operationCount != 0)
                    {
                        await _operationsDrained.Task.AsUniTask().AttachExternalCancellation(cancellationToken);
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                    if (targetProfile != null)
                    {
                        await OpenSwitchTargetAsync(reload, targetProfile, cancellationToken);
                    }
                    reload.Candidate = session.DurableCheckpoint.Snapshot;
                    await UnregisterAsync();
                    await PersistBeforeReloadAsync(session, targetProfile, cancellationToken);
                    return reload;
                }
                catch
                {
                    await AbandonReloadPreparationAsync(reload, session);
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private void RequireReloadAllowed(PlayerProgressSession session, PlayerProgressProfile targetProfile)
        {
            if (_reload != null)
            {
                throw new InvalidOperationException("A progress reload is already active.");
            }
            if (targetProfile != null &&
                (targetProfile.StorageKey == session.Profile.StorageKey ||
                 targetProfile.EnvironmentId != session.Profile.EnvironmentId))
            {
                throw new InvalidOperationException(
                    "Switch requires a different local profile in the current environment.");
            }
        }

        private async Task PersistBeforeReloadAsync(
            PlayerProgressSession session, PlayerProgressProfile targetProfile, CancellationToken cancellationToken)
        {
            await CaptureDataAsync(session, cancellationToken);
            PlayerProgressCommitResult flushed = await session.FlushAsync(cancellationToken);
            if (!flushed.Success)
            {
                throw new InvalidOperationException("Current progress save rejected: " + flushed.Status);
            }
            if (targetProfile == null)
            {
                await _save.SaveAsync(session.Profile.StorageKey + "-reload-backup",
                    new ReloadBackup(session.DurableCheckpoint), 1, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (_isStopping)
            {
                throw new OperationCanceledException("Application shutdown interrupted progress loading.");
            }
        }

        private async Task OpenSwitchTargetAsync(
            Reload reload,
            PlayerProgressProfile targetProfile,
            CancellationToken cancellationToken)
        {
            reload.TargetSession = new PlayerProgressSession(
                _catalog.Registry,
                _save,
                targetProfile,
                _catalog.MaximumEnvelopeBytes);
            PlayerProgressCommitResult opened = await reload.TargetSession.OpenAsync(
                cancellationToken: cancellationToken);

            if (!opened.Success)
            {
                throw new InvalidOperationException(
                    $"Target progress rejected: {opened.Status}, {opened.LoadStatus}. " + opened.Preparation?.Error);
            }
        }

        /// <summary>Undoes a failed reload preparation: closes the target and re-registers the current editors.</summary>
        private async Task AbandonReloadPreparationAsync(Reload reload, PlayerProgressSession session)
        {
            if (reload.TargetSession != null)
            {
                await reload.TargetSession.CloseAsync();
            }

            _reload = null;

            if (!_isStopping)
            {
                RegisterEditors(session);
                NotifyChanged();
            }
        }

        internal async Task<Reload> PrepareCloudReloadAsync(PlayerProgressProfile profile,
            PlayerProgressSnapshot snapshot, PlayerProgressCloudReference reference,
            PlayerProgressSession expectedSession, long expectedRevision, CancellationToken cancellationToken)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.Player)
            {
                throw new ArgumentException("An authenticated progress profile is required.");
            }
            return await PrepareSnapshotReloadAsync(profile, snapshot, reference, expectedSession,
                expectedRevision, cancellationToken);
        }

        internal Task<Reload> PrepareQaReloadAsync(PlayerProgressProfile profile, PlayerProgressSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            if (profile == null || profile.Kind != PlayerProgressProfileKind.QaCopy ||
                profile.EnvironmentId != Session.Profile.EnvironmentId ||
                profile.StorageKey == Session.Profile.StorageKey)
            {
                throw new ArgumentException("A distinct local QA copy in the current environment is required.");
            }
            return PrepareSnapshotReloadAsync(profile, snapshot, null, Session, Session.Revision, cancellationToken);
        }

        private async Task<Reload> PrepareSnapshotReloadAsync(PlayerProgressProfile profile,
            PlayerProgressSnapshot snapshot, PlayerProgressCloudReference reference,
            PlayerProgressSession expectedSession, long expectedRevision, CancellationToken cancellationToken)
        {
            PlayerProgressPreparationResult prepared = Session.PrepareImport(snapshot, cancellationToken);
            if (!prepared.Success)
            {
                throw new InvalidOperationException("Cloud progress is incompatible with this game.");
            }
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                PlayerProgressSession current = Session;
                if (_reload != null || !ReferenceEquals(current, expectedSession))
                {
                    throw new InvalidOperationException("Progress changed after the load decision.");
                }
                Reload reload = new Reload(current);
                _reload = reload;
                try
                {
                    if (_operationCount != 0)
                    {
                        await _operationsDrained.Task.AsUniTask().AttachExternalCancellation(cancellationToken);
                    }
                    if (current.Revision != expectedRevision)
                    {
                        throw new InvalidOperationException("Progress changed after the load decision.");
                    }
                    await UnregisterAsync();
                    await CaptureDataAsync(current, cancellationToken);
                    PlayerProgressCommitResult flushed = await current.FlushAsync(cancellationToken);
                    if (!flushed.Success)
                    {
                        throw new InvalidOperationException("Local backup could not be saved.");
                    }
                    await BackupAsync(current, cancellationToken);
                    await OpenImportTargetAsync(reload, current, profile, cancellationToken);
                    reload.Candidate = snapshot;
                    reload.CloudReference = reference;
                    reload.IsCloudImport = true;
                    return reload;
                }
                catch
                {
                    if (reload.TargetSession != null && !ReferenceEquals(reload.TargetSession, current))
                    {
                        await reload.TargetSession.CloseAsync();
                    }
                    _reload = null;
                    RegisterEditors(current);
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        /// <summary>Selects the session that will receive the imported snapshot, backing up any existing data.</summary>
        private async Task OpenImportTargetAsync(
            Reload reload,
            PlayerProgressSession current,
            PlayerProgressProfile profile,
            CancellationToken cancellationToken)
        {
            if (current.Profile.StorageKey == profile.StorageKey)
            {
                reload.TargetSession = current;
            }
            else
            {
                reload.TargetSession = new PlayerProgressSession(
                    _catalog.Registry, _save, profile, _catalog.MaximumEnvelopeBytes);
                PlayerProgressCommitResult opened = await reload.TargetSession.OpenAsync(
                    cancellationToken: cancellationToken);
                if (!opened.Success && opened.Status != PlayerProgressCommitStatus.NotFound)
                {
                    throw new InvalidOperationException("Existing account progress could not be opened.");
                }
                if (opened.Success)
                {
                    await BackupAsync(reload.TargetSession, cancellationToken);
                }
            }

            if (reload.TargetSession.DurableCheckpoint?.PendingUpload != null)
            {
                throw new InvalidOperationException("An unresolved cloud write prevents replacing this profile.");
            }
        }

        private Task BackupAsync(PlayerProgressSession session, CancellationToken cancellationToken)
        {
            return _save.SaveAsync(session.Profile.StorageKey + "-backup-" + Guid.NewGuid().ToString("N"),
                new ReloadBackup(session.DurableCheckpoint), 1, cancellationToken);
        }

        internal async Task ReplaceSessionAsync(Reload reload, CancellationToken cancellationToken)
        {
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                RequireReload(reload);
                cancellationToken.ThrowIfCancellationRequested();
                if (_isStopping)
                {
                    throw new OperationCanceledException("Application is stopping.");
                }
                if (reload.IsReopened)
                {
                    return;
                }
                if (reload.IsCloudImport)
                {
                    if (!reload.IsImportDurable)
                    {
                        await ImportCloudSnapshotAsync(reload, cancellationToken);
                    }
                    await SwitchToTargetSessionAsync(reload);
                    return;
                }
                if (reload.TargetSession != null)
                {
                    await SwitchToTargetSessionAsync(reload);
                    return;
                }
                await ReplaceInPlaceAsync(reload, cancellationToken);
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        private static async Task ImportCloudSnapshotAsync(Reload reload, CancellationToken cancellationToken)
        {
            PlayerProgressCommitResult imported;
            if (reload.TargetSession.Profile.Kind == PlayerProgressProfileKind.QaCopy)
            {
                PlayerProgressCommitResult opened = await reload.TargetSession.OpenAsync(
                    initializeIfMissing: true, cancellationToken: cancellationToken);
                if (!opened.Success)
                {
                    throw new InvalidOperationException("QA local profile could not be opened.");
                }
                PlayerProgressDraft draft = reload.TargetSession.BeginEdit();
                draft.ReplaceWith(reload.Candidate);
                imported = await reload.TargetSession.CommitAsync(draft, true, cancellationToken);
            }
            else
            {
                imported = await reload.TargetSession.ImportAsync(
                    reload.Candidate, reload.CloudReference, cancellationToken);
            }
            if (!imported.Success)
            {
                throw new InvalidOperationException("Cloud progress import rejected: " + imported.Status);
            }
            reload.IsImportDurable = true;
        }

        /// <summary>Makes the prepared target session the live one and closes the session it replaces.</summary>
        private async Task SwitchToTargetSessionAsync(Reload reload)
        {
            await RememberSelectionAsync(reload.TargetSession.Profile);
            if (!ReferenceEquals(reload.Original, reload.TargetSession))
            {
                await reload.Original.CloseAsync();
            }
            reload.IsReplaced = true;
            _session = reload.TargetSession;
            RegisterEditors(_session);
            RestoringData?.Invoke(_session);
            reload.IsReopened = true;
        }

        /// <summary>Writes the candidate into the current profile, then reopens it as a fresh session.</summary>
        private async Task ReplaceInPlaceAsync(Reload reload, CancellationToken cancellationToken)
        {
            if (!reload.IsReplaced)
            {
                PlayerProgressDraft draft = reload.Original.BeginEdit();
                draft.ReplaceWith(new PlayerProgressSnapshot(
                    Guid.NewGuid().ToString("N"), reload.Candidate.Sections));
                PlayerProgressCommitResult result = await reload.Original.CommitAsync(draft, true,
                    cancellationToken);
                if (!result.Success)
                {
                    throw new InvalidOperationException("Saved progress was rejected: " + result.Status);
                }
                reload.IsReplaced = true;
            }
            await reload.Original.CloseAsync();
            PlayerProgressSession next = new PlayerProgressSession(_catalog.Registry, _save,
                reload.Original.Profile, _catalog.MaximumEnvelopeBytes);
            _session = next;
            try
            {
                PlayerProgressCommitResult opened = await next.OpenAsync();
                if (!opened.Success)
                {
                    throw new InvalidOperationException("Progress reopen rejected: " + opened.Status);
                }
                RegisterEditors(next);
                RestoringData?.Invoke(_session);
                reload.IsReopened = true;
            }
            catch
            {
                await UnregisterAsync();
                await next.CloseAsync();
                throw;
            }
        }

        internal async Task CancelReloadAsync(Reload reload)
        {
            await _lifecycleGate.WaitAsync();
            try
            {
                RequireReload(reload);
                if (reload.IsReplaced || reload.IsImportDurable)
                {
                    throw new InvalidOperationException("A durable replacement must finish recovery, not resume old data.");
                }
                if (reload.TargetSession != null && !ReferenceEquals(reload.TargetSession, reload.Original))
                {
                    await reload.TargetSession.CloseAsync();
                }
                if (!_isStopping)
                {
                    RegisterEditors(_session);
                }
                _reload = null;
                if (!_isStopping)
                {
                    NotifyChanged();
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }
        }

        internal void CompleteReload(Reload reload)
        {
            RequireReload(reload);
            if (!reload.IsReopened)
            {
                throw new InvalidOperationException("The replacement session is not open.");
            }
            _reload = null;
            NotifyChanged();
        }

        private void RequireReload(Reload reload)
        {
            if (reload == null || !ReferenceEquals(_reload, reload))
            {
                throw new InvalidOperationException("Expired or foreign progress reload.");
            }
        }
    }
}
