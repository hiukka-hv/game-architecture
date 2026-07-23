using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Threading;

namespace Game.Debugging
{
    internal sealed class LifecycleDebugPageProvider :
        IDebugPageProvider,
        IDisposable
    {
        private readonly DebugServiceAccessor _services;
        private readonly IUnityLifecycle _lifecycle;
        private int _updateCount;
        private int _lateUpdateCount;
        private int _fixedUpdateCount;
        private int _focusChanges;
        private int _pauseChanges;
        private int _quitCount;
        private int _postErrorCount;
        private string _dispatchResult = "Not executed";
        private string _cancellationResult = "Not executed";
        private bool _disposed;

        public string Id => "lifecycle";
        public string DisplayName => "Lifecycle";
        public int Order => 4;

        public LifecycleDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
            _lifecycle = _services.Get<IUnityLifecycle>();
            _lifecycle.Updated += OnUpdated;
            _lifecycle.LateUpdated += OnLateUpdated;
            _lifecycle.FixedUpdated += OnFixedUpdated;
            _lifecycle.FocusChanged += OnFocusChanged;
            _lifecycle.PauseChanged += OnPauseChanged;
            _lifecycle.Quitting += OnQuitting;
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Lifecycle")
                .Value("Update / Late", () => $"{_updateCount} / {_lateUpdateCount}")
                .Value("Fixed Update", () => _fixedUpdateCount.ToString())
                .Value("Focus / Pause Changes", () => $"{_focusChanges} / {_pauseChanges}")
                .Value("Quit Signals", () => _quitCount.ToString())
                .Header("Main Thread")
                .Value(
                    "Current Is Main",
                    () => GetDispatcher().IsMainThread.ToString())
                .Value(
                    "Current Thread",
                    () => Thread.CurrentThread.ManagedThreadId.ToString())
                .Value(
                    "Pending Invocations",
                    () => GetDispatcher().PendingCount.ToString())
                .Value("Worker Dispatch", () => _dispatchResult)
                .Value("Cancellation", () => _cancellationResult)
                .Value("Post Error Attempts", () => _postErrorCount.ToString())
                .Button("Dispatch From Worker", RunWorkerDispatchAsync)
                .Button("Run Pre-Cancelled Invocation", RunCancellationProbeAsync)
                .Button("Post Expected Error", PostErrorProbeAsync, true)
                .Build();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _lifecycle.Updated -= OnUpdated;
            _lifecycle.LateUpdated -= OnLateUpdated;
            _lifecycle.FixedUpdated -= OnFixedUpdated;
            _lifecycle.FocusChanged -= OnFocusChanged;
            _lifecycle.PauseChanged -= OnPauseChanged;
            _lifecycle.Quitting -= OnQuitting;
        }

        private async Task RunWorkerDispatchAsync(CancellationToken token)
        {
            _dispatchResult = "Running";
            int workerThread = -1;
            int executionThread = -1;
            bool executedOnMain = false;

            await Task.Run(
                async () =>
                {
                    workerThread = Thread.CurrentThread.ManagedThreadId;
                    await GetDispatcher().InvokeAsync(
                        () =>
                        {
                            executionThread =
                                Thread.CurrentThread.ManagedThreadId;
                            executedOnMain = GetDispatcher().IsMainThread;
                        },
                        token);
                },
                token);

            _dispatchResult =
                $"worker={workerThread}, main={executionThread}, " +
                $"valid={executedOnMain}";
        }

        private async Task RunCancellationProbeAsync(
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            bool executed = false;

            await Task.Run(
                async () =>
                {
                    using (CancellationTokenSource cancellation =
                           new CancellationTokenSource())
                    {
                        cancellation.Cancel();

                        try
                        {
                            await GetDispatcher().InvokeAsync(
                                () => executed = true,
                                cancellation.Token);
                        }
                        catch (OperationCanceledException)
                        {
                            _cancellationResult = executed
                                ? "Failed · action executed"
                                : "Passed · cancelled before queue";
                        }
                    }
                },
                token);
        }

        private Task PostErrorProbeAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            GetDispatcher().Post(
                () =>
                {
                    _postErrorCount++;
                    throw new InvalidOperationException(
                        "Expected main-thread Post debug failure.");
                });
            return Task.CompletedTask;
        }

        private IMainThreadDispatcher GetDispatcher()
        {
            return _services.Get<IMainThreadDispatcher>();
        }

        private void OnUpdated()
        {
            _updateCount++;
        }

        private void OnLateUpdated()
        {
            _lateUpdateCount++;
        }

        private void OnFixedUpdated()
        {
            _fixedUpdateCount++;
        }

        private void OnFocusChanged(bool hasFocus)
        {
            _focusChanges++;
        }

        private void OnPauseChanged(bool paused)
        {
            _pauseChanges++;
        }

        private void OnQuitting()
        {
            _quitCount++;
        }
    }
}
