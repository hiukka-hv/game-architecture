using System;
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
        [SerializeField]
        private bool dontDestroyOnLoad = true;

        [SerializeField]
        private Transform applicationRoot;

        [SerializeField]
        private UnityApplicationInstaller[] installers;

        public IApplication Application { get; private set; }

        private void Awake()
        {
            ValidateConfiguration();
            BuildApplication();

            SceneManager.sceneLoaded += OnSceneLoaded;

            InitializeLoadedScenes();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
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
                context);

            Application = builder.Build();
        }

        private void Install(
            ApplicationBuilder builder,
            UnityApplicationContext context)
        {
            if (installers == null)
            {
                return;
            }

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
                MonoBehaviour[] behaviours =
                    rootObject.GetComponentsInChildren<MonoBehaviour>(
                        true);

                foreach (MonoBehaviour behaviour in behaviours)
                {
                    IUnityApplicationConsumer consumer =
                        behaviour as IUnityApplicationConsumer;

                    if (consumer == null)
                    {
                        continue;
                    }

                    consumer.Initialize(
                        serviceProvider);
                }
            }
        }

        private void ValidateConfiguration()
        {
            if (dontDestroyOnLoad &&
                transform.parent != null)
            {
                throw new InvalidOperationException(
                    $"{nameof(UnityApplicationBootstrap)} must be placed " +
                    "on a root GameObject when persistence is enabled.");
            }

            if (installers == null)
            {
                return;
            }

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

                if (!installer.isActiveAndEnabled)
                {
                    throw new InvalidOperationException(
                        $"Installer '{installer.GetType().FullName}' " +
                        "is not active and enabled.");
                }
            }
        }
    }
}