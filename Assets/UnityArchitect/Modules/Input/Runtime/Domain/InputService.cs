using System;
using System.Collections.Generic;
using System.Threading;

namespace UnityArchitect.Systems.Input
{
    internal sealed class InputService :
        IInputService,
        IDisposable
    {
        private readonly IReadOnlyList<IInputMap> _maps;
        private readonly Dictionary<string, MapRegistration> _mapLookup;
        private readonly HashSet<InputMapHandle> _activeHandles;
        private readonly HashSet<InputSuspensionHandle> _activeSuspensions;
        private bool _disposed;

        public IReadOnlyList<IInputMap> Maps
        {
            get
            {
                ThrowIfDisposed();
                return _maps;
            }
        }

        public bool IsSuspended
        {
            get
            {
                ThrowIfDisposed();
                return _activeSuspensions.Count > 0;
            }
        }

        public InputService(
            IInputSource source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            IReadOnlyList<IInputMap> sourceMaps =
                source.Maps;

            if (sourceMaps == null)
            {
                throw new InvalidOperationException(
                    "Input source returned a null map collection.");
            }

            List<IInputMap> maps =
                new List<IInputMap>(sourceMaps.Count);

            _mapLookup =
                new Dictionary<string, MapRegistration>(
                    sourceMaps.Count,
                    StringComparer.Ordinal);

            _activeHandles =
                new HashSet<InputMapHandle>();

            _activeSuspensions =
                new HashSet<InputSuspensionHandle>();

            for (int index = 0;
                 index < sourceMaps.Count;
                 index++)
            {
                AddMap(
                    sourceMaps[index],
                    maps);
            }

            _maps = maps.AsReadOnly();
        }

        public bool ContainsMap(
            string mapId)
        {
            ThrowIfDisposed();

            return !string.IsNullOrWhiteSpace(mapId) &&
                   _mapLookup.ContainsKey(mapId);
        }

        public bool TryGetMap(
            string mapId,
            out IInputMap map)
        {
            ThrowIfDisposed();

            map = null;

            if (string.IsNullOrWhiteSpace(mapId) ||
                !_mapLookup.TryGetValue(
                    mapId,
                    out MapRegistration registration))
            {
                return false;
            }

            map = registration.Map;
            return true;
        }

        public IInputMap GetMap(
            string mapId)
        {
            return GetRegistration(mapId).Map;
        }

        public IInputMapHandle AcquireMap(
            string mapId)
        {
            MapRegistration registration =
                GetRegistration(mapId);

            registration.ActiveHandleCount++;

            if (IsSuspended)
            {
                return AddMapHandle(registration);
            }

            try
            {
                EnsureEnabled(registration.Map);
            }
            catch
            {
                registration.ActiveHandleCount--;
                throw;
            }

            return AddMapHandle(registration);
        }

        public IInputSuspensionHandle AcquireSuspension()
        {
            ThrowIfDisposed();

            InputSuspensionHandle handle =
                new InputSuspensionHandle(this);

            if (_activeSuspensions.Count == 0)
            {
                SuspendMapsCore();
            }

            _activeSuspensions.Add(handle);
            return handle;
        }

        public void EnableMap(
            string mapId)
        {
            MapRegistration registration =
                GetRegistration(mapId);

            bool previousRequest =
                registration.ExplicitEnableRequested;

            registration.ExplicitEnableRequested = true;

            if (IsSuspended)
            {
                return;
            }

            try
            {
                EnsureEnabled(registration.Map);
            }
            catch
            {
                registration.ExplicitEnableRequested = previousRequest;
                throw;
            }
        }

        public void DisableMap(
            string mapId)
        {
            MapRegistration registration =
                GetRegistration(mapId);

            bool previousRequest =
                registration.ExplicitEnableRequested;

            registration.ExplicitEnableRequested = false;

            if (registration.ActiveHandleCount > 0)
            {
                return;
            }

            try
            {
                EnsureDisabled(registration.Map);
            }
            catch
            {
                registration.ExplicitEnableRequested = previousRequest;
                throw;
            }
        }

        public void DisableAll()
        {
            ThrowIfDisposed();
            DisableAllCore();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            DisableAllCore();
            _disposed = true;
        }

        private void DisableAllCore()
        {
            foreach (InputMapHandle handle in _activeHandles)
            {
                handle.Deactivate();
            }

            _activeHandles.Clear();

            foreach (InputSuspensionHandle handle in
                     _activeSuspensions)
            {
                handle.Deactivate();
            }

            _activeSuspensions.Clear();

            List<Exception> exceptions = null;

            foreach (MapRegistration registration in
                     _mapLookup.Values)
            {
                registration.ActiveHandleCount = 0;
                registration.ExplicitEnableRequested = false;

                try
                {
                    EnsureDisabled(registration.Map);
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(
                        new InvalidOperationException(
                            $"Input map '{registration.Map.Id}' failed to " +
                            "disable.",
                            exception));
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "One or more input maps failed to disable.",
                    exceptions);
            }
        }

        private void ReleaseMap(
            InputMapHandle handle)
        {
            if (_disposed)
            {
                handle.Deactivate();
                return;
            }

            if (!_activeHandles.Contains(handle))
            {
                handle.Deactivate();
                return;
            }

            MapRegistration registration =
                _mapLookup[handle.MapId];

            if (registration.ActiveHandleCount == 1 &&
                !registration.ExplicitEnableRequested)
            {
                EnsureDisabled(registration.Map);
            }

            _activeHandles.Remove(handle);
            registration.ActiveHandleCount--;
            handle.Deactivate();
        }

        private void ReleaseSuspension(
            InputSuspensionHandle handle)
        {
            if (_disposed)
            {
                handle.Deactivate();
                return;
            }

            if (!_activeSuspensions.Contains(handle))
            {
                handle.Deactivate();
                return;
            }

            if (_activeSuspensions.Count > 1)
            {
                _activeSuspensions.Remove(handle);
                handle.Deactivate();
                return;
            }

            RestoreOwnedMapsCore();
            _activeSuspensions.Remove(handle);
            handle.Deactivate();
        }

        private InputMapHandle AddMapHandle(
            MapRegistration registration)
        {
            InputMapHandle handle =
                new InputMapHandle(
                    this,
                    registration.Map.Id);

            _activeHandles.Add(handle);
            return handle;
        }

        private void SuspendMapsCore()
        {
            List<IInputMap> disabledMaps = null;

            try
            {
                foreach (MapRegistration registration in
                         _mapLookup.Values)
                {
                    if (!registration.Map.IsEnabled)
                    {
                        continue;
                    }

                    registration.Map.Disable();

                    if (disabledMaps == null)
                    {
                        disabledMaps = new List<IInputMap>();
                    }

                    disabledMaps.Add(registration.Map);
                }
            }
            catch (Exception suspendException)
            {
                Exception rollbackException =
                    EnableMaps(disabledMaps);

                if (rollbackException == null)
                {
                    throw;
                }

                throw new AggregateException(
                    "Input suspension failed and map state could not be " +
                    "fully restored.",
                    suspendException,
                    rollbackException);
            }
        }

        private void RestoreOwnedMapsCore()
        {
            List<IInputMap> enabledMaps = null;

            try
            {
                foreach (MapRegistration registration in
                         _mapLookup.Values)
                {
                    if (!HasOwner(registration) ||
                        registration.Map.IsEnabled)
                    {
                        continue;
                    }

                    registration.Map.Enable();

                    if (enabledMaps == null)
                    {
                        enabledMaps = new List<IInputMap>();
                    }

                    enabledMaps.Add(registration.Map);
                }
            }
            catch (Exception restoreException)
            {
                Exception rollbackException =
                    DisableMaps(enabledMaps);

                if (rollbackException == null)
                {
                    throw;
                }

                throw new AggregateException(
                    "Input resume failed and suspended state could not be " +
                    "fully restored.",
                    restoreException,
                    rollbackException);
            }
        }

        private static Exception EnableMaps(
            IReadOnlyList<IInputMap> maps)
        {
            return MutateMaps(
                maps,
                map => map.Enable());
        }

        private static Exception DisableMaps(
            IReadOnlyList<IInputMap> maps)
        {
            return MutateMaps(
                maps,
                map => map.Disable());
        }

        private static Exception MutateMaps(
            IReadOnlyList<IInputMap> maps,
            Action<IInputMap> mutation)
        {
            if (maps == null)
            {
                return null;
            }

            List<Exception> exceptions = null;

            for (int index = maps.Count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    mutation(maps[index]);
                }
                catch (Exception exception)
                {
                    if (exceptions == null)
                    {
                        exceptions = new List<Exception>();
                    }

                    exceptions.Add(exception);
                }
            }

            return exceptions == null
                ? null
                : new AggregateException(exceptions);
        }

