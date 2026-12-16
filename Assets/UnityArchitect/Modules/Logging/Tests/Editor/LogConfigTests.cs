using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging.Tests
{
    [TestFixture]
    public sealed class LogConfigTests
    {
        private LogConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<LogConfig>();
            SynchronizeLevels(_config);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void IsEnabled_WhenConfigIsNew_EnablesEveryDefinedLevel()
        {
            Array levels = Enum.GetValues(typeof(LogLevel));

            for (int index = 0; index < levels.Length; index++)
            {
                Assert.That(_config.IsEnabled((LogLevel)levels.GetValue(index)), Is.True);
            }
        }

        [Test]
        public void GetPlainPrefix_WhenTagsContainBrackets_SanitizesTags()
        {
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("sourceTag").stringValue = " [GAME] ";
            SerializedProperty information =
                FindLevel(serialized, LogLevel.Information);
            information
                .FindPropertyRelative("tag")
                .stringValue = " [INFO] ";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(_config.GetPlainPrefix(LogLevel.Information), Is.EqualTo("[GAME][INFO]"));
        }

        [Test]
        public void Logger_InReleasePlayer_IgnoresReleaseMinimumOnlyWhenAsked()
        {
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("releaseMinimumLevel").intValue = (int)LogLevel.Warning;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(new UnityLogger(_config, true, false).IsEnabled(LogLevel.Information), Is.False);
            Assert.That(new UnityLogger(_config, false, false).IsEnabled(LogLevel.Information), Is.True);
            Assert.That(new UnityLogger(_config, true, true).IsEnabled(LogLevel.Information), Is.True);
        }

        [Test]
        public void IsEnabled_InReleasePlayer_DropsLevelsBelowReleaseMinimum()
        {
            Assert.That(_config.ReleaseMinimumLevel, Is.EqualTo(LogLevel.Information));
            SerializedObject serialized = new SerializedObject(_config);
            serialized.FindProperty("releaseMinimumLevel").intValue = (int)LogLevel.Warning;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(_config.IsEnabled(LogLevel.Information, false), Is.False);
            Assert.That(_config.IsEnabled(LogLevel.Warning, false), Is.True);
            Assert.That(_config.IsEnabled(LogLevel.Critical, false), Is.True);
            Assert.That(_config.IsEnabled(LogLevel.Trace, true), Is.True);
        }

        [Test]
        public void HasEnabledLevelBelow_WhenMinimumIsInformation_ReturnsTrue()
        {
            Assert.That(_config.HasEnabledLevelBelow(LogLevel.Information), Is.True);
        }

        [Test]
        public void PublicLevelMethods_WhenLevelIsUndefined_Throw()
        {
            LogLevel invalid = (LogLevel)int.MaxValue;

            Assert.Throws<ArgumentOutOfRangeException>(() => _config.IsEnabled(invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => _config.HasEnabledLevelBelow(invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => _config.GetLevelTag(invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => _config.GetEditorColor(invalid));
            Assert.Throws<ArgumentOutOfRangeException>(() => _config.GetPlainPrefix(invalid));
        }

        internal static SerializedProperty FindLevel(SerializedObject serialized, LogLevel level)
        {
            SerializedProperty levels =
                serialized.FindProperty("levels");

            for (int index = 0;
                 index < levels.arraySize;
                 index++)
            {
                SerializedProperty entry =
                    levels.GetArrayElementAtIndex(index);
                if (entry.FindPropertyRelative("level").intValue ==
                    (int)level)
                {
                    return entry;
                }
            }

            throw new InvalidOperationException(
                $"Missing serialized entry for {level}.");
        }

        internal static void SynchronizeLevels(LogConfig config)
        {
            MethodInfo synchronize =
                typeof(LogConfig).GetMethod("SynchronizeLevels", BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(synchronize, Is.Not.Null);
            synchronize.Invoke(config, null);
        }
    }
}
