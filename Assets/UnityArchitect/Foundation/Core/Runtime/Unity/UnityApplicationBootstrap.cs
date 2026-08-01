using System;
using System.Collections.Generic;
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
    public sealed class UnityApplicationBootstrap : MonoBehaviour
    {
        private static UnityApplicationBootstrap _instance;

        [SerializeField]
        private bool dontDestroyOnLoad = true;

        [SerializeField]
        private Transform applicationRoot;

        private UnityApplicationInstaller[] _installers;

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

                InitializeLoadedScenes();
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

            IApplication application = Application;
            Application = null;

            if (_instance == this)
            {
                _instance = null;
            }

            if (application != null)
            {
                ShutdownApplicationAsync(application)
                    .Forget(Debug.LogException);
            }
        }

        private static async UniTask ShutdownApplicationAsync(
            IApplication application)
        {
            List<Exception> exceptions = null;

            try
            {
                await application
                    .ShutdownAsync()
                    .AsUniTask();
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }

            try
            {
                application.Dispose();
            }
            catch (Exception exception)
            {
                AddException(
                    ref exceptions,
                    exception);
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    "Unity application failed during shutdown.",
                    exceptions);
            }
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

        private void InitializeLoadedScenes()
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

            StartApplicationConsumers(
                startConsumers);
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

            StartApplicationConsumers(
                startConsumers);
        }

        private void InitializeSceneConsumers(
            UnityScene scene,
            ICollection<IUnityApplicationStartConsumer> startConsumers)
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
            ICollection<IUnityApplicationStartConsumer> startConsumers)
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
                    IUnityApplicationStartConsumer startConsumer)
                {
                    startConsumers.Add(
                        startConsumer);
                }
            }
        }

        private static void StartApplicationConsumers(
            IReadOnlyList<IUnityApplicationStartConsumer> consumers)
        {
            for (int index = 0;
                 index < consumers.Count;
                 index++)
            {
                IUnityApplicationStartConsumer consumer =
                    consumers[index];

                try
                {
                    consumer.StartApplication();
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        $"Application startup consumer " +
                        $"'{consumer.GetType().FullName}' failed to start.",
                        exception);
                }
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
