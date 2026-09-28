using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Debugging
{
    // Application-owned catalog. Registrations lease the original owner, never a second save writer.
    internal sealed class DebugDataEditorRegistry
    {
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        public IEnumerable<string> Keys => _entries.Keys;

        public IDebugDataEditor Find(string key)
        {
            return key != null && _entries.TryGetValue(key, out Entry entry) ? entry : null;
        }

        public void Register(IDebugDataEditor editor)
        {
            if (editor == null || string.IsNullOrWhiteSpace(editor.Key))
            {
                throw new ArgumentException("A keyed editor is required.", nameof(editor));
            }
            if (_entries.ContainsKey(editor.Key))
            {
                throw new InvalidOperationException("Duplicate data editor: " + editor.Key);
            }
            _entries.Add(editor.Key, new Entry(editor));
        }

        public async Task UnregisterAsync(IDebugDataEditor editor)
        {
            if (!_entries.TryGetValue(editor.Key, out Entry entry) || !ReferenceEquals(entry.Owner, editor))
            {
                return;
            }
            // Keep the key reserved until the in-flight operation drains.
            await entry.StopAsync();
            if (_entries.TryGetValue(editor.Key, out Entry current) && ReferenceEquals(current, entry))
            {
                _entries.Remove(editor.Key);
            }
        }

        private sealed class Entry : IDebugDataEditor
        {
            private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
            private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
            private bool _stopped;
            private Task _stopTask;

            public Entry(IDebugDataEditor owner)
            {
                Owner = owner;
            }

            public IDebugDataEditor Owner { get; }
            public string Key => Owner.Key;
            public DebugDataCapabilities Capabilities => _stopped ? DebugDataCapabilities.ReadOnly : Owner.Capabilities;

            public Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken)
            {
                return RunAsync(token => Owner.ReadAsync(token), cancellationToken);
            }

            public Task<DebugDataApplyResult> WriteAsync(
                DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist, CancellationToken cancellationToken)
            {
                return RunAsync(token => Owner.WriteAsync(baseline, draft, persist, token), cancellationToken);
            }

            public Task StopAsync()
            {
                if (_stopTask == null)
                {
                    _stopped = true;
                    _lifetime.Cancel();
                    _stopTask = DrainAsync();
                }
                return _stopTask;
            }

            private async Task DrainAsync()
            {
                await _gate.WaitAsync();
                _gate.Release();
                _lifetime.Dispose();
                // Stale UI leases still reject cleanly through _stopped; do not dispose their gate.
            }

            private async Task<T> RunAsync<T>(
                Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
            {
                if (_stopped)
                {
                    throw new InvalidOperationException("The data owner left its scene. Reload keys.");
                }
                using (CancellationTokenSource linked =
                    CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token))
                {
                    await _gate.WaitAsync(linked.Token);
                    try
                    {
                        linked.Token.ThrowIfCancellationRequested();
                        if (_stopped)
                        {
                            throw new InvalidOperationException("The data owner left its scene. Reload keys.");
                        }
                        return await operation(linked.Token);
                    }
                    finally
                    {
                        _gate.Release();
                    }
                }
            }
        }
    }
}
