using System;
using Game.Bootstrap;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Names the screen prefab the Gameplay scene mounts under its canvas. A game supplies its own config in its
    /// feature set to show its own screen.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplayScreenConfig", menuName = "Unity Architect/Gameplay/Gameplay Screen Config")]
    public sealed class GameplayScreenConfig : ScriptableObject
    {
        [Tooltip("Screen prefab with a UnityUIScope on its root, a GameplayView and a GameplaySceneContext; no installer.")]
        [SerializeField, ScreenPrefab]
        private GameObject prefab;

        public GameObject Prefab => prefab;

        public void Validate()
        {
            if (prefab == null)
            {
                throw new InvalidOperationException($"Gameplay screen config '{name}' has no prefab.");
            }
        }
    }
}
