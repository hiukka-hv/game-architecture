using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;

namespace Game.Tests.Gameplay
{
    /// <summary>When the level win interstitial shows, how remote config changes it; it never blocks.</summary>
    public sealed class LevelWinInterstitialTests
    {
        private const string Placement = "inter";

        private readonly Dictionary<string, long> _remote = new Dictionary<string, long>();
        private Ads _ads;
        private Logs _logs;
        private double _now;

        [SetUp]
        public void SetUp()
        {
            _remote.Clear();
            _ads = new Ads();
            _logs = new Logs();
            _now = 0;
        }

        [Test]
        public async Task BeforeTheFirstLevel_ShowsNothing()
        {
            LevelWinInterstitial interstitial = Create(firstLevel: 5, levelInterval: 1, cooldown: 0);

            await interstitial.ShowAfterWinAsync(4, CancellationToken.None);

            Assert.That(_ads.Shows, Is.EqualTo(0));
        }

        [Test]
        public async Task FromTheFirstLevel_ShowsOnceEveryLevelInterval()
        {
            LevelWinInterstitial interstitial = Create(firstLevel: 5, levelInterval: 2, cooldown: 0);

            await WinLevels(interstitial, 5, 8);

            Assert.That(_ads.Shows, Is.EqualTo(2));
        }

        [Test]
        public async Task WithinTheCooldown_WaitsUntilItPassed()
        {
            LevelWinInterstitial interstitial = Create(firstLevel: 1, levelInterval: 1, cooldown: 100);

            await interstitial.ShowAfterWinAsync(1, CancellationToken.None);
            _now = 99;
            await interstitial.ShowAfterWinAsync(2, CancellationToken.None);
            _now = 100;
            await interstitial.ShowAfterWinAsync(3, CancellationToken.None);

            Assert.That(_ads.Shows, Is.EqualTo(2));
        }

        [Test]
        public async Task RemoteValues_ReplaceTheDefaults()
        {
            LevelWinInterstitial interstitial = Create(firstLevel: 8, levelInterval: 2, cooldown: 100);
            _remote["first"] = 1;
            _remote["interval"] = 1;
            _remote["cooldown"] = 0;

            await WinLevels(interstitial, 1, 3);

            Assert.That(_ads.Shows, Is.EqualTo(3));
        }

        [Test]
        public async Task ABlockedPlacement_IsNotShownAndTriesAgainOnTheNextWin()
        {
            LevelWinInterstitial interstitial = Create(firstLevel: 1, levelInterval: 1, cooldown: 0);
            _ads.Allowed = false;

            await interstitial.ShowAfterWinAsync(1, CancellationToken.None);
            _ads.Allowed = true;
            await interstitial.ShowAfterWinAsync(2, CancellationToken.None);

            Assert.That(_ads.Shows, Is.EqualTo(1));
        }

        [Test]
        public async Task AFailingAdvertisement_IsLoggedAndCompletes()
        {
            LevelWinInterstitial interstitial = Create(firstLevel: 1, levelInterval: 1, cooldown: 0);
            _ads.Throws = true;

            await interstitial.ShowAfterWinAsync(1, CancellationToken.None);

            Assert.That(_logs.Warnings, Is.EqualTo(1));
        }

        [Test]
        public async Task WithoutAPlacementOrService_ShowsNothing()
        {
            var noPlacement = new LevelWinInterstitial(new LevelWinInterstitialSettings(string.Empty, 1, 1, 0),
                _ => null, () => _now, _ads, _logs);
            var noService = new LevelWinInterstitial(new LevelWinInterstitialSettings(Placement, 1, 1, 0),
                _ => null, () => _now, null, _logs);

            await noPlacement.ShowAfterWinAsync(1, CancellationToken.None);
            await noService.ShowAfterWinAsync(1, CancellationToken.None);

            Assert.That(_ads.Shows, Is.EqualTo(0));
        }

