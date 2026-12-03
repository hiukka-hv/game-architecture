using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace UnityArchitect.Platforms.Unity.Bootstrap
{
    internal static class BootstrapCompositionDiscovery
    {
        internal static UnityApplicationInstaller[] DiscoverInstallers(Transform host)
        {
            return host.GetComponentsInChildren<UnityApplicationInstaller>(true);
        }

        internal static void ValidateConfiguration(
            Transform host,
            Transform applicationRoot,
            bool dontDestroyOnLoad,
            UnityApplicationInstaller[] installers)
        {
            if (installers == null)
            {
                throw new ArgumentNullException(nameof(installers));
            }

            if (dontDestroyOnLoad && host.parent != null)
            {
                throw new InvalidOperationException(
                    $"{nameof(UnityApplicationBootstrap)} must be placed on a root GameObject when persistence is enabled.");
            }

            if (applicationRoot != null && applicationRoot != host && !applicationRoot.IsChildOf(host))
            {
                throw new InvalidOperationException("Application root must be the bootstrap transform or one of its children.");
            }

            if (installers.Length == 0)
            {
                throw new InvalidOperationException("Bootstrap must contain at least one application installer.");
            }

            HashSet<Type> installerTypes = new HashSet<Type>();
            for (int index = 0; index < installers.Length; index++)
            {
                UnityApplicationInstaller installer = installers[index];
                if (installer == null)
                {
                    throw new InvalidOperationException($"Bootstrap contains a null installer at index {index}.");
                }

                Transform installerTransform = installer.transform;
                if (installerTransform != host && !installerTransform.IsChildOf(host))
                {
                    throw new InvalidOperationException(
                        $"Installer '{installer.GetType().FullName}' must belong to the bootstrap hierarchy.");
                }

                Type installerType = installer.GetType();
                if (!installerTypes.Add(installerType))
                {
                    throw new InvalidOperationException($"Bootstrap contains more than one installer of type '{installerType.FullName}'.");
                }
            }
        }

        internal static IEnumerable<MonoBehaviour> DiscoverRuntimeConsumers(GameObject host, bool includeHostHierarchy)
        {
            HashSet<MonoBehaviour> discovered = new HashSet<MonoBehaviour>();
            if (includeHostHierarchy)
            {
                foreach (MonoBehaviour behaviour in DiscoverHierarchyConsumers(host, discovered))
                {
                    yield return behaviour;
                }
            }

            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                foreach (MonoBehaviour behaviour in DiscoverSceneConsumers(SceneManager.GetSceneAt(index), discovered))
                {
                    yield return behaviour;
                }
            }
        }

        internal static IReadOnlyList<IUnityApplicationStartConsumer> DiscoverValidationStartupOwners(GameObject host)
        {
            HashSet<MonoBehaviour> discovered = new HashSet<MonoBehaviour>();
            List<IUnityApplicationStartConsumer> owners = new List<IUnityApplicationStartConsumer>();
            UnityScene bootstrapScene = host.scene;
            CollectStartupOwners(DiscoverSceneConsumers(bootstrapScene, discovered), owners);

            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                UnityScene scene = SceneManager.GetSceneAt(index);
                if (scene != bootstrapScene)
                {
                    CollectStartupOwners(DiscoverSceneConsumers(scene, discovered), owners);
                }
            }

            return owners;
        }

        internal static IUnityApplicationStartConsumer ValidateStartupOwner(IReadOnlyList<IUnityApplicationStartConsumer> consumers)
        {
            if (consumers.Count == 1)
            {
                return consumers[0];
            }

            throw new InvalidOperationException(
                "The initial application composition must contain exactly one " +
                $"{nameof(IUnityApplicationStartConsumer)}; found {consumers.Count}.");
        }

        private static IEnumerable<MonoBehaviour> DiscoverSceneConsumers(UnityScene scene, HashSet<MonoBehaviour> discovered)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                yield break;
            }

            foreach (GameObject rootObject in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour behaviour in DiscoverHierarchyConsumers(rootObject, discovered))
                {
                    yield return behaviour;
                }
            }
        }

        private static IEnumerable<MonoBehaviour> DiscoverHierarchyConsumers(GameObject rootObject, HashSet<MonoBehaviour> discovered)
        {
            if (rootObject == null)
            {
                throw new ArgumentNullException(nameof(rootObject));
            }

            foreach (MonoBehaviour behaviour in rootObject.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour is IUnityApplicationConsumer && discovered.Add(behaviour))
                {
                    yield return behaviour;
                }
            }
        }

        private static void CollectStartupOwners(IEnumerable<MonoBehaviour> consumers, List<IUnityApplicationStartConsumer> owners)
        {
            foreach (MonoBehaviour behaviour in consumers)
            {
                if (behaviour is IUnityApplicationStartConsumer owner)
                {
                    owners.Add(owner);
                }
            }
        }
    }
}
