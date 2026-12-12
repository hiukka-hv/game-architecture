using System;
using UnityArchitect.Platforms.Unity.Tutorial;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// The game's tutorials and the overlay prefab that shows them. The overlay sits on the prefab's root Canvas so
    /// it draws above the rest of the UI; a game swaps the look with a prefab variant. Edit in the Inspector; read-only at run time.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Configs/Tutorial", fileName = "TutorialConfig")]
    public sealed class TutorialConfig : ScriptableObject
    {
        [SerializeField] private TutorialCatalog catalog;
        [SerializeField] private TutorialOverlay overlayPrefab;

        public TutorialCatalog Catalog => catalog;
        public TutorialOverlay OverlayPrefab => overlayPrefab;

        public void Validate()
        {
            if (catalog == null || overlayPrefab == null)
            {
                throw new InvalidOperationException($"{name} needs a tutorial catalog and an overlay prefab.");
            }

            if (overlayPrefab.GetComponent<Canvas>() == null)
            {
                throw new InvalidOperationException($"{name}: the tutorial overlay prefab needs a Canvas on its root.");
            }
        }
    }
}
