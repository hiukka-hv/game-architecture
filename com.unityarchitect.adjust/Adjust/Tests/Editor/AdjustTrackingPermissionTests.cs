using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Adjust.Editor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.Adjust.Tests
{
    [TestFixture]
    public sealed class AdjustTrackingPermissionTests
    {
        [Test]
        [Timeout(5000)]
        public async Task Request_CompletesWithTheAnswer_WhateverItIs()
        {
            const int denied = 2;
            int asked = 0;
            var permission = new AdjustTrackingPermission(callback =>
            {
                asked++;
                callback(denied);
            }, TimeSpan.FromSeconds(4), () => true);

            await permission.RequestAsync();

            Assert.That(asked, Is.EqualTo(1));
        }

        [Test]
        [Timeout(5000)]
        public async Task Request_WithoutAnAnswer_StopsWaitingAtTheTimeout()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("No answer"));
            var permission = new AdjustTrackingPermission(_ => { }, TimeSpan.FromMilliseconds(50), () => true);

            await permission.RequestAsync();
        }

        [Test]
        [Timeout(5000)]
        public async Task Request_WhileTheAppIsInactive_DoesNotAsk()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("No answer"));
            int asked = 0;
            var permission = new AdjustTrackingPermission(_ => asked++, TimeSpan.FromMilliseconds(100), () => false);

            await permission.RequestAsync();

            Assert.That(asked, Is.Zero);
        }

        [Test]
        [Timeout(5000)]
        public async Task Request_WhenCancelled_Throws()
        {
            using var source = new CancellationTokenSource();
            var permission = new AdjustTrackingPermission(_ => { }, TimeSpan.FromSeconds(60), () => true);
            Task request = permission.RequestAsync(source.Token);
            source.Cancel();

            bool cancelled = false;
            try
            {
                await request;
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }

            Assert.That(cancelled, Is.True);
        }

        [Test]
        public void Config_AsksForNothingByDefault()
        {
            AdjustConfig config = ScriptableObject.CreateInstance<AdjustConfig>();
            Assert.That(config.RequestTrackingPermission, Is.False);
            Assert.That(config.TrackingPermissionTimeoutSeconds, Is.GreaterThan(0));
            UnityEngine.Object.DestroyImmediate(config);
        }

        [TestCase("Used for ads that fit you.", true, null)]
        [TestCase("", true, "Usage Description")]
        [TestCase("Used for ads that fit you.", false, "framework")]
        public void BuildCheck_NamesWhatIosMisses(string description, bool hasFramework, string expected)
        {
            string problem = AdjustTrackingPermissionBuildCheck.FindProblem("AdjustConfig", description, hasFramework);

            if (expected == null)
            {
                Assert.That(problem, Is.Null);
                return;
            }

            Assert.That(problem, Does.Contain(expected));
        }
    }
}
