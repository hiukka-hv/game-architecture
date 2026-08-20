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

        public void SetUserProperties(
            IReadOnlyList<AnalyticsUserProperty> properties)
        {
            if (properties == null)
            {
                throw new ArgumentNullException(nameof(properties));
            }

            var names = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < properties.Count; index++)
            {
                AnalyticsUserProperty property = properties[index];
                ValidateUserProperty(property);

                if (!names.Add(property.Name))
                {
                    throw new ArgumentException(
                        $"Analytics User Property '{property.Name}' is " +
                        "duplicated.",
                        nameof(properties));
                }
            }

            AnalyticsServiceSnapshot snapshot = null;
            bool requestSync;

            lock (_sync)
            {
                ThrowIfDisposedLocked();
                bool changed = false;

                for (int index = 0; index < properties.Count; index++)
                {
                    AnalyticsUserProperty property = properties[index];
                    if (_userProperties.TryGetValue(
                            property.Name,
                            out AnalyticsUserProperty current) &&
                        current.Equals(property))
                    {
                        continue;
                    }

                    _userProperties[property.Name] = property;
                    _dirtyUserPropertyNames.Add(property.Name);
                    changed = true;
                }

                snapshot = changed ? RefreshSnapshotLocked() : null;

                requestSync = snapshot != null &&
                              _providerInitialized &&
                              _collectionEnabled;
            }

            NotifyChanged(snapshot);

            if (requestSync)
            {
                RequestBackgroundUserPropertySync();
            }
        }

        private void LoadInitialUserProperties()
        {
            IReadOnlyList<AnalyticsUserProperty> properties =
                _userPropertySource?.Current;
            if (properties == null)
            {
                return;
            }

            for (int index = 0; index < properties.Count; index++)
            {
                AnalyticsUserProperty property = properties[index];
                ValidateUserProperty(property);
                _userProperties[property.Name] = property;
                _dirtyUserPropertyNames.Add(property.Name);
            }
        }

        private void ApplyUserProperty(AnalyticsUserProperty property)
        {
            if (ApplyUserPropertyCore(property))
            {
                RequestBackgroundUserPropertySync();
            }
        }

        private bool ApplyUserPropertyCore(AnalyticsUserProperty property)
        {
            ValidateUserProperty(property);
            AnalyticsServiceSnapshot snapshot;
            bool requestSync;

            lock (_sync)
            {
                ThrowIfDisposedLocked();

                if (_userProperties.TryGetValue(
                        property.Name,
                        out AnalyticsUserProperty current) &&
                    current.Equals(property))
                {
                    return false;
                }

                _userProperties[property.Name] = property;
                _dirtyUserPropertyNames.Add(property.Name);
                snapshot = RefreshSnapshotLocked();
                requestSync = _providerInitialized && _collectionEnabled;
            }

            NotifyChanged(snapshot);
            return requestSync;
        }

        private void ValidateUserProperty(AnalyticsUserProperty property)
        {
            if (property.HasValue)
            {
                property.Value.Validate(
                    property.Name,
                    _options.MaximumStringLength);
            }

            _provider.ValidateUserProperty(property);
        }

        private void HandleUserPropertyChanged(
            AnalyticsUserProperty property)
        {
            try
            {
                ApplyUserProperty(property);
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
                Track(request);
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
                    snapshot = CreateSnapshotLocked(
                        _current.State,
                        exception.Message);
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

                snapshot = CreateSnapshotLocked(
                    _providerInitialized
                        ? AnalyticsServiceState.Degraded
                        : _current.State,
                    exception.Message);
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

        private void RequestBackgroundUserPropertySync()
        {
            Task operation;

            lock (_sync)
            {
                if (_disposed ||
                    !_providerInitialized ||
                    !_collectionEnabled ||
                    _dirtyUserPropertyNames.Count == 0)
                {
                    return;
                }

                operation = _userPropertySyncTask;
                if (operation == null)
                {
                    operation = SynchronizeUserPropertiesOwnedAsync();
                    _userPropertySyncTask = operation;
                }
            }

            ObserveBackgroundOperation(operation);
        }

        private async Task SynchronizeUserPropertiesOwnedAsync()
        {
            await Task.Yield();
            AnalyticsServiceSnapshot snapshot = null;
            bool completedNormally = false;

            try
            {
                await _providerGate.WaitAsync(_lifetime.Token)
                    .ConfigureAwait(false);

                try
                {
                    await ApplyDirtyUserPropertiesUnderGateAsync(
                            _lifetime.Token)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _providerGate.Release();
                }

                lock (_sync)
                {
                    if (!_disposed)
                    {
                        snapshot = CreateSnapshotLocked(
                            AnalyticsServiceState.Ready,
                            string.Empty);
                    }
                }

                NotifyChanged(snapshot);
                completedNormally = true;
            }
            catch (OperationCanceledException)
                when (_lifetime.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                lock (_sync)
                {
                    if (!_disposed)
                    {
                        snapshot = CreateSnapshotLocked(
                            AnalyticsServiceState.Degraded,
                            exception.Message);
                    }
                }

                NotifyChanged(snapshot);
                throw;
            }
            finally
            {
                bool repeat;

                lock (_sync)
                {
                    _userPropertySyncTask = null;
                    repeat = completedNormally &&
                             !_disposed &&
                             _providerInitialized &&
                             _collectionEnabled &&
                             _dirtyUserPropertyNames.Count > 0;
                }

                if (repeat)
                {
                    RequestBackgroundUserPropertySync();
                }
            }
        }

        private async Task ApplyDirtyUserPropertiesUnderGateAsync(
            CancellationToken cancellationToken,
            bool allowWhileEnabling = false)
        {
            AnalyticsUserProperty[] batch;

            lock (_sync)
            {
                if ((!_collectionEnabled && !allowWhileEnabling) ||
                    _dirtyUserPropertyNames.Count == 0)
                {
                    return;
                }

                var names = new List<string>(_dirtyUserPropertyNames);
                names.Sort(StringComparer.Ordinal);
                batch = new AnalyticsUserProperty[names.Count];

                for (int index = 0; index < names.Count; index++)
                {
                    batch[index] = _userProperties[names[index]];
                }
            }

            await _provider.ApplyUserPropertiesAsync(
                    batch,
                    cancellationToken)
                .ConfigureAwait(false);

            AnalyticsServiceSnapshot snapshot;

            lock (_sync)
            {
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

                snapshot = RefreshSnapshotLocked();
            }

            NotifyChanged(snapshot);
        }
    }
}
