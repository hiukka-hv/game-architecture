using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UINavigationServicePopupTests
    {
        private const string Home = "screens/home";
        private const string First = "popups/first";
        private const string Second = "popups/second";

        private List<string> _calls;
        private UINavigationService _service;

        [SetUp]
        public void SetUp()
        {
            _calls = new List<string>();
            _service = new UINavigationService(new Provider(_calls), Home);
            _calls.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            _service.Dispose();
        }

        [Test]
        public async Task Present_EntersScopeAfterPrepareAndBeforeEnter()
        {
            await _service.PresentAsync(new UINavigationRequest(First));

            Assert.That(_calls, Is.EqualTo(new[] { "prepare:" + First, "scope:" + First, "enter:" + First }));
        }

        [Test]
        public async Task DismissRoute_WhenAnotherPopupIsOnTop_ClosesNothing()
        {
            await _service.PresentAsync(new UINavigationRequest(First), UIPopupPresentationMode.Stack);
            await _service.PresentAsync(new UINavigationRequest(Second), UIPopupPresentationMode.Stack);

            Assert.That(await _service.DismissAsync(First), Is.False);
            Assert.That(Popups.Depth, Is.EqualTo(2));
            Assert.That(await _service.DismissAsync(Second), Is.True);
            Assert.That(await _service.DismissAsync(Second), Is.False);
            Assert.That(Popups.CurrentRoute, Is.EqualTo(First));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public async Task DismissRoute_WhenRouteIsEmpty_ClosesNothing(string route)
        {
            await _service.PresentAsync(new UINavigationRequest(First), UIPopupPresentationMode.Stack);

            Assert.That(await _service.DismissAsync(route), Is.False);
            Assert.That(Popups.CurrentRoute, Is.EqualTo(First));
            Assert.That(await _service.DismissAsync(Popups.CurrentRoute), Is.True);
            Assert.That(await _service.DismissAsync(Popups.CurrentRoute), Is.False);
        }

        [Test]
        public async Task Present_WhenEnterFails_RestoresPreviousPopup()
        {
            await _service.PresentAsync(new UINavigationRequest(First), UIPopupPresentationMode.Stack);
            Provider.FailEnterRoute = Second;

            try
            {
                Assert.CatchAsync<Exception>(
                    () => _service.PresentAsync(new UINavigationRequest(Second), UIPopupPresentationMode.Stack));
            }
            finally
            {
                Provider.FailEnterRoute = null;
            }

            Assert.That(Popups.CurrentRoute, Is.EqualTo(First));
            Assert.That(_calls, Does.Contain("resume:" + First));
        }

        private IUIPopupService Popups => _service;

        private sealed class Provider : IUINavigationTargetProvider
        {
            internal static string FailEnterRoute;
            private readonly List<string> _calls;

            internal Provider(List<string> calls)
            {
                _calls = calls;
            }

            public void Validate(string route, UINavigationLayer layer)
            {
            }

            public IUINavigationTargetLease AcquireInitial(string route, UINavigationLayer layer)
            {
                return new Lease(new Target(route, layer, _calls), _calls);
            }

            public Task<IUINavigationTargetLease> AcquireAsync(
                string route,
                UINavigationLayer layer,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult<IUINavigationTargetLease>(new Lease(new Target(route, layer, _calls), _calls));
            }
        }

        private sealed class Lease : IUINavigationScopedTargetLease
        {
            private readonly List<string> _calls;
            public IUINavigationTarget Target { get; }

            internal Lease(IUINavigationTarget target, List<string> calls)
            {
                Target = target;
                _calls = calls;
            }

            public void EnterScope() => _calls.Add("scope:" + Target.Route);

            public void Dispose()
            {
            }
        }

        private sealed class Target : IUINavigationTarget
        {
            private readonly List<string> _calls;
            public string Route { get; }
            public UINavigationLayer Layer { get; }

            internal Target(string route, UINavigationLayer layer, List<string> calls)
            {
                Route = route;
                Layer = layer;
                _calls = calls;
            }

            public Task PrepareAsync(UINavigationContext context, CancellationToken cancellationToken = default)
            {
                return Record("prepare");
            }

            public Task EnterAsync(UINavigationContext context, CancellationToken cancellationToken = default)
            {
                return Route == Provider.FailEnterRoute
                    ? Task.FromException(new InvalidOperationException("controlled enter"))
                    : Record("enter");
            }

            public Task ExitAsync(UINavigationContext context, CancellationToken cancellationToken = default)
            {
                return Record("exit");
            }

            public Task PauseAsync(UINavigationContext context, CancellationToken cancellationToken = default)
            {
                return Record("pause");
            }

            public Task ResumeAsync(UINavigationContext context, CancellationToken cancellationToken = default)
            {
                return Record("resume");
            }

            private Task Record(string call)
            {
                _calls.Add(call + ":" + Route);
                return Task.CompletedTask;
            }
        }
    }
}
