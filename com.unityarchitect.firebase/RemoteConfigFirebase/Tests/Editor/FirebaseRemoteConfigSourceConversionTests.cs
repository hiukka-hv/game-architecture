using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Tests
{
    [TestFixture]
    public sealed class FirebaseRemoteConfigSourceConversionTests
    {
        [Test]
        public void ToFirebaseValue_MapsEachDeclaredType()
        {
            Assert.That(FirebaseRemoteConfigSource.ToFirebaseValue(RemoteConfigValue.FromString("a")), Is.EqualTo("a"));
            Assert.That(FirebaseRemoteConfigSource.ToFirebaseValue(RemoteConfigValue.FromBoolean(true)), Is.EqualTo(true));
            Assert.That(FirebaseRemoteConfigSource.ToFirebaseValue(RemoteConfigValue.FromInteger(7)), Is.EqualTo(7L));
            Assert.That(FirebaseRemoteConfigSource.ToFirebaseValue(RemoteConfigValue.FromNumber(1.5)), Is.EqualTo(1.5d));
            Assert.That(FirebaseRemoteConfigSource.ToFirebaseValue(RemoteConfigValue.FromJson("{}")), Is.EqualTo("{}"));
        }

        [TestCase(0d, 0UL)]
        [TestCase(1500d, 1500UL)]
        [TestCase(12d * 60d * 60d * 1000d, 43200000UL)]
        public void ToMilliseconds_ConvertsDuration(double milliseconds, ulong expected)
        {
            Assert.That(FirebaseRemoteConfigSource.ToMilliseconds(TimeSpan.FromMilliseconds(milliseconds)), Is.EqualTo(expected));
        }

        [Test]
        public void ReadInto_WhenAKeyCannotBeRead_NamesItAndReadsTheNext()
        {
            var values = new Dictionary<string, RemoteConfigValue>();
            var issues = new List<string>();

            FirebaseRemoteConfigSource.ReadInto(values, issues, "bad", RemoteConfigValueType.Integer,
                () => throw new FormatException("not a number"));
            FirebaseRemoteConfigSource.ReadInto(values, issues, "good", RemoteConfigValueType.Integer,
                () => RemoteConfigValue.FromInteger(5));

            Assert.That(values.Keys, Is.EqualTo(new[] { "good" }));
            Assert.That(issues, Has.Count.EqualTo(1));
            StringAssert.Contains("'bad'", issues[0]);
        }

        [Test]
        public void ToMilliseconds_RejectsNegativeDuration()
        {
            Assert.That(
                () => FirebaseRemoteConfigSource.ToMilliseconds(TimeSpan.FromSeconds(-1)),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Constructor_RejectsInvalidArguments()
        {
            var defaults = new Dictionary<string, RemoteConfigValue>();

            Assert.That(
                () => new FirebaseRemoteConfigSource(null, TimeSpan.Zero, TimeSpan.FromSeconds(1)),
                Throws.TypeOf<ArgumentNullException>());
            Assert.That(
                () => new FirebaseRemoteConfigSource(defaults, TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(1)),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(
                () => new FirebaseRemoteConfigSource(defaults, TimeSpan.Zero, TimeSpan.Zero),
                Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }
}
