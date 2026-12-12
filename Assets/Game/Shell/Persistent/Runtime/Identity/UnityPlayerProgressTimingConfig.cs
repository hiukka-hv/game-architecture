using System;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityEngine;

namespace Game.Persistent
{
    [Serializable]
    public sealed class UnityPlayerProgressTimingConfig
    {
        [SerializeField, Tooltip("Total deadline for discovery, downloads and final confirmation, in seconds.")]
        private int readTimeoutSeconds = UnityCloudSaveTimingOptions.DefaultReadTimeoutSeconds;

        [SerializeField, Tooltip("Deadline for one upload request, in seconds. A timeout does not retry the upload.")]
        private int uploadTimeoutSeconds = UnityCloudSaveTimingOptions.DefaultUploadTimeoutSeconds;

        [SerializeField, Tooltip("Request observation interval in milliseconds. Cancellation interrupts this wait.")]
        private int pollIntervalMilliseconds = UnityCloudSaveTimingOptions.DefaultPollIntervalMilliseconds;

        public UnityCloudSaveTimingOptions Capture()
        {
            return new UnityCloudSaveTimingOptions(readTimeoutSeconds, uploadTimeoutSeconds, pollIntervalMilliseconds);
        }
    }
}
