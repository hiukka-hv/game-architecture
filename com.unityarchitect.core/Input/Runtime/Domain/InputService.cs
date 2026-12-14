using System;
using System.Collections.Generic;
using System.Threading;

namespace UnityArchitect.Systems.Input
{
    internal sealed partial class InputService :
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

            try
            {
                DisableAllCore();
            }
            finally
            {
                _disposed = true;
            }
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
    }
}
