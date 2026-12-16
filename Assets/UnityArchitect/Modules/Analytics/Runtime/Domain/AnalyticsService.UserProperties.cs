using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.Analytics
{
    internal sealed partial class AnalyticsService
    {
        public AnalyticsTrackResult Track(AnalyticsEventRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return Track(request.Name, request.Properties);
        }

        public void SetUserProperty(string name, AnalyticsValue value)
        {
            ApplyUserProperty(AnalyticsUserProperty.Set(name, value));
        }

        public void ClearUserProperty(string name)
        {
            ApplyUserProperty(AnalyticsUserProperty.Clear(name));
        }

        public void SetUserProperties(IReadOnlyList<AnalyticsUserProperty> properties)
        {
            AnalyticsUserProperty[] batch = CaptureValidatedUserProperties(properties);
            var changes = new List<AnalyticsUserProperty>(batch.Length);
            AnalyticsServiceSnapshot snapshot;
            bool requestSync = false;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                foreach (AnalyticsUserProperty property in batch)
                {
                    if (StoreUserPropertyLocked(property))
                    {
                        changes.Add(property);
                    }

                    requestSync |= _dirtyUserPropertyNames.Contains(property.Name);
                }

                snapshot = changes.Count > 0 ? RefreshSnapshotLocked() : null;
                requestSync = requestSync && _providerInitialized && _collectionEnabled;
            }

            NotifyChanged(snapshot);
            foreach (AnalyticsUserProperty property in changes)
            {
                ObserveUserProperty(property);
            }

            if (requestSync)
            {
                RequestBackgroundUserPropertySync();
            }
        }

        private AnalyticsUserProperty[] CaptureValidatedUserProperties(IReadOnlyList<AnalyticsUserProperty> properties)
        {
            if (properties == null)
            {
                throw new ArgumentNullException(nameof(properties));
            }

            var batch = new AnalyticsUserProperty[properties.Count];
            for (int index = 0; index < batch.Length; index++)
            {
                batch[index] = properties[index];
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (AnalyticsUserProperty property in batch)
            {
                ValidateUserProperty(property);
                if (!names.Add(property.Name))
                {
                    throw new ArgumentException($"Analytics User Property '{property.Name}' is duplicated.", nameof(properties));
                }
            }

            return batch;
        }

        private void LoadInitialUserProperties()
        {
            IReadOnlyList<AnalyticsUserProperty> properties = _userPropertySource?.Current;
            if (properties == null)
            {
                return;
            }

            foreach (AnalyticsUserProperty property in CaptureValidatedUserProperties(properties))
            {
                if (StoreUserPropertyLocked(property))
                {
                    ObserveUserProperty(property);
                }
            }
        }

        private bool StoreUserPropertyLocked(AnalyticsUserProperty property)
        {
            if (_userProperties.TryGetValue(property.Name, out AnalyticsUserProperty current) && current.Equals(property))
            {
                return false;
            }

            _userProperties[property.Name] = property;
            _dirtyUserPropertyNames.Add(property.Name);
            return true;
        }

        private void ApplyUserProperty(AnalyticsUserProperty property, bool fromSource = false)
        {
            ValidateUserProperty(property);
            AnalyticsServiceSnapshot snapshot;
            bool changed;
            bool requestSync;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                changed = StoreUserPropertyLocked(property);
                bool recovered = fromSource && ClearHealthErrorLocked(HealthArea.UserPropertySource);
                snapshot = changed || recovered ? RefreshSnapshotLocked() : null;
                requestSync = _providerInitialized && _collectionEnabled && _dirtyUserPropertyNames.Contains(property.Name);
            }

            NotifyChanged(snapshot);
            if (changed)
            {
                ObserveUserProperty(property);
            }

            if (requestSync)
            {
                RequestBackgroundUserPropertySync();
            }
        }

        private void ObserveUserProperty(AnalyticsUserProperty property)
        {
            if (_userPropertyObserver == null)
            {
                return;
            }

            try
            {
                _userPropertyObserver.Observe(property);
            }
            catch
            {
                // Diagnostics must never alter analytics delivery behavior.
            }
        }

        private void ValidateUserProperty(AnalyticsUserProperty property)
        {
            string name = AnalyticsOptions.RequireName(property.Name, nameof(property), "user property name");
            if (name.Length > _options.MaximumStringLength)
            {
                throw new ArgumentException(
                    $"Analytics User Property name '{name}' exceeds the configured length of {_options.MaximumStringLength}.",
                    nameof(property));
            }

            if (property.HasValue)
            {
                property.Value.Validate(name, _options.MaximumStringLength);
            }

            _provider.ValidateUserProperty(property);
        }

        private void HandleUserPropertyChanged(
            AnalyticsUserProperty property)
        {
            try
            {
                ApplyUserProperty(property, fromSource: true);
            }
            catch (Exception exception)
            {
                RecordSourceFailure(exception);
            }
        }

        private void HandleEventRequested(AnalyticsEventRequest request)
        {
            try
            {
                if (request == null)
                {
                    throw new ArgumentNullException(nameof(request));
                }

                TrackCore(request.Name, request.Properties, fromSource: true);
            }
            catch (Exception exception)
            {
                AnalyticsServiceSnapshot snapshot;

                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    AddDroppedLocked(1);
                    RecordHealthErrorLocked(HealthArea.EventRequest, exception);
                    snapshot = RefreshSnapshotLocked();
                }

                NotifyChanged(snapshot);
            }
        }

        private void RecordSourceFailure(Exception exception)
        {
            AnalyticsServiceSnapshot snapshot;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                RecordHealthErrorLocked(HealthArea.UserPropertySource, exception);
                snapshot = RefreshSnapshotLocked();
            }

            NotifyChanged(snapshot);
        }

        private void MarkAllUserPropertiesDirtyLocked()
        {
            foreach (string name in _userProperties.Keys)
            {
                _dirtyUserPropertyNames.Add(name);
            }
        }

        private void RequestBackgroundUserPropertySync(bool requestedByMutation = true)
        {
            TaskCompletionSource<bool> completion;
            CancellationToken lifetimeToken;
            CancellationToken collectionToken;

            lock (_sync)
            {
                if (_disposed || !_providerInitialized || !_collectionEnabled ||
                    _collectionLifetime == null || _dirtyUserPropertyNames.Count == 0)
                {
                    return;
                }

                collectionToken = _collectionLifetime.Token;
                if (_userPropertySyncTask != null && _userPropertyCollectionToken == collectionToken)
                {
                    _userPropertySyncRequested |= requestedByMutation;
                    return;
                }

                lifetimeToken = _lifetime.Token;
                completion = CreateCompletionSource();
                _userPropertySyncTask = completion.Task;
                _userPropertyCollectionToken = collectionToken;
                _userPropertySyncRequested = false;
            }

            ObserveBackgroundOperation(completion.Task);
            _ = SynchronizeUserPropertiesOwnedAsync(completion, lifetimeToken, collectionToken);
        }

        private async Task SynchronizeUserPropertiesOwnedAsync(TaskCompletionSource<bool> completion, CancellationToken lifetimeToken,
            CancellationToken collectionToken)
        {
            Exception failure = null;
            bool completedNormally = false;

            try
            {
                await Task.Yield();
                lock (_sync)
                {
                    ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                }

                await _providerGate.WaitAsync(collectionToken).ConfigureAwait(false);

                try
                {
                    lock (_sync)
                    {
                        ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                        _userPropertySyncRequested = false;
                    }

                    await ApplyDirtyUserPropertiesUnderGateAsync(collectionToken).ConfigureAwait(false);

                    lock (_sync)
                    {
                        ThrowIfCollectionEpochEndedLocked(lifetimeToken, collectionToken);
                    }
                    completedNormally = true;
                }
                finally
                {
                    _providerGate.Release();
                }
            }
            catch (OperationCanceledException) when (IsCollectionEpochRevoked(lifetimeToken, collectionToken))
            {
                // Revoked work cannot acknowledge or update a later collection epoch.
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            bool repeat = false;
            lock (_sync)
            {
                bool revoked = !IsCollectionEpochCurrentLocked(collectionToken);
                if (ReferenceEquals(_userPropertySyncTask, completion.Task))
                {
                    _userPropertySyncTask = null;
                    _userPropertyCollectionToken = default;
                    repeat = !_disposed && _providerInitialized && _collectionEnabled &&
                             _dirtyUserPropertyNames.Count > 0 &&
                             (revoked || _userPropertySyncRequested || (completedNormally && failure == null));
                    _userPropertySyncRequested = false;
                }

                if (_disposed || lifetimeToken.IsCancellationRequested)
                {
                    completion.TrySetCanceled(lifetimeToken);
                }
                else if (failure != null)
                {
                    completion.TrySetException(failure);
                }
                else
                {
                    completion.TrySetResult(true);
                }
            }

            if (repeat)
            {
                RequestBackgroundUserPropertySync(requestedByMutation: false);
            }
        }

        private async Task<bool> ApplyDirtyUserPropertiesUnderGateAsync(CancellationToken collectionToken, bool allowWhileEnabling = false)
        {
            AnalyticsUserProperty[] batch;

            lock (_sync)
            {
                if (!IsCollectionEpochCurrentLocked(collectionToken, allowWhileEnabling))
                {
                    throw new OperationCanceledException(collectionToken);
                }

                if (_dirtyUserPropertyNames.Count == 0)
                {
                    return false;
                }

                var names = new List<string>(_dirtyUserPropertyNames);
                names.Sort(StringComparer.Ordinal);
                batch = new AnalyticsUserProperty[names.Count];

                for (int index = 0; index < names.Count; index++)
                {
                    batch[index] = _userProperties[names[index]];
                }
            }

            try
            {
                collectionToken.ThrowIfCancellationRequested();
                await _provider.ApplyUserPropertiesAsync(batch, collectionToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                AnalyticsServiceSnapshot failedSnapshot = null;
                lock (_sync)
                {
                    if (IsCollectionEpochCurrentLocked(collectionToken, allowWhileEnabling))
                    {
                        RecordHealthErrorLocked(HealthArea.UserProperties, exception);
                        failedSnapshot = RefreshSnapshotLocked();
                    }
                }

                NotifyChanged(failedSnapshot);
                throw;
            }

            AnalyticsServiceSnapshot snapshot;

            lock (_sync)
            {
                if (!IsCollectionEpochCurrentLocked(collectionToken, allowWhileEnabling))
                {
                    throw new OperationCanceledException(collectionToken);
                }

                for (int index = 0; index < batch.Length; index++)
                {
                    AnalyticsUserProperty sent = batch[index];
                    if (_userProperties.TryGetValue(
                            sent.Name,
                            out AnalyticsUserProperty current) &&
                        current.Equals(sent))
                    {
                        _dirtyUserPropertyNames.Remove(sent.Name);
                    }
                }

                if (_dirtyUserPropertyNames.Count == 0)
                {
                    ClearHealthErrorLocked(HealthArea.UserProperties);
                }

                snapshot = RefreshSnapshotLocked();
            }

            NotifyChanged(snapshot);
            return true;
        }
    }
}
