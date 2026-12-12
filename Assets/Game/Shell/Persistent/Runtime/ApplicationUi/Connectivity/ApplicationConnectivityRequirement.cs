using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent.Network;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Persistent.ApplicationUi.Connectivity
{
    internal sealed class ApplicationConnectivityRequirement :
        IApplicationConnectivityRequirement,
        ISceneServiceLifetime
    {
        private readonly IConnectivityGate _connectivityGate;

        private TaskCompletionSource<bool> _completion;
        private ConnectivityAccessPolicy _activePolicy;
        private CancellationTokenSource _activeSource;
        private CancellationTokenRegistration _cancellationRegistration;
        private bool _initialized;
        private bool _isChecking;

        public bool IsVisible => _completion != null;
        public bool IsChecking => _isChecking;

        public event Action Changed;

        public ApplicationConnectivityRequirement(
            IConnectivityGate connectivityGate)
        {
            _connectivityGate = connectivityGate
                ?? throw new ArgumentNullException(nameof(connectivityGate));
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _connectivityGate.Changed += OnConnectivityChanged;
            _initialized = true;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return UniTask.CompletedTask;
            }

            _connectivityGate.Changed -= OnConnectivityChanged;
            CancelActiveRequirement();
            _initialized = false;
            Changed = null;
            return UniTask.CompletedTask;
        }

        public async UniTask WaitUntilAllowedAsync(
            ConnectivityAccessPolicy policy,
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Application connectivity requirement is not initialized.");
            }

            if (policy == null)
            {
                throw new ArgumentNullException(nameof(policy));
            }

            if (policy.Access !=
                ConnectivityAccessPolicy.AccessMode.OnlineRequired)
            {
                throw new ArgumentException(
                    "A blocking connectivity requirement needs an " +
                    "OnlineRequired policy.",
                    nameof(policy));
            }

            cancellationToken.ThrowIfCancellationRequested();
            IConnectivityGate.AccessResult current =
                _connectivityGate.Evaluate(
                    policy,
                    _connectivityGate.Current);
            if (current.IsAllowed)
            {
                return;
            }

            if (_completion != null)
            {
                throw new InvalidOperationException(
                    "Only one application connectivity requirement may be " +
                    "active at a time.");
            }

            _activePolicy = policy;
            _activeSource = CancellationTokenSource
                .CreateLinkedTokenSource(cancellationToken);
            _completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            Task completionTask = _completion.Task;
            _cancellationRegistration = cancellationToken.Register(
                CancelFromCaller);
            Changed?.Invoke();

            CompleteIfAllowed(_connectivityGate.Current);
            await completionTask.AsUniTask();
        }

        public async UniTask RetryAsync()
        {
            if (_completion == null || _isChecking)
            {
                return;
            }

            _isChecking = true;
            Changed?.Invoke();

            try
            {
                IConnectivityGate.AccessResult result =
                    await _connectivityGate.EvaluateAsync(
                            _activePolicy,
                            _activeSource.Token)
                        .AsUniTask();
                if (result.IsAllowed)
                {
                    CompleteActiveRequirement();
                }
            }
            finally
            {
                if (_completion != null)
                {
                    _isChecking = false;
                    Changed?.Invoke();
                }
            }
        }

        private void OnConnectivityChanged(
            UnityArchitect.Systems.Network.ConnectivitySnapshot snapshot)
        {
            CompleteIfAllowed(snapshot);
        }

        private void CompleteIfAllowed(
            UnityArchitect.Systems.Network.ConnectivitySnapshot snapshot)
        {
            if (_completion == null)
            {
                return;
            }

            IConnectivityGate.AccessResult result =
                _connectivityGate.Evaluate(_activePolicy, snapshot);
            if (result.IsAllowed)
            {
                CompleteActiveRequirement();
            }
        }

        private void CompleteActiveRequirement()
        {
            TaskCompletionSource<bool> completion = _completion;
            ClearActiveRequirement();
            completion?.TrySetResult(true);
        }

        private void CancelActiveRequirement()
        {
            TaskCompletionSource<bool> completion = _completion;
            ClearActiveRequirement(true);
            completion?.TrySetCanceled();
        }

        private void CancelFromCaller()
        {
            TaskCompletionSource<bool> completion = _completion;
            ClearActiveRequirement(false);
            completion?.TrySetCanceled();
        }

        private void ClearActiveRequirement(
            bool disposeCancellationRegistration = true)
        {
            if (_completion == null)
            {
                return;
            }

            _completion = null;
            _activePolicy = null;
            _isChecking = false;
            CancellationTokenSource activeSource = _activeSource;
            _activeSource = null;
            activeSource?.Cancel();
            activeSource?.Dispose();
            if (disposeCancellationRegistration)
            {
                _cancellationRegistration.Dispose();
            }

            _cancellationRegistration = default;
            Changed?.Invoke();
        }
    }
}
