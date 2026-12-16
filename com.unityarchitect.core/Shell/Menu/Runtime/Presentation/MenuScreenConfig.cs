using System;
using Game.Bootstrap;
using UnityEngine;

namespace Game.Menu
{
    /// <summary>
    /// Names the screen prefab the Menu scene mounts under its canvas. A game supplies its own config in its feature
    /// set to show its own menu screen, usually a variant of the shell's.
    /// </summary>
    [CreateAssetMenu(fileName = "MenuScreenConfig", menuName = "Unity Architect/Menu/Menu Screen Config")]
    public sealed class MenuScreenConfig : ScriptableObject
    {
        [Tooltip("Screen prefab with its navigation screen, view and presenter binder; no installer.")]
        [SerializeField]
        [ScreenPrefab]
        private GameObject prefab;

        public GameObject Prefab => prefab;

        public void Validate()
        {
            if (prefab == null)
            {
                throw new InvalidOperationException($"Menu screen config '{name}' has no prefab.");
            }
        }
    }
}
