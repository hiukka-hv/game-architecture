using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.Input
{
    internal sealed class InputService : IInputService
    {
        private readonly IReadOnlyList<IInputMap> _maps;
        private readonly Dictionary<string, IInputMap> _mapLookup;

        public IReadOnlyList<IInputMap> Maps =>
            _maps;

        public InputService(
            IInputSource source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (source.Maps == null)
            {
                throw new InvalidOperationException(
                    "Input source returned a null map collection.");
            }

            List<IInputMap> maps =
                new List<IInputMap>(source.Maps.Count);

            _mapLookup =
                new Dictionary<string, IInputMap>(
                    source.Maps.Count,
                    StringComparer.Ordinal);

            foreach (IInputMap map in source.Maps)
            {
                AddMap(
                    map,
                    maps);
            }

            _maps = maps.AsReadOnly();
        }

        public bool ContainsMap(
            string mapId)
        {
            if (string.IsNullOrWhiteSpace(mapId))
            {
                return false;
            }

            return _mapLookup.ContainsKey(mapId);
        }

        public IInputMap GetMap(
            string mapId)
        {
            ValidateId(
                mapId,
                nameof(mapId));

            if (!_mapLookup.TryGetValue(
                    mapId,
                    out IInputMap map))
            {
                throw new InvalidOperationException(
                    $"Input map '{mapId}' is not registered.");
            }

            return map;
        }

        public void EnableMap(
            string mapId)
        {
            GetMap(mapId).Enable();
        }

        public void DisableMap(
            string mapId)
        {
            GetMap(mapId).Disable();
        }

        public void DisableAll()
        {
            foreach (IInputMap map in _maps)
            {
                map.Disable();
            }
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
                map);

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
    }
}