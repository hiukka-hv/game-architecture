using System;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Account deadlines request cancellation; operation ownership persists until drain.</summary>
    [Serializable]
    public sealed class PlayerAccountTimingConfig
    {
        private const double DefaultTimeoutSeconds = 120d;

        [SerializeField, Tooltip("Deadline for session restore and its cloud check, in seconds.")]
        private double restoreTimeoutSeconds = DefaultTimeoutSeconds;
        [SerializeField, Tooltip("Deadline for checkpoint, account command and cloud check, in seconds.")]
        private double commandTimeoutSeconds = DefaultTimeoutSeconds;

        public PlayerAccountTimingConfig(double restoreTimeoutSeconds = DefaultTimeoutSeconds,
            double commandTimeoutSeconds = DefaultTimeoutSeconds)
        {
            this.restoreTimeoutSeconds = restoreTimeoutSeconds;
            this.commandTimeoutSeconds = commandTimeoutSeconds;
            Validate();
        }

        public TimeSpan RestoreTimeout => CaptureDuration(restoreTimeoutSeconds, nameof(restoreTimeoutSeconds));
        public TimeSpan CommandTimeout => CaptureDuration(commandTimeoutSeconds, nameof(commandTimeoutSeconds));

        public void Validate()
        {
            _ = RestoreTimeout;
            _ = CommandTimeout;
        }

        internal static TimeSpan CaptureDuration(double seconds, string parameter)
        {
            // Use the common positive millisecond range accepted by Task.Delay and CancelAfter on this runtime.
            double milliseconds = seconds * 1000d;
            if (double.IsNaN(milliseconds) || double.IsInfinity(milliseconds) ||
                milliseconds < 1d || milliseconds > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(parameter,
                    "Duration must be finite and between 1 and Int32.MaxValue milliseconds.");
            }
            return TimeSpan.FromMilliseconds(milliseconds);
        }
    }
}
