using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    public sealed class RuntimeLogToastQueueTests
    {
        [Test]
        public void Toasts_ThemeLoadsFromResources()
        {
            Assert.That(Resources.Load<ThemeStyleSheet>(UnityRuntimeLogToasts.ThemeResource), Is.Not.Null);
        }

        [Test]
        public void Add_WhenBelowMinimumLevel_IgnoresMessage()
        {
            RuntimeLogToastQueue queue = new RuntimeLogToastQueue(DebugSeverity.Warning, 4f);

            Assert.That(queue.Add(LogType.Log, "info"), Is.False);
            Assert.That(queue.Add(LogType.Warning, "warning"), Is.True);
            Assert.That(queue.Add(LogType.Exception, "exception"), Is.True);
        }

        [Test]
        public void Tick_ShowsAtMostThreeAndHidesAfterDuration()
        {
            RuntimeLogToastQueue queue = new RuntimeLogToastQueue(DebugSeverity.Info, 4f);
            for (int index = 0; index < 5; index++)
            {
                queue.Add(LogType.Error, "error " + index);
            }

            Assert.That(queue.Tick(0f), Is.True);
            Assert.That(queue.Visible.Count, Is.EqualTo(RuntimeLogToastQueue.MaximumVisible));
            Assert.That(queue.Visible[0].Severity, Is.EqualTo(DebugSeverity.Error));
            Assert.That(queue.Tick(1f), Is.False);
            queue.Tick(4f);
            Assert.That(queue.Visible.Count, Is.EqualTo(2));
            Assert.That(queue.Visible[0].Text, Is.EqualTo("error 3"));
        }

        [Test]
        public void Add_WhenSameMessageIsShowing_DropsRepeat()
        {
            RuntimeLogToastQueue queue = new RuntimeLogToastQueue(DebugSeverity.Info, 4f);
            queue.Add(LogType.Warning, "same");
            queue.Tick(0f);

            Assert.That(queue.Add(LogType.Warning, "same"), Is.False);
            queue.Tick(5f);
            Assert.That(queue.Add(LogType.Warning, "same"), Is.True);
        }

        [Test]
        public void Add_WhenWaitingIsFull_DropsOldest()
        {
            RuntimeLogToastQueue queue = new RuntimeLogToastQueue(DebugSeverity.Info, 4f);
            for (int index = 0; index < RuntimeLogToastQueue.MaximumWaiting + 1; index++)
            {
                queue.Add(LogType.Log, "log " + index);
            }

            queue.Tick(0f);
            Assert.That(queue.Visible[0].Text, Is.EqualTo("log 1"));
        }

        [Test]
        public void Shorten_KeepsFirstLineRedactsAndLimitsLength()
        {
            Assert.That(RuntimeLogToastQueue.Shorten("first\nsecond"), Is.EqualTo("first"));
            Assert.That(RuntimeLogToastQueue.Shorten("password=abc"), Is.EqualTo("[Sensitive log line redacted]"));
            string longText = new string('a', RuntimeLogToastQueue.MaximumLength + 20);
            Assert.That(RuntimeLogToastQueue.Shorten(longText).Length, Is.EqualTo(RuntimeLogToastQueue.MaximumLength + 1));
        }
    }
}