        private static bool HasOwner(
            MapRegistration registration)
        {
            return registration.ActiveHandleCount > 0 ||
                   registration.ExplicitEnableRequested;
        }

        private MapRegistration GetRegistration(
            string mapId)
        {
            ThrowIfDisposed();
            ValidateId(
                mapId,
                nameof(mapId));

            if (!_mapLookup.TryGetValue(
                    mapId,
                    out MapRegistration registration))
            {
                throw new InvalidOperationException(
                    $"Input map '{mapId}' is not registered.");
            }

            return registration;
        }

        private void AddMap(
            IInputMap map,
            ICollection<IInputMap> maps)
        {
            if (map == null)
            {
                throw new InvalidOperationException(
                    "Input source contains a null map.");
            }

            ValidateId(
                map.Id,
                nameof(map.Id));

            if (_mapLookup.ContainsKey(map.Id))
            {
                throw new InvalidOperationException(
                    $"Input map '{map.Id}' is registered more than once.");
            }

            _mapLookup.Add(
                map.Id,
                new MapRegistration(map));

            maps.Add(map);
        }

        private static void EnsureEnabled(
            IInputMap map)
        {
            if (!map.IsEnabled)
            {
                map.Enable();
            }
        }

        private static void EnsureDisabled(
            IInputMap map)
        {
            if (map.IsEnabled)
            {
                map.Disable();
            }
        }

