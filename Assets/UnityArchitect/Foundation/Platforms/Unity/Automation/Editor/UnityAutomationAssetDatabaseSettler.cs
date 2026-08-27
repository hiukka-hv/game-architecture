using System;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationAssetDatabaseSettler
    {
        private readonly TimeSpan _quietPeriod;

        private string _token;
        private uint _dependencyVersion;
        private uint _processedVersion;
        private DateTime _quietSinceUtc;
        private bool _hasSample;

        public UnityAutomationAssetDatabaseSettler(TimeSpan quietPeriod)
        {
            if (quietPeriod < TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(quietPeriod),
                    quietPeriod,
                    "The asset database quiet period cannot be negative.");
            }

            _quietPeriod = quietPeriod;
        }

        public bool IsSettled(
            string token,
            DateTime utcNow,
            DateTime minimumSettleUtc,
            uint dependencyVersion,
            uint processedVersion)
        {
            if (string.IsNullOrEmpty(token))
            {
                throw new ArgumentException(
                    "An automation request token is required.",
                    nameof(token));
            }

            if (!_hasSample ||
                !string.Equals(_token, token, StringComparison.Ordinal) ||
                _dependencyVersion != dependencyVersion ||
                _processedVersion != processedVersion)
            {
                _token = token;
                _dependencyVersion = dependencyVersion;
                _processedVersion = processedVersion;
                _quietSinceUtc = utcNow;
                _hasSample = true;
                return false;
            }

            if (utcNow < minimumSettleUtc || utcNow < _quietSinceUtc)
            {
                return false;
            }

            return utcNow - _quietSinceUtc >= _quietPeriod;
        }
    }
}
