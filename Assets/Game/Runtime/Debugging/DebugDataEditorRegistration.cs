using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Debugging
{
    internal sealed class DebugDataEditorRegistration : ISceneServiceLifetime
    {
        private readonly DebugDataEditorRegistry _registry;
        private readonly Func<IDebugDataEditor[]> _create;
        private readonly List<IDebugDataEditor> _registered = new List<IDebugDataEditor>();
        private readonly object _registrationGate = new object();
        private Task _initialization;
        private Task _shutdown;
        private bool _stopped;

        public DebugDataEditorRegistration(DebugDataEditorRegistry registry, Func<IDebugDataEditor[]> create)
        {
            _registry = registry;
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_stopped)
            {
                throw new InvalidOperationException("A stopped data registration cannot be restarted.");
            }

            if (_registry == null)
            {
                return UniTask.CompletedTask;
            }

            if (_initialization == null)
            {
                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _initialization = completion.Task;
                _ = InitializeCoreAsync(completion, cancellationToken);
                return completion.Task.AsUniTask();
            }

            return _initialization.AsUniTask();
        }

        private async Task InitializeCoreAsync(TaskCompletionSource<bool> completion, CancellationToken token)
        {
            try
            {
                IDebugDataEditor[] editors = _create() ?? throw new InvalidOperationException("Editor factory returned no registration list.");
                foreach (IDebugDataEditor editor in editors)
                {
                    token.ThrowIfCancellationRequested();
                    if (_stopped)
                    {
                        throw new InvalidOperationException("Registration stopped during initialization.");
                    }

                    _registry.Register(editor);
                    lock (_registrationGate)
                    {
                        _registered.Add(editor);
                    }
                }

                token.ThrowIfCancellationRequested();
                if (_stopped)
                {
                    throw new InvalidOperationException("Registration stopped during initialization.");
                }

                completion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                List<Exception> failures = await UnregisterOwnedAsync();
                if (failures.Count == 0)
                {
                    completion.TrySetException(exception);
                }
                else
                {
                    failures.Insert(0, exception);
                    completion.TrySetException(new AggregateException("Debug registration and rollback failed.", failures));
                }

                if (!_stopped)
                {
                    _initialization = null;
                }
            }
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_shutdown == null)
            {
                _stopped = true;
                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _shutdown = completion.Task;
                _ = ShutdownCoreAsync(completion);
            }

            return _shutdown.AsUniTask();
        }

        private async Task ShutdownCoreAsync(TaskCompletionSource<bool> completion)
        {
            if (_initialization != null)
            {
                try
                {
                    await _initialization;
                }
                catch (Exception)
                {
                    // Initialization reports its own failure and rollback.
                }
            }

            List<Exception> failures = await UnregisterOwnedAsync();
            if (failures.Count == 0)
            {
                completion.TrySetResult(true);
            }
            else
            {
                completion.TrySetException(new AggregateException("Debug registration shutdown failed.", failures));
            }
        }

        private async Task<List<Exception>> UnregisterOwnedAsync()
        {
            List<Exception> failures = new List<Exception>();
            IDebugDataEditor[] owned;
            lock (_registrationGate)
            {
                owned = _registered.ToArray();
                _registered.Clear();
            }

            for (int index = owned.Length - 1; index >= 0; index--)
            {
                IDebugDataEditor editor = owned[index];
                try
                {
                    await _registry.UnregisterAsync(editor);
                }
                catch (Exception exception)
                {
                    failures.Add(exception);
                }
            }

            return failures;
        }
    }
}
