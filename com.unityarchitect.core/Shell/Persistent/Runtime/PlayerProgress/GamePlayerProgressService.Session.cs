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
        internal async Task OpenStartupAsync(PlayerProgressProfile guest,
            CancellationToken cancellationToken = default)
        {
            if (_startupGuest != null && _startupGuest.StorageKey != guest?.StorageKey)
            {
                throw new InvalidOperationException("The local startup context cannot change while progress is open.");
            }
            PlayerProgressProfile selected = await _selection.ReadAsync(guest, cancellationToken);
            await OpenAsync(selected, initializeIfMissing: selected.StorageKey == guest.StorageKey,
                cancellationToken: cancellationToken);
            _startupGuest = guest;
        }

        private Task RememberSelectionAsync(PlayerProgressProfile profile)
        {
            return _startupGuest == null ? Task.CompletedTask :
                profile.Kind == PlayerProgressProfileKind.QaCopy
                    ? _selection.WriteQaAsync(_startupGuest, profile, _reload.Original.Profile)
                    : _selection.WriteAsync(_startupGuest, profile);
        }

        internal Task RememberStartupProfileAsync(PlayerProgressProfile profile)
        {
            return _startupGuest == null ? Task.CompletedTask : _selection.WriteAsync(_startupGuest, profile);
        }

        public async Task OpenAsync(PlayerProgressProfile profile, bool initializeIfMissing = false,
            CancellationToken cancellationToken = default)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }
            if (initializeIfMissing && profile.Kind != PlayerProgressProfileKind.Guest)
            {
                throw new InvalidOperationException(
                    "Only an explicit local guest creation may initialize defaults here.");
            }
            bool isNewSession = false;
            await _lifecycleGate.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_isStopping || _isStopped || _reload != null)
                {
                    throw new InvalidOperationException("Progress owner is stopping or stopped.");
                }
                if (_session != null)
                {
                    if (_session.Profile.StorageKey != profile.StorageKey)
                    {
                        throw new InvalidOperationException("Close the current profile before replacing its owner.");
                    }
                    return;
                }
                PlayerProgressSession candidate = new PlayerProgressSession(
                    _catalog.Registry, _save, profile, _catalog.MaximumEnvelopeBytes);
                try
                {
                    PlayerProgressCommitResult opened = await candidate.OpenAsync(
                        initializeIfMissing, cancellationToken);
                    if (!opened.Success)
                    {
                        throw new InvalidOperationException(
                            $"Progress load rejected: {opened.Status}, {opened.LoadStatus}. " +
                            opened.Preparation?.Error);
                    }
                    _session = candidate;
                    RegisterEditors(candidate);
                    isNewSession = true;
                }
                catch
                {
                    await UnregisterAsync();
                    await candidate.CloseAsync();
                    _session = null;
                    throw;
                }
            }
            finally
            {
                _lifecycleGate.Release();
            }

            // A first open is a change too, as a reload is: views and services read the opened data.
            if (isNewSession)
            {
                NotifyChanged();
            }
        }

        public async Task<PlayerProgressCommitResult> CommitAsync(PlayerProgressSession session,
            PlayerProgressDraft draft, bool persist, CancellationToken cancellationToken = default)
        {
            using (Operation operation = AcquireOperation(session))
            {
                return await operation.CommitAsync(draft, persist, cancellationToken);
            }
        }

        public async Task<PlayerProgressCommitResult> SaveAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!CanEditData)
            {
                throw new InvalidOperationException("Progress saving requires an idle, active player session.");
            }
            PlayerProgressSession session = Session;
            using (Operation operation = AcquireOperation(session))
            {
                await CaptureDataAsync(session, cancellationToken);
                return await session.FlushAsync(cancellationToken);
            }
        }

        public Operation AcquireOperation(PlayerProgressSession session)
        {
            if (_reload != null)
            {
                throw new InvalidOperationException("Progress is being reloaded.");
            }
            if (!ReferenceEquals(Session, session))
            {
                throw new InvalidOperationException("The operation belongs to another player session.");
            }
            if (_operationCount++ == 0)
            {
                _operationsDrained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            return new Operation(this, session);
        }

        private async Task<PlayerProgressCommitResult> CommitCoreAsync(PlayerProgressSession session,
            PlayerProgressDraft draft, bool persist, CancellationToken cancellationToken)
        {
            CapturingData?.Invoke(draft);
            PlayerProgressCommitResult result = await session.CommitAsync(draft, persist, cancellationToken);
            if (result.Status == PlayerProgressCommitStatus.Succeeded)
            {
                NotifyChanged();
            }
            return result;
        }

        private async Task CaptureDataAsync(PlayerProgressSession session, CancellationToken cancellationToken)
        {
            if (CapturingData == null)
            {
                return;
            }
            PlayerProgressDraft draft = session.BeginEdit();
            CapturingData.Invoke(draft);
            PlayerProgressCommitResult result = await session.CommitAsync(draft, false, cancellationToken);
            if (!result.Success)
            {
                throw new InvalidOperationException("Game data capture failed: " + result.Status);
            }
        }

        private void RegisterEditors(PlayerProgressSession session)
        {
            if (_editors == null)
            {
                return;
            }
            if (_registered == null)
            {
                _registered = _catalog.CreateEditors(this, session);
            }
            while (_registeredCount < _registered.Length)
            {
                _editors.Register(_registered[_registeredCount]);
                _registeredCount++;
            }
        }

        private void NotifyChanged()
        {
            if (_isStopping || _reload != null)
            {
                return;
            }
            Delegate[] handlers = Changed?.GetInvocationList();
            if (handlers == null)
            {
                return;
            }
            foreach (Delegate handler in handlers)
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception exception)
                {
                    UnityEngine.Debug.LogException(exception);
                }
            }
        }

        private async Task UnregisterAsync()
        {
            while (_registeredCount > 0)
            {
                await _editors.UnregisterAsync(_registered[_registeredCount - 1]);
                _registeredCount--;
            }
            _registered = null;
        }
    }
}
