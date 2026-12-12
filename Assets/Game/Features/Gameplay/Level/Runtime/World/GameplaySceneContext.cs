using System;
using Game.Persistent;
using UnityEngine;

namespace Game.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class GameplaySceneContext : MonoBehaviour
    {
        [SerializeField]
        private RectTransform levelRoot;

        [SerializeField]
        private RectTransform playerRoot;

        [SerializeField]
        private RectTransform runtimeEntitiesRoot;

        [SerializeField]
        private RectTransform movementBounds;

        [SerializeField]
        [Tooltip("Where a mode puts its HUD and controls: one instance for the whole route, shared by every level.")]
        private RectTransform modeHudRoot;

        internal GamePlayerProgressService LevelProgress { get; set; }

        /// <summary>The services of the gameplay scene, including the persistent scene's; set by the screen binder.</summary>
        internal IServiceProvider SceneServices { get; set; }

        public Transform LevelRoot => Require(levelRoot, nameof(levelRoot));

        public Transform PlayerRoot => Require(playerRoot, nameof(playerRoot));

        public Transform RuntimeEntitiesRoot =>
            Require(runtimeEntitiesRoot, nameof(runtimeEntitiesRoot));

        public RectTransform MovementBounds =>
            Require(movementBounds, nameof(movementBounds));

        public Transform ModeHudRoot => Require(modeHudRoot, nameof(modeHudRoot));

        public void ValidateConfiguration()
        {
            _ = LevelRoot;
            _ = PlayerRoot;
            _ = RuntimeEntitiesRoot;
            _ = MovementBounds;
            _ = ModeHudRoot;

            if (ReferenceEquals(playerRoot, runtimeEntitiesRoot))
            {
                throw new InvalidOperationException(
                    $"Gameplay scene context '{name}' requires distinct " +
                    "player and runtime-entity roots.");
            }
        }

        private T Require<T>(T value, string fieldName)
            where T : UnityEngine.Object
        {
            if (value == null)
            {
                throw new InvalidOperationException(
                    $"Gameplay scene context '{name}' field " +
                    $"'{fieldName}' is not assigned.");
            }

            return value;
        }
    }
}
