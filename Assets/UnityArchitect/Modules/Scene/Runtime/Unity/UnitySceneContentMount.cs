using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Places a prefab chosen at runtime into the scene before the scene root builds its services,
    /// so a package scene can show content that a game picks through its own config.
    /// </summary>
    public abstract class UnitySceneContentMount : MonoBehaviour
    {
        [Tooltip("Parent of the mounted instance. Empty uses this object.")]
        [SerializeField]
        private Transform parent;

        [Tooltip("Initializes, enters and disposes the outermost lifecycle participants of the instance with the scene.")]
        [SerializeField]
        private bool participatesInLifecycle;

        public GameObject Instance { get; private set; }

        internal bool ParticipatesInLifecycle =>
            participatesInLifecycle;

        /// <summary>Returns the prefab to mount; the application services can resolve its config.</summary>
        protected abstract GameObject SelectPrefab(IServiceProvider applicationServices);

        internal GameObject Mount(IServiceProvider applicationServices)
        {
            if (Instance != null)
            {
                return Instance;
            }

            GameObject prefab = SelectPrefab(applicationServices);
            if (prefab == null)
            {
                throw new InvalidOperationException(
                    $"Content mount '{name}' has no prefab to mount.");
            }

            if (prefab.GetComponentInChildren<UnitySceneServiceInstaller>(true) != null)
            {
                throw new InvalidOperationException(
                    $"Prefab '{prefab.name}' of content mount '{name}' contains a " +
                    $"{nameof(UnitySceneServiceInstaller)}; keep installers in the scene.");
            }

            Instance = Instantiate(prefab, parent != null ? parent : transform, false);
            Instance.name = prefab.name;
            return Instance;
        }

        internal void Unmount()
        {
            if (Instance == null)
            {
                Instance = null;
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(Instance);
            }
            else
            {
                DestroyImmediate(Instance);
            }

            Instance = null;
        }
    }
}
