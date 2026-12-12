using System;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Local settings save coalescing, independent of cloud auto-save and account deadlines.</summary>
    [Serializable]
    public sealed class GameSettingsPersistenceConfig
    {
        private const double DefaultSaveDebounceSeconds = 0.5d;

        [SerializeField, Tooltip("Local save coalescing window in seconds. Zero schedules the next update.")]
        private double saveDebounceSeconds = DefaultSaveDebounceSeconds;

        public GameSettingsPersistenceConfig(double saveDebounceSeconds = DefaultSaveDebounceSeconds)
        {
            this.saveDebounceSeconds = saveDebounceSeconds;
            Validate();
        }

        public TimeSpan SaveDebounce
        {
            get
            {
                if (double.IsNaN(saveDebounceSeconds) || double.IsInfinity(saveDebounceSeconds) ||
                    saveDebounceSeconds < 0d)
                {
                    throw new ArgumentOutOfRangeException(nameof(saveDebounceSeconds),
                        "Local save debounce must be finite, nonnegative and representable as a TimeSpan.");
                }
                try
                {
                    return TimeSpan.FromSeconds(saveDebounceSeconds);
                }
                catch (OverflowException)
                {
                    throw new ArgumentOutOfRangeException(nameof(saveDebounceSeconds),
                        "Local save debounce exceeds the supported TimeSpan range.");
                }
            }
        }

        public void Validate() => _ = SaveDebounce;
    }
}
