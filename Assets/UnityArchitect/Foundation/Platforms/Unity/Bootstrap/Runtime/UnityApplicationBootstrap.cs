using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Core.Application;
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
    public sealed class UnityApplicationBootstrap : MonoBehaviour, IUnityApplicationLifetime
    {
        private const string ShutdownSceneName = "__UnityArchitectShutdown";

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
                _installers = BootstrapCompositionDiscovery.DiscoverInstallers(transform);
                BootstrapCompositionDiscovery.ValidateConfiguration(transform, applicationRoot, dontDestroyOnLoad, _installers);
                BuildApplication();

                startupToken.ThrowIfCancellationRequested();
                IUnityApplicationStartConsumer startupOwner = InitializeLoadedScenes(startupToken);
                startupToken.ThrowIfCancellationRequested();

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

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> shutdownCompletion = null;
            Task shutdownTask;

            lock (_lifetimeLock)
            {
                if (_startupTask == null && Application == null)
                {
                    return UniTask.CompletedTask;
                }

                if (_shutdownTask == null || (_shutdownTask.IsCompleted && Application != null &&
                    (_shutdownPreparationPending || (Application is IShutdownCleanupState cleanup && cleanup.HasPendingCleanup))))
                {
                    shutdownCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _shutdownTask = shutdownCompletion.Task;
                }

                shutdownTask = _shutdownTask;
            }

            if (shutdownCompletion != null)
            {
                CompleteShutdownAsync(shutdownCompletion).Forget(Debug.LogException);
            }

            return AwaitSharedTaskAsync(shutdownTask, cancellationToken);
        }

        private async UniTask CompleteShutdownAsync(TaskCompletionSource<bool> shutdownCompletion)
        {
            Exception failure = null;
            try
            {
                await ShutdownOwnedApplicationAsync();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            // A destroyed Unity host can still own managed cleanup.
            lock (_lifetimeLock)
            {
                if (Application == null)
                {
                    Interlocked.CompareExchange(ref _instance, null, this);
                }
            }

            if (failure == null)
            {
                shutdownCompletion.TrySetResult(true);
            }
            else
            {
                shutdownCompletion.TrySetException(failure);
            }
        }

        private async Task ShutdownOwnedApplicationAsync()
        {
            CancellationTokenSource startupCancellationSource;
            Task startupTask;

            lock (_lifetimeLock)
            {
                startupCancellationSource = _startupCancellationSource;
                startupTask = _startupTask;
            }

            List<Exception> exceptions = null;

            try
            {
                startupCancellationSource?.Cancel();
            }
            catch (Exception exception)
            {
                AddException(ref exceptions, exception);
            }

            if (startupTask != null)
            {
                try
                {
                    await startupTask;
                }
                catch (OperationCanceledException)
                    when (startupCancellationSource != null && startupCancellationSource.IsCancellationRequested)
                {
                }
                catch (Exception)
                {
                    // Startup failure stays observable through WaitForStartupAsync.
                }
            }

            IApplication application;

            lock (_lifetimeLock)
            {
                application = Application;

                if (ReferenceEquals(_startupCancellationSource, startupCancellationSource))
                {
                    _startupCancellationSource = null;
                }
            }

            startupCancellationSource?.Dispose();

            if (application != null)
            {
                lock (_lifetimeLock)
                {
                    _shutdownPreparationPending = true;
                }

                try
                {
                    await PrepareShutdownAsync(application);
                    await EnsureNeutralShutdownSceneAsync(application);
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                    throw new AggregateException(
                        "Unity application shutdown preparation failed; ownership is retained for retry.",
                        exceptions);
                }

                lock (_lifetimeLock)
                {
                    _shutdownPreparationPending = false;
                }

                try
                {
                    await application.ShutdownAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    AddException(ref exceptions, exception);
                }

                if (!(application is IShutdownCleanupState cleanup) || !cleanup.HasPendingCleanup)
                {
                    try
                    {
                        application.Dispose();
                    }
                    catch (Exception exception)
                    {
                        AddException(ref exceptions, exception);
                    }
                    finally
                    {
                        lock (_lifetimeLock)
                        {
                            Application = null;
                        }
                    }
                }
            }

            if (exceptions != null)
            {
                throw new AggregateException("Unity application failed during shutdown.", exceptions);
            }
        }

        private static async Task PrepareShutdownAsync(IApplication application)
        {
            await UniTask.SwitchToMainThread();
            IReadOnlyList<IUnityApplicationShutdownPreparation> participants = application.Services.GetServices<IUnityApplicationShutdownPreparation>();
            for (int index = participants.Count - 1; index >= 0; index--)
            {
                await UniTask.SwitchToMainThread();
                await participants[index].PrepareForShutdownAsync();
            }
        }

        private static async UniTask EnsureNeutralShutdownSceneAsync(IApplication application)
        {
            if (application == null)
            {
                throw new ArgumentNullException(nameof(application));
            }

            await UniTask.SwitchToMainThread();
            IInitialSceneReleaseService initialSceneReleaseService = application.Services.GetRequiredService<IInitialSceneReleaseService>();

            if (!initialSceneReleaseService.IsReleased)
            {
                return;
            }

            UnityScene shutdownScene = SceneManager.GetSceneByName(ShutdownSceneName);

            if (!shutdownScene.IsValid() || !shutdownScene.isLoaded)
            {
                shutdownScene = SceneManager.CreateScene(ShutdownSceneName);
            }

            if (!shutdownScene.IsValid() || !shutdownScene.isLoaded)
            {
                throw new InvalidOperationException("Unity did not create the neutral shutdown scene.");
            }

            if (SceneManager.GetActiveScene() != shutdownScene && !SceneManager.SetActiveScene(shutdownScene))
            {
                throw new InvalidOperationException("Unity could not activate the neutral shutdown scene.");
            }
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

        private static void AddException(ref List<Exception> exceptions, Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }
    }
}
