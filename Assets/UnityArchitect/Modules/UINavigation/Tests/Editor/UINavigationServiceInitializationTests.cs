using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UINavigationServiceInitializationTests
    {
        private const string HomeRoute = "screens/home";

        [Test]
        public void Constructor_DefaultPath_InitializesImmediately()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider(HomeRoute);

            using (UINavigationService service =
                   new UINavigationService(
                       targetProvider,
                       HomeRoute))
            {
                IUIScreenNavigator navigator = service;

                Assert.That(targetProvider.AcquireCount, Is.EqualTo(1));
                Assert.That(navigator.CurrentRoute, Is.EqualTo(HomeRoute));
                Assert.That(navigator.Depth, Is.EqualTo(1));
            }

            Assert.That(
                targetProvider.LeaseDisposeCount,
                Is.EqualTo(1));
        }

        [Test]
        public void Module_DefaultPath_InitializesWhenResolved()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider(HomeRoute);

            using (IApplication application =
                   CreateApplication(
                       targetProvider,
                       false))
            {
                Assert.That(targetProvider.AcquireCount, Is.EqualTo(0));

                UINavigationService service = application.Services
                    .GetRequiredService<UINavigationService>();
                IUIScreenNavigator navigator = service;

                Assert.That(targetProvider.AcquireCount, Is.EqualTo(1));
                Assert.That(navigator.CurrentRoute, Is.EqualTo(HomeRoute));
            }
        }

        [Test]
        public void Module_DeferredPath_CachesServiceBeforeActivation()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider(HomeRoute);

            using (IApplication application =
                   CreateApplication(
                       targetProvider,
                       true))
            {
                UINavigationService service = application.Services
                    .GetRequiredService<UINavigationService>();
                IUIScreenNavigator navigator = application.Services
                    .GetRequiredService<IUIScreenNavigator>();

                Assert.That(navigator, Is.SameAs(service));
                Assert.That(targetProvider.AcquireCount, Is.EqualTo(0));
                Assert.ThrowsAsync<InvalidOperationException>(
                    async () =>
                        await navigator.PushAsync(
                            new UINavigationRequest("screens/next")).ConfigureAwait(false));

                service.Initialize();
                service.Initialize();

                Assert.That(targetProvider.AcquireCount, Is.EqualTo(1));
                Assert.That(navigator.CurrentRoute, Is.EqualTo(HomeRoute));
                Assert.That(navigator.Depth, Is.EqualTo(1));
            }

            Assert.That(
                targetProvider.LeaseDisposeCount,
                Is.EqualTo(1));
        }

        [Test]
        public void Initialize_WhenTargetIsInvalid_CleansUpAndCanRetry()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider("screens/wrong");

            using (IApplication application =
                   CreateApplication(
                       targetProvider,
                       true))
            {
                UINavigationService service = application.Services
                    .GetRequiredService<UINavigationService>();
                IUIScreenNavigator navigator = service;

                Assert.Throws<InvalidOperationException>(
                    () => service.Initialize());
                Assert.That(navigator.Depth, Is.EqualTo(0));
                Assert.That(
                    targetProvider.LeaseDisposeCount,
                    Is.EqualTo(1));

                targetProvider.TargetRoute = HomeRoute;
                service.Initialize();

                Assert.That(targetProvider.AcquireCount, Is.EqualTo(2));
                Assert.That(navigator.CurrentRoute, Is.EqualTo(HomeRoute));
                Assert.That(navigator.Depth, Is.EqualTo(1));
            }

            Assert.That(
                targetProvider.LeaseDisposeCount,
                Is.EqualTo(2));
        }

        [Test]
        public void Initialize_AfterDeferredDisposal_DoesNotAcquireTarget()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider(HomeRoute);
            IApplication application =
                CreateApplication(
                    targetProvider,
                    true);
            UINavigationService service = application.Services
                .GetRequiredService<UINavigationService>();

            application.Dispose();

            Assert.Throws<ObjectDisposedException>(
                () => service.Initialize());
            Assert.That(targetProvider.AcquireCount, Is.EqualTo(0));
        }

        private static IApplication CreateApplication(
            IUINavigationTargetProvider targetProvider,
            bool deferInitialization)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton(targetProvider);
            builder.Modules.Add(
                new UINavigationModule(
                    HomeRoute,
                    deferInitialization));
            return builder.Build();
        }

        private sealed class StubTargetProvider :
            IUINavigationTargetProvider
        {
            public string TargetRoute { get; set; }
            public int AcquireCount { get; private set; }
            public int LeaseDisposeCount { get; private set; }

            public StubTargetProvider(string targetRoute)
            {
                TargetRoute = targetRoute;
            }

            public void Validate(
                string route,
                UINavigationLayer layer)
            {
            }

            public IUINavigationTargetLease AcquireInitial(
                string route,
                UINavigationLayer layer)
            {
                AcquireCount++;
                return new StubLease(
                    this,
                    new StubTarget(TargetRoute));
            }

            public Task<IUINavigationTargetLease> AcquireAsync(
                string route,
                UINavigationLayer layer,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult<IUINavigationTargetLease>(
                    new StubLease(
                        this,
                        new StubTarget(TargetRoute)));
            }

            private sealed class StubLease : IUINavigationTargetLease
            {
                private StubTargetProvider _owner;

                public IUINavigationTarget Target { get; }

                public StubLease(
                    StubTargetProvider owner,
                    IUINavigationTarget target)
                {
                    _owner = owner;
                    Target = target;
                }

                public void Dispose()
                {
                    StubTargetProvider owner = _owner;
                    _owner = null;

                    if (owner != null)
                    {
                        owner.LeaseDisposeCount++;
                    }
                }
            }
        }

        private sealed class StubTarget : IUINavigationTarget
        {
            public string Route { get; }
            public UINavigationLayer Layer => UINavigationLayer.Screen;

            public StubTarget(string route)
            {
                Route = route;
            }

            public Task PrepareAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task EnterAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task ExitAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task PauseAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task ResumeAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }
    }
}
