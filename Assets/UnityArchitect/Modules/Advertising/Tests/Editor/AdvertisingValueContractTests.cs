using System;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Systems.Advertising.Tests
{
    [TestFixture]
    public sealed class AdvertisingValueContractTests
    {
        [Test]
        public void PlacementDefinition_WhenRewarded_ExposesStableOwnedSemantics()
        {
            AdvertisingPlacementDefinition placement =
                Rewarded(
                    TimeSpan.FromSeconds(5d),
                    2);

            Assert.That(placement.Id, Is.EqualTo("reward"));
            Assert.That(placement.PlacementKey, Is.EqualTo("reward"));
            Assert.That(placement.FormatKey, Is.EqualTo("rewarded"));
            Assert.That(placement.Format, Is.EqualTo(AdvertisingFormat.Rewarded));
            Assert.That(placement.Behavior, Is.EqualTo(AdvertisingBehavior.Rewarded));
            Assert.That(placement.IsFullScreen, Is.True);
            Assert.That(placement.IsDisplay, Is.False);
            Assert.That(placement.GrantsReward, Is.True);
            Assert.That(placement.Enabled, Is.True);
            Assert.That(placement.MinimumInterval, Is.EqualTo(TimeSpan.FromSeconds(5d)));
            Assert.That(placement.MaxShowsPerSession, Is.EqualTo(2));
        }

        [Test]
        public void PlacementDefinition_WhenInputIsInvalid_RejectsBeforeConstruction()
        {
            Assert.Throws<ArgumentException>(
                () => new AdvertisingPlacementDefinition(
                    " ",
                    "rewarded",
                    AdvertisingBehavior.Rewarded,
                    false,
                    TimeSpan.Zero,
                    0));
            Assert.Throws<ArgumentException>(
                () => new AdvertisingPlacementDefinition(
                    "reward",
                    "reward ed",
                    AdvertisingBehavior.Rewarded,
                    false,
                    TimeSpan.Zero,
                    0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AdvertisingPlacementDefinition(
                    "reward",
                    "rewarded",
                    AdvertisingBehavior.Rewarded,
                    false,
                    TimeSpan.FromSeconds(-1d),
                    0));
        }

        [Test]
        public void ServiceSnapshot_WhenSourceArrayChanges_PreservesImmutableView()
        {
            var original = new AdvertisingPlacementSnapshot(
                "reward",
                "rewarded",
                AdvertisingBehavior.Rewarded,
                AdvertisingAvailability.Ready,
                false);
            var source = new[] { original };
            var snapshot = new AdvertisingServiceSnapshot(
                AdvertisingServiceState.Ready,
                AdvertisingConsentStatus.NotRequired,
                true,
                false,
                source);

            source[0] = new AdvertisingPlacementSnapshot(
                "other",
                "rewarded",
                AdvertisingBehavior.Rewarded,
                AdvertisingAvailability.Unavailable,
                false);

            Assert.That(
                snapshot.TryGetPlacement(" reward ", out var resolved),
                Is.True);
            Assert.That(resolved, Is.SameAs(original));
            Assert.That(snapshot.TryGetPlacement("missing", out _), Is.False);
            Assert.That(snapshot.TryGetPlacement(" ", out _), Is.False);
        }

        [Test]
        public void ShowAndOperationResults_WhenCreated_ExposeFinalStatusSemantics()
        {
            var rewarded = new AdvertisingShowResult(
                "request",
                "reward",
                AdvertisingShowStatus.RewardEarned,
                "done");
            var skipped = new AdvertisingOperationResult(
                "reward",
                AdvertisingOperationStatus.Skipped,
                "policy");

            Assert.That(rewarded.Succeeded, Is.True);
            Assert.That(rewarded.RewardEarned, Is.True);
            Assert.That(rewarded.Message, Is.EqualTo("done"));
            Assert.That(skipped.Succeeded, Is.False);
            Assert.That(skipped.Message, Is.EqualTo("policy"));
        }

        [Test]
        public void Revenue_WhenCurrencyIsValid_NormalizesAndPreservesPrecision()
        {
            var revenue = new AdvertisingRevenue(
                "reward",
                "rewarded",
                AdvertisingBehavior.Rewarded,
                "simulation",
                "Simulation",
                0.25m,
                "usd",
                AdvertisingRevenuePrecision.Exact);

            Assert.That(revenue.CurrencyCode, Is.EqualTo("USD"));
            Assert.That(revenue.Value, Is.EqualTo(0.25m));
            Assert.That(
                revenue.Precision,
                Is.EqualTo(AdvertisingRevenuePrecision.Exact));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AdvertisingRevenue(
                    "reward",
                    "rewarded",
                    AdvertisingBehavior.Rewarded,
                    "simulation",
                    string.Empty,
                    -1m,
                    "USD"));
        }

        [Test]
        public void ConsentSnapshot_WhenResolvedOrDegraded_ReportsInitializationBoundary()
        {
            var granted = new AdvertisingConsentSnapshot(
                true,
                false,
                AdvertisingConsentStatus.Obtained);
            var denied = new AdvertisingConsentSnapshot(
                true,
                false,
                AdvertisingConsentStatus.Denied);
            var degraded = new AdvertisingConsentSnapshot(
                true,
                true,
                AdvertisingConsentStatus.Obtained,
                " failed ");

            Assert.That(granted.CanInitializeAdvertising, Is.True);
            Assert.That(denied.CanInitializeAdvertising, Is.True);
            Assert.That(degraded.CanInitializeAdvertising, Is.False);
            Assert.That(degraded.LastError, Is.EqualTo("failed"));
            Assert.That(
                AdvertisingConsentSnapshot.Uninitialized()
                    .CanInitializeAdvertising,
                Is.False);
        }

        [Test]
        public void NativeOverlayRect_WhenValid_UsesNormalizedValueSemantics()
        {
            var first = new AdvertisingNativeOverlayRect(
                0.1f,
                0.2f,
                0.3f,
                0.4f);
            var second = new AdvertisingNativeOverlayRect(
                0.1f,
                0.2f,
                0.3f,
                0.4f);

            Assert.That(first, Is.EqualTo(second));
            Assert.That(first == second, Is.True);
            Assert.That(first != second, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AdvertisingNativeOverlayRect(
                    0.9f,
                    0f,
                    0.2f,
                    0.2f));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AdvertisingNativeOverlayRect(
                    float.NaN,
                    0f,
                    0.2f,
                    0.2f));
        }

        [Test]
        public void SimulationViewOptions_WhenFormatChanges_UsesFormatDefaults()
        {
            AdvertisingSimulationViewOptions banner =
                AdvertisingSimulationViewOptions.DefaultFor("banner");
            AdvertisingSimulationViewOptions mrec =
                AdvertisingSimulationViewOptions.DefaultFor("mrec");
            AdvertisingSimulationViewOptions native =
                AdvertisingSimulationViewOptions.DefaultFor("native");

            Assert.That(banner.ReferenceSize, Is.EqualTo(new Vector2(320f, 50f)));
            Assert.That(banner.AdaptiveWidth, Is.True);
            Assert.That(mrec.ReferenceSize, Is.EqualTo(new Vector2(300f, 250f)));
            Assert.That(mrec.Anchor, Is.EqualTo(AdvertisingSimulationAnchor.Center));
            Assert.That(native.ReferenceSize, Is.EqualTo(new Vector2(360f, 120f)));
            Assert.That(
                native.Anchor,
                Is.EqualTo(AdvertisingSimulationAnchor.BottomCenter));
        }

        [Test]
        public void AccessContext_WhenOperationIsInvalid_RejectsIt()
        {
            AdvertisingPlacementDefinition placement =
                Rewarded();
            var context = new AdvertisingAccessContext(
                placement,
                AdvertisingAccessOperation.Present);

            Assert.That(context.Placement, Is.SameAs(placement));
            Assert.That(
                context.Operation,
                Is.EqualTo(AdvertisingAccessOperation.Present));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AdvertisingAccessContext(
                    placement,
                    (AdvertisingAccessOperation)999));
        }

        private static AdvertisingPlacementDefinition Rewarded(
            TimeSpan? minimumInterval = null,
            int maxShowsPerSession = 0)
        {
            return new AdvertisingPlacementDefinition(
                "reward",
                "rewarded",
                AdvertisingBehavior.Rewarded,
                false,
                minimumInterval ?? TimeSpan.Zero,
                maxShowsPerSession);
        }
    }
}
