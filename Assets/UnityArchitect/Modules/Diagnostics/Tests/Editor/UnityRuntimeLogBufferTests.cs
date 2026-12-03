using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    [TestFixture]
    public sealed class UnityRuntimeLogBufferTests
    {
        private readonly List<UnityEngine.Object> _ownedObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _ownedObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object.DestroyImmediate(_ownedObjects[index]);
            }

            _ownedObjects.Clear();
        }

        [Test]
        public void LogBuffer_WhenCapacityExceeded_BoundsSnapshotAndRedactsCredentials()
        {
            GameObject owner = new GameObject("LogBufferTest");
            _ownedObjects.Add(owner);
            UnityRuntimeLogBuffer buffer = owner.AddComponent<UnityRuntimeLogBuffer>();
            MethodInfo receive = typeof(UnityRuntimeLogBuffer).GetMethod("Receive",
                BindingFlags.Instance | BindingFlags.NonPublic);
            for (int index = 0; index < 210; index++)
            {
                receive.Invoke(buffer, new object[] { "message-" + index, string.Empty, LogType.Log });
            }
            string[] snapshot = buffer.Read();
            Assert.That(snapshot.Length, Is.EqualTo(200));
            StringAssert.Contains("message-10", snapshot[0]);
            StringAssert.Contains("message-209", snapshot[199]);
            receive.Invoke(buffer, new object[] { "api_key=test-secret-value", "trace", LogType.Error });
            string entry = buffer.Read()[199];
            StringAssert.DoesNotContain("test-secret-value", entry);
            StringAssert.Contains("redacted", entry);
            buffer.Clear();
            Assert.That(buffer.Read(), Is.Empty);
            Assert.That(snapshot.Length, Is.EqualTo(200));
        }

        [Test]
        public void Receive_WhenMessageHasNoMarker_KeepsTextUnchanged()
        {
            UnityRuntimeLogBuffer buffer = CreateBuffer();

            Receive(buffer, "Loaded scene Menu", "at Scene.Load()", LogType.Log);

            UnityRuntimeLogEntry entry = buffer.ReadEntries()[0];
            Assert.That(entry.Message, Is.EqualTo("Loaded scene Menu"));
            Assert.That(entry.StackTrace, Is.EqualTo("at Scene.Load()"));
        }

        [Test]
        public void Receive_WhenOneLineIsSensitive_RedactsOnlyThatLine()
        {
            UnityRuntimeLogBuffer buffer = CreateBuffer();

            Receive(buffer, "first\nAuthorization: Bearer abc\nlast", string.Empty, LogType.Warning);

            string message = buffer.ReadEntries()[0].Message;
            StringAssert.Contains("first", message);
            StringAssert.Contains("last", message);
            StringAssert.Contains("redacted", message);
            StringAssert.DoesNotContain("abc", message);
        }

        [Test]
        public void ErrorCount_CountsErrorsAndSurvivesEvictionUntilCleared()
        {
            UnityRuntimeLogBuffer buffer = CreateBuffer();

            Receive(buffer, "error", string.Empty, LogType.Error);
            for (int index = 0; index < 250; index++)
            {
                Receive(buffer, "info " + index, string.Empty, LogType.Log);
            }

            Assert.That(buffer.ErrorCount, Is.EqualTo(1));
            buffer.Clear();
            Assert.That(buffer.ErrorCount, Is.Zero);
        }

        [Test]
        public void StopCapture_WhenCalled_IgnoresLaterMessagesAndKeepsSnapshot()
        {
            UnityRuntimeLogBuffer buffer = CreateBuffer();
            Receive(buffer, "before", string.Empty, LogType.Log);

            buffer.StopCapture();
            buffer.StopCapture();
            Receive(buffer, "after", string.Empty, LogType.Log);

            Assert.That(buffer.Read(), Has.Length.EqualTo(1));
            StringAssert.Contains("before", buffer.Read()[0]);
        }

        private UnityRuntimeLogBuffer CreateBuffer()
        {
            GameObject owner = new GameObject("LogBufferTest");
            _ownedObjects.Add(owner);
            return owner.AddComponent<UnityRuntimeLogBuffer>();
        }

        private static void Receive(UnityRuntimeLogBuffer buffer, string message, string stack, LogType type)
        {
            typeof(UnityRuntimeLogBuffer)
                .GetMethod("Receive", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(buffer, new object[] { message, stack, type });
        }
    }
}
