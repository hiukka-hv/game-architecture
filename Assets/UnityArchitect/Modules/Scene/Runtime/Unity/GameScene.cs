using System;
using UnityEngine;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene
{
    [CreateAssetMenu(
        fileName = "GameScene",
        menuName = "Unity Architect/Scene/Game Scene")]
    public sealed class GameScene : ScriptableObject
    {
        [SerializeField]
        private string id;

        [SerializeField]
        private string address;

        [SerializeField]
        private bool persistent;

        public string Id => id;
        public string Address => address;
        public bool Persistent => persistent;

        public SceneDefinition CreateDefinition()
        {
            Validate();

            return new SceneDefinition(
                id,
                address,
                persistent);
        }

        public void Validate()
        {
            ValidateValue(id, nameof(id));
            ValidateValue(address, nameof(address));

        }

        private static void ValidateValue(
            string value,
            string fieldName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Game scene field '{fieldName}' is not configured.");
            }

            if (!string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Game scene field '{fieldName}' cannot contain leading " +
                    "or trailing whitespace.");
            }
        }
    }
}
