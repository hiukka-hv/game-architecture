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

                if (dontDestroyOnLoad)
                {
                    InitializeHierarchyConsumers(
                        gameObject);
                }

                InitializeLoadedScenes();
            }
            catch
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;

                try
                {
                    Application?.Dispose();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
                finally
                {
                    Application = null;
                }

                if (_instance == this)
                {
                    _instance = null;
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
            try
            {
                await application
                    .ShutdownAsync()
                    .AsUniTask();
            }
            finally
            {
                application.Dispose();
            }
        }

        private void BuildApplication()
        {
            if (Application != null)
            {
                throw new InvalidOperationException(
                    "Unity application has already been built.");
            }

            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }

            Application =
                CreateApplication(
                    _installers);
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
                    CreateApplication(installers);
            }
            finally
            {
                validationApplication?.Dispose();
            }
        }

        private IApplication CreateApplication(
            UnityApplicationInstaller[] installers)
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
                    root);

            ApplicationBuilder builder =
                new ApplicationBuilder();

            builder.Services.AddSingleton(context);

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
            catch
            {
                application?.Dispose();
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
            for (int index = 0;
                 index < SceneManager.sceneCount;
                 index++)
            {
                UnityScene scene =
                    SceneManager.GetSceneAt(index);

                InitializeSceneConsumers(scene);
            }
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
                    serviceProvider);
            }
        }

        private void InitializeHierarchyConsumers(
            GameObject rootObject)
        {
            InitializeHierarchyConsumers(
                rootObject,
                Application.Services);
        }

        private static void InitializeHierarchyConsumers(
            GameObject rootObject,
            IServiceProvider serviceProvider)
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

                consumer.Initialize(
                    serviceProvider);
            }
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
