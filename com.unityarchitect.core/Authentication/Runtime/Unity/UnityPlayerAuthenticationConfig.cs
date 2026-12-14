using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Authentication
{
    [CreateAssetMenu(fileName = "UnityPlayerAuthenticationConfig",
        menuName = "Unity Architect/Authentication/Unity Player Authentication Config")]
    public sealed class UnityPlayerAuthenticationConfig : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Existing Unity Services environment name. Project and provider IDs come from Unity settings.")]
        private string environmentName = "sandbox";
        private string _hostValidationError;

        public string EnvironmentName => environmentName;

        // Editor validation supplies a diagnostic only; it never grants authentication.
        public void SetHostValidationError(string error)
        {
            _hostValidationError = error;
        }

        public string GetUnavailableReason()
        {
            if (!string.IsNullOrEmpty(_hostValidationError))
            {
                return _hostValidationError;
            }
            if (string.IsNullOrWhiteSpace(environmentName) || environmentName.Length > 64 ||
                environmentName != environmentName.Trim())
            {
                return "Choose an existing environment name from Unity Dashboard > Environments.";
            }
            return string.Empty;
        }
    }
}