        [Test]
        public async Task ShowOnFirstDueWin_ShowsAtTheFirstLevel_ThenKeepsTheInterval()
        {
            var interstitial = new LevelWinInterstitial(
                new LevelWinInterstitialSettings(Placement, 1, 3, 0, showOnFirstDueWin: true),
                _ => null, () => _now, _ads, _logs);

            await WinLevels(interstitial, 1, 1);
            int atFirstLevel = _ads.Shows;
            await WinLevels(interstitial, 2, 4);

            Assert.That(atFirstLevel, Is.EqualTo(1), "the first due win shows at once");
            Assert.That(_ads.Shows, Is.EqualTo(2), "then once every three wins");
        }

        [Test]
        public async Task TheShow_ReportsTheTrackingPlacement()
        {
            var placements = new Game.Tracking.AdTrackingPlacements();
            var interstitial = new LevelWinInterstitial(
                new LevelWinInterstitialSettings(Placement, 1, 1, 0, trackingPlacement: "level_end"),
                _ => null, () => _now, _ads, _logs, placements);

            await interstitial.ShowAfterWinAsync(1, CancellationToken.None);

            Assert.That(_ads.Shows, Is.EqualTo(1));
            Assert.That(placements.PlacementOf(Placement), Is.EqualTo("level_end"));
        }

        private LevelWinInterstitial Create(int firstLevel, int levelInterval, int cooldown) =>
            new LevelWinInterstitial(
                new LevelWinInterstitialSettings(Placement, firstLevel, levelInterval, cooldown, "first", "interval",
                    "cooldown"),
                key => _remote.TryGetValue(key, out long value) ? value : (long?)null, () => _now, _ads, _logs);

        private static async Task WinLevels(LevelWinInterstitial interstitial, int first, int last)
        {
            for (int level = first; level <= last; level++)
            {
                await interstitial.ShowAfterWinAsync(level, CancellationToken.None);
            }
        }

        private sealed class Ads : IAdvertisingService
        {
            public bool Allowed { get; set; } = true;
            public bool Throws { get; set; }
            public int Shows { get; private set; }

            public AdvertisingServiceSnapshot Current => throw new NotSupportedException();
            public event Action<AdvertisingServiceSnapshot> Changed { add { } remove { } }
            public event Action<AdvertisingShowResult> ShowCompleted { add { } remove { } }
            public event Action<AdvertisingImpression> ImpressionRecorded { add { } remove { } }
            public event Action<AdvertisingClick> ClickRecorded { add { } remove { } }
            public event Action<AdvertisingRevenue> RevenuePaid { add { } remove { } }
            public event Action<AdvertisingFailure> FailureReported { add { } remove { } }

            public AdvertisingAccessDecision CanShow(string placementId) =>
                Allowed ? AdvertisingAccessDecision.Allow() : AdvertisingAccessDecision.Block("blocked");

            public Task<AdvertisingShowResult> ShowAsync(string placementId,
                CancellationToken cancellationToken = default)
            {
                if (Throws)
                {
                    throw new InvalidOperationException("show failed");
                }

                Shows++;
                return Task.FromResult(new AdvertisingShowResult("request", placementId,
                    AdvertisingShowStatus.Completed));
            }

            public Task InitializeAsync(CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
            public bool IsRemoved(string placementId) => throw new NotSupportedException();
            public void SetRemoved(string placementId, bool removed) => throw new NotSupportedException();
            public Task<AdvertisingOperationResult> PreloadAsync(string placementId,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<AdvertisingOperationResult> ShowDisplayAsync(string placementId,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(string placementId, bool visible,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
            public Task<AdvertisingOperationResult> DestroyDisplayAsync(string placementId,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private sealed class Logs : ILogService
        {
            public int Warnings { get; private set; }
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) => Log(level, message, null);

            public void Log(LogLevel level, string message, Exception exception)
            {
                if (level == LogLevel.Warning)
                {
                    Warnings++;
                }
            }
        }
    }
}
