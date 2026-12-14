using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Async;
using UnityArchitect.Core.DependencyInjection;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    /// <summary>Builds, starts and shuts down the application from the Bootstrap scene.</summary>
    /// <remarks>
    /// Initializes the initial composition and starts its single startup owner.
    /// Later scenes use their own scopes. Shutdown retains application ownership
    /// until pending cleanup completes.
    /// </remarks>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed partial class UnityApplicationBootstrap : MonoBehaviour, IUnityApplicationLifetime
    {
        private const string ShutdownSceneName = "__UnityArchitectShutdown";

        private static readonly ProfilerMarker DiscoverMarker = new ProfilerMarker("UnityArchitect.Bootstrap.Discover");
        private static readonly ProfilerMarker BuildMarker = new ProfilerMarker("UnityArchitect.Bootstrap.Build");
        private static readonly ProfilerMarker InitializeMarker =
            new ProfilerMarker("UnityArchitect.Bootstrap.InitializeConsumers");

        private static UnityApplicationBootstrap _instance;

        private readonly object _lifetimeLock = new object();

        [SerializeField]
        private bool dontDestroyOnLoad = true;

        [SerializeField]
        private Transform applicationRoot;

        private UnityApplicationInstaller[] _installers;
        private CancellationTokenSource _startupCancellationSource;
        private Task _startupTask;
        private Task _shutdownTask;
        private bool _shutdownPreparationPending;

        public IApplication Application { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ReportObserverFailuresToConsole()
        {
            SafeEventInvoker.DefaultErrorReporter = Debug.LogException;
            UnityEngine.Application.quitting -= ReleaseObserverReporter;
            UnityEngine.Application.quitting += ReleaseObserverReporter;
        }

        // Leaving Play Mode returns the global to its default, so Edit Mode never inherits a play session's reporter.
        private static void ReleaseObserverReporter()
        {
            UnityEngine.Application.quitting -= ReleaseObserverReporter;
            SafeEventInvoker.DefaultErrorReporter = null;
        }

#if UNITY_EDITOR
        // With domain reload disabled, statics survive into the next play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsForEnterPlayMode()
        {
            UnityApplicationBootstrap previous = _instance;
            _instance = null;

            if (!ReferenceEquals(previous, null) && previous.Application != null)
            {
                Debug.LogWarning("The previous play session ended before its application finished shutdown.");
            }
        }
#endif

        private void Awake()
        {
            if (!ReferenceEquals(_instance, null) && !ReferenceEquals(_instance, this))
            {
                throw new InvalidOperationException("Only one Unity application bootstrap may be active.");
            }

            TaskCompletionSource<bool> completion;
            CancellationToken startupToken;
            lock (_lifetimeLock)
            {
                if (_startupTask != null)
                {
                    throw new InvalidOperationException("Application startup has already begun.");
                }

                completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _startupCancellationSource = new CancellationTokenSource();
                startupToken = _startupCancellationSource.Token;
                _startupTask = completion.Task;
                _instance = this;
            }

            try
            {
                IUnityApplicationStartConsumer startupOwner = ComposeApplication(startupToken);

                CompleteStartupAsync(completion, startupOwner, startupToken).Forget(Debug.LogException);
                ObserveStartupAsync(completion.Task, startupToken).Forget(Debug.LogException);
            }
            catch (OperationCanceledException exception) when (
                startupToken.IsCancellationRequested && exception.CancellationToken == startupToken)
            {
                completion.TrySetCanceled(startupToken);
            }
            catch (Exception exception)
            {
                bool shutdownRequested;
                lock (_lifetimeLock)
                {
                    shutdownRequested = _shutdownTask != null;
                }

                completion.TrySetException(exception);
                // Awake reports the synchronous failure; keep it observable without logging it twice.
                _ = completion.Task.Exception;
                if (!shutdownRequested)
                {
                    ShutdownAsync().Forget(Debug.LogException);
                }

                throw;
            }
        }

        private IUnityApplicationStartConsumer ComposeApplication(CancellationToken startupToken)
        {
            using (DiscoverMarker.Auto())
            {
                _installers = BootstrapCompositionDiscovery.DiscoverInstallers(transform);
                BootstrapCompositionDiscovery.ValidateConfiguration(transform, applicationRoot, dontDestroyOnLoad, _installers);
            }

            using (BuildMarker.Auto())
            {
                BuildApplication();
            }

            startupToken.ThrowIfCancellationRequested();
            IUnityApplicationStartConsumer startupOwner;
            using (InitializeMarker.Auto())
            {
                startupOwner = InitializeLoadedScenes(startupToken);
            }

            startupToken.ThrowIfCancellationRequested();
            return startupOwner;
        }

        private static async UniTask CompleteStartupAsync(
            TaskCompletionSource<bool> completion,
            IUnityApplicationStartConsumer startupOwner,
            CancellationToken cancellationToken)
        {
            try
            {
                await StartApplicationOwnerAsync(startupOwner, cancellationToken);
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this))
            {
                ShutdownAsync().Forget(Debug.LogException);
            }
        }

        public UniTask WaitForStartupAsync(CancellationToken cancellationToken = default)
        {
            Task startupTask;

            lock (_lifetimeLock)
            {
                startupTask = _startupTask;
            }

            if (startupTask == null)
            {
                throw new InvalidOperationException("Application startup has not begun.");
            }

            return AwaitSharedTaskAsync(startupTask, cancellationToken);
        }

        private async UniTask ObserveStartupAsync(Task startupTask, CancellationToken startupToken)
        {
            try
            {
                await startupTask;
            }
            catch (OperationCanceledException)
                when (startupToken.IsCancellationRequested)
            {
            }
            catch (Exception startupException)
            {
                try
                {
                    await ShutdownAsync();
                }
                catch (Exception shutdownException)
                {
                    Debug.LogException(
                        new AggregateException(
                            "Unity application startup failed and emergency " + "cleanup also failed.",
                            startupException,
                            shutdownException));
                    return;
                }

                Debug.LogException(startupException);
            }
        }

        // Unlike Core's TaskCancellation.WaitForCallerAsync this keeps the caller's context, so callers
        // that started on the Unity main thread continue there.
        private static async UniTask AwaitSharedTaskAsync(Task task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled || task.IsCompleted)
            {
                await task;
                return;
            }

            TaskCompletionSource<bool> cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => cancellation.TrySetResult(true)))
            {
                Task completed = await Task.WhenAny(task, cancellation.Task);
                if (!ReferenceEquals(completed, task))
                {
                    // The observer stops waiting; owned execution and its fault observation remain active.
                    _ = task.ContinueWith(
                        observed => { _ = observed.Exception; },
                        CancellationToken.None,
                        TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                        TaskScheduler.Default);
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task;
        }

        private void BuildApplication()
        {
            if (Application != null)
            {
                throw new InvalidOperationException("Unity application has already been built.");
            }

            IApplication application = BootstrapApplicationComposer.Create(gameObject, applicationRoot, this, _installers);

            try
            {
                if (dontDestroyOnLoad)
                {
                    DontDestroyOnLoad(gameObject);
                }

                Application = application;
            }
            catch (Exception commitException)
            {
                try
                {
                    application.Dispose();
                }
                catch (Exception cleanupException)
                {
                    throw new AggregateException(
                        "Unity application failed while committing bootstrap " + "ownership and cleaning up.",
                        commitException,
                        cleanupException);
                }

                throw;
            }
        }

        public void ValidateComposition()
        {
            if (Application != null)
            {
                throw new InvalidOperationException("Cannot validate composition after the application has been built.");
            }

            UnityApplicationInstaller[] installers = BootstrapCompositionDiscovery.DiscoverInstallers(transform);
            BootstrapCompositionDiscovery.ValidateConfiguration(transform, applicationRoot, dontDestroyOnLoad, installers);
            BootstrapCompositionDiscovery.ValidateStartupOwner(BootstrapCompositionDiscovery.DiscoverValidationStartupOwners(gameObject));

            IApplication validationApplication = null;

            try
            {
                validationApplication = BootstrapApplicationComposer.Create(gameObject, applicationRoot, this, installers, true);
            }
            finally
            {
                validationApplication?.Dispose();
            }
        }

        private IUnityApplicationStartConsumer InitializeLoadedScenes(CancellationToken cancellationToken)
        {
            List<IUnityApplicationStartConsumer> startConsumers = new List<IUnityApplicationStartConsumer>();
            IServiceProvider serviceProvider = Application.Services;

            foreach (MonoBehaviour behaviour in BootstrapCompositionDiscovery.DiscoverRuntimeConsumers(gameObject, dontDestroyOnLoad))
            {
                cancellationToken.ThrowIfCancellationRequested();
                IUnityApplicationConsumer consumer = (IUnityApplicationConsumer)behaviour;
                try
                {
                    consumer.Initialize(serviceProvider);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Application consumer '{consumer.GetType().FullName}' on GameObject " +
                        $"'{behaviour.gameObject.name}' failed to initialize.", exception);
                }

                if (consumer is IUnityApplicationStartConsumer startConsumer)
                {
                    startConsumers.Add(startConsumer);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            return BootstrapCompositionDiscovery.ValidateStartupOwner(startConsumers);
        }

        private static async UniTask StartApplicationOwnerAsync(
            IUnityApplicationStartConsumer consumer,
            CancellationToken cancellationToken)
        {
            try
            {
                await consumer.StartApplicationAsync(cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Application startup owner " + $"'{consumer.GetType().FullName}' failed to start.",
                    exception);
            }
        }
    }
}
