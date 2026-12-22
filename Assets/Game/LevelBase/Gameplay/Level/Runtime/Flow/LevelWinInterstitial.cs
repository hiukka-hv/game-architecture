using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Tracking;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;

namespace Game.Gameplay
{
    /// <summary>
    /// The level win interstitial's placement and rules: their default values and the remote config keys that may
    /// replace them. An empty key keeps the default.
    /// </summary>
    internal sealed class LevelWinInterstitialSettings
    {
        public LevelWinInterstitialSettings(string placementId, int firstLevel, int levelInterval,
            int cooldownSeconds, string firstLevelKey = null, string levelIntervalKey = null,
            string cooldownSecondsKey = null, string trackingPlacement = null, bool showOnFirstDueWin = false)
        {
            ShowOnFirstDueWin = showOnFirstDueWin;
            TrackingPlacement = trackingPlacement ?? string.Empty;
            PlacementId = placementId ?? string.Empty;
            FirstLevel = firstLevel;
            LevelInterval = levelInterval;
            CooldownSeconds = cooldownSeconds;
            FirstLevelKey = firstLevelKey;
            LevelIntervalKey = levelIntervalKey;
            CooldownSecondsKey = cooldownSecondsKey;
        }

        public string PlacementId { get; }
        public int FirstLevel { get; }
        public int LevelInterval { get; }
        public int CooldownSeconds { get; }
        public string FirstLevelKey { get; }
        public string LevelIntervalKey { get; }
        public string CooldownSecondsKey { get; }
        public string TrackingPlacement { get; }

        /// <summary>The first due win shows without waiting for the level interval.</summary>
        public bool ShowOnFirstDueWin { get; }
    }

    /// <summary>
    /// The interstitial shown when the player leaves a won level for the next one: from a first level on, once every
    /// so many won levels and no sooner than a cooldown after the last one closed. The rules are read from remote
    /// config on every win, so a refresh applies at once. The count and cooldown live for the application run. An
    /// advertisement that cannot show or fails never stops the next level. Main thread only.
    /// </summary>
    internal sealed class LevelWinInterstitial : ILevelWinInterstitial
    {
        private readonly LevelWinInterstitialSettings _settings;
        private readonly Func<string, long?> _remoteInteger;
        private readonly Func<double> _clock;
        private readonly IAdvertisingService _advertising;
        private readonly ILogService _logging;
        private readonly AdTrackingPlacements _placements;
        private int _winsSinceShown;
        private bool _shown;
        private double _lastClosedAt = double.NegativeInfinity;

        /// <param name="remoteInteger">The remote config integer of a key, or null when it has none.</param>
        /// <param name="clock">Seconds from a clock that keeps running while the game is paused.</param>
        public LevelWinInterstitial(LevelWinInterstitialSettings settings, Func<string, long?> remoteInteger,
            Func<double> clock, IAdvertisingService advertising, ILogService logging,
            AdTrackingPlacements placements = null)
        {
            _placements = placements;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _remoteInteger = remoteInteger ?? throw new ArgumentNullException(nameof(remoteInteger));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _advertising = advertising;
            _logging = logging?.For<LevelWinInterstitial>() ?? throw new ArgumentNullException(nameof(logging));
        }

        private bool Enabled => _advertising != null && !string.IsNullOrEmpty(_settings.PlacementId);

        /// <summary>Counts the won level and shows the interstitial when it is due; completes when it closed.</summary>
        public async Task ShowAfterWinAsync(int levelNumber, CancellationToken cancellationToken)
        {
            if (!Enabled)
            {
                return;
            }

            _winsSinceShown++;
            if (!IsDue(levelNumber) || !_advertising.CanShow(_settings.PlacementId).Allowed)
            {
                return;
            }

            try
            {
                _placements?.Use(_settings.PlacementId, _settings.TrackingPlacement);
                AdvertisingShowResult result = await _advertising.ShowAsync(_settings.PlacementId, cancellationToken);
                if (result.Succeeded)
                {
                    _winsSinceShown = 0;
                    _shown = true;
                    _lastClosedAt = _clock();
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logging.Warning($"The level win interstitial '{_settings.PlacementId}' failed.", exception);
            }
        }

        private bool IsDue(int levelNumber)
        {
            int firstLevel = Read(_settings.FirstLevelKey, _settings.FirstLevel);
            int levelInterval = Math.Max(1, Read(_settings.LevelIntervalKey, _settings.LevelInterval));
            int cooldownSeconds = Math.Max(0, Read(_settings.CooldownSecondsKey, _settings.CooldownSeconds));
            bool intervalPassed = _winsSinceShown >= levelInterval || (_settings.ShowOnFirstDueWin && !_shown);
            return levelNumber >= firstLevel && intervalPassed && _clock() - _lastClosedAt >= cooldownSeconds;
        }

        private int Read(string key, int fallback)
        {
            long? value = string.IsNullOrEmpty(key) ? null : _remoteInteger(key);
            return value.HasValue ? (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, value.Value)) : fallback;
        }
    }
}
