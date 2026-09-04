using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LocalNotifications
{
    internal sealed partial class LocalNotificationService
    {
        public Task<LocalNotificationAuthorizationStatus>
            RefreshAuthorizationAsync(
                CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationAuthorizationStatus> operation =
                RefreshAuthorizationCoreAsync();
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationAuthorizationStatus>
            RequestAuthorizationAsync(
                CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationAuthorizationStatus> operation =
                RequestAuthorizationCoreAsync();
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationOperationResult> ScheduleAsync(
            LocalNotificationRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            request.Schedule.ValidateForScheduling();
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationOperationResult> operation =
                ScheduleCoreAsync(request);
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationOperationResult> CancelAsync(
            string id,
            CancellationToken cancellationToken = default)
        {
            string normalized = LocalNotificationRequest.RequireId(id);
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationOperationResult> operation =
                CancelCoreAsync(normalized);
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<bool> IsOwnedAsync(
            string id,
            CancellationToken cancellationToken = default)
        {
            string normalized = LocalNotificationRequest.RequireId(id);
            cancellationToken.ThrowIfCancellationRequested();
            Task<bool> operation = IsOwnedCoreAsync(normalized);
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationOperationResult> CancelGroupAsync(
            string group,
            CancellationToken cancellationToken = default)
        {
            string normalized = LocalNotificationRequest.RequireGroup(group);
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationOperationResult> operation =
                CancelGroupCoreAsync(normalized);
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationOperationResult> CancelAllOwnedAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationOperationResult> operation =
                CancelAllOwnedCoreAsync();
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationOperationResult> ClearBadgeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationOperationResult> operation =
                RunProviderActionAsync(
                    (provider, token) => provider.ClearBadgeAsync(token));
            return WaitForCallerAsync(operation, cancellationToken);
        }

        public Task<LocalNotificationOperationResult> OpenSettingsAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Task<LocalNotificationOperationResult> operation =
                RunProviderActionAsync(
                    (provider, token) => provider.OpenSettingsAsync(token));
            return WaitForCallerAsync(operation, cancellationToken);
        }

        private async Task<LocalNotificationAuthorizationStatus>
            RefreshAuthorizationCoreAsync()
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return LocalNotificationAuthorizationStatus.Unsupported;
                }

                LocalNotificationAuthorizationStatus authorization =
                    await _provider.RefreshAuthorizationAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                PublishReady(authorization);
                return authorization;
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                throw;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationAuthorizationStatus>
            RequestAuthorizationCoreAsync()
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return LocalNotificationAuthorizationStatus.Unsupported;
                }

                PublishReady(
                    LocalNotificationAuthorizationStatus.Requesting);
                LocalNotificationAuthorizationStatus authorization =
                    await _provider.RequestAuthorizationAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                PublishReady(authorization);
                return authorization;
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                throw;
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationOperationResult> ScheduleCoreAsync(
            LocalNotificationRequest request)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(
                        LocalNotificationOperationStatus.Unsupported,
                        request.Id);
                }

                LocalNotificationAuthorizationStatus authorization =
                    await _provider.RefreshAuthorizationAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                PublishReady(authorization);

                if (authorization !=
                    LocalNotificationAuthorizationStatus.Granted)
                {
                    return Result(
                        LocalNotificationOperationStatus.NotAuthorized,
                        request.Id);
                }

                LocalNotificationRegistryEntry entry = GetOrCreateEntry(
                    request,
                    out bool created,
                    out bool previousRepeats,
                    out string previousGroup);

                // Persist ownership before the native mutation. A crash can
                // leave a harmless stale mapping, never an unowned notification.
                try
                {
                    await SaveRegistryAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                }
                catch
                {
                    RollbackEntryMutation(
                        entry,
                        created,
                        previousRepeats,
                        previousGroup);
                    throw;
                }

                await _provider.ScheduleAsync(
                        new LocalNotificationProviderRequest(
                            entry.nativeId,
                            request),
                        _lifetime.Token)
                    .ConfigureAwait(false);
                PublishReady(authorization);
                return Result(
                    LocalNotificationOperationStatus.Succeeded,
                    request.Id);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(
                    LocalNotificationOperationStatus.Failed,
                    request.Id,
                    exception.Message);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationOperationResult> CancelCoreAsync(
            string id)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(
                        LocalNotificationOperationStatus.Unsupported,
                        id);
                }

                if (!_entriesById.TryGetValue(
                        id,
                        out LocalNotificationRegistryEntry entry))
                {
                    return Result(
                        LocalNotificationOperationStatus.NotFound,
                        id);
                }

                await _provider.CancelAsync(
                        entry.nativeId,
                        _lifetime.Token)
                    .ConfigureAwait(false);
                RemoveEntry(entry);

                try
                {
                    await SaveRegistryAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                }
                catch
                {
                    _entriesById[entry.id] = entry;
                    _entriesByNativeId[entry.nativeId] = entry;
                    throw;
                }

                PublishReady(_provider.Authorization);
                return Result(
                    LocalNotificationOperationStatus.Succeeded,
                    id);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(
                    LocalNotificationOperationStatus.Failed,
                    id,
                    exception.Message);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<bool> IsOwnedCoreAsync(string id)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                return _entriesById.ContainsKey(id);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationOperationResult>
            CancelGroupCoreAsync(string group)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(
                        LocalNotificationOperationStatus.Unsupported);
                }

                var entries = new List<LocalNotificationRegistryEntry>();
                foreach (LocalNotificationRegistryEntry entry in
                         _entriesById.Values)
                {
                    if (string.Equals(
                            entry.group,
                            group,
                            StringComparison.Ordinal))
                    {
                        entries.Add(entry);
                    }
                }

                if (entries.Count == 0)
                {
                    return Result(
                        LocalNotificationOperationStatus.NotFound);
                }

                for (int index = 0; index < entries.Count; index++)
                {
                    await _provider.CancelAsync(
                            entries[index].nativeId,
                            _lifetime.Token)
                        .ConfigureAwait(false);
                }

                for (int index = 0; index < entries.Count; index++)
                {
                    RemoveEntry(entries[index]);
                }

                try
                {
                    await SaveRegistryAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                }
                catch
                {
                    for (int index = 0; index < entries.Count; index++)
                    {
                        LocalNotificationRegistryEntry entry = entries[index];
                        _entriesById[entry.id] = entry;
                        _entriesByNativeId[entry.nativeId] = entry;
                    }

                    throw;
                }

                PublishReady(_provider.Authorization);
                return Result(LocalNotificationOperationStatus.Succeeded);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(
                    LocalNotificationOperationStatus.Failed,
                    error: exception.Message);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationOperationResult>
            CancelAllOwnedCoreAsync()
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(
                        LocalNotificationOperationStatus.Unsupported);
                }

                var entries = new List<LocalNotificationRegistryEntry>(
                    _entriesById.Values);

                for (int index = 0; index < entries.Count; index++)
                {
                    await _provider.CancelAsync(
                            entries[index].nativeId,
                            _lifetime.Token)
                        .ConfigureAwait(false);
                }

                _entriesById.Clear();
                _entriesByNativeId.Clear();

                try
                {
                    await SaveRegistryAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                }
                catch
                {
                    for (int index = 0; index < entries.Count; index++)
                    {
                        LocalNotificationRegistryEntry entry = entries[index];
                        _entriesById[entry.id] = entry;
                        _entriesByNativeId[entry.nativeId] = entry;
                    }

                    throw;
                }

                PublishReady(_provider.Authorization);
                return Result(
                    LocalNotificationOperationStatus.Succeeded);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(
                    LocalNotificationOperationStatus.Failed,
                    error: exception.Message);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationOperationResult>
            RunProviderActionAsync(
                Func<
                    ILocalNotificationProvider,
                    CancellationToken,
                    Task> action)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(
                        LocalNotificationOperationStatus.Unsupported);
                }

                await action(_provider, _lifetime.Token)
                    .ConfigureAwait(false);
                PublishReady(_provider.Authorization);
                return Result(LocalNotificationOperationStatus.Succeeded);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(
                    LocalNotificationOperationStatus.Failed,
                    error: exception.Message);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private void HandleProviderOpened(
            LocalNotificationProviderOpened providerOpened)
        {
            if (providerOpened != null && providerOpened.NativeId > 0)
            {
                _ = HandleProviderOpenedAsync(providerOpened);
            }
        }

        private async Task HandleProviderOpenedAsync(
            LocalNotificationProviderOpened providerOpened)
        {
            try
            {
                await _operationGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    if (!_entriesByNativeId.TryGetValue(
                            providerOpened.NativeId,
                            out LocalNotificationRegistryEntry entry))
                    {
                        return;
                    }

                    var opened = new LocalNotificationOpened(
                        entry.id,
                        providerOpened.Payload,
                        DateTimeOffset.UtcNow);

                    if (!entry.repeats)
                    {
                        RemoveEntry(entry);

                        try
                        {
                            await SaveRegistryAsync(_lifetime.Token)
                                .ConfigureAwait(false);
                        }
                        catch
                        {
                            _entriesById[entry.id] = entry;
                            _entriesByNativeId[entry.nativeId] = entry;
                            throw;
                        }
                    }

                    LocalNotificationServiceSnapshot snapshot;

                    lock (_sync)
                    {
                        if (_disposed)
                        {
                            return;
                        }

                        snapshot = SetSnapshotLocked(
                            LocalNotificationServiceState.Ready,
                            _provider.IsSupported,
                            _provider.Authorization,
                            string.Empty,
                            opened);
                    }

                    NotifyChanged(snapshot);
                    InvokeSafely(Opened, opened);
                }
                finally
                {
                    _operationGate.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Service disposal owns cancellation.
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
            }
        }

        private void PublishReady(
            LocalNotificationAuthorizationStatus authorization)
        {
            LocalNotificationServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                snapshot = SetSnapshotLocked(
                    LocalNotificationServiceState.Ready,
                    _provider.IsSupported,
                    authorization,
                    string.Empty);
            }

            NotifyChanged(snapshot);
        }

        private void PublishFailure(Exception exception)
        {
            if (exception is OperationCanceledException && _disposed)
            {
                return;
            }

            LocalNotificationServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                snapshot = SetSnapshotLocked(
                    LocalNotificationServiceState.Degraded,
                    _provider.IsSupported,
                    _provider.Authorization,
                    exception?.Message ?? "Local notification operation failed.");
            }

            NotifyChanged(snapshot);
        }

        private static LocalNotificationOperationResult Result(
            LocalNotificationOperationStatus status,
            string id = "",
            string error = "")
        {
            return new LocalNotificationOperationResult(status, id, error);
        }
    }
}
