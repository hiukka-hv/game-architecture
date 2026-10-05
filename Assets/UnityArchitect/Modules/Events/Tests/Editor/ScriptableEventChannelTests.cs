using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Tests
{
    [TestFixture]
    public sealed class ScriptableEventChannelTests
    {
        [Test]
        public void Raise_WhenNested_PreservesOuterAndInnerSubscriberOrder()
        {
            VoidEventChannel channel = CreateChannel<VoidEventChannel>();
            List<string> calls = new List<string>();
            bool nested = false;

            try
            {
                channel.Subscribe(() =>
                {
                    calls.Add(nested ? "nested first" : "outer first");
                    if (!nested)
                    {
                        nested = true;
                        channel.Raise();
                        nested = false;
                    }
                });
                channel.Subscribe(() => calls.Add(nested ? "nested last" : "outer last"));
                channel.Raise();
                Assert.That(calls, Is.EqualTo(new[]
                {
                    "outer first", "nested first", "nested last", "outer last"
                }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void RaiseUsesPriorityAndStableSubscriptionOrder()
        {
            IntEventChannel channel = CreateChannel<IntEventChannel>();
            var calls = new List<string>();

            try
            {
                channel.Subscribe(_ => calls.Add("normal-a"));
                channel.Subscribe(
                    _ => calls.Add("high"),
                    priority: 10);
                channel.Subscribe(_ => calls.Add("normal-b"));

                channel.Raise(1);

                CollectionAssert.AreEqual(
                    new[] { "high", "normal-a", "normal-b" },
                    calls);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void DisposedSubscriberIsSkippedDuringActiveRaise()
        {
            VoidEventChannel channel =
                CreateChannel<VoidEventChannel>();
            int calls = 0;
            IScriptableSubscription later = null;

            try
            {
                channel.Subscribe(
                    () => later.Dispose(),
                    priority: 10);
                later = channel.Subscribe(() => calls++);

                channel.Raise();

                Assert.That(calls, Is.Zero);
                Assert.That(channel.SubscriberCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void SubscriberAddedDuringRaiseStartsOnNextRaise()
        {
            VoidEventChannel channel =
                CreateChannel<VoidEventChannel>();
            int calls = 0;
            IScriptableSubscription added = null;

            try
            {
                channel.Subscribe(
                    () =>
                    {
                        added ??= channel.Subscribe(() => calls++);
                    });

                channel.Raise();
                Assert.That(calls, Is.Zero);

                channel.Raise();
                Assert.That(calls, Is.EqualTo(1));
            }
            finally
            {
                added?.Dispose();
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void RaiseAttemptsEverySubscriberAndAggregatesFailures()
        {
            VoidEventChannel channel =
                CreateChannel<VoidEventChannel>();
            int successfulCalls = 0;

            try
            {
                channel.Subscribe(
                    () => throw new InvalidOperationException("first"));
                channel.Subscribe(() => successfulCalls++);
                channel.Subscribe(
                    () => throw new ArgumentException("second"));

                AggregateException failure = Assert.Throws<
                    AggregateException>(() => channel.Raise());

                Assert.That(successfulCalls, Is.EqualTo(1));
                Assert.That(
                    failure.InnerExceptions.Count,
                    Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void SnapshotIdentifiesOwnerDescriptionAndHandler()
        {
            VoidEventChannel channel =
                CreateChannel<VoidEventChannel>();
            var owner = new GameObject("Subscriber Owner");

            try
            {
                IScriptableSubscription subscription = channel.Subscribe(
                    Receive,
                    priority: 4,
                    owner: owner,
                    description: "Player Died Listener");

                ScriptableSubscriberInfo[] snapshot =
                    channel.GetSubscriberSnapshot();

                Assert.That(snapshot, Has.Length.EqualTo(1));
                Assert.That(snapshot[0].Owner, Is.SameAs(owner));
                Assert.That(
                    snapshot[0].Description,
                    Is.EqualTo("Player Died Listener"));
                Assert.That(snapshot[0].MethodName, Is.EqualTo(nameof(Receive)));
                Assert.That(snapshot[0].Priority, Is.EqualTo(4));

                subscription.Dispose();
                Assert.That(
                    channel.GetSubscriberSnapshot(),
                    Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        [Test]
        public void NewRuntimeSessionClearsRetainedSubscribers()
        {
            VoidEventChannel channel =
                CreateChannel<VoidEventChannel>();

            try
            {
                IScriptableSubscription subscription =
                    channel.Subscribe(Receive);
                Assert.That(subscription.IsActive, Is.True);

                ScriptableRuntimeSession.BeginNewSessionForTests();

                Assert.That(channel.SubscriberCount, Is.Zero);
                Assert.That(subscription.IsActive, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(channel);
            }
        }

        private static TChannel CreateChannel<TChannel>()
            where TChannel : ScriptableEventChannelBase
        {
            return ScriptableObject.CreateInstance<TChannel>();
        }

        private static void Receive()
        {
        }
    }
}