        private static void ValidateId(
            string id,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "Input identifier cannot be null or whitespace.",
                    parameterName);
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(InputService));
            }
        }

        private sealed class MapRegistration
        {
            public IInputMap Map { get; }

            public int ActiveHandleCount { get; set; }

            public bool ExplicitEnableRequested { get; set; }

            public MapRegistration(
                IInputMap map)
            {
                Map = map
                    ?? throw new ArgumentNullException(nameof(map));

                ExplicitEnableRequested = map.IsEnabled;
            }
        }

        private sealed class InputMapHandle : IInputMapHandle
        {
            private InputService _owner;
            private int _active = 1;

            public string MapId { get; }

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public InputMapHandle(
                InputService owner,
                string mapId)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));

                MapId = mapId
                    ?? throw new ArgumentNullException(nameof(mapId));
            }

            public void Dispose()
            {
                InputService owner =
                    Volatile.Read(ref _owner);

                owner?.ReleaseMap(this);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
            }
        }

        private sealed class InputSuspensionHandle :
            IInputSuspensionHandle
        {
            private InputService _owner;
            private int _active = 1;

            public bool IsActive =>
                Volatile.Read(ref _active) != 0;

            public InputSuspensionHandle(
                InputService owner)
            {
                _owner = owner
                    ?? throw new ArgumentNullException(nameof(owner));
            }

            public void Dispose()
            {
                InputService owner =
                    Volatile.Read(ref _owner);

                owner?.ReleaseSuspension(this);
            }

            public void Deactivate()
            {
                Interlocked.Exchange(ref _active, 0);
                Interlocked.Exchange(ref _owner, null);
            }
        }
    }
}
