using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// The data only the gameplay route reads, such as mode configs. It is Addressable and loaded by
    /// <see cref="GameplayContentLoader"/> when gameplay opens, then released after the gameplay scene unloads, so it
    /// is not kept in memory from boot. Boot data (routes, the mode catalog, save definitions) stays in
    /// <see cref="GameplayConfig"/>. Add a field here for each mode's settings.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplayContent", menuName = "Game/Gameplay/Gameplay Content")]
    public sealed class GameplayContent : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Settings of the sample mission mode.")]
        private MissionModeConfig mission;

        public MissionModeConfig Mission => mission;

        public void Validate()
        {
            if (mission == null)
            {
                throw new InvalidOperationException($"Gameplay content '{name}' has no mission mode config.");
            }

            mission.Validate();
        }
    }
}
