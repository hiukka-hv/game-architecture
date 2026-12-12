using System;
using Game.Persistent;
using UnityEngine;

namespace Game.Settings
{
    /// <summary>Cadence for observing account expiry and late cleanup while the account panel is visible.</summary>
    [Serializable]
    public sealed class AccountObservationConfig
    {
        [SerializeField, Tooltip("Seconds between account-state checks while this panel is visible.")]
        private double intervalSeconds = 1d;

        public AccountObservationConfig(double intervalSeconds = 1d)
        {
            this.intervalSeconds = intervalSeconds;
            Validate();
        }

        public TimeSpan Interval => PlayerAccountTimingConfig.CaptureDuration(intervalSeconds, nameof(intervalSeconds));
        public void Validate() => _ = Interval;
    }
}
