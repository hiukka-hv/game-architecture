using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    internal sealed class RemoteConfigVariableApplier :
        IRemoteConfigSnapshotApplier
    {
        private readonly RemoteConfigEntry[] _entries;
        private readonly IMainThreadDispatcher _dispatcher;

        public RemoteConfigVariableApplier(
            RemoteConfigEntry[] entries,
            IMainThreadDispatcher dispatcher)
        {
            _entries = entries ??
                throw new ArgumentNullException(nameof(entries));
            _dispatcher = dispatcher ??
                throw new ArgumentNullException(nameof(dispatcher));
        }

        public Task ApplyAsync(
            RemoteConfigSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            return _dispatcher.InvokeAsync(
                () => ApplyOnMainThread(snapshot),
                cancellationToken);
        }

        private void ApplyOnMainThread(RemoteConfigSnapshot snapshot)
        {
            for (int index = 0; index < _entries.Length; index++)
            {
                RemoteConfigEntry entry = _entries[index];
                if (entry?.WritesToVariable != true)
                {
                    continue;
                }

                if (!snapshot.TryGetValue(
                        entry.Key,
                        out RemoteConfigValue value))
                {
                    throw new InvalidOperationException(
                        $"Remote Config snapshot is missing declared key " +
                        $"'{entry.Key}'.");
                }

                entry.Apply(value);
            }
        }
    }
}
