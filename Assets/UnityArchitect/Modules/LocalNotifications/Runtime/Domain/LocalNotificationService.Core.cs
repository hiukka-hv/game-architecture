using System;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.LocalNotifications
{
    internal sealed partial class LocalNotificationService
    {
        private async Task<LocalNotificationOperationResult> ScheduleCoreAsync(LocalNotificationRequest request)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(LocalNotificationOperationStatus.Unsupported, request.Id);
                }

                LocalNotificationAuthorizationStatus authorization =
                    await _provider.RefreshAuthorizationAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                PublishReady(authorization);

                if (authorization !=
                    LocalNotificationAuthorizationStatus.Granted)
                {
                    return Result(LocalNotificationOperationStatus.NotAuthorized, request.Id);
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
                    RollbackEntryMutation(entry, created, previousRepeats, previousGroup);
                    throw;
                }

                await _provider.ScheduleAsync(
                        new LocalNotificationProviderRequest(entry.nativeId, request),
                        _lifetime.Token)
                    .ConfigureAwait(false);
                PublishReady(authorization);
                return Result(LocalNotificationOperationStatus.Succeeded, request.Id);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(LocalNotificationOperationStatus.Failed, request.Id, exception.Message);
            }
            finally
            {
                _operationGate.Release();
            }
        }

        private async Task<LocalNotificationOperationResult> CancelCoreAsync(string id)
        {
            await InitializeAsync(_lifetime.Token).ConfigureAwait(false);
            await _operationGate.WaitAsync(_lifetime.Token)
                .ConfigureAwait(false);

            try
            {
                if (!_provider.IsSupported)
                {
                    return Result(LocalNotificationOperationStatus.Unsupported, id);
                }

                if (!_entriesById.TryGetValue(id, out LocalNotificationRegistryEntry entry))
                {
                    return Result(LocalNotificationOperationStatus.NotFound, id);
                }

                await _provider.CancelAsync(entry.nativeId, _lifetime.Token)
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
                return Result(LocalNotificationOperationStatus.Succeeded, id);
            }
            catch (Exception exception)
            {
                PublishFailure(exception);
                return Result(LocalNotificationOperationStatus.Failed, id, exception.Message);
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
    }
}
