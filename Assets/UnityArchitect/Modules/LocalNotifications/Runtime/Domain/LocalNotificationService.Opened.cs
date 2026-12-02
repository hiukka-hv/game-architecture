using System;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.SafeEventInvoker;

namespace UnityArchitect.Systems.LocalNotifications
{
    internal sealed partial class LocalNotificationService
    {
        private void HandleProviderOpened(LocalNotificationProviderOpened providerOpened)
        {
            if (providerOpened != null && providerOpened.NativeId > 0)
            {
                _ = HandleProviderOpenedAsync(providerOpened);
            }
        }

        private async Task HandleProviderOpenedAsync(LocalNotificationProviderOpened providerOpened)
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

                    var opened = new LocalNotificationOpened(entry.id, providerOpened.Payload, DateTimeOffset.UtcNow);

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
    }
}
