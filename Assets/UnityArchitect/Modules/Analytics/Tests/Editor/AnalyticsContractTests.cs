using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace UnityArchitect.Systems.Analytics.Tests
{
    [TestFixture]
    public sealed class AnalyticsContractTests
    {
        [Test]
        public void Options_WhenDefaultsAreUsed_ExposeStableLimits()
        {
            var options = new AnalyticsOptions();

            Assert.That(options.CollectionEnabled, Is.True);
            Assert.That(
                options.QueueCapacity,
                Is.EqualTo(AnalyticsOptions.DefaultQueueCapacity));
            Assert.That(
                options.BatchSize,
                Is.EqualTo(AnalyticsOptions.DefaultBatchSize));
            Assert.That(
                options.MaximumPropertiesPerEvent,
                Is.EqualTo(
                    AnalyticsOptions.DefaultMaximumPropertiesPerEvent));
            Assert.That(
                options.MaximumStringLength,
                Is.EqualTo(AnalyticsOptions.DefaultMaximumStringLength));
        }

        [Test]
        public void Options_WhenLimitsAreInvalid_RejectsBeforeConstruction()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsOptions(queueCapacity: 0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsOptions(
                    queueCapacity: AnalyticsOptions.MaximumQueueCapacity + 1));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsOptions(queueCapacity: 4, batchSize: 5));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsOptions(
                    maximumPropertiesPerEvent:
                        AnalyticsOptions.MaximumPropertiesPerEventLimit + 1));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsOptions(maximumStringLength: 0));
        }

        [Test]
        public void ValueFactories_WhenRead_ReturnTypedInvariantValues()
        {
            AnalyticsValue text = AnalyticsValue.FromString(null);
            AnalyticsValue boolean = AnalyticsValue.FromBoolean(true);
            AnalyticsValue integer = AnalyticsValue.FromInteger(42);
            AnalyticsValue number = AnalyticsValue.FromNumber(2.5d);

            Assert.That(text.Type, Is.EqualTo(AnalyticsValueType.String));
            Assert.That(text.TryGetString(out string textValue), Is.True);
            Assert.That(textValue, Is.Empty);
            Assert.That(text.TryGetInteger(out _), Is.False);

            Assert.That(boolean.TryGetBoolean(out bool boolValue), Is.True);
            Assert.That(boolValue, Is.True);
            Assert.That(boolean.ToString(), Is.EqualTo("True"));

            Assert.That(integer.TryGetInteger(out long integerValue), Is.True);
            Assert.That(integerValue, Is.EqualTo(42));
            Assert.That(integer.ToString(), Is.EqualTo("42"));

            Assert.That(number.TryGetNumber(out double numberValue), Is.True);
            Assert.That(numberValue, Is.EqualTo(2.5d));
            Assert.That(number.ToString(), Is.EqualTo("2.5"));
        }

        [Test]
        public void ValueFactories_WhenNumberIsNonFinite_RejectsValue()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AnalyticsValue.FromNumber(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AnalyticsValue.FromNumber(double.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => AnalyticsValue.FromNumber(double.NegativeInfinity));
        }

        [Test]
        public void ValueEquality_WhenValuesMatch_UsesValueSemantics()
        {
            AnalyticsValue first = AnalyticsValue.FromString("midcore");
            AnalyticsValue same = AnalyticsValue.FromString("midcore");
            AnalyticsValue different = AnalyticsValue.FromString("puzzle");

            Assert.That(first.Equals(same), Is.True);
            Assert.That(first.Equals((object)same), Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(first.Equals(different), Is.False);
        }

        [Test]
        public void ValueEquality_DefaultValueEqualsEmptyString()
        {
            AnalyticsValue empty = AnalyticsValue.FromString(string.Empty);
            AnalyticsValue value = default;

            Assert.That(value.Equals(empty), Is.True);
            Assert.That(empty.Equals(value), Is.True);
            Assert.That(value.Equals((object)empty), Is.True);
            Assert.That(value.TryGetString(out string text), Is.True);
            Assert.That(text, Is.Empty);
        }

        [Test]
        public void ValueHash_DefaultAndEmptyString_AreInterchangeableDictionaryKeys()
        {
            AnalyticsValue empty = AnalyticsValue.FromString(string.Empty);
            AnalyticsValue value = default;
            var values = new Dictionary<AnalyticsValue, int> { [value] = 1 };

            Assert.That(value.GetHashCode(), Is.EqualTo(empty.GetHashCode()));
            Assert.That(values[empty], Is.EqualTo(1));
            Assert.That(AnalyticsValue.FromString(null).Equals(value), Is.True);
        }

        [Test]
        public void ValueEquality_DistinctTypes_RemainDistinct()
        {
            AnalyticsValue[] values =
            {
                AnalyticsValue.FromString("1"),
                AnalyticsValue.FromBoolean(true),
                AnalyticsValue.FromInteger(1),
                AnalyticsValue.FromNumber(1d)
            };

            Assert.That(new HashSet<AnalyticsValue>(values).Count, Is.EqualTo(values.Length));
        }

        [Test]
        public void ValueEquality_EqualTypedValues_HaveEqualHashes()
        {
            AnalyticsValue[] values =
            {
                AnalyticsValue.FromBoolean(false),
                AnalyticsValue.FromInteger(long.MinValue),
                AnalyticsValue.FromNumber(2.5d),
                AnalyticsValue.FromString("text")
            };
            AnalyticsValue[] same =
            {
                AnalyticsValue.FromBoolean(false),
                AnalyticsValue.FromInteger(long.MinValue),
                AnalyticsValue.FromNumber(2.5d),
                AnalyticsValue.FromString("text")
            };

            for (int index = 0; index < values.Length; index++)
            {
                Assert.That(values[index].Equals(same[index]), Is.True);
                Assert.That(values[index].GetHashCode(), Is.EqualTo(same[index].GetHashCode()));
            }

            Assert.That(AnalyticsValue.FromNumber(0d).Equals(AnalyticsValue.FromNumber(-0d)), Is.True);
            Assert.That(AnalyticsValue.FromNumber(0d).GetHashCode(), Is.EqualTo(AnalyticsValue.FromNumber(-0d).GetHashCode()));
        }

        [Test]
        public void UserProperty_DefaultStruct_HashIsSafe()
        {
            AnalyticsUserProperty property = default;

            Assert.DoesNotThrow(() => property.GetHashCode());
            Assert.That(property.Equals(default(AnalyticsUserProperty)), Is.True);
            Assert.That(property.Equals(AnalyticsUserProperty.Clear("name")), Is.False);
        }

        [Test]
        public void EventRequest_DefaultParameter_RejectsAtRequestBoundary()
        {
            ArgumentException failure = Assert.Throws<ArgumentException>(
                () => new ContractEventRequest("event_name", default(AnalyticsParameter)));

            Assert.That(failure.ParamName, Is.EqualTo("parameters"));
        }

        [Test]
        public void ParameterConstructors_WhenTyped_PreserveNameAndValue()
        {
            var parameters = new[]
            {
                new AnalyticsParameter(" text ", "value"),
                new AnalyticsParameter("boolean", true),
                new AnalyticsParameter("integer", 3),
                new AnalyticsParameter("long", 4L),
                new AnalyticsParameter("float", 1.5f),
                new AnalyticsParameter("double", 2.5d),
                new AnalyticsParameter(
                    "typed",
                    AnalyticsValue.FromInteger(8))
            };

            Assert.That(parameters[0].Name, Is.EqualTo("text"));
            Assert.That(parameters[0].Value.ToString(), Is.EqualTo("value"));
            Assert.That(parameters[1].Value.Type,
                Is.EqualTo(AnalyticsValueType.Boolean));
            Assert.That(parameters[2].Value.Type,
                Is.EqualTo(AnalyticsValueType.Integer));
            Assert.That(parameters[3].Value.ToString(), Is.EqualTo("4"));
            Assert.That(parameters[4].Value.Type,
                Is.EqualTo(AnalyticsValueType.Number));
            Assert.That(parameters[5].Value.ToString(), Is.EqualTo("2.5"));
            Assert.That(parameters[6].Value.ToString(), Is.EqualTo("8"));

            Assert.Throws<ArgumentException>(
                () => new AnalyticsParameter(" ", 1));
        }

        [Test]
        public void EventRequest_WhenCreated_NormalizesAndFreezesParameters()
        {
            var request = new ContractEventRequest(
                " level_started ",
                new AnalyticsParameter("level", 7));

            Assert.That(request.Name, Is.EqualTo("level_started"));
            Assert.That(request.Properties.Count, Is.EqualTo(1));
            Assert.That(
                request.Properties["level"].TryGetInteger(out long level),
                Is.True);
            Assert.That(level, Is.EqualTo(7));

            var mutable = (IDictionary<string, AnalyticsValue>)
                request.Properties;
            Assert.Throws<NotSupportedException>(
                () => mutable.Add(
                    "score",
                    AnalyticsValue.FromInteger(10)));
        }

        [Test]
        public void EventRequest_WhenParametersDuplicate_RejectsRequest()
        {
            Assert.Throws<ArgumentException>(
                () => new ContractEventRequest(
                    "level_started",
                    new AnalyticsParameter("level", 1),
                    new AnalyticsParameter("level", 2)));
        }

        [Test]
        public void UserProperty_WhenSetOrCleared_UsesStableValueSemantics()
        {
            AnalyticsUserProperty set = AnalyticsUserProperty.Set(
                " player_level ",
                AnalyticsValue.FromInteger(4));
            AnalyticsUserProperty same = AnalyticsUserProperty.Set(
                "player_level",
                AnalyticsValue.FromInteger(4));
            AnalyticsUserProperty clear =
                AnalyticsUserProperty.Clear("player_level");

            Assert.That(set.Name, Is.EqualTo("player_level"));
            Assert.That(set.HasValue, Is.True);
            Assert.That(set.Equals(same), Is.True);
            Assert.That(set.Equals((object)same), Is.True);
            Assert.That(set.GetHashCode(), Is.EqualTo(same.GetHashCode()));
            Assert.That(clear.HasValue, Is.False);
            Assert.That(clear.Equals(set), Is.False);
            Assert.Throws<ArgumentException>(
                () => AnalyticsUserProperty.Clear(string.Empty));
        }

        [Test]
        public void TrackResult_WhenCreated_ValidatesStatusAndPendingCount()
        {
            var accepted = new AnalyticsTrackResult(
                AnalyticsTrackStatus.Accepted,
                2);
            var dropped = new AnalyticsTrackResult(
                AnalyticsTrackStatus.DroppedQueueFull,
                2);

            Assert.That(accepted.Accepted, Is.True);
            Assert.That(accepted.PendingEventCount, Is.EqualTo(2));
            Assert.That(dropped.Accepted, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsTrackResult(
                    (AnalyticsTrackStatus)int.MaxValue,
                    0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new AnalyticsTrackResult(
                    AnalyticsTrackStatus.Accepted,
                    -1));
        }

        [Test]
        public void Snapshot_WhenCreated_ValidatesAndNormalizesState()
        {
            var snapshot = new AnalyticsServiceSnapshot(
                AnalyticsServiceState.Degraded,
                isInitialized: true,
                collectionEnabled: true,
                isFlushing: false,
                pendingEventCount: 2,
                pendingUserPropertyCount: 1,
                sentEventCount: 8,
                droppedEventCount: 3);

            Assert.That(snapshot.State,
                Is.EqualTo(AnalyticsServiceState.Degraded));
            Assert.That(snapshot.IsInitialized, Is.True);
            Assert.That(snapshot.CollectionEnabled, Is.True);
            Assert.That(snapshot.IsFlushing, Is.False);
            Assert.That(snapshot.PendingEventCount, Is.EqualTo(2));
            Assert.That(snapshot.PendingUserPropertyCount, Is.EqualTo(1));
            Assert.That(snapshot.SentEventCount, Is.EqualTo(8));
            Assert.That(snapshot.DroppedEventCount, Is.EqualTo(3));
            Assert.That(snapshot.LastError, Is.Empty);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSnapshot(
                    (AnalyticsServiceState)int.MaxValue,
                    0,
                    0,
                    0,
                    0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSnapshot(
                    AnalyticsServiceState.Ready,
                    -1,
                    0,
                    0,
                    0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSnapshot(
                    AnalyticsServiceState.Ready,
                    0,
                    -1,
                    0,
                    0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSnapshot(
                    AnalyticsServiceState.Ready,
                    0,
                    0,
                    -1,
                    0));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => CreateSnapshot(
                    AnalyticsServiceState.Ready,
                    0,
                    0,
                    0,
                    -1));
        }

        [Test]
        public void Enums_WhenRead_KeepStableContractValues()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    AnalyticsValueType.String,
                    AnalyticsValueType.Boolean,
                    AnalyticsValueType.Integer,
                    AnalyticsValueType.Number
                },
                Enum.GetValues(typeof(AnalyticsValueType)));
            CollectionAssert.AreEqual(
                new[]
                {
                    AnalyticsTrackStatus.Accepted,
                    AnalyticsTrackStatus.DroppedCollectionDisabled,
                    AnalyticsTrackStatus.DroppedDisposed,
                    AnalyticsTrackStatus.DroppedQueueFull,
                    AnalyticsTrackStatus.DroppedNotSent
                },
                Enum.GetValues(typeof(AnalyticsTrackStatus)));
        }

        private static AnalyticsServiceSnapshot CreateSnapshot(
            AnalyticsServiceState state,
            int pendingEvents,
            int pendingUserProperties,
            long sentEvents,
            long droppedEvents)
        {
            return new AnalyticsServiceSnapshot(
                state,
                isInitialized: false,
                collectionEnabled: false,
                isFlushing: false,
                pendingEvents,
                pendingUserProperties,
                sentEvents,
                droppedEvents);
        }

        private sealed class ContractEventRequest : AnalyticsEventRequest
        {
            public ContractEventRequest(
                string name,
                params AnalyticsParameter[] parameters)
                : base(name, parameters)
            {
            }
        }
    }
}
