using System;
using Game.Bootstrap;
using UnityEngine;

namespace Game.Persistent.ApplicationUi
{
    /// <summary>
    /// Names the prefab the Persistent scene shows as application UI: notifications, connectivity and consent popups.
    /// A game supplies its own config in its feature set to show its own prefab.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ApplicationUiConfig",
        menuName = "Unity Architect/Application UI/Application UI Config")]
    public sealed class ApplicationUiConfig : ScriptableObject
    {
        [Tooltip("Prefab with a UnityUIScope on its root; it holds no scene service installer.")]
        [SerializeField]
        [ScreenPrefab]
        private GameObject prefab;

        public GameObject Prefab => prefab;

        public void Validate()
        {
            if (prefab == null)
            {
                throw new InvalidOperationException($"Application UI config '{name}' has no prefab.");
            }
        }
    }
}
