using System;
using UnityEngine;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureValidationResult
    {
        [SerializeField]
        private bool success;

        [SerializeField]
        private string title;

        [SerializeField]
        private string message;

        [SerializeField]
        private string assetPath;

        public bool Success => success;
        public string Title => title;
        public string Message => message;
        public string AssetPath => assetPath;

        public ArchitectureValidationResult(
            bool success,
            string title,
            string message,
            string assetPath)
        {
            this.success = success;
            this.title = title;
            this.message = message;
            this.assetPath = assetPath;
        }
    }
}
