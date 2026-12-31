using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Analytics;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class CompositeAnalyticsProviderTests
    {
        private readonly List<Exception> _reported = new List<Exception>();
        private RecordingAnalyticsProvider _first;
        private RecordingAnalyticsProvider _second;
        private long _sequence;

        [SetUp]
        public void SetUp()
        {
            _reported.Clear();
            _first = new RecordingAnalyticsProvider();
            _second = new RecordingAnalyticsProvider();
        }

        [Test]
        public void TrackingPermission_ComesFromTheFirstProviderThatAsksForOne()
        {
            var silent = ScriptableObject.CreateInstance<FixedAnalyticsProviderFactoryAsset>();
            var asking = ScriptableObject.CreateInstance<FixedAnalyticsProviderFactoryAsset>();
            CompositeAnalyticsProviderFactoryAsset composite =
                CompositeAnalyticsProviderFactoryAsset.Create(new[] { silent, asking });
            Assert.That(composite.CreateTrackingPermission(), Is.Null);

            asking.TrackingPermission = new GrantedPermission();

            Assert.That(composite.CreateTrackingPermission(), Is.SameAs(asking.TrackingPermission));
            UnityEngine.Object.DestroyImmediate(composite);
            UnityEngine.Object.DestroyImmediate(asking);
            UnityEngine.Object.DestroyImmediate(silent);
        }

        private sealed class GrantedPermission : ITrackingPermission
        {
            public Task RequestAsync(System.Threading.CancellationToken cancellationToken = default) =>
                Task.CompletedTask;
        }

        [Test]
        public async Task Send_WhenOneProviderFails_TheOtherGetsEachEventOnceAndTheFailingOneCatchesUp()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _second.SendFailuresRemaining = 1;

            await composite.SendBatchAsync(new[] { Event("a") });
            await composite.SendBatchAsync(new[] { Event("b") });

            Assert.That(Names(_first.SentEvents), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(Names(_second.SentEvents), Is.EqualTo(new[] { "a", "b" }));
            Assert.That(composite.BacklogOf(1), Is.Zero);
            Assert.That(_reported, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Send_WhenEveryProviderFails_ThrowsAndHoldsNothing()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _first.SendFailuresRemaining = 1;
            _second.SendFailuresRemaining = 1;

            AggregateException failure = null;
            try
            {
                await composite.SendBatchAsync(new[] { Event("a") });
            }
            catch (AggregateException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);
            Assert.That(composite.BacklogOf(0), Is.Zero);
            Assert.That(composite.BacklogOf(1), Is.Zero);
        }

        [Test]
        public async Task Send_WhenAFailingProviderFallsTooFarBehind_DropsItsOldestEvents()
        {
            CompositeAnalyticsProvider composite = await StartedAsync(backlogCapacity: 2);
            _second.SendFailuresRemaining = 10;

            await composite.SendBatchAsync(new[] { Event("a"), Event("b"), Event("c") });

            Assert.That(composite.BacklogOf(1), Is.EqualTo(2));
            Assert.That(_reported, Has.Some.Message.Contains("dropped the 1 oldest"));
        }

        [Test]
        public async Task CollectionOff_DropsWhatAFailingProviderStillHeld()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _second.SendFailuresRemaining = 1;
            await composite.SendBatchAsync(new[] { Event("a") });

            await composite.SetCollectionEnabledAsync(false);
            await composite.SetCollectionEnabledAsync(true);
            await composite.FlushAsync();

            Assert.That(_second.SentEvents, Is.Empty);
            Assert.That(composite.BacklogOf(1), Is.Zero);
        }

        [Test]
        public async Task Initialize_WhenOneProviderFails_ItInitializesBeforeItsNextSend()
        {
            _second.InitializeFailuresRemaining = 1;
            CompositeAnalyticsProvider composite = await StartedAsync();

            await composite.SendBatchAsync(new[] { Event("a") });

            Assert.That(_second.CollectionStates, Is.EqualTo(new[] { true }));
            Assert.That(Names(_second.SentEvents), Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public async Task Flush_RetriesTheBacklogOfAProviderThatFailedEarlier()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _second.SendFailuresRemaining = 1;
            await composite.SendBatchAsync(new[] { Event("a") });

            await composite.FlushAsync();

            Assert.That(Names(_second.SentEvents), Is.EqualTo(new[] { "a" }));
            Assert.That(_second.FlushCount, Is.EqualTo(1));
        }

        [Test]
        public async Task UserProperties_WhenOneProviderFails_ItGetsTheLatestValueOnTheNextCall()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _second.UserPropertyFailuresRemaining = 1;

            await composite.ApplyUserPropertiesAsync(new[] { Property("tier", "free") });
            await composite.ApplyUserPropertiesAsync(new[] { Property("tier", "paid") });

            Assert.That(_first.AppliedUserProperties, Has.Count.EqualTo(2));
            Assert.That(_second.AppliedUserProperties, Has.Count.EqualTo(1));
            Assert.That(_second.AppliedUserProperties[0], Is.EqualTo(Property("tier", "paid")));
        }

        [Test]
        public void Factory_WhenProvidersAreMissingNestedOrRepeated_FailsValidation()
        {
            var leaf = ScriptableObject.CreateInstance<FixedAnalyticsProviderFactoryAsset>();
            var inner = ScriptableObject.CreateInstance<CompositeAnalyticsProviderFactoryAsset>();
            try
            {
                Assert.Throws<InvalidOperationException>(() => Composite().Validate(null));
                Assert.Throws<InvalidOperationException>(() => Composite(leaf, leaf).Validate(null));
                Assert.Throws<InvalidOperationException>(() => Composite(leaf, inner).Validate(null));
                Assert.Throws<InvalidOperationException>(() => Composite(leaf, null).Validate(null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(leaf);
                UnityEngine.Object.DestroyImmediate(inner);
            }
        }

        [Test]
        public void Factory_CreatesOneProviderFromEachListedFactory()
        {
            var leaf = ScriptableObject.CreateInstance<FixedAnalyticsProviderFactoryAsset>();
            try
            {
                IAnalyticsProvider provider = Composite(leaf).CreateProvider(null);

                Assert.That(provider, Is.TypeOf<CompositeAnalyticsProvider>());
                provider.Dispose();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(leaf);
            }
        }

        [Test]
        public async Task Validate_WhenOneProviderRejectsAnEvent_TheOtherStillSendsIt()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _first.OnEventValidation = analyticsEvent =>
            {
                if (analyticsEvent.Name == "long")
                {
                    throw new ArgumentException("Too long.");
                }
            };
            AnalyticsEvent rejected = Event("long");

            composite.ValidateEvent(rejected);
            await composite.SendBatchAsync(new[] { rejected, Event("ok") });

            Assert.That(Names(_first.SentEvents), Is.EqualTo(new[] { "ok" }));
            Assert.That(Names(_second.SentEvents), Is.EqualTo(new[] { "long", "ok" }));
            Assert.That(_reported, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Validate_WhenEveryProviderRejectsAnEvent_Throws()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _first.OnEventValidation = _ => throw new ArgumentException("First.");
            _second.OnEventValidation = _ => throw new ArgumentException("Second.");

            Assert.Throws<AggregateException>(() => composite.ValidateEvent(Event("a")));
            Assert.That(_reported, Is.Empty);
        }

        [Test]
        public async Task Send_WhenEveryProviderFailsAfterOneRejected_HandsBackOnlyWhatEachHeld()
        {
            CompositeAnalyticsProvider composite = await StartedAsync();
            _first.OnEventValidation = analyticsEvent =>
            {
                if (analyticsEvent.Name == "long")
                {
                    throw new ArgumentException("Too long.");
                }
            };
            _first.SendFailuresRemaining = 1;
            await composite.SendBatchAsync(new[] { Event("held") });
            _first.SendFailuresRemaining = 1;
            _second.SendFailuresRemaining = 1;

            Assert.ThrowsAsync<AggregateException>(() => composite.SendBatchAsync(new[] { Event("long") }));

            Assert.That(composite.BacklogOf(0), Is.EqualTo(1));
            Assert.That(composite.BacklogOf(1), Is.Zero);
        }

        private async Task<CompositeAnalyticsProvider> StartedAsync(
            int backlogCapacity = CompositeAnalyticsProvider.DefaultBacklogCapacity)
        {
            var composite = new CompositeAnalyticsProvider(
                new IAnalyticsProvider[] { _first, _second }, _reported.Add, backlogCapacity);
            await composite.InitializeAsync(true);
            return composite;
        }

        private AnalyticsEvent Event(string name) => new AnalyticsEvent(
            ++_sequence, name, new Dictionary<string, AnalyticsValue>(), null, DateTimeOffset.UtcNow,
            new AnalyticsOptions());

        private static AnalyticsUserProperty Property(string name, string value) =>
            AnalyticsUserProperty.Set(name, AnalyticsValue.FromString(value));

        private static List<string> Names(IEnumerable<AnalyticsEvent> events)
        {
            var names = new List<string>();
            foreach (AnalyticsEvent analyticsEvent in events)
            {
                names.Add(analyticsEvent.Name);
            }

            return names;
        }

        private static CompositeAnalyticsProviderFactoryAsset Composite(
            params UnityAnalyticsProviderFactoryAsset[] providers) =>
            CompositeAnalyticsProviderFactoryAsset.Create(providers);
    }
}
