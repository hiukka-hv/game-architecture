using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using System;
using Game.Persistent;
using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Advertising;

namespace Game.Tests.Persistent.Advertising
{
    public sealed class AdRemovalTests
    {
        [Test]
        public void Removal_CombinesPurchaseAndDebugAndDebugNeverRestoresAPurchase()
        {
            var removal = new AdRemoval();
            int changes = 0;
            removal.Changed += () => changes++;

            removal.SetPurchased(new[] { "banner", "interstitial" });
            removal.SetPurchased(new[] { "interstitial", "banner" });
            removal.SetDebug("rewarded", true);
            removal.SetDebug("banner", false);

            Assert.That(changes, Is.EqualTo(2), "Repeating the same state raises nothing.");
            Assert.That(removal.IsRemoved("banner"), Is.True);
            Assert.That(removal.IsRemoved("rewarded"), Is.True);
            Assert.That(removal.IsRemovedByDebug("rewarded"), Is.True);
            Assert.That(removal.IsRemovedByPurchase("rewarded"), Is.False);
            Assert.That(removal.IsRemoved("app_open"), Is.False);
        }

        [Test]
        public void Policy_BlocksOnlyRemovedFormatsAndReportsChanges()
        {
            var removal = new AdRemoval();
            var policy = new AdRemovalAccessPolicy(removal);
            int changes = 0;
            policy.Changed += () => changes++;

            removal.SetDebug("interstitial", true);

            Assert.That(policy.Evaluate(Placement("inter", "interstitial", AdvertisingBehavior.Fullscreen)).Allowed,
                Is.False);
            Assert.That(policy.Evaluate(Placement("bottom", "banner", AdvertisingBehavior.Display)).Allowed, Is.True);
            Assert.That(changes, Is.EqualTo(1));

            policy.Dispose();
            removal.SetDebug("banner", true);
            Assert.That(changes, Is.EqualTo(1), "A disposed policy stops listening.");
        }

        [Test]
        public async Task Rewarded_IsEarnedWithoutAnAdWhenItsFormatIsRemoved()
        {
            var removal = new AdRemoval();
            ShowRecorder service = ShowRecorder.Create(AdvertisingShowStatus.RewardEarned);
            var ads = new GameRewardedAds((IAdvertisingService)(object)service, new Catalog(), removal);

            Assert.That(await ads.ShowAsync("revive"), Is.True);
            Assert.That(service.Shows, Is.EqualTo(1));

            removal.SetDebug("rewarded", true);
            Assert.That(await ads.ShowAsync("revive"), Is.True);
            Assert.That(service.Shows, Is.EqualTo(1), "A removed format shows no ad.");
        }

        [Test]
        public void DebugSection_TogglesEachFormatAndShowsThePurchase()
        {
            var removal = new AdRemoval();
            removal.SetPurchased(new[] { "rewarded" });
            DebugPage page = new AdsDebugSection(removal, new Catalog()).CreatePage();
            var toggle = (DebugToggle)page.Controls.Single(control => control.Label == "Remove rewarded");
            var purchased = (DebugValue)page.Controls.Single(control => control.Label == "Removed by purchase");

            Assert.That(purchased.GetValue(), Is.EqualTo("rewarded"));
            Assert.That(toggle.GetValue(), Is.True);
            toggle.SetValueAsync(false, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(removal.IsRemoved("rewarded"), Is.True, "debug never restores a purchase");

            removal.SetPurchased(Array.Empty<string>());
            toggle.SetValueAsync(true, CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(removal.IsRemovedByDebug("rewarded"), Is.True);
        }

        private static AdvertisingPlacementDefinition Placement(string id, string format, AdvertisingBehavior behavior)
        {
            return new AdvertisingPlacementDefinition(id, format, behavior, false, TimeSpan.Zero, 0);
        }

        private sealed class Catalog : IAdvertisingCatalog
        {
            public IReadOnlyList<AdvertisingPlacementDefinition> Placements { get; } =
                new[] { Placement("revive", "rewarded", AdvertisingBehavior.Rewarded) };

        }

        // Only ShowAsync is used; every other member of the service fails the test if called.
        public class ShowRecorder : DispatchProxy
        {
            public int Shows { get; private set; }
            private AdvertisingShowStatus _status;

            public static ShowRecorder Create(AdvertisingShowStatus status)
            {
                object proxy = Create<IAdvertisingService, ShowRecorder>();
                ((ShowRecorder)proxy)._status = status;
                return (ShowRecorder)proxy;
            }

            protected override object Invoke(MethodInfo targetMethod, object[] args)
            {
                if (targetMethod.Name != nameof(IAdvertisingService.ShowAsync))
                {
                    throw new NotSupportedException(targetMethod.Name);
                }

                Shows++;
                return Task.FromResult(new AdvertisingShowResult("request", (string)args[0], _status, string.Empty));
            }
        }
    }
}
