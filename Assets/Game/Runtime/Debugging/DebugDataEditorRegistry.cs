using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Debugging
{
    // Application-owned catalog. Registrations lease the original owner, never a second save writer.
    internal sealed class DebugDataEditorRegistry
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        public IEnumerable<string> Keys
        {
            get
            {
                lock (_sync)
                {
                    return new List<string>(_entries.Keys);
                }
            }
        }

        public IDebugDataEditor Find(string key)
        {
            lock (_sync)
            {
                return key != null && _entries.TryGetValue(key, out Entry entry) ? entry : null;
            }
        }

        public void Register(IDebugDataEditor editor)
        {
            string key = editor?.Key;
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A keyed editor is required.", nameof(editor));
            }

            lock (_sync)
            {
                if (_entries.ContainsKey(key))
                {
                    throw new InvalidOperationException("Duplicate data editor: " + key);
                }
                _entries.Add(key, new Entry(editor, key));
            }
        }

        public async Task UnregisterAsync(IDebugDataEditor editor)
        {
            string key = editor.Key;
            Entry entry;
            lock (_sync)
            {
                if (!_entries.TryGetValue(key, out entry) || !ReferenceEquals(entry.Owner, editor))
                {
                    return;
                }
            }

            // Keep the key reserved until all admitted operations have settled.
            try
            {
                await entry.StopAsync();
            }
            finally
            {
                lock (_sync)
                {
                    if (_entries.TryGetValue(key, out Entry current) && ReferenceEquals(current, entry))
                    {
                        _entries.Remove(key);
                    }
                }
            }
        }

        private sealed class Entry : IDebugDataEditor
        {
            private readonly object _sync = new object();
            private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
            private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
            private volatile bool _stopped;
            private int _operations;
            private TaskCompletionSource<bool> _drained;
            private Task _stopTask;

            public Entry(IDebugDataEditor owner, string key)
            {
                Owner = owner;
                Key = key;
            }

            public IDebugDataEditor Owner { get; }
            public string Key { get; }
            public DebugDataCapabilities Capabilities => _stopped ? DebugDataCapabilities.ReadOnly : Owner.Capabilities;

            public Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken)
            {
                return RunAsync(token => Owner.ReadAsync(token), cancellationToken);
            }

            public Task<DebugDataApplyResult> WriteAsync(DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist,
                CancellationToken cancellationToken)
            {
                return RunAsync(token => Owner.WriteAsync(baseline, draft, persist, token), cancellationToken);
            }

            public Task StopAsync()
            {
                TaskCompletionSource<bool> completion;
                Task drain;
                lock (_sync)
                {
                    if (_stopTask != null)
                    {
                        return _stopTask;
                    }

                    _stopped = true;
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _stopTask = completion.Task;
                    _drained = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    if (_operations == 0)
                    {
                        _drained.TrySetResult(true);
                    }
                    drain = _drained.Task;
                }

                _ = StopCoreAsync(completion, drain);
                return completion.Task;
            }

            private async Task StopCoreAsync(TaskCompletionSource<bool> completion, Task drain)
            {
                Exception cancellationFailure = null;
                try
                {
                    _lifetime.Cancel();
                }
                catch (Exception exception)
                {
                    cancellationFailure = exception;
                }

                await drain;
                _lifetime.Dispose();
                _gate.Dispose();

                if (cancellationFailure == null)
                {
                    completion.TrySetResult(true);
                }
                else
                {
                    completion.TrySetException(cancellationFailure);
                }
            }

            private async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
            {
                CancellationTokenSource linked;
                lock (_sync)
                {
                    ThrowIfStopped();
                    cancellationToken.ThrowIfCancellationRequested();
                    linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
                    _operations++;
                }

                try
                {
                    using (linked)
                    {
                        await _gate.WaitAsync(linked.Token);
                        try
                        {
                            linked.Token.ThrowIfCancellationRequested();
                            ThrowIfStopped();
                            return await operation(linked.Token);
                        }
                        finally
                        {
                            _gate.Release();
                        }
                    }
                }
                finally
                {
                    lock (_sync)
                    {
                        _operations--;
                        if (_stopped && _operations == 0)
                        {
                            _drained.TrySetResult(true);
                        }
                    }
                }
            }

            private void ThrowIfStopped()
            {
                if (_stopped)
                {
                    throw new InvalidOperationException("The data owner left its scene. Reload keys.");
                }
            }
        }
    }
}
