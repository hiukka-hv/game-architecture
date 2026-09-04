using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.LocalNotifications
{
    internal sealed partial class LocalNotificationService :
        ILocalNotificationService,
        IDisposable
    {
        private readonly object _sync = new object();
        private readonly ILocalNotificationProvider _provider;
        private readonly ISaveService _save;
        private readonly string _registryKey;
        private readonly Dictionary<string, LocalNotificationRegistryEntry>
            _entriesById = new Dictionary<
                string,
                LocalNotificationRegistryEntry>(StringComparer.Ordinal);
        private readonly Dictionary<int, LocalNotificationRegistryEntry>
            _entriesByNativeId = new Dictionary<
                int,
                LocalNotificationRegistryEntry>();
        private readonly SemaphoreSlim _operationGate =
            new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _lifetime =
            new CancellationTokenSource();

        private LocalNotificationServiceSnapshot _current;
        private Task _initializationTask;
        private bool _disposed;

        public event Action<LocalNotificationServiceSnapshot> Changed;
        public event Action<LocalNotificationOpened> Opened;

        public LocalNotificationServiceSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public LocalNotificationService(
            ILocalNotificationProvider provider,
            ISaveService save,
            string registryKey)
        {
            _provider = provider
                ?? throw new ArgumentNullException(nameof(provider));
            _save = save
                ?? throw new ArgumentNullException(nameof(save));
            SaveKeyValidator.Validate(registryKey);
            _registryKey = registryKey;
            _current = new LocalNotificationServiceSnapshot(
                LocalNotificationServiceState.Uninitialized,
                false,
                LocalNotificationAuthorizationStatus.Unknown,
                0);
            _provider.Opened += HandleProviderOpened;
        }

        public async Task InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Task initialization;
            TaskCompletionSource<bool> completion = null;
            LocalNotificationServiceSnapshot snapshot = null;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (_initializationTask == null)
                {
                    completion = CreateCompletionSource();
                    _initializationTask = completion.Task;
                    snapshot = SetSnapshotLocked(
                        LocalNotificationServiceState.Initializing,
                        false,
                        LocalNotificationAuthorizationStatus.Unknown,
                        string.Empty);
                }

                initialization = _initializationTask;
            }

            NotifyChanged(snapshot);

            if (completion != null)
            {
                _ = RunInitializationAsync(completion);
            }

            await WaitForCallerAsync(
                    initialization,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        public void Dispose()
        {
            LocalNotificationServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                snapshot = SetSnapshotLocked(
                    LocalNotificationServiceState.Disposed,
                    _current.IsSupported,
                    _current.Authorization,
                    string.Empty);
            }

            _provider.Opened -= HandleProviderOpened;
            _lifetime.Cancel();
            _lifetime.Dispose();
            InvokeSafely(Changed, snapshot);
        }

        private async Task RunInitializationAsync(
            TaskCompletionSource<bool> completion)
        {
            try
            {
                await _operationGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    await LoadRegistryAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                    await _provider.InitializeAsync(_lifetime.Token)
                        .ConfigureAwait(false);
                    LocalNotificationAuthorizationStatus authorization =
                        await _provider.RefreshAuthorizationAsync(
                                _lifetime.Token)
                            .ConfigureAwait(false);

                    LocalNotificationServiceSnapshot snapshot;

                    lock (_sync)
                    {
                        ThrowIfDisposedLocked();
                        snapshot = SetSnapshotLocked(
                            LocalNotificationServiceState.Ready,
                            _provider.IsSupported,
                            authorization,
                            string.Empty);
                    }

                    NotifyChanged(snapshot);
                }
                finally
                {
                    _operationGate.Release();
                }

                completion.TrySetResult(true);
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                LocalNotificationServiceSnapshot snapshot = null;

                lock (_sync)
                {
                    if (!_disposed)
                    {
                        snapshot = SetSnapshotLocked(
                            LocalNotificationServiceState.Failed,
                            _provider.IsSupported,
                            _provider.Authorization,
                            exception.Message);
                        _initializationTask = null;
                    }
                }

                NotifyChanged(snapshot);
                completion.TrySetException(exception);
            }
        }

        private async Task LoadRegistryAsync(CancellationToken cancellationToken)
        {
            SaveLoadResult<LocalNotificationRegistryData> result =
                await _save.TryLoadAsync<LocalNotificationRegistryData>(
                        _registryKey,
                        cancellationToken)
                    .ConfigureAwait(false);

            _entriesById.Clear();
            _entriesByNativeId.Clear();

            if (result.Status == SaveLoadStatus.NotFound)
            {
                return;
            }

            if (!result.Success || result.Value == null)
            {
                throw new InvalidOperationException(
                    $"Local notification ownership registry '{_registryKey}' " +
                    $"is corrupted. {result.Error}".Trim());
            }

            List<LocalNotificationRegistryEntry> entries =
                result.Value.entries;

            if (entries == null)
            {
                throw new InvalidOperationException(
                    "Local notification ownership registry has no entry list.");
            }

            for (int index = 0; index < entries.Count; index++)
            {
                LocalNotificationRegistryEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"Local notification registry entry {index} is null.");
                string id;
                string group;

                try
                {
                    id = LocalNotificationRequest.RequireId(entry.id);
                    group = LocalNotificationRequest.RequireOptionalGroup(
                        entry.group);
                }
                catch (ArgumentException exception)
                {
                    throw new InvalidOperationException(
                        $"Local notification registry entry {index} has an " +
                        "invalid logical id or group.",
                        exception);
                }

                if (entry.nativeId <= 0)
                {
                    throw new InvalidOperationException(
                        $"Local notification registry entry '{id}' has an " +
                        "invalid native id.");
                }

                entry.id = id;
                entry.group = group;

                if (!_entriesById.TryAdd(id, entry) ||
                    !_entriesByNativeId.TryAdd(entry.nativeId, entry))
                {
                    throw new InvalidOperationException(
                        $"Local notification registry contains a duplicate " +
                        $"mapping for '{id}'.");
                }
            }
        }

        private async Task SaveRegistryAsync(CancellationToken cancellationToken)
        {
            var data = new LocalNotificationRegistryData();

            foreach (LocalNotificationRegistryEntry entry in
                     _entriesById.Values)
            {
                data.entries.Add(
                    new LocalNotificationRegistryEntry(
                        entry.id,
                        entry.nativeId,
                        entry.repeats,
                        entry.group));
            }

            data.entries.Sort(
                (left, right) => string.CompareOrdinal(left.id, right.id));

            await _save.SaveAsync(
                    _registryKey,
                    data,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private LocalNotificationRegistryEntry GetOrCreateEntry(
            LocalNotificationRequest request,
            out bool created,
            out bool previousRepeats,
            out string previousGroup)
        {
            if (_entriesById.TryGetValue(
                    request.Id,
                    out LocalNotificationRegistryEntry existing))
            {
                previousRepeats = existing.repeats;
                previousGroup = existing.group;
                existing.repeats =
                    request.Schedule.Kind ==
                    LocalNotificationScheduleKind.DailyLocalTime;
                existing.group = request.Group;
                created = false;
                return existing;
            }

            int nativeId = AllocateNativeId(request.Id);
            var entry = new LocalNotificationRegistryEntry(
                request.Id,
                nativeId,
                request.Schedule.Kind ==
                LocalNotificationScheduleKind.DailyLocalTime,
                request.Group);
            _entriesById.Add(entry.id, entry);
            _entriesByNativeId.Add(entry.nativeId, entry);
            created = true;
            previousRepeats = false;
            previousGroup = string.Empty;
            return entry;
        }

        private void RollbackEntryMutation(
            LocalNotificationRegistryEntry entry,
            bool created,
            bool previousRepeats,
            string previousGroup)
        {
            if (created)
            {
                RemoveEntry(entry);
                return;
            }

            entry.repeats = previousRepeats;
            entry.group = previousGroup;
        }

        private int AllocateNativeId(string id)
        {
            const uint offset = 2166136261;
            const uint prime = 16777619;
            uint hash = offset;

            for (int index = 0; index < id.Length; index++)
            {
                hash ^= id[index];
                hash *= prime;
            }

            int candidate = (int)(hash & 0x7fffffff);

            if (candidate == 0)
            {
                candidate = 1;
            }

            while (_entriesByNativeId.ContainsKey(candidate))
            {
                candidate = candidate == int.MaxValue
                    ? 1
                    : candidate + 1;
            }

            return candidate;
        }

        private void RemoveEntry(LocalNotificationRegistryEntry entry)
        {
            _entriesById.Remove(entry.id);
            _entriesByNativeId.Remove(entry.nativeId);
        }

        private LocalNotificationServiceSnapshot SetSnapshotLocked(
            LocalNotificationServiceState state,
            bool isSupported,
            LocalNotificationAuthorizationStatus authorization,
            string error,
            LocalNotificationOpened lastOpened = null)
        {
            _current = new LocalNotificationServiceSnapshot(
                state,
                isSupported,
                authorization,
                _entriesById.Count,
                lastOpened ?? _current?.LastOpened,
                error);
            return _current;
        }

        private void ThrowIfDisposedLocked()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(
                    nameof(LocalNotificationService));
            }
        }

        private void NotifyChanged(LocalNotificationServiceSnapshot snapshot)
        {
            if (snapshot != null)
            {
                InvokeSafely(Changed, snapshot);
            }
        }

        private static void InvokeSafely<T>(Action<T> handlers, T value)
        {
            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<T>)invocationList[index]).Invoke(value);
                }
                catch
                {
                    // Observers must not corrupt notification ownership.
                }
            }
        }

        private static TaskCompletionSource<bool> CreateCompletionSource()
        {
            return new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private static async Task WaitForCallerAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task.ConfigureAwait(false);
                return;
            }

            TaskCompletionSource<bool> cancellation =
                CreateCompletionSource();

            using (cancellationToken.Register(
                       state =>
                           ((TaskCompletionSource<bool>)state)
                           .TrySetResult(true),
                       cancellation))
            {
                if (task != await Task.WhenAny(task, cancellation.Task)
                        .ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }

        private static async Task<TResult> WaitForCallerAsync<TResult>(
            Task<TResult> task,
            CancellationToken cancellationToken)
        {
            await WaitForCallerAsync((Task)task, cancellationToken)
                .ConfigureAwait(false);
            return await task.ConfigureAwait(false);
        }
    }
}
