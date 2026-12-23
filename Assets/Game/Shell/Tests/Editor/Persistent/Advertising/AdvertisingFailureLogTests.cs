using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;

namespace Game.Tests.Persistent.Advertising
{
    public sealed class AdvertisingFailureLogTests
    {
        private FailingAds _ads;
        private RecordingLog _log;
        private double _now;
        private AdvertisingFailureLog _failures;

        [SetUp]
        public void SetUp()
        {
            _ads = new FailingAds();
            _log = new RecordingLog();
            _now = 100d;
            _failures = new AdvertisingFailureLog(_ads, _log, () => _now);
            _failures.InitializeAsync().GetAwaiter().GetResult();
        }

        [Test]
        public void Failure_IsLoggedWithPlacementStageCodeAndRetry()
        {
            _ads.Fail(Load("204", 2));

            Assert.That(_log.Warnings, Has.Count.EqualTo(1));
            Assert.That(_log.Warnings[0], Does.Contain("Load").And.Contain("'rewarded'").And.Contain("204")
                .And.Contain("No fill").And.Contain("Retry 2"));
        }

        [Test]
        public void SameFailure_IsLoggedOnceAMinute_AndAnotherCodeAtOnce()
        {
            _ads.Fail(Load("204", 1));
            _ads.Fail(Load("204", 2));
            Assert.That(_log.Warnings, Has.Count.EqualTo(1));

            _ads.Fail(Load("-1009", 3));
            Assert.That(_log.Warnings, Has.Count.EqualTo(2));

            _now += AdvertisingFailureLog.RepeatIntervalSeconds;
            _ads.Fail(Load("204", 4));
            Assert.That(_log.Warnings, Has.Count.EqualTo(3));
        }

        [Test]
        public void Shutdown_StopsLogging()
        {
            _failures.ShutdownAsync().GetAwaiter().GetResult();

            _ads.Fail(Load("204", 1));

            Assert.That(_log.Warnings, Is.Empty);
        }

        private static AdvertisingFailure Load(string code, int retry) =>
            new AdvertisingFailure("rewarded", "test", AdvertisingFailureStage.Load, code, "No fill", true, retry, 4d);

        private sealed class RecordingLog : ILogService
        {
            public readonly List<string> Warnings = new List<string>();

            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) => Warnings.Add(message);
            public void Log(LogLevel level, string message, Exception exception) => Warnings.Add(message);
        }

        private sealed class FailingAds : IAdvertisingService
        {
            public event Action<AdvertisingFailure> FailureReported;
            public event Action<AdvertisingServiceSnapshot> Changed { add { } remove { } }
            public event Action<AdvertisingShowResult> ShowCompleted { add { } remove { } }
            public event Action<AdvertisingImpression> ImpressionRecorded { add { } remove { } }
            public event Action<AdvertisingClick> ClickRecorded { add { } remove { } }
            public event Action<AdvertisingRevenue> RevenuePaid { add { } remove { } }

            public AdvertisingServiceSnapshot Current => throw new NotSupportedException();

            public void Fail(AdvertisingFailure failure) => FailureReported?.Invoke(failure);

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public AdvertisingAccessDecision CanShow(string placementId) => throw new NotSupportedException();

            public bool IsRemoved(string placementId) => false;

            public void SetRemoved(string placementId, bool removed) => throw new NotSupportedException();

            public Task<AdvertisingOperationResult> PreloadAsync(string placementId,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task<AdvertisingShowResult> ShowAsync(string placementId,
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
    }
}
