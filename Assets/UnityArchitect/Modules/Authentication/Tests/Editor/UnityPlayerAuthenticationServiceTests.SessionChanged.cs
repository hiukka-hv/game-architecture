using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;
using Outcome = UnityArchitect.Systems.Authentication.PlayerAuthenticationOutcome;

namespace UnityArchitect.Authentication.Tests
{
    public sealed partial class UnityPlayerAuthenticationServiceTests
    {
        [Test]
        public async Task SessionChanged_WhenCommandsFinish_NotifiesSubscribersEvenIfOneFails()
        {
            UnityPlayerAuthenticationService service = Create();
            int notifications = 0;
            service.SessionChanged += () => throw new InvalidOperationException("subscriber failure");
            service.SessionChanged += () => notifications++;

            await service.SignInAsync(_provider.Id);
            int afterSignIn = notifications;
            await service.SignOutAsync();

            Assert.That(afterSignIn, Is.GreaterThan(0));
            Assert.That(notifications, Is.GreaterThan(afterSignIn));
            await service.CloseAsync();
        }

        [Test]
        public async Task SessionChanged_WhenSdkSignsOut_IsRaisedWithoutCommand()
        {
            UnityPlayerAuthenticationService service = Create();
            await service.SignInAsync(_provider.Id);
            int notifications = 0;
            service.SessionChanged += () => notifications++;

            _proxy.Raise("SignedOut");

            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(service.CurrentSession, Is.Null);
            await service.CloseAsync();
        }
    }
}
