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
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class UnityApplicationBootstrap :
        MonoBehaviour,
        IUnityApplicationLifetime
    {
        private const string ShutdownSceneName =
            "__UnityArchitectShutdown";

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

        public IApplication Application { get; private set; }

        private void Awake()
        {
            if (_instance != null &&
                _instance != this)
            {
                throw new InvalidOperationException(
                    "Only one Unity application bootstrap may be active.");
            }

            _instance = this;

            try
            {
                _installers =
                    DiscoverInstallers();

                ValidateConfiguration(
                    _installers);
                BuildApplication();

                SceneManager.sceneLoaded += OnSceneLoaded;

                IUnityApplicationStartConsumer startupOwner =
                    InitializeLoadedScenes();

                _startupCancellationSource =
                    new CancellationTokenSource();

                _startupTask = StartApplicationOwnerAsync(
                        startupOwner,
                        _startupCancellationSource.Token)
                    .AsTask();

                ObserveStartupAsync(_startupTask)
                    .Forget(Debug.LogException);
            }
            catch (Exception bootstrapException)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;

                Exception cleanupException = null;

                try
                {
                    Application?.Dispose();
                }
                catch (Exception exception)
                {
                    cleanupException = exception;
                }
                finally
                {
                    Application = null;
                    _startupCancellationSource?.Cancel();
                    _startupCancellationSource?.Dispose();
                    _startupCancellationSource = null;
                    _startupTask = null;
                }

                if (_instance == this)
                {
                    _instance = null;
                }

                if (cleanupException != null)
                {
                    throw new AggregateException(
                        "Unity application bootstrap failed during startup " +
                        "and cleanup.",
                        bootstrapException,
                        cleanupException);
                }

                throw;
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            if (_instance == this)
            {
                _instance = null;
            }

            ShutdownAsync()
                .Forget(Debug.LogException);
        }

        public UniTask WaitForStartupAsync(
            CancellationToken cancellationToken = default)
        {
            Task startupTask;

            lock (_lifetimeLock)
            {
                startupTask = _startupTask;
            }

            if (startupTask == null)
            {
                throw new InvalidOperationException(
                    "Application startup has not begun.");
            }

            return AwaitSharedTaskAsync(
                startupTask,
                cancellationToken);
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            TaskCompletionSource<bool> shutdownCompletion = null;
            Task shutdownTask;

            lock (_lifetimeLock)
            {
                if (_shutdownTask == null ||
                    (_shutdownTask.IsCompleted &&
                     Application is IShutdownCleanupState cleanup &&
                     cleanup.HasPendingCleanup))
                {
                    if (_startupTask == null &&
                        Application != null)
                    {
                        throw new InvalidOperationException(
                            "Application shutdown cannot begin before " +
                            "startup ownership has been established.");
                    }

                    if (_startupTask == null &&
                        Application == null)
                    {
                        _shutdownTask = Task.CompletedTask;
                    }
                    else
                    {
                        shutdownCompletion =
                            new TaskCompletionSource<bool>(
                                TaskCreationOptions
                                    .RunContinuationsAsynchronously);
                        _shutdownTask =
                            shutdownCompletion.Task;
                    }
                }

                shutdownTask = _shutdownTask;
            }

            if (shutdownCompletion != null)
            {
                CompleteShutdownAsync(
                        shutdownCompletion)
                    .Forget(Debug.LogException);
            }

            return AwaitSharedTaskAsync(
                shutdownTask,
                cancellationToken);
        }

        private async UniTask CompleteShutdownAsync(
            TaskCompletionSource<bool> shutdownCompletion)
        {
            try
            {
                await ShutdownOwnedApplicationAsync();
                shutdownCompletion.TrySetResult(true);
            }
            catch (Exception exception)
            {
                shutdownCompletion.TrySetException(
                    exception);
            }
        }

        private async Task ShutdownOwnedApplicationAsync()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            CancellationTokenSource startupCancellationSource;
            Task startupTask;

            lock (_lifetimeLock)
            {
                startupCancellationSource =
                    _startupCancellationSource;
                startupTask = _startupTask;
            }

            List<Exception> exceptions = null;

            try
            {
                startupCancellationSource?.Cancel();
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }

            if (startupTask != null)
            {
                try
                {
                    await startupTask;
                }
                catch (OperationCanceledException)
                    when (startupCancellationSource != null &&
                          startupCancellationSource.IsCancellationRequested)
                {
                }
                catch (Exception)
                {
                    // Startup failure remains observable through
                    // WaitForStartupAsync. Shutdown still owns cleanup.
                }
            }

            IApplication application;

            lock (_lifetimeLock)
            {
                application = Application;

                if (ReferenceEquals(
                        _startupCancellationSource,
                        startupCancellationSource))
                {
                    _startupCancellationSource = null;
                }
            }

            startupCancellationSource?.Dispose();

            if (application != null)
            {
                try
                {
                    await EnsureNeutralShutdownSceneAsync(
                        application);
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }

                try
                {
                    await application
                        .ShutdownAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }

                if (!(application is IShutdownCleanupState cleanup) ||
                    !cleanup.HasPendingCleanup)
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
                throw new AggregateException(
                    "Unity application failed during shutdown.",
                    exceptions);
            }
        }

        private static async UniTask EnsureNeutralShutdownSceneAsync(
            IApplication application)
        {
            if (application == null)
            {
                throw new ArgumentNullException(
                    nameof(application));
            }

            IInitialSceneReleaseService initialSceneReleaseService =
                application.Services
                    .GetRequiredService<
                        IInitialSceneReleaseService>();

            if (!initialSceneReleaseService.IsReleased)
            {
                return;
            }

            await UniTask.SwitchToMainThread();

            UnityScene shutdownScene =
                SceneManager.GetSceneByName(
                    ShutdownSceneName);

            if (!shutdownScene.IsValid() ||
                !shutdownScene.isLoaded)
            {
                shutdownScene =
                    SceneManager.CreateScene(
                        ShutdownSceneName);
            }

            if (!shutdownScene.IsValid() ||
                !shutdownScene.isLoaded)
            {
                throw new InvalidOperationException(
                    "Unity did not create the neutral shutdown scene.");
            }

            if (SceneManager.GetActiveScene() != shutdownScene &&
                !SceneManager.SetActiveScene(shutdownScene))
            {
                throw new InvalidOperationException(
                    "Unity could not activate the neutral shutdown scene.");
            }
        }

        private async UniTask ObserveStartupAsync(
            Task startupTask)
        {
            try
            {
                await startupTask;
            }
            catch (OperationCanceledException)
                when (_startupCancellationSource == null ||
                      _startupCancellationSource.IsCancellationRequested)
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
                            "Unity application startup failed and emergency " +
                            "cleanup also failed.",
                            startupException,
                            shutdownException));
                    return;
                }

                Debug.LogException(startupException);
            }
        }

        private static async UniTask AwaitSharedTaskAsync(
            Task task,
            CancellationToken cancellationToken)
        {
            await task
                .AsUniTask()
                .AttachExternalCancellation(
                    cancellationToken);
        }

        private void BuildApplication()
        {
            if (Application != null)
            {
                throw new InvalidOperationException(
                    "Unity application has already been built.");
            }

            IApplication application =
                CreateApplication(
                    _installers);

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
                        "Unity application failed while committing bootstrap " +
                        "ownership and cleaning up.",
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
                throw new InvalidOperationException(
                    "Cannot validate composition after the application has been built.");
            }

            UnityApplicationInstaller[] installers =
                DiscoverInstallers();

            ValidateConfiguration(installers);
            ValidateStartupOwner(
                DiscoverLoadedStartupConsumers());

            IApplication validationApplication = null;

            try
            {
                validationApplication =
                    CreateApplication(
                        installers,
                        true);
            }
            finally
            {
                validationApplication?.Dispose();
            }
        }

        private IApplication CreateApplication(
            UnityApplicationInstaller[] installers,
            bool isValidation = false)
        {
            if (installers == null)
            {
                throw new ArgumentNullException(nameof(installers));
            }

            Transform root = applicationRoot != null
                ? applicationRoot
                : transform;

            UnityApplicationContext context =
                new UnityApplicationContext(
                    gameObject,
                    root,
                    isValidation);

            ApplicationBuilder builder =
                new ApplicationBuilder();

            builder.Services.AddSingleton(context);
            builder.Services.AddSingleton<IUnityApplicationLifetime>(this);
            builder.Services.AddSingleton<IInitialSceneReleaseService>(
                new UnityInitialSceneReleaseService(gameObject.scene));

            Install(
                builder,
                context,
                installers);

            IApplication application = null;

            try
            {
                application = builder.Build();

                ValidateApplicationComposition(
                    application.Services);

                return application;
            }
            catch (Exception creationException)
            {
                if (application != null)
                {
                    try
                    {
                        application.Dispose();
                    }
                    catch (Exception cleanupException)
                    {
                        throw new AggregateException(
                            "Unity application failed during composition " +
                            "and cleanup.",
                            creationException,
                            cleanupException);
                    }
                }

                throw;
            }
        }

        private static void ValidateApplicationComposition(
            IServiceProvider serviceProvider)
        {
            IReadOnlyList<IApplicationCompositionValidator> validators =
                serviceProvider.GetServices<
                    IApplicationCompositionValidator>();

            for (int index = 0;
                 index < validators.Count;
                 index++)
            {
                validators[index].Validate();
            }
        }

        private void Install(
            ApplicationBuilder builder,
            UnityApplicationContext context,
            UnityApplicationInstaller[] installers)
        {
            foreach (UnityApplicationInstaller installer in installers)
            {
                installer.Install(
                    builder,
                    context);
            }
        }

        private IUnityApplicationStartConsumer InitializeLoadedScenes()
        {
            List<IUnityApplicationStartConsumer> startConsumers =
                new List<IUnityApplicationStartConsumer>();

            if (dontDestroyOnLoad)
            {
                InitializeHierarchyConsumers(
                    gameObject,
                    Application.Services,
                    startConsumers);
            }

            for (int index = 0;
                 index < SceneManager.sceneCount;
                 index++)
            {
                UnityScene scene =
                    SceneManager.GetSceneAt(index);

                InitializeSceneConsumers(
                    scene,
                    startConsumers);
            }

            return ValidateStartupOwner(
                startConsumers);
        }

        private IReadOnlyList<IUnityApplicationStartConsumer>
            DiscoverLoadedStartupConsumers()
        {
            List<IUnityApplicationStartConsumer> startConsumers =
                new List<IUnityApplicationStartConsumer>();
            UnityScene bootstrapScene = gameObject.scene;

            CollectSceneStartupConsumers(
                bootstrapScene,
                startConsumers);

            for (int index = 0;
                 index < SceneManager.sceneCount;
                 index++)
            {
                UnityScene scene =
                    SceneManager.GetSceneAt(index);

                if (scene == bootstrapScene)
                {
                    continue;
                }

                CollectSceneStartupConsumers(
                    scene,
                    startConsumers);
            }

            return startConsumers;
        }

        private void OnSceneLoaded(
            UnityScene scene,
            LoadSceneMode loadSceneMode)
        {
            InitializeSceneConsumers(scene);
        }

        private void InitializeSceneConsumers(
            UnityScene scene)
        {
            List<IUnityApplicationStartConsumer> startConsumers =
                new List<IUnityApplicationStartConsumer>();

            InitializeSceneConsumers(
                scene,
                startConsumers);

            if (startConsumers.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Loaded scene '{scene.name}' contains an application " +
                    "startup owner. The startup owner must exist only in the " +
                    "initial application composition.");
            }
        }

        private void InitializeSceneConsumers(
            UnityScene scene,
            List<IUnityApplicationStartConsumer> startConsumers)
        {
            if (!scene.IsValid() ||
                !scene.isLoaded)
            {
                return;
            }

            IServiceProvider serviceProvider =
                Application.Services;

            GameObject[] rootObjects =
                scene.GetRootGameObjects();

            foreach (GameObject rootObject in rootObjects)
            {
                InitializeHierarchyConsumers(
                    rootObject,
                    serviceProvider,
                    startConsumers);
            }
        }

        private static void InitializeHierarchyConsumers(
            GameObject rootObject,
            IServiceProvider serviceProvider,
            List<IUnityApplicationStartConsumer> startConsumers)
        {
            if (rootObject == null)
            {
                throw new ArgumentNullException(
                    nameof(rootObject));
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            if (startConsumers == null)
            {
                throw new ArgumentNullException(
                    nameof(startConsumers));
            }

            MonoBehaviour[] behaviours =
                rootObject.GetComponentsInChildren<MonoBehaviour>(
                    true);

            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (!(behaviour is
                        IUnityApplicationConsumer consumer))
                {
                    continue;
                }

                try
                {
                    consumer.Initialize(
                        serviceProvider);
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Application consumer " +
                        $"'{consumer.GetType().FullName}' on GameObject " +
                        $"'{behaviour.gameObject.name}' failed to initialize.",
                        exception);
                }

                if (consumer is
                        IUnityApplicationStartConsumer startConsumer &&
                    !ContainsReference(
                        startConsumers,
                        startConsumer))
                {
                    startConsumers.Add(
                        startConsumer);
                }
            }
        }

        private static void CollectSceneStartupConsumers(
            UnityScene scene,
            List<IUnityApplicationStartConsumer> startConsumers)
        {
            if (startConsumers == null)
            {
                throw new ArgumentNullException(
                    nameof(startConsumers));
            }

            if (!scene.IsValid() ||
                !scene.isLoaded)
            {
                return;
            }

            GameObject[] rootObjects =
                scene.GetRootGameObjects();

            for (int rootIndex = 0;
                 rootIndex < rootObjects.Length;
                 rootIndex++)
            {
                MonoBehaviour[] behaviours =
                    rootObjects[rootIndex]
                        .GetComponentsInChildren<MonoBehaviour>(true);

                for (int behaviourIndex = 0;
                     behaviourIndex < behaviours.Length;
                     behaviourIndex++)
                {
                    if (behaviours[behaviourIndex] is
                            IUnityApplicationStartConsumer startConsumer &&
                        !ContainsReference(
                            startConsumers,
                            startConsumer))
                    {
                        startConsumers.Add(
                            startConsumer);
                    }
                }
            }
        }

        private static bool ContainsReference(
            IReadOnlyList<IUnityApplicationStartConsumer> consumers,
            IUnityApplicationStartConsumer candidate)
        {
            for (int index = 0;
                 index < consumers.Count;
                 index++)
            {
                if (ReferenceEquals(
                        consumers[index],
                        candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static IUnityApplicationStartConsumer ValidateStartupOwner(
            IReadOnlyList<IUnityApplicationStartConsumer> consumers)
        {
            if (consumers.Count == 1)
            {
                return consumers[0];
            }

            throw new InvalidOperationException(
                "The initial application composition must contain exactly " +
                $"one {nameof(IUnityApplicationStartConsumer)}; found " +
                $"{consumers.Count}.");
        }

        private static async UniTask StartApplicationOwnerAsync(
            IUnityApplicationStartConsumer consumer,
            CancellationToken cancellationToken)
        {
            try
            {
                await consumer.StartApplicationAsync(
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException(
                    $"Application startup owner " +
                    $"'{consumer.GetType().FullName}' failed to start.",
                    exception);
            }
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }

        private void ValidateConfiguration(
            UnityApplicationInstaller[] installers)
        {
            if (installers == null)
            {
                throw new ArgumentNullException(nameof(installers));
            }

            if (dontDestroyOnLoad &&
                transform.parent != null)
            {
                throw new InvalidOperationException(
                    $"{nameof(UnityApplicationBootstrap)} must be placed " +
                    "on a root GameObject when persistence is enabled.");
            }

            if (applicationRoot != null &&
                applicationRoot != transform &&
                !applicationRoot.IsChildOf(transform))
            {
                throw new InvalidOperationException(
                    "Application root must be the bootstrap transform or one of its children.");
            }

            if (installers.Length == 0)
            {
                throw new InvalidOperationException(
                    "Bootstrap must contain at least one application installer.");
            }

            HashSet<Type> installerTypes =
                new HashSet<Type>();

            for (int index = 0;
                 index < installers.Length;
                 index++)
            {
                UnityApplicationInstaller installer =
                    installers[index];

                if (installer == null)
                {
                    throw new InvalidOperationException(
                        $"Bootstrap contains a null installer at index {index}.");
                }

                Transform installerTransform =
                    installer.transform;

                if (installerTransform != transform &&
                    !installerTransform.IsChildOf(transform))
                {
                    throw new InvalidOperationException(
                        $"Installer '{installer.GetType().FullName}' " +
                        "must belong to the bootstrap hierarchy.");
                }

                Type installerType =
                    installer.GetType();

                if (!installerTypes.Add(installerType))
                {
                    throw new InvalidOperationException(
                        $"Bootstrap contains more than one installer of type " +
                        $"'{installerType.FullName}'.");
                }
            }
        }

        private UnityApplicationInstaller[] DiscoverInstallers()
        {
            return transform.GetComponentsInChildren<
                UnityApplicationInstaller>(
                    true);
        }
    }
}
