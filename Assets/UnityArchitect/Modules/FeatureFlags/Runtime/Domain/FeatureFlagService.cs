using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.FeatureFlags
{
    internal sealed class FeatureFlagService : IFeatureFlagService
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, Entry> _entries =
            new Dictionary<string, Entry>(StringComparer.Ordinal);

        public event Action<FeatureFlagChanged> Changed;

        public FeatureFlagService()
            : this(null)
        {
        }

        public FeatureFlagService(
            IReadOnlyDictionary<string, bool> defaults)
        {
            if (defaults == null)
            {
                return;
            }

            Dictionary<string, bool> normalized =
                Normalize(defaults, nameof(defaults));
            foreach (KeyValuePair<string, bool> pair in normalized)
            {
                _entries.Add(
                    pair.Key,
                    new Entry(true, pair.Value, null, null));
            }
        }

        public bool IsEnabled(string key, bool fallback = false)
        {
            key = RequireKey(key);

            lock (_gate)
            {
                return _entries.TryGetValue(key, out Entry entry)
                    ? entry.OverrideValue ?? entry.RemoteValue ?? entry.DefaultValue
                    : fallback;
            }
        }

        public void RegisterDefault(string key, bool enabled)
        {
            key = RequireKey(key);
            FeatureFlagChanged? change = null;

            lock (_gate)
            {
                if (_entries.TryGetValue(key, out Entry entry))
                {
                    if (entry.HasDefaultValue &&
                        entry.DefaultValue == enabled)
                    {
                        return;
                    }

                    FeatureFlagSnapshot previous = entry.Snapshot(key);
                    entry.HasDefaultValue = true;
                    entry.DefaultValue = enabled;
                    change = new FeatureFlagChanged(previous, entry.Snapshot(key));
                }
                else
                {
                    Entry created = new Entry(true, enabled, null, null);
                    _entries.Add(key, created);
                    FeatureFlagSnapshot snapshot = created.Snapshot(key);
                    change = new FeatureFlagChanged(
                        new FeatureFlagSnapshot(
                            key,
                            false,
                            false,
                            null,
                            null),
                        snapshot);
                }
            }

            Changed?.Invoke(change.Value);
        }

        public void SetOverride(string key, bool? enabled)
        {
            key = RequireKey(key);
            FeatureFlagChanged? change = null;

            lock (_gate)
            {
                if (!_entries.TryGetValue(key, out Entry entry))
                {
                    if (!enabled.HasValue)
                    {
                        return;
                    }

                    entry = new Entry(false, false, null, null);
                    _entries.Add(key, entry);
                }

                if (entry.OverrideValue == enabled)
                {
                    return;
                }

                FeatureFlagSnapshot previous = entry.Snapshot(key);
                entry.OverrideValue = enabled;
                change = new FeatureFlagChanged(previous, entry.Snapshot(key));

                if (!entry.IsDefined)
                {
                    _entries.Remove(key);
                }
            }

            Changed?.Invoke(change.Value);
        }

        public bool TryGet(string key, out FeatureFlagSnapshot snapshot)
        {
            key = RequireKey(key);

            lock (_gate)
            {
                if (_entries.TryGetValue(key, out Entry entry))
                {
                    snapshot = entry.Snapshot(key);
                    return true;
                }
            }

            snapshot = default;
            return false;
        }

        public void SetRemote(string key, bool? enabled)
        {
            key = RequireKey(key);
            FeatureFlagChanged? change = null;

            lock (_gate)
            {
                if (!_entries.TryGetValue(key, out Entry entry))
                {
                    if (!enabled.HasValue)
                    {
                        return;
                    }

                    entry = new Entry(false, false, null, null);
                    _entries.Add(key, entry);
                }

                if (entry.RemoteValue == enabled)
                {
                    return;
                }

                FeatureFlagSnapshot previous = entry.Snapshot(key);
                entry.RemoteValue = enabled;
                change = new FeatureFlagChanged(previous, entry.Snapshot(key));

                if (!entry.IsDefined)
                {
                    _entries.Remove(key);
                }
            }

            Changed?.Invoke(change.Value);
        }

        public void ApplyRemote(
            IReadOnlyDictionary<string, bool> values,
            bool clearMissing = true)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            Dictionary<string, bool> normalized =
                Normalize(values, nameof(values));

            List<FeatureFlagChanged> changes = new List<FeatureFlagChanged>();
            List<string> removedKeys = null;

            lock (_gate)
            {
                if (clearMissing)
                {
                    foreach (KeyValuePair<string, Entry> pair in _entries)
                    {
                        if (!pair.Value.RemoteValue.HasValue ||
                            normalized.ContainsKey(pair.Key))
                        {
                            continue;
                        }

                        FeatureFlagSnapshot previous = pair.Value.Snapshot(pair.Key);
                        pair.Value.RemoteValue = null;
                        changes.Add(
                            new FeatureFlagChanged(
                                previous,
                                pair.Value.Snapshot(pair.Key)));

                        if (!pair.Value.IsDefined)
                        {
                            if (removedKeys == null)
                            {
                                removedKeys = new List<string>();
                            }

                            removedKeys.Add(pair.Key);
                        }
                    }

                    if (removedKeys != null)
                    {
                        for (int index = 0;
                             index < removedKeys.Count;
                             index++)
                        {
                            _entries.Remove(removedKeys[index]);
                        }
                    }
                }

                foreach (KeyValuePair<string, bool> pair in normalized)
                {
                    if (!_entries.TryGetValue(pair.Key, out Entry entry))
                    {
                        entry = new Entry(false, false, null, null);
                        _entries.Add(pair.Key, entry);
                    }

                    if (entry.RemoteValue == pair.Value)
                    {
                        continue;
                    }

                    FeatureFlagSnapshot previous = entry.Snapshot(pair.Key);
                    entry.RemoteValue = pair.Value;
                    changes.Add(
                        new FeatureFlagChanged(
                            previous,
                            entry.Snapshot(pair.Key)));
                }
            }

            for (int index = 0; index < changes.Count; index++)
            {
                Changed?.Invoke(changes[index]);
            }
        }

        public void ClearRemote()
        {
            ApplyRemote(
                new Dictionary<string, bool>(StringComparer.Ordinal),
                true);
        }

        public IReadOnlyList<FeatureFlagSnapshot> GetAll()
        {
            List<FeatureFlagSnapshot> snapshots;

            lock (_gate)
            {
                snapshots = new List<FeatureFlagSnapshot>(_entries.Count);

                foreach (KeyValuePair<string, Entry> pair in _entries)
                {
                    snapshots.Add(pair.Value.Snapshot(pair.Key));
                }
            }

            snapshots.Sort(
                (left, right) => string.Compare(
                    left.Key,
                    right.Key,
                    StringComparison.Ordinal));

            return snapshots.AsReadOnly();
        }

        public void ClearOverrides()
        {
            List<FeatureFlagChanged> changes = null;
            List<string> removedKeys = null;

            lock (_gate)
            {
                foreach (KeyValuePair<string, Entry> pair in _entries)
                {
                    if (!pair.Value.OverrideValue.HasValue)
                    {
                        continue;
                    }

                    if (changes == null)
                    {
                        changes = new List<FeatureFlagChanged>();
                    }

                    FeatureFlagSnapshot previous = pair.Value.Snapshot(pair.Key);
                    pair.Value.OverrideValue = null;
                    changes.Add(
                        new FeatureFlagChanged(
                            previous,
                            pair.Value.Snapshot(pair.Key)));

                    if (!pair.Value.IsDefined)
                    {
                        if (removedKeys == null)
                        {
                            removedKeys = new List<string>();
                        }

                        removedKeys.Add(pair.Key);
                    }
                }

                if (removedKeys != null)
                {
                    for (int index = 0;
                         index < removedKeys.Count;
                         index++)
                    {
                        _entries.Remove(removedKeys[index]);
                    }
                }
            }

            if (changes == null)
            {
                return;
            }

            for (int index = 0; index < changes.Count; index++)
            {
                Changed?.Invoke(changes[index]);
            }
        }

        private static string RequireKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Feature flag key cannot be empty.",
                    nameof(key));
            }

            return key.Trim();
        }

        private static Dictionary<string, bool> Normalize(
            IReadOnlyDictionary<string, bool> values,
            string parameterName)
        {
            Dictionary<string, bool> normalized =
                new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, bool> pair in values)
            {
                string key = RequireKey(pair.Key);

                if (normalized.ContainsKey(key))
                {
                    throw new ArgumentException(
                        $"Feature flag key '{key}' is registered more than once.",
                        parameterName);
                }

                normalized.Add(key, pair.Value);
            }

            return normalized;
        }

        private sealed class Entry
        {
            public bool HasDefaultValue;
            public bool DefaultValue;
            public bool? RemoteValue;
            public bool? OverrideValue;
            public bool IsDefined =>
                HasDefaultValue ||
                RemoteValue.HasValue ||
                OverrideValue.HasValue;

            public Entry(
                bool hasDefaultValue,
                bool defaultValue,
                bool? remoteValue,
                bool? overrideValue)
            {
                HasDefaultValue = hasDefaultValue;
                DefaultValue = defaultValue;
                RemoteValue = remoteValue;
                OverrideValue = overrideValue;
            }

            public FeatureFlagSnapshot Snapshot(string key)
            {
                return new FeatureFlagSnapshot(
                    key,
                    HasDefaultValue,
                    DefaultValue,
                    RemoteValue,
                    OverrideValue);
            }
        }
    }
}
